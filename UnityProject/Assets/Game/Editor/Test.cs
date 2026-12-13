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
    public static class Test
    {
        const string Key="M2.Route";
        static string Folder=>Path.GetFullPath(Application.dataPath+"/../../verification/m2_gameplay/");
        static LabPlay p;
        static Sequence s;
        static Texture2D rgb;
        static RenderTexture target;
        static IEnumerator route;
        static int last,errors,count;
        static double started;
        static float due;
        static readonly float[] peak=new float[3],vol=new float[3],blink=new float[3],hair=new float[3],gaze=new float[3];
        static readonly string[] vowels={"","",""};
        static readonly Transform[] locks=new Transform[3];
        static readonly Quaternion[] restHair=new Quaternion[3],restEye=new Quaternion[3];
        static float Mouth(int i)
        {
            var a=p.actors[i];
            return a.lips.blendShapes.Max(b=>a.lips.skinnedMeshRenderer.GetBlendShapeWeight(b.index));
        }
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
            if(!test)throw new Exception("M2 FAIL "+msg);
            Debug.Log("M2 PASS "+msg);
        }
        static void Snap(string name)
        {
            var prev=RenderTexture.active;RenderTexture.active=target;
            rgb.ReadPixels(new Rect(0,0,1920,1080),0,0);rgb.Apply();RenderTexture.active=prev;
            File.WriteAllBytes(Folder+name+".png",rgb.EncodeToPNG());
            count++;
            Debug.Log($"M2 SNAP {name} frame={last} {p.lab.activeTime} shot={p.Shot} t={Time.time:F2} warp={s.warpTime:F2} digits={s.prop.digits}");
            for(int i=0;i<3;i++)
            {
                var a=p.actors[i];
                var lips=a.lips.GetComponent<uLipSync.uLipSync>().result;
                Debug.Log($"M2 POSE {a.name} {s.bodies[i].Current} elapsed={s.bodies[i].Elapsed:F2} yaw={Mathf.DeltaAngle(a.transform.eulerAngles.y,a.Bone(HumanBodyBones.Head).eulerAngles.y):F1} eye={a.Eye.position:F3} foot={a.Bone(HumanBodyBones.LeftFoot).position:F3} wrist={a.Bone(HumanBodyBones.RightHand).position:F3} speaking={s.voices[i].isPlaying} sample={s.voices[i].timeSamples} vowel={lips.phoneme} raw={lips.rawVolume:F4} mouth={Mouth(i):F1}");
            }
        }
        static void Observe()
        {
            for(int i=0;i<3;i++)
            {
                var a=p.actors[i];var data=a.lips.GetComponent<uLipSync.uLipSync>().result;
                if(s.voices[i].isPlaying && s.voices[i].timeSamples>0 && data.rawVolume>.002f)
                {
                    vol[i]=Mathf.Max(vol[i],data.rawVolume);peak[i]=Mathf.Max(peak[i],Mouth(i));
                    if(!string.IsNullOrEmpty(data.phoneme) && !vowels[i].Contains(data.phoneme))vowels[i]+=data.phoneme;
                }
                blink[i]=Mathf.Max(blink[i],a.Blink);
                hair[i]=Mathf.Max(hair[i],Quaternion.Angle(restHair[i],locks[i].localRotation));
                gaze[i]=Mathf.Max(gaze[i],Quaternion.Angle(restEye[i],a.Eye.localRotation));
            }
        }
        static IEnumerator Route()
        {
            ShaderUtil.allowAsyncCompilation=false;
            p=UnityEngine.Object.FindAnyObjectByType<LabPlay>();s=p.story;
            target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.Create();rgb=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            p.lens.targetTexture=target;p.lens.aspect=16f/9;
            Debug.Log($"M2 PLAY {Application.unityVersion} {SystemInfo.graphicsDeviceName} audio={AudioSettings.outputSampleRate}");
            Check(s.bodies.All(b=>b.clips.Length==10 && b.clips.All(c=>c.humanMotion && c.isLooping)),"10 looping humanoids x 3");
            for(int i=0;i<3;i++)
            {
                var a=p.actors[i];
                locks[i]=a.model.GetComponentsInChildren<Transform>().First(t=>t.name=="leftHair2");
                restHair[i]=locks[i].localRotation;restEye[i]=a.Eye.localRotation;
                Check(a.model.Runtime.SpringBone!=null && a.lips.blendShapes.Count==5 && a.body.avatar.isHuman,a.name+" VRM + spring + lip bindings");
            }
            var letters=string.Join("",new[]{"Prompt.cs","Sequence.cs","Instruments.cs","Resources/M2/echo.json"}
                .Select(file=>File.ReadAllText(Application.dataPath+"/Game/"+file))).Where(c=>c>127 && c!='\ufeff').Distinct().ToArray();
            var missing=new string(letters.Where(c=>!p.hud.font.HasCharacter(c)).ToArray());
            Check(missing.Length==0,"font coverage "+letters.Length+" missing="+missing);
            Check(s.script.Values.All(l=>Resources.Load<AudioClip>("M2/Voice/"+l.id)?.length>1),"all WAVs bound");
            p.Select(1);yield return 1.65f;Snap("01_cast");
            var idle=p.actors[2].Bone(HumanBodyBones.RightUpperArm).rotation;
            p.Select(0);var start=p.shots[0].transform.position;p.Walk(Vector2.up,.05f);
            Check((start-p.shots[0].transform.position).magnitude>.06f,"walk");
            var point=new V(.22f,0,.70f);p.Place(point,p.targets[0].point-(point+V.up*1.665f));
            yield return 1.22f;Snap("02_explore");
            Check(p.Selected==0,"microwave highlight");
            s.Meter();yield return .4f;Snap("25_original");
            Check(s.prop.digits=="0.571024","initial tube display");
            s.Meter();yield return .2f;
            p.Interact();yield return 2.1f;Snap("03_wave");
            Check(p.Interactions==1 && s.Line.id=="paper","explore to drama");
            Check(Quaternion.Angle(idle,p.actors[2].Bone(HumanBodyBones.RightUpperArm).rotation)>3,"mocap transition");
            s.Next();yield return 1.28f;Snap("04_explain");
            s.Next();yield return 1.96f;Snap("05_speech");
            yield return 1.16f;float limit=Time.time+1.02f;
            while((Mouth(0)<39 || p.actors[0].Blink>.1f || p.actors[0].lips.GetComponent<uLipSync.uLipSync>().result.rawVolume<.005f) && Time.time<limit)yield return 0f;
            Check(Mouth(0)>20 && s.voices[0].isPlaying,"live open mouth "+Mouth(0));
            Snap("06_voice");
            s.Next();yield return 2.19f;Snap("07_argument");
            s.Backlog();yield return .26f;Snap("08_backlog");s.Backlog();
            s.Next();yield return .32f;Snap("09_opening");yield return .6f;Snap("10_ring");
            s.Choose(1);yield return 1.58f;Snap("11_call");
            Check(s.Phone==Page.Talking && s.bodies[0].Current=="phone_call","answer");
            s.Choose(1);yield return 1.12f;Snap("12_sms");
            Check(s.Phone==Page.Mail && s.prop.raised==1 && s.prop.LCD.IsCreated(),"hang up + live display");
            s.Choose(1);yield return .24f;Snap("13_reply");s.Save();
            s.Choose(1);yield return 1.85f;Snap("14_A");
            Check(!s.shifting && s.Number=="0.571024" && (int)p.lab.activeTime==1 && s.Line.id=="stay","branch A");
            s.Next();yield return 1.31f;Snap("15_promise");s.Next();yield return .24f;
            s.Load();yield return 1.68f;
            Check(s.Phone==Page.Reply && p.Shot==5 && s.Line.id=="warn" && s.state.log.Count==5,"load phone + camera + log");
            s.Choose(2);yield return .23f;Snap("16_dmail");
            s.Choose(1);yield return 1.05f;Snap("17_steiner");
            while(s.warpTime<2.71f)yield return 0f;
            Snap("18_roll");yield return .96f;Snap("19_lock");
            Check(s.prop.passes>0 && s.prop.digits=="1.048596","URP warp passes="+s.prop.passes+" and tubes settled");
            while(s.shifting)yield return 0f;
            yield return 1.23f;Snap("20_B");
            Check(s.Line.id=="shift" && (int)p.lab.activeTime==2 && s.Number=="1.048596","branch B");
            s.Next();yield return 1.46f;Snap("21_cheer");s.Next();yield return 1.34f;Snap("22_night");
            s.Save();s.StartStory();yield return 1.13f;s.Load();yield return 1.8f;Snap("23_load");
            Check(s.Line.id=="shift3" && p.Shot==3 && (int)p.lab.activeTime==2 && s.Number=="1.048596","load B + line + shot + light");
            s.Next();p.Select(0);
            point=new V(-.064f,0,-1.62f);p.Place(point,p.targets[2].point-(point+V.up*1.665f));
            yield return 1.23f;
            Check(p.Selected==2,"sofa");p.Interact();yield return 1.67f;Snap("24_rest");
            s.Next();yield return 1.05f;
            s.Open(Page.Mail);yield return .67f;
            Check(s.Phone==Page.Mail && p.Shot==0,"open from free exploration");
            s.Open(Page.Closed);yield return .64f;
            Check(!s.Busy && s.prop.raised==0,"close and restore control");
            s.StartStory();s.auto=true;
            yield return s.voices[s.Line.who].clip.length+1.25f;
            Check(s.Line.id=="scale","auto playback");
            s.auto=false;s.AdvancePlayback(true);yield return .4f;
            Check(s.Line.id=="oath","fast forward");
            s.Begin(null);yield return 1.1f;
            Check(p.Selected==2,"return to highlighted sofa before shutdown");
            for(int i=0;i<3;i++)Debug.Log($"M2 VOICE {p.actors[i].name} raw={vol[i]:F3} peak={peak[i]:F1} vowels={vowels[i]} blink={blink[i]:F2} spring={hair[i]:F2} eye={gaze[i]:F2}");
            Check(peak.All(x=>x>20) && vowels.All(x=>x.Length>=2),"live uLipSync x 3");
            Check(blink.All(x=>x>.3f) && hair.All(x=>x>.01f) && gaze.All(x=>x>.01f),"blink / spring / gaze");
            Check(errors==0,"runtime errors="+errors);
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup-started>230)throw new TimeoutException();
                if(!Application.isPlaying || !EditorApplication.isPlaying || last==Time.frameCount || Time.frameCount<5)return;
                last=Time.frameCount;
                if(route==null)route=Route();else Observe();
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
            Debug.Log($"M2 END {code} screenshots={count}");EditorApplication.Exit(code);
        }
    }
}
