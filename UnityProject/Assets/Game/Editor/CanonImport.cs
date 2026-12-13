using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using M1;
using V=UnityEngine.Vector3;

namespace M2
{
    // SMPL-H names are side-prefixed. The joints called Shoulder are the upper arms.
    public class CanonImport : AssetPostprocessor
    {
        [Serializable] class Selection {public Take[] clips=default;}
        [Serializable] class Take {public string fbx="",sha256="";}
        const string Root="Assets/Game/Resources/Canon/";
        void OnPreprocessAudio()
        {
            if(!assetPath.StartsWith(Root+"Voice/"))return;
            var m=(AudioImporter)assetImporter;
            var settings=m.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat=AudioCompressionFormat.PCM;
            settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData=true;
            m.defaultSampleSettings=settings;
        }
        void OnPreprocessModel()
        {
            if(!assetPath.StartsWith(Root+"Flow/"))return;
            var m=(ModelImporter)assetImporter;
            m.materialImportMode=ModelImporterMaterialImportMode.None;
            m.animationType=ModelImporterAnimationType.Human;
            m.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            m.importAnimation=true;
            m.importNormals=ModelImporterNormals.Calculate;
            m.animationCompression=ModelImporterAnimationCompression.Off;
            var desc=m.humanDescription;
            string[] map={"Pelvis","L_Hip","R_Hip","L_Knee","R_Knee","L_Ankle","R_Ankle",
                "Spine1","Spine2","Neck","Head","L_Collar","R_Collar","L_Shoulder","R_Shoulder",
                "L_Elbow","R_Elbow","L_Wrist","R_Wrist","L_Foot","R_Foot"};
            HumanBone Bone(int i,string bone)=>new HumanBone {boneName=bone,humanName=HumanTrait.BoneName[i],
                limit=new HumanLimit {useDefaultValues=true}};
            var bones=map.Select((b,i)=>Bone(i,b)).ToList();
            bones.Add(Bone((int)HumanBodyBones.UpperChest,"Spine3"));
            int finger=(int)HumanBodyBones.LeftThumbProximal;
            foreach(string side in new[]{"L_","R_"})
                foreach(string f in new[]{"Thumb","Index","Middle","Ring","Pinky"})
                    for(int j=1;j<=3;j++)bones.Add(Bone(finger++,side+f+j));
            desc.human=bones.ToArray();
            desc.upperArmTwist=desc.lowerArmTwist=.5f;
            desc.armStretch=desc.legStretch=.03f;
            m.humanDescription=desc;
        }
        [MenuItem("Lab/Sync FlowHMR and Japanese WAV")]
        public static void Sync()
        {
            var script=JsonUtility.FromJson<Script>(File.ReadAllText(Root+"script.json"));
            void Import(string input,string output,string ext,string[] paths=null)
            {
                if(!Directory.Exists(input))return;
                Directory.CreateDirectory(Root+output);
                var seen=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var src in paths??Directory.GetFiles(input,"*."+ext,SearchOption.AllDirectories))
                {
                    string id=Path.GetFileNameWithoutExtension(src);
                    if(ext=="wav")
                    {
                        var match=System.Text.RegularExpressions.Regex.Match(id,@"(?i)(?:^|[_-])0*([1-9]|[1-5][0-9]|6[0-4])(B?)(?=$|[_-])");
                        if(!match.Success)continue;
                        id=int.Parse(match.Groups[1].Value).ToString("D2")+match.Groups[2].Value.ToUpperInvariant();
                        if(!script.lines.Any(b=>b.id==id))continue;
                    }
                    if(!seen.Add(id))throw new InvalidDataException("Duplicate "+ext+" for "+id);
                    var path=Root+output+"/"+id+"."+ext;
                    if(File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(src)) &&
                        (ext=="wav" || AssetImporter.GetAtPath(path) is ModelImporter saved && saved.clipAnimations.Length==1))continue;
                    if(!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(src)))
                        File.Copy(src,path,true);
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                    if(ext!="fbx")continue;
                    var m=(ModelImporter)AssetImporter.GetAtPath(path);
                    var takes=m.defaultClipAnimations;
                    if(takes.Length!=1)throw new InvalidDataException(path+" expected one take");
                    var c=takes[0];
                    c.name=Path.GetFileNameWithoutExtension(path);
                    c.loopTime=false;
                    c.lockRootRotation=c.lockRootHeightY=c.lockRootPositionXZ=true;
                    c.heightFromFeet=true;
                    m.clipAnimations=takes;
                    m.SaveAndReimport();
                    var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(x=>x.name==c.name);
                    Debug.Log($"CANON import {clip.name} human={clip.humanMotion} {clip.length} seconds");
                    if(!clip.humanMotion || clip.length<=0)throw new InvalidDataException(path);
                }
            }
            Import("../assets/animations/flowhmr","Flow","fbx");
            const string batch="../assets/animations/flowhmr_batch5/";
            var picks=JsonUtility.FromJson<Selection>(File.ReadAllText(batch+"selection.json")).clips;
            if(picks.Length!=16)throw new InvalidDataException("Batch 5 count");
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                foreach(var pick in picks){
                    string actual=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(batch+pick.fbx))).Replace("-","").ToLowerInvariant();
                    if(actual!=pick.sha256)throw new InvalidDataException("Batch 5 checksum "+pick.fbx);
                }
            }
            Import(batch,"Flow","fbx",picks.Select(c=>batch+c.fbx).ToArray());
            Import(Environment.GetEnvironmentVariable("CANON_WAV")??"../assets/audio/canon","Voice","wav");
            AssetDatabase.Refresh();
            string missing=string.Join(", ",JsonUtility.FromJson<LibraryData>(File.ReadAllText(Root+"slots.json")).slots
                .Where(slot=>!File.Exists(Root+"Flow/"+slot.file+".fbx")).Select(slot=>slot.file));
            Debug.Log("CANON pending gestures: "+missing);
        }
        [MenuItem("Lab/Validate complete voice and motion library")]
        public static void ValidateDelivery()
        {
            var slots=JsonUtility.FromJson<LibraryData>(File.ReadAllText(Root+"slots.json")).slots;
            var lines=JsonUtility.FromJson<Script>(File.ReadAllText(Root+"script.json")).lines;
            var pending=slots.Where(slot=>!AssetDatabase.LoadAllAssetsAtPath(Root+"Flow/"+slot.file+".fbx")
                .OfType<AnimationClip>().Any(c=>c.name==slot.file && c.humanMotion && c.length>.25f)).Select(slot=>slot.id)
                .Concat(lines.Where(b=>!AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"Voice/"+b.id+".wav")).Select(b=>b.id)).ToArray();
            if(pending.Length!=0 || slots.Length!=52 || lines.Length!=68)
                throw new InvalidDataException("Missing delivery: "+string.Join(", ",pending));
        }
        [MenuItem("Lab/Prepare playable stage")]
        public static void Prepare()
        {
            Sync();
            var scene=EditorSceneManager.OpenScene(Assemble.Destination);
            var p=UnityEngine.Object.FindAnyObjectByType<LabPlay>();
            var root=p.transform.Find("Blocking");
            if(!root){root=new GameObject("Blocking").transform;root.SetParent(p.transform,false);}
            void Mark(string id,V pos,float yaw)
            {
                var t=root.Find(id);
                if(!t){t=new GameObject(id).transform;t.SetParent(root,false);}
                t.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
            }
            Mark("Sofa",new V(-1.56f,0,-1.27f),92);
            Mark("Whiteboard",new V(-1.32f,0,-.52f),108);
            Mark("Oven",new V(.85f,0,1.31f),-112);
            Mark("Window",new V(.56f,0,-1.46f),-70);
            Mark("Icebox",new V(-1.25f,0,-.55f),110);
            Mark("Table",new V(-.79f,.409f,-1.12f),0);
            Mark("Lifter",new V(0,.76f,-9),0);
            p.brain.DefaultBlend=new Unity.Cinemachine.CinemachineBlendDefinition(Unity.Cinemachine.CinemachineBlendDefinition.Styles.EaseInOut,.44f);
            p.shots[1].Lens.FieldOfView=33;
            p.shots[1].transform.LookAt(new V(.23f,1.18f,.76f));
            if(!EditorSceneManager.SaveScene(scene,Assemble.Destination))throw new IOException();
        }
        public static void Install(){Prepare();EditorApplication.Exit(0);}
    }
}