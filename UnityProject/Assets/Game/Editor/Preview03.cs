using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using M1;
using V=UnityEngine.Vector3;

namespace M2
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Preview03
    {
        const string Key="M3.Preview";
        static string Folder=>Path.GetFullPath(Application.dataPath+"/../../verification/canon_v03/preview/");
        static LabPlay p;
        static Sequence s;
        static Texture2D rgb;
        static RenderTexture target;
        static IEnumerator route;
        static int last,errors,count;
        static double started;
        static float due;
        public static void Run()
        {
            Directory.CreateDirectory(Folder);

            EditorSceneManager.OpenScene("Assets/Scenes/Lab_Playable.unity");
            SessionState.SetBool(Key,true);
            Arm();EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        static void Arm()
        {
            if(!SessionState.GetBool(Key,false))return;
            EditorApplication.update-=Tick;EditorApplication.update+=Tick;
            Application.logMessageReceived-=Log;Application.logMessageReceived+=Log;
            started=EditorApplication.timeSinceStartup;
        }
        static void Log(string message,string trace,LogType type)
        {
            if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert) errors++;
        }
        static void Check(bool test,string msg)
        {
            if(!test)throw new Exception("CANON FAIL "+msg);
            Debug.Log("CANON PASS "+msg);
        }
        static void Snap(string name)
        {
            Canvas.ForceUpdateCanvases();
            foreach(var c in Camera.allCameras)if(c.targetTexture==s.prop.LCD)c.Render();
            p.lens.Render();
            var prev=RenderTexture.active;RenderTexture.active=target;
            rgb.ReadPixels(new Rect(0,0,1920,1080),0,0);rgb.Apply();RenderTexture.active=prev;
            File.WriteAllBytes(Folder+name+".jpg",rgb.EncodeToJPG(90));
            count++;
            if(name.StartsWith("Rig") || name is "Wave" or "Frame19" or "Profile" or "Reading"){
                var a=p.actors[0];
                var phone=s.transform.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="H04_FlipPhone_Hero_v03(Clone)");
                var hand=a.Bone(HumanBodyBones.RightHand);
                var elbow=a.Bone(HumanBodyBones.RightLowerArm);
                var shoulder=a.Bone(HumanBodyBones.RightUpperArm);
                var palm=a.Bone(HumanBodyBones.RightMiddleProximal).position-hand.position;
                Debug.Log($"ARM {name} elbowHeight={elbow.position.y-shoulder.position.y:F3} wristAngle={V.Angle(hand.position-elbow.position,palm):F1}");
                if(phone){
                    var mesh=new Mesh();
                    var skin=a.skins.First(x=>x.name=="Performance");skin.BakeMesh(mesh);
                    var bones=skin.bones;
                    var weights=skin.sharedMesh.boneWeights;
                    foreach(var bone in Enumerable.Range((int)HumanBodyBones.RightThumbProximal,15).Select(n=>(HumanBodyBones)n))
                        Debug.Log($"JOINT {name} {bone} {phone.InverseTransformPoint(a.Bone(bone).position):F4} scale={skin.transform.lossyScale:F3}");
                    var points=mesh.vertices.Select((v,i)=>(p:phone.InverseTransformPoint(skin.transform.TransformPoint(v/skin.transform.lossyScale.x)),bone:bones[weights[i].boneIndex0]))
                        .Where(x=>x.bone.IsChildOf(hand)).GroupBy(x=>x.bone).ToArray();
                    if(name=="Frame19" || name=="Reading"){
                        File.WriteAllLines(Folder+name+".csv",points.SelectMany(q=>q.Select(x=>$"{x.bone.name},{x.p.x:F6},{x.p.y:F6},{x.p.z:F6}")));
                    }
                    foreach(var group in points){
                        float Gap(V pt){
                            V d=new V(Mathf.Abs(pt.x)-.0225f,Mathf.Abs(pt.y-.103f)-.098f,Mathf.Abs(pt.z)-.0065f);
                            return Mathf.Max(d.x,Mathf.Max(d.y,d.z))*890;
                        }
                        Debug.Log($"GRIP {name} {group.Key.name} min_mm={group.Min(x=>Gap(x.p)):F1} avg={group.Aggregate(V.zero,(t,x)=>t+x.p)/group.Count():F3}");
                    }
                    UnityEngine.Object.Destroy(mesh);
                }
            }
            if(s.Line?.id is "18" or "27"){
                var a=p.actors[s.Line.who];var finger=a.Bone(HumanBodyBones.RightIndexDistal);
                var tip=finger.position+(finger.position-finger.parent.position).normalized*.016f;
                var lip=(a.Eye.position+a.Bone(HumanBodyBones.RightEye).position)*.5f+a.Bone(HumanBodyBones.Head).TransformDirection(new V(0,-.045f,.021f));
                Debug.Log($"CONTACT {name} progress={s.Progress:F3} tip={tip:F4} lip={lip:F4} gap={V.Distance(tip,lip):F4}");
            }
            Debug.Log($"CANON SNAP {name} frame={last} {p.lab.activeTime} shot={p.Shot} t={Time.time:F2} warp={s.warpTime:F2} digits={s.prop.digits}");
            for(int i=0;i<3;i++)
            {
                var a=p.actors[i];
                var lips=a.lips.GetComponent<uLipSync.uLipSync>().result;
                Debug.Log($"CANON POSE {a.name} {s.bodies[i].Current} elapsed={s.bodies[i].Elapsed:F2} yaw={Mathf.DeltaAngle(a.transform.eulerAngles.y,a.Bone(HumanBodyBones.Head).eulerAngles.y):F1} eye={a.Eye.position:F3} foot={a.Bone(HumanBodyBones.LeftFoot).position:F3} wrist={a.Bone(HumanBodyBones.RightHand).position:F3} speaking={s.voices[i].isPlaying} track={s.bodies[i].TakeTime:F2} weight={s.bodies[i].Blend:F2} vowel={lips.phoneme} raw={lips.rawVolume:F4} mouth={a.mouth:F1}");
            }
        }
        static Canvas hud;

        static IEnumerator Route()
        {
            ShaderUtil.allowAsyncCompilation=false;
            Time.captureDeltaTime=1f/14;
            p=UnityEngine.Object.FindAnyObjectByType<LabPlay>();s=p.story;
            target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.Create();rgb=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            p.lens.targetTexture=target;p.lens.aspect=16f/9;
            hud=p.GetComponentsInChildren<Canvas>(true).Single(c=>c.renderMode==RenderMode.ScreenSpaceCamera);
            Debug.Log($"CANON PLAY {Application.unityVersion} {SystemInfo.graphicsDeviceName} audio={AudioSettings.outputSampleRate}");
            foreach(var clip in s.bodies[0].clips.Where(c=>c.name is "p01_flash_A" or "lead_big_reveal")){
                foreach(var binding in AnimationUtility.GetCurveBindings(clip).Where(b=>b.propertyName.Contains("Arm") || b.propertyName.Contains("Spine"))){
                    var curve=AnimationUtility.GetEditorCurve(clip,binding);
                    Debug.Log($"CURVE {clip.name} {binding.propertyName} {curve.Evaluate(0):F3} {curve.Evaluate(.8f):F3} {curve.Evaluate(1.5f):F3}");
                }
            }
            s.Show(Menu.Title);s.Activate(0);s.Show(Menu.Pause);s.Activate(4);
            yield return 1.4f;Snap("Title");
            s.Show(Menu.Help);yield return .28f;Snap("Help");s.Show(Menu.Title);
            s.Activate(0);s.auto=false;
            s.Begin(null);p.Select(2);var body=s.bodies[0];
            p.shots[2].Lens.FieldOfView=57;
            body.Cue("cheerful_wave");yield return .36f;Snap("RigLift");yield return .60f;Snap("Wave");
            yield return .20f;Snap("RigWaveR");yield return .42f;Snap("RigWaveL");
            yield return 1.14f;Snap("RigDrop");
            s.Begin("19");yield return .80f;
            var okabe=p.actors[0];var shot=p.shots[2];
            hud.enabled=false;
            shot.transform.position=okabe.Eye.position+okabe.transform.right*.83f+okabe.transform.forward*.45f;
            shot.Lens.FieldOfView=22;yield return .38f;Snap("RigOuter");
            shot.transform.position=okabe.Eye.position+okabe.transform.right*.54f-okabe.transform.forward*.50f;
            yield return .32f;Snap("RigBack");
            shot.transform.position=okabe.Eye.position+okabe.transform.right*.06f+okabe.transform.forward*.85f;
            shot.Lens.FieldOfView=27;yield return .32f;Snap("RigFront");hud.enabled=true;
            foreach(var n in new[]{"07","09","17","20","21","28","32","39","47","48","50","52"}){
                s.Begin(n);
                float start=n switch{"20"=>.30f,"47"=>s.Duration*.66f,"32"=>s.Duration*.61f,_=>0};
                bool pair=n is "20" or "21" or "47" or "48";
                yield return start+(pair?.72f:1.88f);Snap("Motion"+n);
                if(pair){
                    Check(s.TwoShot && Mathf.Abs(s.bodies[1].Elapsed-s.bodies[2].Elapsed)<.001f,"sync "+n);
                    yield return .61f;Snap("Motion"+n+"b");
                }
            }
            s.Begin("27");yield return s.Duration*.237f;Snap("Dip");
            yield return s.Duration*.26f;Snap("Taste");
            s.Begin("41");yield return s.Duration*.93f;Snap("Rise");
            s.Begin("43");yield return 1.4f;Snap("Reading");yield return s.Duration*.4f;Snap("Dial");
            s.Begin("15");yield return s.Duration*.66f;Snap("CRT");
            foreach(string id in new[]{"02","06","11","13","18","19","20","22","23","24","27","35","37","43","46","48","49","54","61","64"}){
                s.state.route=id is "54" or "61" or "64"?"A":"";
                s.Begin(id);
                float at=id switch{"18"=>.185f,"22"=>.86f,"27"=>.53f,"43"=>.76f,_=>1.15f/s.Duration};
                yield return s.Duration*at;Snap("Frame"+id);
                if(id=="18"){yield return .23f*s.Duration;Snap("Place");}
                if(id=="19"){
                    var a=p.actors[0];
                    p.shots[2].transform.position=a.Eye.position+a.transform.right*1.25f;
                    yield return .63f;Snap("Profile");
                }
                if(id=="46"){
                    s.Open(Page.Draft);yield return .86f;Snap("Phone");
                    s.Open(Page.Closed);
                }
            }
            s.state.route="";s.Begin(null);
            s.auto=true;
            for(int i=0;i<3;i++){
                s.Guide();yield return .91f;Snap("Guide"+i);
                Check(p.Selected==new[]{0,2,1}[i],"guide hit "+i);
                p.Interact();s.Next();s.Next();
                if(i==0){
                    s.Save();s.auto=false;Check(s.Load() && s.auto && s.Found==1,"restore playback preference and clue");
                    yield return .86f;Snap("Checked");p.Interact();Check(s.Line==null,"no repeated clue");
                }
            }
            Check(s.Line.id=="17","all clues");
            s.Begin("46");s.Open(Page.Draft);s.Save();s.auto=false;
            Check(s.Load() && s.Phone==Page.Draft && s.auto,"restore draft");
            yield return .85f;
            for(int j=0;j<2;j++)Check(s.prop.PhoneKey(p.lens.WorldToScreenPoint(s.prop.OptionPoint(j)))==j+1,"3D choice "+j);
            s.Open(Page.Closed);s.AdvancePlayback(true);Check(s.state.held && s.Phone==Page.Closed,"hold on close");
            s.Next();s.Choose(2);for(int i=0;i<4;i++)s.Next();
            Check(s.menu==Menu.Result && s.auto && s.state.route=="B","B run");
            s.Activate(0);Check(s.auto && s.AtCall && s.Phone==Page.Draft,"B replay preference");
            s.Choose(1);Check(s.auto && s.Line.id=="47","send after retry");
            s.auto=false;s.Begin(null);
            s.state.route="A";s.Begin(null);
            s.Inspect(8);yield return .7f;Snap("Specimen");
            s.prop.Sample(2);p.hud.Draw();yield return .4f;Snap("Cluster");
            s.prop.Sample(0);s.Meter();yield return .8f;Snap("Meter");s.Meter();s.Show(Menu.Result);yield return .3f;Snap("Result");
            s.Activate(2);s.Activate(0);s.auto=false;
            if(Environment.GetEnvironmentVariable("M3_ALL")=="1")foreach(var b in s.script.Values){
                if(b.id=="47B")s.state.route="B";
                if(b.id=="47")s.state.route="";
                if(b.id=="50")s.state.route="A";
                s.Begin(b.id);
                yield return Mathf.Min(s.Duration*.47f,2.52f);Snap("Cast"+b.id);
            }
            Check(errors==0,"runtime errors="+errors);
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup-started>450)throw new TimeoutException();
                if(errors>0){Done(2);return;}
                if(!Application.isPlaying || !EditorApplication.isPlaying || last==Time.frameCount || Time.frameCount<5)return;
                last=Time.frameCount;
                if(route==null)route=Route();
                if(Time.time<due)return;
                if(route.MoveNext()){due=Time.time+(float)route.Current;return;}
                Done(0);
            }
            catch(Exception e){Debug.LogException(e);Done(1);}
        }
        static void Done(int code)
        {
            SessionState.SetBool(Key,false);EditorApplication.update-=Tick;
            if(p)p.lens.targetTexture=null;
            if(target)target.Release();
            Debug.Log($"CANON END {code} screenshots={count}");EditorApplication.Exit(code);
        }
    }
}
