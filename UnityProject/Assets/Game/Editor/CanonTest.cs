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
    public static class CanonTest
    {
        const string Key="Canon.Route";
        static string Folder=>Path.GetFullPath(Application.dataPath+"/../../verification/canon_stage1/");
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
            var prev=RenderTexture.active;RenderTexture.active=target;
            rgb.ReadPixels(new Rect(0,0,1920,1080),0,0);rgb.Apply();RenderTexture.active=prev;
            File.WriteAllBytes(Folder+name+".png",rgb.EncodeToPNG());
            count++;
            Debug.Log($"CANON SNAP {name} frame={last} {p.lab.activeTime} shot={p.Shot} t={Time.time:F2} warp={s.warpTime:F2} digits={s.prop.digits}");
            for(int i=0;i<3;i++)
            {
                var a=p.actors[i];
                var lips=a.lips.GetComponent<uLipSync.uLipSync>().result;
                Debug.Log($"CANON POSE {a.name} {s.bodies[i].Current} elapsed={s.bodies[i].Elapsed:F2} yaw={Mathf.DeltaAngle(a.transform.eulerAngles.y,a.Bone(HumanBodyBones.Head).eulerAngles.y):F1} eye={a.Eye.position:F3} foot={a.Bone(HumanBodyBones.LeftFoot).position:F3} wrist={a.Bone(HumanBodyBones.RightHand).position:F3} speaking={s.voices[i].isPlaying} sample={s.voices[i].timeSamples} vowel={lips.phoneme} raw={lips.rawVolume:F4} mouth={a.mouth:F1}");
            }
        }
        static Canvas hud;
        static readonly string[] ids={"01","06","07","19"};
        static IEnumerator Route()
        {
            ShaderUtil.allowAsyncCompilation=false;
            Time.captureDeltaTime=1f/24;
            p=UnityEngine.Object.FindAnyObjectByType<LabPlay>();s=p.story;
            target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.Create();rgb=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            p.lens.targetTexture=target;p.lens.aspect=16f/9;
            hud=p.GetComponentsInChildren<Canvas>(true).Single(c=>c.renderMode==RenderMode.ScreenSpaceCamera);
            Debug.Log($"CANON PLAY {Application.unityVersion} {SystemInfo.graphicsDeviceName} audio={AudioSettings.outputSampleRate}");
            Check(s.script.Count==68 && s.slotCount==52 && s.bodies.All(b=>b.clips.Count(c=>c.humanMotion)>=5),"68 lines / 52 slots / 4 gestures");
            var letters=string.Concat(s.script.Values.Select(b=>b.text))+"送信を中止する岡部倫太郎週間前送信履歴仮";
            Debug.Log("CANON missing glyphs "+string.Concat(letters.Distinct().Where(c=>!p.hud.font.HasCharacter(c))));
            Check(p.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials)
                .Where(m=>m).All(m=>m.shader.isSupported && !m.shader.name.Contains("ErrorShader")),"supported shaders");
            p.Select(1);s.Show(Menu.Title);yield return .84f;Snap("Title");
            s.Activate(0);s.auto=false;yield return 1f;Snap("Opening");
            Check(p.actors.All(a=>a.portrait && a.lips.blendShapes.Count==5),"VRM portrait and uLipSync x3");
            hud.enabled=false;
            s.Begin(null);
            var bench=p.shots[1];
            bench.transform.SetPositionAndRotation(new V(-1.48f,1.39f,-2.24f),Quaternion.LookRotation(new V(.23f,1.18f,.76f)-new V(-1.48f,1.39f,-2.24f)));
            bench.Lens.FieldOfView=33;
            for(int i=0;i<3;i++)
            {
                p.Period(i);p.Select(1);yield return 1.15f;Snap("Light"+i);
                var view=p.shots[1];var pose=view.transform.position;var angle=view.transform.rotation;
                view.Lens.FieldOfView=51;
                view.transform.position=new V(-.097f,.67f,-2.83f);
                view.transform.LookAt(new V(.04f,1.14f,.22f));
                yield return .63f;Snap("Lounge"+i);
                view.transform.SetPositionAndRotation(pose,angle);view.Lens.FieldOfView=33;
                p.Select(3);yield return .98f;Snap("Kurisu"+i);
            }
            p.Period(0);
            foreach(string id in ids)
            {
                var who=s.script[id].who;
                s.Begin(null);p.Select(who+2);
                p.shots[who+2].Lens.FieldOfView=55;yield return .7f;
                s.Begin(id);int i=s.Line.who;p.Select(i+2);
                p.shots[i+2].Lens.FieldOfView=55;
                var body=s.bodies[i];var actor=p.actors[i];var foot=actor.Bone(HumanBodyBones.LeftFoot);
                yield return .16f;
                var start=foot.position;
                var other=actor.Bone(HumanBodyBones.RightFoot);var otherStart=other.position;float drift=0;
                string prefix="Motion_"+body.Current;
                Snap(prefix+"_1");
                for(int frame=0;frame<31;frame++){
                    drift=Mathf.Max(drift,V.Distance(start,foot.position),V.Distance(otherStart,other.position));
                    yield return 0f;
                }
                Snap(prefix+"_2");Check(body.Blend>.98f,prefix+" active");
                for(int frame=0;frame<44;frame++){
                    drift=Mathf.Max(drift,V.Distance(start,foot.position),V.Distance(otherStart,other.position));
                    if(frame==31)Snap(prefix+"_3");
                    yield return 0f;
                }
                Check(body.Blend<.01f && drift<.001f,prefix+" max ankle drift (m) "+drift);
            }
            s.Begin("04");p.shots[4].Lens.FieldOfView=22;yield return .46f;Snap("Wink");
            s.Begin("35");yield return 3.15f;Snap("Blush");
            Check(p.actors[1].portrait.Blush>.7f,"Blush");
            yield return s.Duration*.22f;Snap("Pout");
            Check(p.actors[1].Pout>.75f,"Pout");
            s.Begin("25");yield return .89f;Snap("Dim");
            Check(p.actors[1].Dim>.8f,"Dim");
            s.Begin("41");yield return .9f;p.Select(8);
            p.shots[8].transform.position=new V(.25f,1.14f,-1.65f);
            p.shots[8].transform.LookAt(new V(-1.61f,.89f,-1.24f));p.shots[8].Lens.FieldOfView=44;
            yield return .91f;Snap("Sofa");
            hud.enabled=true;
            s.Show(Menu.Title);s.Activate(0);
            yield return s.Duration+.9f;
            Check(s.Line.id=="02","timed fallback auto");
            s.auto=false;
            for(int n=2;n<=10;n++){Check(s.Line.id==n.ToString("D2"),"line "+n);s.Next();yield return .17f;}
            for(int i=0;i<3;i++)
            {
                s.Guide();yield return .83f;
                Check(p.Selected==new[]{0,2,1}[i],"guide "+i+" picked "+p.Selected);
                p.Interact();yield return .81f;Snap("Clue"+i);
                s.Next();yield return .18f;s.Next();yield return .25f;
            }
            Check(s.Found==3 && s.Line.id=="17","all clues");
            for(int n=17;n<=46;n++)
            {
                Check(s.Line.id==n.ToString(),"line "+n);
                if(n is 18 or 20 or 23 or 24 or 37 or 41 or 44){yield return 1f;Snap("Line"+n);}
                if(n==29){yield return s.Duration*.55f;Snap("Inbox");}
                yield return .18f;s.Next();
            }
            yield return .96f;Snap("Phone");
            Check(s.Phone==Page.Draft && s.prop.raised==1,"3D handset");
            Check(s.prop.board.text.Contains("LOTO6"),"board before shift");

            for(int j=0;j<2;j++)
            {
                var pixel=p.lens.WorldToScreenPoint(s.prop.OptionPoint(j));
                Check(s.prop.PhoneKey(pixel)==j+1,"3D button ray "+j);
            }
            s.Choose(2);for(int i=47;i<=50;i++){Check(s.Line.id==i+"B","B "+i);yield return .21f;s.Next();}
            yield return .76f;Snap("EndB");
            Check(s.menu==Menu.Result && s.Number=="0.571024" && s.prop.gel,"B unaltered");
            s.Activate(0);yield return .76f;
            Check(s.AtCall && s.Phone==Page.Draft,"return to trigger");
            s.Choose(1);
            for(int n=47;n<=64;n++)
            {
                Check(s.Line.id==n.ToString(),"line "+n);
                if(n==48){yield return .8f;Snap("Before");yield return s.Duration*.55f;Snap("CRT");}
                if(n==54){yield return .93f;Snap("BoardAfter");yield return s.Duration*.6f;Snap("After");}
                if(n is 55 or 58 or 61){yield return s.Duration*.67f;Snap("Line"+n);}
                if(n is 50 or 62 or 63){yield return 1.09f;Snap("Line"+n);}
                yield return .22f;s.Next();
                if(n==49){yield return 1.03f;Snap("Steiner");yield return 2.67f;Snap("Divergence");yield return 2.3f;}
            }
            yield return .93f;Snap("EndA");
            Check(s.menu==Menu.Result && s.Number=="0.571015" && !s.prop.gel && string.IsNullOrEmpty(s.prop.board.text) && s.prop.passes>0,"A shifted");
            Check(s.state.log.Distinct().Count()==68,"both timelines 68/68");
            // Run a continuous silent pass without skipping, including three 15s searches.
            Time.captureDeltaTime=1f/12;
            s.Activate(2);s.Activate(0);float clock=Time.time;
            int visited=0;
            while(s.menu!=Menu.Result && Time.time-clock<660)
            {
                if(s.Phone==Page.Draft){yield return 6f;s.Choose(1);}
                else if(s.Line==null && !s.shifting)
                {
                    yield return 14.1f;s.Guide();yield return .9f;p.Interact();visited++;
                }
                yield return 0f;
            }
            Debug.Log($"CANON duration {Time.time-clock:F2}s, searches={visited}, log={s.state.log.Count}");
            Check(s.menu==Menu.Result && s.state.log.Count==64 && visited==3 && s.Number=="0.571015","timed canon route");
            // Exercise the real lip components independently of the unvoiced chapter.
            Time.captureDeltaTime=0;
            s.Show(Menu.None);s.Begin(null);
            var sample=Resources.Load<AudioClip>("Canon/Voice/01");
            var peaks=new float[3];
            foreach(var v in s.voices){v.clip=sample;v.Play();}
            double end=EditorApplication.timeSinceStartup+2.4;
            while(EditorApplication.timeSinceStartup<end)
            {
                for(int i=0;i<3;i++)peaks[i]=Mathf.Max(peaks[i],p.actors[i].mouth);
                yield return 0f;
            }
            Check(peaks.All(v=>v>.12f),"lip calibration (Canon sample) "+string.Join(", ",peaks));
            Check(errors==0,"runtime errors="+errors);
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup-started>450)throw new TimeoutException();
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
