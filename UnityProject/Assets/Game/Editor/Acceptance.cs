using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.AI;
using UnityEditor;
using LabEnvironment;
using V=UnityEngine.Vector3;
using Object=UnityEngine.Object;

namespace M1
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    static class Acceptance
    {
        const string Key="M1.Acceptance";
        static string Folder=>Path.GetFullPath(Application.dataPath+"/../../verification/m1_integration/");
        static LabPlay p;
        static Texture2D rgb;
        static RenderTexture target;
        static int step,frame,last,blends,errors;
        static double started;
        static readonly Quaternion[] initialChest=new Quaternion[3], initialEye=new Quaternion[3], initialHair=new Quaternion[3];
        static readonly float[] breath=new float[3], blink=new float[3], gaze=new float[3], hair=new float[3];
        static readonly Transform[] locks=new Transform[3];
        static void Observe()
        {
            for(int i=0;i<3;i++)
            {
                var a=p.actors[i];
                var chest=a.Bone(HumanBodyBones.Chest);
                breath[i]=Mathf.Max(breath[i],Quaternion.Angle(initialChest[i],chest.localRotation));
                blink[i]=Mathf.Max(blink[i],a.Blink);
                gaze[i]=Mathf.Max(gaze[i],Quaternion.Angle(initialEye[i],a.Eye.localRotation));
                hair[i]=Mathf.Max(hair[i],Quaternion.Angle(initialHair[i],locks[i].localRotation));
            }
        }
        static readonly string[] Names={"01_summer","02_dusk","03_midnight","04_okabe","05_kurisu","06_mayuri","07_shoulder","08_ground",
            "09_microwave_E","10_microwave","11_terminal_E","12_terminal","13_sofa_E","14_sofa","15_kurisu_E","16_kurisu_dof","17_mayuri_E","18_mayuri_dof"};
        static readonly V[] Positions={new V(.22f,0,.70f),new V(-.045f,0,.94f),new V(-.064f,0,-1.62f),new V(.06f,0,.38f),new V(.067f,0,-.72f)};
        static void Check(bool test,string message)
        {
            if(!test) throw new Exception(message);
            Debug.Log("M1 PASS "+message);
        }
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            SessionState.SetBool(Key,true);
            Arm();
            EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        static void Arm()
        {
            if(!SessionState.GetBool(Key,false))return;
            EditorApplication.update-=Tick;
            EditorApplication.update+=Tick;
            Application.logMessageReceived-=Log;
            Application.logMessageReceived+=Log;
            started=EditorApplication.timeSinceStartup;
        }
        static void Log(string message,string trace,LogType type)
        {
            if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert) errors++;
        }
        static void Begin()
        {
            ShaderUtil.allowAsyncCompilation=false;
            p=Object.FindAnyObjectByType<LabPlay>();
            Check(p && p.actors.Length==3 && p.shots.Length==10 && p.targets.Length==5,"bindings");
            Check(p.lens.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing,
                "URP post processing");
            Debug.Log($"M1 PLAY {Application.unityVersion} {SystemInfo.graphicsDeviceName} {GraphicsSettings.currentRenderPipeline.name} realtimeProbes={QualitySettings.realtimeReflectionProbes}");
            target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.Create();
            rgb=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            p.lens.targetTexture=target;
            p.lens.aspect=16f/9;
            var route=p.lab.route;
            var path=new NavMeshPath();
            for(int i=1;i<route.Length;i++)
                Check(NavMesh.CalculatePath(route[i-1],route[i],NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete,"nav segment "+i);
            var walker=p.shots[0].transform;
            V initial=walker.position;
            p.Walk(Vector2.up,.05f);
            Check((walker.position-initial).magnitude>.07f,"forward motion");
            var before=walker.rotation;
            p.Look(new Vector2(50,5));
            Check(Quaternion.Angle(before,walker.rotation)>4,"mouse rotation");
            for(int i=0;i<3;i++)
            {
                var a=p.actors[i];
                locks[i]=a.model.GetComponentsInChildren<Transform>().First(t=>t.name=="leftHair2");
                initialHair[i]=locks[i].localRotation;
                initialEye[i]=a.Eye.localRotation;
                initialChest[i]=a.Bone(HumanBodyBones.Chest).localRotation;
                var bank=a.GetComponent<MotionSlots>();
                Check(bank.clips.Length==6 && bank.clips.All(c=>!c) && !bank.Play(0),a.name+" six empty motion inputs");
                Check(a.body.avatar.isValid && a.body.avatar.isHuman && !a.body.runtimeAnimatorController &&
                    a.model.Runtime.SpringBone!=null && a.lips.blendShapes.Count==5 &&
                    a.lips.blendShapes.All(b=>b.index>=0) && !a.lips.GetComponent<AudioSource>().clip,
                    a.name+" humanoid, empty motion slot, springs, five vowels, no clip");
                Check(a.skins.All(s=>s.probeAnchor && s.lightProbeUsage==LightProbeUsage.BlendProbes),a.name+" light probes");
                var m=new Mesh();
                var r=a.skins.Single(s=>s.name=="Wardrobe");
                r.BakeMesh(m);
                float y=m.vertices.Min(v=>r.transform.TransformPoint(v).y);
                Object.Destroy(m);
                Check(Mathf.Abs(y)<.006f,$"{a.name} sole y={y:F5} m, eye={a.Eye.position}");
            }
            Next();
        }
        static void Next()
        {
            frame=0;
            if(step<3){p.Period(step);p.Select(1);}
            else if(step<8){p.Period(step==6 ? 1 : 0);p.Select(step==7 ? 9 : step-1);}
            else if(step%2==0)
            {
                int i=(step-8)/2;
                if(step==8)p.Select(0);else p.Interact();
                var pos=Positions[i];
                p.Place(pos,p.targets[i].point-new V(pos.x,1.665f,pos.z));
            }
            else p.Interact();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup-started>240) throw new TimeoutException("M1 timeout");
                if(!Application.isPlaying || !EditorApplication.isPlaying || last==Time.frameCount)return;
                last=Time.frameCount;
                if(!target){if(Time.frameCount>=4) Begin();return;}
                Observe();
                frame++;
                if(p.brain.IsBlending){blends++;frame=0;return;}
                if(frame<16 || p.actors.Any(a=>a.Blink>.05f))return;
                Check(ReferenceEquals(p.brain.ActiveVirtualCamera,p.shots[p.Shot]) && V.Distance(p.lens.transform.position,p.shots[p.Shot].transform.position)<.01f,"Cinemachine "+p.shots[p.Shot].name);
                if(step>=8)
                {
                    int i=(step-8)/2;
                    Check(step%2==0 ? p.Selected==i && p.Shot==0 : p.Shot==p.targets[i].shot,"interaction "+Names[step]);
                }
                if(step>=8 && step%2==0)
                {
                    var r=p.targets[p.Selected].parts[0];
                    var tint=new MaterialPropertyBlock();
                    r.GetPropertyBlock(tint);
                    Check(tint.GetColor("_Color").r>1f && p.hud.GetComponentInChildren<Canvas>().enabled,"highlight + HUD");
                }
                if(step<3) Check(p.room.IsFinishedRendering(p.ProbeId) && p.room.texture!=null,"reflection probe "+p.lab.activeTime);
                var prev=RenderTexture.active;
                RenderTexture.active=target;
                rgb.ReadPixels(new Rect(0,0,1920,1080),0,0);
                rgb.Apply();
                RenderTexture.active=prev;
                File.WriteAllBytes(Folder+Names[step]+".png",rgb.EncodeToPNG());
                Debug.Log($"M1 SNAP {Names[step]} {p.lab.activeTime} focus={p.Focus:F3} frame={last}");
                if(++step<Names.Length){Next();return;}
                for(int i=0;i<3;i++)
                {
                    var a=p.actors[i];
                    Check(breath[i]>.25f && blink[i]>.15f && gaze[i]>.1f && hair[i]>.001f,
                        $"{a.name} chestDeg={breath[i]:F3} blink={blink[i]:F3} gazeDeg={gaze[i]:F3} springDeg={hair[i]:F3}");
                }
                Check(p.lens.GetComponent<LabPhotography>().Frames>0,"Lab photography");
                var shaders=Object.FindObjectsByType<Renderer>().SelectMany(r=>r.sharedMaterials)
                    .Where(m=>m).Select(m=>m.shader).Append(p.lens.GetComponent<LabPhotography>().photography.shader).Distinct().ToArray();
                Check(shaders.All(s=>s && s.isSupported && !ShaderUtil.ShaderHasError(s)),shaders.Length+" rendered shaders supported");
                Check(p.actors.All(a=>a.skins.All(r=>r.sharedMaterials.All(m=>m.shader.name.Contains("lilToon")||m.shader.name.Contains("Optics")))),"toon and optics shaders");
                Check(p.Interactions==5 && blends>10,$"interactions={p.Interactions} blending frames={blends}");
                Check(errors==0,"runtime errors="+errors);
                Done(0);
            }
            catch(Exception e){Debug.LogException(e);Done(1);}
        }
        static void Done(int code)
        {
            SessionState.SetBool(Key,false);
            EditorApplication.update-=Tick;
            if(p) p.lens.targetTexture=null;
            if(target) target.Release();
            Debug.Log("M1 finished "+code);
            EditorApplication.Exit(code);
        }
    }
}