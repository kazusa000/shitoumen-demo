using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UniVRM10;
using U = uLipSync;

namespace M1
{
    // Animator evaluates first. Only the empty slot receives the procedural body pose.
    // VRM's gaze, expressions and spring simulation then run once on the final skeleton.
    [DefaultExecutionOrder(500)]
    public sealed partial class Performer : MonoBehaviour
    {
        [System.NonSerialized] public HandTake hand;
        public Animator body;
        public RuntimeAnimatorController motion;
        public Vrm10Instance model;
        public U.uLipSyncBlendShape lips;
        public Transform gaze;
        [System.NonSerialized] public Transform partner;
        [System.NonSerialized] public string mood;
        public Camera lens;
        public Shader fringeShader;
        public Transform[] contacts;
        public float armDrop, phase;
        [Range(0,1)] public float smile;
        [System.NonSerialized] public bool playingClip;
        [System.NonSerialized] public bool greeted;

        public bool autoBlink = true, useVoice = true;
        public Transform Eye { get; private set; }
        public float Blink { get; private set; }
        public SkinnedMeshRenderer[] skins;
        public Transform Bone(HumanBodyBones id) => body.GetBoneTransform(id);
        readonly ExpressionKey[] vowels = { ExpressionKey.Aa, ExpressionKey.Ih, ExpressionKey.Ou, ExpressionKey.Ee, ExpressionKey.Oh };
        readonly Dictionary<Material,Color> pigments = new();
        readonly List<Material> copies = new();
        MaterialPropertyBlock glints;
        Transform head, chest;
        readonly Transform[] arms = new Transform[2], elbows = new Transform[2], feet = new Transform[2];
        readonly Quaternion[] restArm = new Quaternion[2], restElbow = new Quaternion[2];
        Quaternion restHead, restChest;
        SkinnedMeshRenderer hair, optics;
        Material[] solid, layered, brows, obscured;
        Material fringe;
        bool split;
        float nextBlink, turn;
        Material Copy(Material source)
        {
            var m = new Material(source){name = source.name};
            copies.Add(m);
            if (m.HasProperty("_Color")) pigments[m] = m.GetColor("_Color");
            return m;
        }
        void Awake()
        {
            glints=new MaterialPropertyBlock();
            model.UpdateType = Vrm10Instance.UpdateTypes.None;
            model.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
            model.LookAtTarget = gaze;
            if (motion) body.runtimeAnimatorController = motion;
            head = Bone(HumanBodyBones.Head);
            chest = Bone(HumanBodyBones.Chest);
            Eye = Bone(HumanBodyBones.LeftEye);
            restHead = head.localRotation;
            restChest = chest.localRotation;
            nextBlink = 2.3f + phase;
            for (int i=0;i<2;i++)
            {
                feet[i] = Bone(i==0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                arms[i] = Bone(i==0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                elbows[i] = Bone(i==0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                restArm[i] = arms[i].localRotation;
                restElbow[i] = elbows[i].localRotation;
            }
            foreach (var r in skins)
            {
                r.sharedMaterials = r.sharedMaterials.Select(Copy).ToArray();
                if (r.sharedMaterial.name=="Optics") optics=r;
                if (r.sharedMaterial.name=="Hair") hair=r;
            }
            InitFringe();
        }
        // Keep the accepted Plan A eye stencil. Switch to depth-tested eyebrows in profile
        // so another actor cannot inherit a brow through the back of a head.
        void InitFringe()
        {
            solid = hair.sharedMaterials;
            var mask = Copy(solid[0]);
            foreach (var prefix in new[]{"_","_Outline"})
            {
                mask.SetFloat(prefix+"StencilReadMask",4);
                mask.SetFloat(prefix+"StencilComp",3);
            }
            fringe = Copy(solid[0]);
            fringe.shader = fringeShader;
            fringe.renderQueue = 2011;
            fringe.SetFloat("_StencilRef",4);
            fringe.SetFloat("_StencilReadMask",6);
            fringe.SetFloat("_StencilWriteMask",2);
            fringe.SetFloat("_StencilComp",3);
            fringe.SetFloat("_StencilPass",5);
            fringe.SetFloat("_ZTest",4);
            fringe.SetFloat("_ZWrite",1);
            fringe.SetFloat("_Cutoff",0);
            fringe.SetFloat("_SrcBlend",(int)BlendMode.One);
            fringe.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            layered = new[]{mask,fringe};
            brows = lips.skinnedMeshRenderer.sharedMaterials;
            obscured = (Material[])brows.Clone();
            int b = System.Array.FindIndex(brows,m=>m.name=="Brow");
            var natural = obscured[b] = Copy(brows[b]);
            natural.renderQueue = 2001;
            natural.SetFloat("_ZTest",4);
            natural.SetFloat("_ZWrite",1);
            natural.SetFloat("_StencilComp",8);
            lips.skinnedMeshRenderer.sharedMaterials = obscured;
        }
        public void Grade(int period)
        {
            bool day = period==0, night = period==2, window = name=="Mayuri";
            var tint = day ? new Color(1,.976f,.946f) :
                       night ? new Color(.73f,.80f,.967f) : new Color(1,.847f,.81f);
            // UniVRM can instance the wardrobe after Awake. Grade those live slots
            // from the original swatches too, never from a previous period's tint.
            foreach (var renderer in skins)
            {
                if (renderer.name is not ("Wardrobe" or "Sunhat")) continue;
                foreach (var m in renderer.sharedMaterials)
                    if (m && !pigments.ContainsKey(m) && copies.Find(c => c.name==m.name) is Material source)
                        pigments[m] = pigments[source];
            }
            foreach (var pair in pigments)
            {
                var m = pair.Key;
                if(name=="Kurisu" && m.name=="Hair")continue;
                m.SetColor("_Color",pair.Value*tint);
                if (m.name=="Hair")
                {
                    m.SetFloat("_AsUnlit",.12f);
                    m.SetFloat("_LightMinLimit",night ? .62f : .44f);
                    m.SetFloat("_ShadowReceive",.42f);
                    continue;
                }
                bool skin = m.name=="Face";
                if (m.name is "Brow" or "Lash" or "Ink" or "Eye" or "Optics") continue;

                // LabFilm adds a second window key and halation before URP bloom.
                // Reserve headroom there, lift cloth in the shaded half of the room.
                (float floor, float ceiling) = (window,skin,period) switch
                {
                    (_,true,2) => name=="Kurisu" ? (.775f,.94f) : (.63f,.79f),
                    (_,false,2) => name=="Kurisu" ? (.445f,.615f) : (.33f,.49f),
                    (true,true,_) => (.493f,.516f),
                    (true,false,_) => day ? (.386f,.419f) : (.52f,.56f),
                    (_,true,_) => day ? (.69f,.81f) : (.60f,.81f),
                    _ => day ? (.65f,.73f) : (.534f,.60f)
                };
                float fill = (name,m.name) switch
                {
                    ("Mayuri","Lace") when day => .148f,
                    ("Kurisu","Coat") when !night => .115f,
                    ("Kurisu","Shirt") when !night => .074f,
                    _ => 0
                };
                // Counter the window projection along its world-space slope.
                if (window && (skin || m.name=="Lace"))
                {
                    m.SetVector("_LightDirectionOverride",night ? new Vector4(.6f,1,.6f,1) :
                        day ? new Vector4(-3,-1.58f,1.02f,0) : new Vector4(-3,-1.09f,-.48f,0));
                    m.SetColor("_ShadowColor",night ? new Color(1,.87f,.82f) : new Color(.51f,.516f,.604f));
                    m.SetFloat("_ShadowBorder",night ? .34f : .451f);
                    m.SetFloat("_ShadowBlur",night ? .44f : .24f);
                    m.SetFloat("_ShadowStrength",night ? .45f : 1f);
                    m.SetFloat("_Shadow2ndBorder",.04f);
                    m.SetFloat("_ShadowReceive",0);
                }
                m.SetFloat("_LightMinLimit",floor+fill);
                m.SetFloat("_LightMaxLimit",ceiling+fill);
                m.SetFloat("_AsUnlit",night ? .045f : window ? .035f : skin ? .26f : .09f);
                if (!skin)
                {
                    var rim = m.GetColor("_RimColor");
                    var key = night ? new Color(.48f,.65f,.96f) :
                              day ? new Color(.79f,.89f,1) : new Color(1,.63f,.41f);
                    key.a = rim.a;
                    m.SetColor("_RimColor",key);
                }
            }
        }
        public void Visible(bool visible)
        {
            foreach(var r in skins) r.forceRenderingOff=!visible;
            foreach(var t in contacts) t.gameObject.SetActive(visible);
        }
        void Idle(float t,Vector3 direction)
        {
            float breath = Mathf.Sin(1.72f*t);
            turn = Mathf.Lerp(turn,Mathf.Clamp(Vector3.SignedAngle(transform.forward,
                Vector3.ProjectOnPlane(direction,Vector3.up),Vector3.up),-38,38)*.36f,1-Mathf.Exp(-5*Time.deltaTime));
            chest.localRotation = restChest*Quaternion.Euler(.82f*breath,1.42f*Mathf.Sin(t),.67f*Mathf.Cos(t));
            head.localRotation = restHead*Quaternion.Euler(1.05f*Mathf.Sin(1.55f*t),turn,.94f*Mathf.Cos(.9f*t));
            for(int i=0;i<2;i++)
            {
                float side = Mathf.Sign(Vector3.Dot(transform.right,arms[i].position-chest.position));
                arms[i].localRotation = restArm[i];
                arms[i].Rotate(transform.forward,-side*(armDrop+.63f*breath),Space.World);
                arms[i].Rotate(transform.right,1f+2.5f*i,Space.World);
                elbows[i].localRotation = restElbow[i];
                elbows[i].Rotate(transform.right,-17f-7f*i+1.6f*breath,Space.World);
                elbows[i].Rotate(transform.forward,-side*(i==0 ? 8f : 13f),Space.World);
            }
        }
        void LateUpdate()
        {
            float t=Time.time+phase;
            var ray=lens.transform.position-head.position;
            if(!playingClip && !body.runtimeAnimatorController) Idle(t,ray);
            if(hand?.Active!=true)DirectGaze(ray);
            float angle=Vector3.Angle(ray,head.forward);
            bool show=angle<53;
            if(show!=split)
            {
                split=show;
                hair.sharedMaterials=show ? layered : solid;
                lips.skinnedMeshRenderer.sharedMaterials=show ? brows : obscured;
            }
            if(show)
            {
                var c=fringe.GetColor("_Color");
                c.a=.80f+.20f*Mathf.InverseLerp(44,53,angle);
                fringe.SetColor("_Color",c);
            }
            Act();
            model.Runtime.Process();
            if(hand?.Active==true)hand.Eyes();
            optics.GetPropertyBlock(glints);
            glints.SetVector("_Travel",new Vector4(.006f*Mathf.Sin(2.4f*t),.004f*Mathf.Sin(2.1f*t),0,0));
            optics.SetPropertyBlock(glints);
            for(int i=0;i<2;i++)
            {
                var p=feet[i].position+transform.forward*.066f;
                contacts[i].position=new Vector3(p.x,.004f,p.z);
                contacts[i].localScale=new Vector3(.34f,.53f,1)*Mathf.Clamp01(1-(p.y-.14f)*5);
            }
        }
        void OnDestroy(){ foreach(var m in copies) if(m) Destroy(m); }
    }
}
