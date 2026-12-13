using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Cinemachine;
using LabEnvironment;
using UniVRM10;
using V=UnityEngine.Vector3;
using Object=UnityEngine.Object;

namespace M1
{
    public static class Assemble
    {
        public const string Destination="Assets/Scenes/Lab_Playable.unity";
        const string Original="Assets/Scenes/Lab/Lab.unity";
        const string Contact="Assets/Game/Contact.mat";
        static Transform Child(Transform parent,string name)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }
        static Performer Cast(LabPlay play,string source,V position,float heading,float scale,float drop,float phase)
        {
            var extra=EditorSceneManager.OpenScene("Assets/"+source+".unity",OpenSceneMode.Additive);
            var roots=extra.GetRootGameObjects();
            var model=roots.Single(o=>o.GetComponent<Vrm10Instance>());
            var voice=roots.Single(o=>o.GetComponent<uLipSync.uLipSyncBlendShape>());
            var actor=Child(play.transform,model.name).gameObject.AddComponent<Performer>();
            foreach(var obj in new[]{model,voice})
            {
                SceneManager.MoveGameObjectToScene(obj,play.gameObject.scene);
                obj.transform.SetParent(actor.transform,false);
            }
            voice.name="Voice input";
            voice.GetComponent<AudioSource>().clip=null;
            Object.DestroyImmediate(voice.GetComponents<MonoBehaviour>().Single(c=>c.GetType().Name.EndsWith("Demo")));
            EditorSceneManager.CloseScene(extra,true);
            actor.model=model.GetComponent<Vrm10Instance>();
            actor.body=model.GetComponent<Animator>();
            actor.body.applyRootMotion=false;
            actor.gameObject.AddComponent<MotionSlots>().performer=actor;
            actor.body.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor.body);
            actor.gaze=Child(actor.transform,"Gaze");
            actor.lips=voice.GetComponent<uLipSync.uLipSyncBlendShape>();
            actor.armDrop=drop;
            actor.phase=phase;
            actor.lens=play.lens;
            actor.fringeShader=Shader.Find("Hidden/lilToonOnePassTransparent");
            actor.skins=model.GetComponentsInChildren<SkinnedMeshRenderer>();
            var mesh=new Mesh();
            float floor=100,top=-100;
            foreach(var r in actor.skins)
            {
                r.lightProbeUsage=LightProbeUsage.BlendProbes;
                r.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
                r.probeAnchor=actor.body.GetBoneTransform(HumanBodyBones.Chest);
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                r.BakeMesh(mesh);
                foreach(var vert in mesh.vertices)
                {
                    float y=r.transform.TransformPoint(vert).y;
                    floor=Mathf.Min(floor,y);
                    top=Mathf.Max(top,y);
                }
            }
            Object.DestroyImmediate(mesh);
            position.y=-floor*scale;
            actor.transform.SetPositionAndRotation(position,Quaternion.Euler(0,heading,0));
            actor.transform.localScale=V.one*scale;
            Debug.Log($"M1 cast {actor.name} height={(top-floor)*scale:F4} m, sole lift={position.y:F4}");
            var shade=AssetDatabase.LoadAssetAtPath<Material>(Contact);
            if(!shade)
            {
                shade=new Material(Shader.Find("M1/Contact"));
                AssetDatabase.CreateAsset(shade,Contact);
            }
            actor.contacts=new Transform[2];
            for(int i=0;i<2;i++)
            {
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name=i==0 ? "Left contact" : "Right contact";
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(actor.transform,false);
                quad.transform.localRotation=Quaternion.Euler(90,0,0);
                quad.transform.localScale=new V(.34f,.53f,1);
                var r=quad.GetComponent<MeshRenderer>();
                r.sharedMaterial=shade;
                r.shadowCastingMode=ShadowCastingMode.Off;
                actor.contacts[i]=quad.transform;
            }
            return actor;
        }
        public static void Build()
        {
            var scene=EditorSceneManager.OpenScene(Original);
            if(!EditorSceneManager.SaveScene(scene,Destination,true)) throw new Exception("Lab copy failed");
            scene=EditorSceneManager.OpenScene(Destination);
            var lab=Object.FindAnyObjectByType<LabDirector>();
            var play=new GameObject("M1   /   Lab").AddComponent<LabPlay>();
            play.lab=lab;
            lab.SetShot(0);
            lab.SummerAfternoon();
            var cam=play.lens=Object.Instantiate(lab.shots[0],play.transform);
            lab.shots[0].transform.parent.gameObject.SetActive(false);
            cam.name="Main Camera";
            cam.gameObject.AddComponent<AudioListener>();
            cam.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
            play.brain=cam.gameObject.AddComponent<CinemachineBrain>();
            play.brain.UpdateMethod=CinemachineBrain.UpdateMethods.LateUpdate;
            play.brain.DefaultBlend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut,.86f);
            play.hud=play.gameObject.AddComponent<Prompt>();
            play.actors=new[]{
                Cast(play,"PlanA_Okabe/Okabe",new V(-.44f,0,.758f),132,1.04f,77,0),
                Cast(play,"PlanA/Kurisu",new V(1.02f,0,1.22f),-126,.955f,77,1.4f),
                Cast(play,"PlanA_Mayuri/Mayuri",new V(.85f,0,.018f),-125,1.025f,72,2.7f)
            };
            var probe=play.room=Child(play.transform,"Room reflection").gameObject.AddComponent<ReflectionProbe>();
            probe.mode=ReflectionProbeMode.Realtime;
            probe.refreshMode=ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.transform.position=new V(.08f,1.31f,.65f);
            probe.size=new V(4.5f,2.7f,7.5f);
            probe.center=new V(-.08f,.04f,-.65f);
            probe.boxProjection=true;
            probe.resolution=128;
            probe.intensity=.56f;
            probe.farClipPlane=35;
            var gallery=Child(play.transform,"Cinemachine");
            CinemachineCamera Shot(string name,V pos,V aim,float fov)
            {
                var t=Child(gallery,name);
                t.position=pos;
                t.LookAt(aim);
                var c=t.gameObject.AddComponent<CinemachineCamera>();
                c.Lens.FieldOfView=fov;
                c.Lens.NearClipPlane=.028f;
                c.Lens.FarClipPlane=65;
                c.Priority=0;
                return c;
            }
            play.shots=new[]{
                Shot("Explore",new V(.06f,1.665f,-2.61f),new V(.21f,1.24f,.94f),63),
                Shot("01  Bench",new V(-1.48f,1.39f,-2.24f),new V(.35f,.987f,.73f),40),
                Shot("02  Okabe",new V(.465f,1.66f,-.025f),new V(-.44f,1.59f,.758f),31),
                Shot("03  Kurisu",new V(.08f,1.555f,.44f),new V(1.02f,1.453f,1.22f),30),
                Shot("04  Mayuri",new V(-.016f,1.39f,-.86f),new V(.85f,1.29f,.018f),30),
                Shot("05  Shoulder",new V(-.98f,1.65f,.228f),new V(.65f,1.468f,1.105f),26),
                Shot("06  Microwave",new V(.21f,1.27f,1.06f),new V(.49f,1.03f,2.11f),42),
                Shot("07  Terminal",new V(-.16f,1.29f,1.14f),new V(-.70f,.96f,2.13f),36),
                Shot("08  Lounge",new V(.33f,1.24f,-1.89f),new V(-1.84f,.58f,-1.1f),43),
                Shot("09  Contact",new V(.25f,.245f,.004f),new V(-.44f,.13f,.758f),25)
            };
            play.focus=new[]{3.9f,4.66f,1.265f,1.28f,1.335f,2.29f,1.27f,1.28f,2.67f,1.29f};
            play.shots[0].Priority=30;
            var start=play.shots[0].transform;
            cam.transform.SetPositionAndRotation(start.position,start.rotation);
            var modules=lab.transform.GetComponentsInChildren<Transform>().Where(t=>t.parent && t.parent.name.StartsWith("01   Architecture")).ToArray();
            LabPlay.Target Prop(string id,string label,V point,int shot)
            {
                var parts=modules.Single(t=>t.name.StartsWith(id)).GetComponentsInChildren<Renderer>();
                return new LabPlay.Target{label=label,point=point,parts=parts,range=2.28f,shot=shot};
            }
            LabPlay.Target Person(int i,string label)
            {
                var a=play.actors[i];
                return new LabPlay.Target{label=label,point=a.Bone(HumanBodyBones.LeftEye).position-V.up*.15f,
                    parts=a.skins.Where(r=>r.name=="Wardrobe").Cast<Renderer>().ToArray(),range=2.05f,shot=i+2};
            }
            play.targets=new[]{
                Prop("H01_Wave08","PHONE MICROWAVE",new V(.49f,1.04f,1.91f),6),
                Prop("H02a_LabPC","CRT TERMINAL",new V(-.70f,1.00f,1.94f),7),
                Prop("01_sofa","LOUNGE SOFA",new V(-1.68f,.57f,-1.1f),8),
                Person(1,"KURISU"),Person(2,"MAYURI")
            };
            if(!EditorSceneManager.SaveScene(scene,Destination)) throw new Exception("Save failed");
        }
        public static void Verify()
        {
            EditorSceneManager.OpenScene(Destination);
            Acceptance.Run();
        }
    }
}