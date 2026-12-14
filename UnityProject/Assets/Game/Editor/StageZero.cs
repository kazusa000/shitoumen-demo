using System;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using M1;
using Process=System.Diagnostics.Process;
using StartInfo=System.Diagnostics.ProcessStartInfo;

namespace M2
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static partial class StageZero
    {
        const string Key="Hand.StageZero", Name="v1_stage0_unity_preview.mp4";
        static string Folder=>Path.GetFullPath(Application.dataPath+"/../../verification/"+(Review?"v1_review":"v1_stage0"));
        static bool Draft=>Environment.GetEnvironmentVariable("HAND_DRAFT")=="1";
        static int W=>Draft?960:1920;
        static int H=>Draft?540:1080;
        static int last,frame,errors,rate;
        static double started;
        static LabPlay lab;
        static Sequence story;
        static RenderTexture target;
        static Texture2D rgb;
        static Process encoder;
        static FileStream sound;
        static bool recording;
        static readonly float[] peak=new float[3];
        public static void Run(){
            Directory.CreateDirectory(Folder);
            // After a cold Library import UniGLTF can run before its converter shader exists.
            foreach(var path in new[]{"Assets/PlanA/Kurisu.vrm","Assets/PlanA_Okabe/Okabe.vrm","Assets/PlanA_Mayuri/Mayuri.vrm"}){
                if(!AssetDatabase.LoadAssetAtPath<GameObject>(path))
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                if(!AssetDatabase.LoadAssetAtPath<GameObject>(path))throw new Exception("VRM import failed "+path);
            }
            EditorSceneManager.OpenScene("Assets/Scenes/Lab_Playable.unity");
            SessionState.SetBool(Key,true);
            Arm();EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        static void Arm(){
            if(!SessionState.GetBool(Key,false))return;
            EditorApplication.update-=Tick;EditorApplication.update+=Tick;
            Application.logMessageReceived-=Log;Application.logMessageReceived+=Log;
            started=EditorApplication.timeSinceStartup;
        }
        static void Log(string message,string trace,LogType type){
            if(type is LogType.Error or LogType.Exception or LogType.Assert)errors++;
        }
        static Process FF(string args)=>Process.Start(new StartInfo("ffmpeg.exe","-y -hide_banner -loglevel error "+args){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,WorkingDirectory=Folder});
        static void Setup(){
            ShaderUtil.allowAsyncCompilation=false;
            Time.captureFramerate=30;
            lab=UnityEngine.Object.FindAnyObjectByType<LabPlay>();story=lab.story;
            target=new RenderTexture(W,H,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.Create();
            rgb=new Texture2D(W,H,TextureFormat.RGB24,false);
            lab.lens.targetTexture=target;lab.lens.aspect=16f/9;
            rate=AudioSettings.outputSampleRate;
            Debug.Log($"STAGE0 Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceName}, {rate} {AudioSettings.speakerMode}");
            if(AudioSettings.speakerMode!=AudioSpeakerMode.Stereo)throw new Exception("Stereo mix required");
            AudioRenderer.Start();recording=true;
            if(Review){
                story.Show(Menu.None);story.auto=false;
                review=ReviewTakes();return;
            }
            encoder=FF($"-f rawvideo -pix_fmt rgb24 -s {W}x{H} -r 30 -i pipe:0 -vf vflip -c:v libx264 -threads 5 -preset veryfast -crf 15 -pix_fmt yuv420p picture.mp4");
            sound=File.Create(Path.Combine(Folder,"mix.f32"));
            story.Show(Menu.None);
            story.Begin("01");story.auto=false;
            frame=-35;
        }
        static void Capture(){
            int n=AudioRenderer.GetSampleCountForCaptureFrame()*2;
            using var audio=new NativeArray<float>(n,Allocator.Temp);
            AudioRenderer.Render(audio);
            if(frame<0)return;
            var bytes=audio.Reinterpret<byte>(4).ToArray();
            sound.Write(bytes,0,bytes.Length);
            Canvas.ForceUpdateCanvases();
            lab.lens.Render();
            var prev=RenderTexture.active;RenderTexture.active=target;
            rgb.ReadPixels(new Rect(0,0,W,H),0,0,false);RenderTexture.active=prev;
            var pixels=rgb.GetRawTextureData<byte>().ToArray();
            encoder.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
            var i=story.Line.who;
            var a=lab.actors[i];
            peak[i]=Mathf.Max(peak[i],a.mouth);
            if(frame%10==0 || story.TakeAge<.035f){
                var spring=a.body.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="leftHair0");
                var cloth=a.body.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="leftHem0");
                Debug.Log($"STAGE0 {frame} {story.Line.id} t={story.TakeAge:F3}/{story.Duration:F3} voice={story.voices[i].time:F3} samples={n} mouth={a.mouth:F3} blink={a.Blink:F2} eye={a.Eye.position:F4} hand={a.Bone(HumanBodyBones.RightHand).position:F4} hair={spring?.localEulerAngles} hem={cloth?.localEulerAngles} shot={lab.Shot}");
            }
            if(lab.actors.Any(x=>!x.hand.Active))throw new Exception("Missing FK track");
        }
        static readonly HumanBodyBones[] landmarks={HumanBodyBones.LeftEye,HumanBodyBones.RightHand,HumanBodyBones.RightIndexDistal,HumanBodyBones.LeftFoot};
        static readonly float[] deviations=new float[4];
        static string[][] marks;
        static string measured;
        static void Compare(){
            if(story.TakeAge<.21f)return;
            if(measured!=story.Line.id){
                measured=story.Line.id;
                var lane=Sequence.HandPath(measured).Split('/')[2];
                marks=lab.actors.Select(a=>File.ReadAllLines(Path.Combine(Folder,"../../performance",lane,"out",measured,a.name+".marks"))).ToArray();
            }
            int sample=Mathf.RoundToInt(story.TakeAge*30);
            for(int i=0;i<3;i++){
                var a=lab.actors[i];
                var values=marks[i][Math.Min(sample,marks[i].Length-1)].Split(' ').Select(x=>float.Parse(x,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                for(int j=0;j<4;j++){
                    var actual=a.transform.InverseTransformVector(a.Bone(landmarks[j]).position-a.Bone(HumanBodyBones.Hips).position);
                    var expected=new Vector3(values[3*j],values[3*j+1],values[3*j+2]);
                    if(j==3 && (frame==10 || frame==215 || frame==392)){
                        var ankle=a.Bone(HumanBodyBones.LeftFoot);
                        Debug.Log($"STAGE0 LEG {a.name} expected={expected:F6} actual={actual:F6} thigh={ankle.parent.parent.localPosition:F6} shin={ankle.parent.localPosition:F6} ankle={ankle.localPosition:F6}");
                    }
                    deviations[j]=Mathf.Max(deviations[j],1000*Vector3.Distance(actual,expected));
                }
            }
        }
        static int test;
        static float stamp;
        static Vector3 wrist;
        static void Probe(){
            test++;
            var actor=lab.actors[1];
            var pos=actor.Bone(HumanBodyBones.RightHand).position;
            void Hold(){
                if(Mathf.Abs(story.TakeAge-stamp)>.0001f || Vector3.Distance(wrist,pos)>.0001f)
                    throw new Exception("Hold failure "+test);
            }
            switch(test){
                case 1:
                    if(lab.actors.Any(x=>x.hand.Active))throw new Exception("Fallback failure");
                    story.auto=false;story.Begin("03");break;
                case 26:stamp=story.TakeAge;wrist=pos;story.Backlog();break;
                case 32:Hold();story.Backlog();break;
                case 40:
                    if(story.TakeAge<=stamp)throw new Exception("Resume failure");
                    stamp=story.TakeAge;wrist=pos;story.Open(Page.Mail);break;
                case 46:Hold();story.Open(Page.Closed);break;
                case 53:stamp=story.TakeAge;wrist=pos;story.Show(Menu.Pause);break;
                case 59:Hold();story.Show(Menu.None);break;
                case 67:story.Next();break;
                case 68:
                    if(story.Line.id!="04" || !actor.hand.Active)throw new Exception("Skip failure");
                    story.Begin(null);break;
                case 81:
                    if(story.Line!=null || actor.hand.Active)throw new Exception("Release failure");
                    if(deviations.Any(d=>d>.5f))throw new Exception("Retarget drift (mm) "+string.Join(",",deviations));
                    Debug.Log("STAGE0 PASS history, phone, pause, resume, early skip, release. Max deviation mm [leftEye rightHand rightIndexDistal leftFoot] "+string.Join(",",deviations));
                    Done(0);break;
            }
        }
        static void Tick(){
            try{
                if(EditorApplication.timeSinceStartup-started>900)throw new TimeoutException();
                if(errors>0){Done(2);return;}
                if(!Application.isPlaying || !EditorApplication.isPlaying || last==Time.frameCount || Time.frameCount<5)return;
                if(last>0 && last+1!=Time.frameCount)throw new Exception("Frame skipped");
                last=Time.frameCount;
                if(!lab){Setup();return;}
                if(Review){
                    using var audio=new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*2,Allocator.Temp);
                    AudioRenderer.Render(audio);
                    if(!review.MoveNext())Done(0);
                    return;
                }
                if(frame==-1){story.Begin("02");story.auto=true;}
                if(test>0 || story.Line?.id=="05"){
                    if(peak.Any(x=>x<.08f))throw new Exception("Missing live lips "+string.Join(",",peak));
                    Probe();return;
                }
                Capture();if(frame>=0)Compare();frame++;
            }catch(Exception e){Debug.LogException(e);Done(1);}
        }
        static void Done(int code){
            SessionState.SetBool(Key,false);EditorApplication.update-=Tick;
            if(recording)AudioRenderer.Stop();
            if(lab)lab.lens.targetTexture=null;
            if(target)target.Release();
            sound?.Dispose();
            try{
                if(encoder!=null){
                    encoder.StandardInput.Close();
                    if(!encoder.WaitForExit(60000)||encoder.ExitCode!=0)code=3;
                    encoder.Dispose();
                }
                if(code==0 && !Review){
                    var dest=Draft?"draft.mp4":Name;
                    using var mux=FF($"-i picture.mp4 -f f32le -ar {rate} -ac 2 -i mix.f32 -c:v copy -c:a aac -b:a 256k -movflags +faststart "+dest);
                    if(!mux.WaitForExit(30000)||mux.ExitCode!=0)code=4;
                    if(code==0){
                        File.Delete(Path.Combine(Folder,"picture.mp4"));
                        File.Delete(Path.Combine(Folder,"mix.f32"));
                    }
                }
            }catch(Exception e){Debug.LogException(e);code=5;}
            Debug.Log($"STAGE0 END code={code} frames={frame} peaks="+string.Join(",",peak));
            EditorApplication.Exit(code);
        }
    }
}
