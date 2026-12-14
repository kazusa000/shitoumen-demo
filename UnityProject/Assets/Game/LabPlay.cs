using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Cinemachine;
using LabEnvironment;

namespace M1
{
    [DefaultExecutionOrder(320)]
    public sealed class LabPlay : MonoBehaviour
    {
        [System.Serializable] public class Target
        {
            public string label;
            public Vector3 point;
            public Renderer[] parts;
            public float range;
            public int shot;
        }
        public LabDirector lab;
        public Camera lens;
        public CinemachineBrain brain;
        public CinemachineCamera[] shots;
        public float[] focus;
        public Performer[] actors;
        public Target[] targets;
        public ReflectionProbe room;
        public int ProbeId { get; private set; }
        public int Shot { get; private set; }
        public int Selected { get; private set; } = -1;
        public int Interactions { get; private set; }
        public float Focus => depth.gaussianStart.value;
        public Prompt hud;
        public M2.Sequence story {get; private set;}
        public const int Explore = 0, Wide = 1, Okabe = 2, Kurisu = 3, Mayuri = 4, Shoulder = 5;
        DepthOfField depth;
        float yaw, pitch;
        int period=-1;
        bool restoreProbes;
        MaterialPropertyBlock block;
        Transform Walker => shots[Explore].transform;
        const float Height = 1.665f;
        Material film;
        FloatParameter keyedExposure;
        Light key,rim;
        Light Lamp(string id)
        {
            var l=new GameObject(id).AddComponent<Light>();
            l.transform.SetParent(transform,false);
            l.type=LightType.Point;l.range=1.13f;
            return l;
        }
        void Start()
        {
            block=new MaterialPropertyBlock();
            restoreProbes=!QualitySettings.realtimeReflectionProbes;
            if(restoreProbes) QualitySettings.realtimeReflectionProbes=true;
            var volume=gameObject.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.priority=50;
            depth=volume.profile.Add<DepthOfField>();
            depth.mode.Override(DepthOfFieldMode.Gaussian);
            depth.gaussianMaxRadius.Override(1.47f);
            var optical=lens.GetComponent<LabPhotography>();
            film=new Material(optical.photography);
            optical.photography=film;
            film.SetFloat("_Air",1.56f);
            film.SetFloat("_Halo",1.63f);
            var bloom=volume.profile.Add<Bloom>();
            bloom.intensity.Override(.49f);
            bloom.threshold.Override(.87f);
            bloom.scatter.Override(.77f);
            var vignette=volume.profile.Add<Vignette>();
            vignette.intensity.Override(.24f);
            vignette.smoothness.Override(.56f);
            var grade=volume.profile.Add<ColorAdjustments>();
            keyedExposure=grade.postExposure;
            grade.saturation.Override(-10);
            grade.contrast.Override(7);
            key=Lamp("Camera bounce");
            rim=Lamp("Pendant edge");
            depth.highQualitySampling.Override(true);
            depth.gaussianStart.Override(focus[0]);
            depth.gaussianEnd.Override(focus[0]+1);
            story=gameObject.AddComponent<M2.Sequence>();
            story.Init(this);
            Period((int)lab.activeTime);
            Place(Walker.position,Walker.forward);
            Select(Explore);
            story.Launch();
        }
        public void Period(int index)
        {
            if(index!=(int)lab.activeTime) lab.SetTime((LabDirector.TimeOfDay)index);
            period=index;
            lens.backgroundColor=lab.rigs[index].background;
            foreach(var actor in actors) actor.Grade(index);
            if(QualitySettings.realtimeReflectionProbes) ProbeId=room.RenderProbe();
        }
        public void Select(int shot)
        {
            // Distant inserts must cut, otherwise the lens travels through the walls.
            bool cut=Shot is 6 or 7 or 8 || shot is 6 or 7 or 8 ||
                story!=null && story.Line!=null && Shot!=Explore && shot!=Explore;
            brain.DefaultBlend=new CinemachineBlendDefinition(cut?CinemachineBlendDefinition.Styles.Cut:
                CinemachineBlendDefinition.Styles.EaseInOut,cut?0:.44f);
            Shot=shot;
            foreach(var a in actors) a.greeted=false;
            for(int i=0;i<shots.Length;i++) shots[i].Priority=i==shot ? 30 : 0;
            Highlight(-1);
            if(!Application.isBatchMode && !story.Smoke)
            {
                Cursor.lockState=shot==Explore ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible=shot!=Explore;
            }
        }
        public void Interact()
        {
            if(Shot!=Explore){Select(Explore);return;}
            if(Selected<0){story.score.Fx("ui_error");return;}
            Interactions++;
            Select(targets[Selected].shot);
            story.Inspect(Shot);
        }
        public void Place(Vector3 point,Vector3 direction)
        {
            point.y=0;
            if(!NavMesh.SamplePosition(point,out var hit,.5f,NavMesh.AllAreas))
                throw new System.InvalidOperationException("No walkable floor at "+point);
            Walker.position=new Vector3(hit.position.x,Height,hit.position.z);
            var e=Quaternion.LookRotation(direction).eulerAngles;
            yaw=e.y;
            pitch=Mathf.DeltaAngle(0,e.x);
            Look(Vector2.zero);
        }
        public void Look(Vector2 delta)
        {
            yaw+=delta.x*.105f;
            pitch=Mathf.Clamp(pitch-delta.y*.105f,-75,78);
            Walker.rotation=Quaternion.Euler(pitch,yaw,0);
        }
        public void Walk(Vector2 axis,float dt)
        {
            stride=Vector2.MoveTowards(stride,axis,dt*11);
            axis=stride;
            var old=Walker.position;
            Vector3 step=Quaternion.Euler(0,yaw,0)*Vector3.ClampMagnitude(new Vector3(axis.x,0,axis.y),1)*1.58f*dt;
            // Test the axes separately for sliding along the pre-baked furniture clearance.
            Slide(new Vector3(step.x,0,0));
            Slide(new Vector3(0,0,step.z));
            if((Walker.position-old).sqrMagnitude<step.sqrMagnitude*.19f)stride*=.48f;
            else if(axis.sqrMagnitude>.36f && Time.time>=nextStep){
                story.score.Step();nextStep=Time.time+.52f;
            }
        }
        void Slide(Vector3 delta)
        {
            if(delta.sqrMagnitude<1e-10f) return;
            Vector3 from=Walker.position-Height*Vector3.up;
            var to=from+delta;
            if(NavMesh.Raycast(from,to,out _,NavMesh.AllAreas)) return;
            for(int i=1;i<actors.Length;i++)
            {
                var offset=to-actors[i].transform.position;
                if(offset.sqrMagnitude<.445f*.445f && Vector3.Dot(offset,delta)<0) return;
            }
            Walker.position=to+Height*Vector3.up;
        }
        void Update()
        {
            if(period!=(int)lab.activeTime) Period((int)lab.activeTime);
            var k=Keyboard.current;
            if(k==null || Application.isBatchMode || story.Smoke) return;
            if(story.Input(k))return;
            #if UNITY_EDITOR
            if(k.tKey.wasPressedThisFrame && story.state.route=="")Period((period+1)%3);
            if(k.tabKey.wasPressedThisFrame) Select(Shot==Explore ? Wide : Explore);
            for(int i=0;i<5;i++) if(k[Key.Digit1+i].wasPressedThisFrame) Select(i+1);
            if(k.spaceKey.wasPressedThisFrame && Shot!=Explore) Select(Shot%5+1);
            #endif
            if(k.eKey.wasPressedThisFrame){Interact();return;}
            if(Shot!=Explore || brain.IsBlending) return;
            var mouse=Mouse.current;
            if(mouse!=null)
            {
                if(mouse.leftButton.wasPressedThisFrame) {Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
                if(Cursor.lockState==CursorLockMode.Locked) Look(mouse.delta.ReadValue());
            }
            Walk(new Vector2(k.dKey.ReadValue()-k.aKey.ReadValue(),k.wKey.ReadValue()-k.sKey.ReadValue()),Mathf.Min(.08f,Time.deltaTime));
        }
        float nextStep;
        Vector2 stride;
        int Pick()
        {
            int best=-1;
            float limit=.926f;
            for(int i=0;i<3;i++)
            {
                var t=targets[i];
                Vector3 ray=t.point-lens.transform.position;
                float alignment=Vector3.Dot(ray.normalized,lens.transform.forward);
                if(ray.magnitude>t.range || alignment<=limit) continue;
                bool blocked=false;
                for(int j=1;j<actors.Length;j++)
                {
                    if(t.shot==j+2) continue;
                    var body=actors[j].transform.position;
                    float a=Vector3.Dot(body-lens.transform.position,ray)/ray.sqrMagnitude;
                    Vector3 p=lens.transform.position+ray*a;
                    float y=p.y;
                    p.y=body.y;
                    if(a>0 && a<1 && (p-body).sqrMagnitude<.0576f && y<actors[j].Eye.position.y+.16f) blocked=true;
                }
                if(!blocked){best=i;limit=alignment;}
            }
            return best;
        }
        void Highlight(int index)
        {
            if(Selected==index) return;
            if(Selected>=0) Tint(targets[Selected],false);
            Selected=index;
            if(index>=0 && !story.Checked(index)){Tint(targets[index],true);story.score.Fx("ui_cursor");}
        }
        void Tint(Target target,bool lit)
        {
            foreach(var r in target.parts)
            {
                if(!r)continue; // target may already be gone during scene teardown
                r.GetPropertyBlock(block);
                if(lit && r.sharedMaterial && r.sharedMaterial.HasProperty("_Highlight"))block.SetFloat("_Highlight",1);
                else if(lit) block.SetColor("_Color",new Color(1.4f,1.26f,.78f));
                else block.Clear();
                r.SetPropertyBlock(block);
            }
        }
        void LateUpdate()
        {
            bool portrait=Shot>=2 && Shot<=4;
            bool keyed=portrait && story.HandLens;
            depth.active=portrait && !story.Busy && !story.prop.inspect;
            keyedExposure.overrideState=keyed;
            keyedExposure.value=keyed && period==0 ? (Shot==Mayuri?.17f:.55f) : 0;
            var subject=actors[portrait?Shot-2:story.Line?.who??1];
            Vector3 face=subject.Eye.position;
            Vector3 front=(lens.transform.position-face).normalized;
            bool night=period==2;
            key.transform.position=face+front*(night?.42f:.73f)+Vector3.up*(night?.12f:.29f)-lens.transform.right*(night?.095f:.24f);
            key.range=night?.67f:1.13f;
            rim.transform.position=face-front*(night?.24f:.57f)+Vector3.up*.17f+lens.transform.right*(night?.16f:.38f);
            key.color=period==2?new Color(1,.79f,.66f):new Color(.83f,.93f,1);
            rim.color=period==1?new Color(1,.54f,.24f):new Color(.65f,.81f,1);
            key.intensity=night?(subject==actors[1]?.165f:.112f):.22f;
            rim.intensity=night?.024f:.08f;
            rim.range=night?.48f:.89f;
            float f=Mathf.Lerp(depth.gaussianStart.value,focus[Shot],1-Mathf.Exp(-6*Time.deltaTime));
            depth.gaussianStart.value=f;
            depth.gaussianEnd.value=f+(Shot==Explore ? 2 : .58f);
            for(int i=0;i<actors.Length;i++)
            {
                Vector3 d=lens.transform.position-actors[i].transform.position;
                d.y=0;
                actors[i].Visible((i>0 || Shot!=Explore && !story.TwoShot) && d.sqrMagnitude>.0784f);
            }
            bool exploring=Shot==Explore && !brain.IsBlending && !story.Busy;
            Highlight(exploring ? Pick() : -1);
            hud.Display(exploring,Selected<0 ? null : targets[Selected]);
        }
        void OnDestroy(){if(film)Destroy(film);if(restoreProbes) QualitySettings.realtimeReflectionProbes=false;}
        void OnDisable()
        {
            Highlight(-1);
            if(!Application.isBatchMode){Cursor.lockState=CursorLockMode.None; Cursor.visible=true;}
        }
    }
}
