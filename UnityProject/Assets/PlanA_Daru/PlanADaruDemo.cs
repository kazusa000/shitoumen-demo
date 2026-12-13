using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UniVRM10;
using U = uLipSync;

namespace DaruStage
{
[DefaultExecutionOrder(500)]
public class PlanADaruDemo : MonoBehaviour
{
    public Camera lens;
    public Vrm10Instance model;
    public AudioSource voice;
    public U.uLipSync analyzer;
    public U.uLipSyncBlendShape lips;
    public Material brow;
    public Shader fringeShader;
    public bool glintMotion=true, fringeTransmission=true;
    [Range(.15f,.25f)] public float transmission=.18f;
    Material hairMask, fringe;
    MaterialPropertyBlock reflection;
    SkinnedMeshRenderer tresses, sheets, framesRenderer;
    public bool spectacles=true;
    void Wear(bool value){spectacles=value;framesRenderer.enabled=value;}
    Material[] opaqueHair, splitHair;
    bool split;
    Vector2 travel;
    void InitOptics(){
        var renderers=model.GetComponentsInChildren<SkinnedMeshRenderer>();
        framesRenderer=renderers.Single(r=>r.sharedMaterials.Any(m=>m.name=="Glass"));
        Wear(spectacles);
        sheets=renderers.Single(r=>r.sharedMaterial.name=="Optics");
        tresses=renderers.Single(r=>r.sharedMaterial.name=="Hair");
        reflection=new MaterialPropertyBlock();
        opaqueHair=tresses.sharedMaterials;
        hairMask=new Material(opaqueHair[0]){name="Depth outside eyes"};
        // The hair and its outline skip pixels tagged by a visible eye or eyelash.
        foreach(string prefix in new[]{"_","_Outline"}){
            hairMask.SetFloat(prefix+"StencilReadMask",4);
            hairMask.SetFloat(prefix+"StencilComp",3);
        }
        // Only the first overlying fringe strand can blend here. Flip bit 1 on pass.
        fringe=new Material(opaqueHair[0]){name="Gauze",shader=fringeShader,renderQueue=2011};
        fringe.SetFloat("_StencilRef",4);fringe.SetFloat("_StencilReadMask",6);
        fringe.SetFloat("_StencilWriteMask",2);fringe.SetFloat("_StencilComp",3);fringe.SetFloat("_StencilPass",5);
        fringe.SetFloat("_ZTest",4);fringe.SetFloat("_ZWrite",1);fringe.SetFloat("_Cutoff",0);
        fringe.SetFloat("_SrcBlend",(int)BlendMode.One);fringe.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
        splitHair=new[]{hairMask,fringe};
        Debug.Log($"PLAN slots={renderers.Sum(r=>r.sharedMaterials.Length)+1} fringe={fringe.shader.name} transmission={transmission}");
    }
    void SetHair(bool active,float weight){
        if(split!=active){tresses.sharedMaterials=active?splitHair:opaqueHair;split=active;}
        if(active)fringe.SetColor("_Color",new Color(1,1,1,1-weight));
    }
    void AnimateReflection(float t,bool play){
        travel=play?new Vector2(.0068f*Mathf.Sin(2.4f*t)+.0023f*Mathf.Sin(10.2f*t),.0046f*Mathf.Sin(2.08f*t+.3f)+.0017f*Mathf.Sin(8*t)):Vector2.zero;
        ApplyOptics(1);
    }
    void ApplyOptics(float intensity){
        // Apply after VRM expressions have resolved the actual renderer material.
        sheets.GetPropertyBlock(reflection);
        reflection.SetVector("_Travel",new Vector4(travel.x,travel.y,0,0));
        reflection.SetFloat("_Glints",intensity);
        sheets.SetPropertyBlock(reflection);
    }
    void Witness(string id){
        Debug.Log($"PLAN motion {id} t={elapsed:F4} offset_um=({travel.x*14620:F2},{travel.y*21080:F2}) dim={sheets.GetBlendShapeWeight(0):F2}");
    }
    // The cap keeps the native bangs clear of both pupils. Exercise an actual
    // eye/hair overlap separately with a transient copy of the evaluated strand mesh.
    void OccluderTest(string id){
        var mesh=new Mesh(); tresses.BakeMesh(mesh);
        var obj=new GameObject("QA only - fringe displacement");
        obj.transform.SetPositionAndRotation(tresses.transform.position+head.right*.027f+head.forward*.029f,tresses.transform.rotation);
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=obj.AddComponent<MeshRenderer>();r.shadowCastingMode=ShadowCastingMode.Off;
        r.sharedMaterials=tresses.sharedMaterials;
        Snap(id+"_challenge");
        r.sharedMaterials=opaqueHair;Snap(id+"_challenge_depth");
        DestroyImmediate(obj);DestroyImmediate(mesh);
    }
    void DepthPair(string id){
        bool wasSplit=split;
        Color col=fringe.GetColor("_Color");
        SetHair(false,0);Snap(id+"_depth");
        SetHair(wasSplit,1-col.a);
    }
    Material activeBrow, naturalBrow;
    int browSlot=-1;
    public Transform gaze;
    public static readonly string[] Names = "Aa Ih Uu Ee Oh Blink BlinkLeft BlinkRight Happy Angry Sad Relaxed Surprised Dim Pout".Split(' ');
    readonly ExpressionKey[] keys = { ExpressionKey.Aa, ExpressionKey.Ih, ExpressionKey.Ou, ExpressionKey.Ee, ExpressionKey.Oh,
        ExpressionKey.Blink, ExpressionKey.BlinkLeft, ExpressionKey.BlinkRight, ExpressionKey.Happy, ExpressionKey.Angry, ExpressionKey.Sad, ExpressionKey.Relaxed, ExpressionKey.Surprised, ExpressionKey.CreateCustom("Dim"), ExpressionKey.CreateCustom("Pout") };
    Transform head, chest, armL, armR, eye, hair, nape;
    Quaternion h0,c0,l0,r0,eye0,hair0,nape0;
    float angle, height=1.4320f, span=.53f, nextBlink=2, elapsed, eyeDelta,hairDelta,napeDelta;
    float driftStart;
    int selected=-1, step, frames, audioFrames;
    bool talking=true, capturing;
    float[] weights=new float[15];
    readonly float[] peaks=new float[5];
    string folder;
    Transform Bone(HumanBodyBones id) { if (!model.TryGetBoneTransform(id,out var bone)) throw new Exception(id.ToString()); return bone; }
    VolumeProfile stageProfile;
    void Start()
    {
        if(Application.isBatchMode)UnityEngine.Random.InitState(8364);
        capturing=Application.isBatchMode && Environment.GetCommandLineArgs().Contains("DaruStage.PlanADaruSetup.Run");
        InitOptics();
        activeBrow=new Material(brow){name="Gaze brow"};
        naturalBrow=new Material(brow){name="Depth brow",renderQueue=2001};
        naturalBrow.SetFloat("_ZTest",4); naturalBrow.SetFloat("_ZWrite",1);
        naturalBrow.SetFloat("_StencilComp",8);
        var mats=lips.skinnedMeshRenderer.sharedMaterials;
        for(int i=0;i<mats.Length;i++)if(mats[i]==brow||mats[i].name.StartsWith("Brow")){mats[i]=activeBrow; browSlot=i;}
        lips.skinnedMeshRenderer.sharedMaterials=mats;
        stageProfile=FindAnyObjectByType<Volume>().profile;
        folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../verification/daru_r1"));
        model.UpdateType=Vrm10Instance.UpdateTypes.None;
        model.LookAtTargetType=VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
        model.LookAtTarget=gaze;
        head=Bone(HumanBodyBones.Head); chest=Bone(HumanBodyBones.Chest);
        armL=Bone(HumanBodyBones.LeftUpperArm); armR=Bone(HumanBodyBones.RightUpperArm);
        eye=Bone(HumanBodyBones.LeftEye);
        hair=model.GetComponentsInChildren<Transform>().First(t=>t.name=="leftHair2");
        nape=model.GetComponentsInChildren<Transform>().First(t=>t.name=="rightNape1");
        eye0=eye.localRotation;hair0=hair.localRotation;nape0=nape.localRotation;
        h0=head.localRotation;c0=chest.localRotation;l0=armL.localRotation;r0=armR.localRotation;
        Debug.Log($"PLAN Start head {head.position} eye {eye.position} hair {hair.position} expressions {model.Runtime.Expression.ExpressionKeys.Count} springs {model.Runtime.SpringBone}");
        voice.loop=!capturing;if(!capturing)voice.Play();
    }
    void Update()
    {
        if(!capturing||step!=8)elapsed+=Time.deltaTime;
        if(capturing) return;
        var k=Keyboard.current;
        if(k!=null)
        {
            if(k.rightArrowKey.wasPressedThisFrame) selected=selected==14?-1:selected+1;
            if(k.leftArrowKey.wasPressedThisFrame) selected=selected==-1?14:selected-1;
            if(k.escapeKey.wasPressedThisFrame) selected=-1;
            if(k.spaceKey.wasPressedThisFrame) {talking=!talking;if(talking)voice.UnPause();else voice.Pause();}
            if(k.hKey.wasPressedThisFrame)Wear(!spectacles);
            if(k.gKey.wasPressedThisFrame)glintMotion=!glintMotion;
            if(k.fKey.wasPressedThisFrame)fringeTransmission=!fringeTransmission;
            if(k.homeKey.wasPressedThisFrame){angle=0;span=.53f;height=1.4320f;}
        }
        var m=Mouse.current;
        if(m!=null)
        {
            if(m.leftButton.isPressed) angle+=m.delta.ReadValue().x*.32f;
            span=Mathf.Clamp(span-m.scroll.ReadValue().y*.00045f,.17f,2);
            height=Mathf.Lerp(1.4820f,.88f,Mathf.InverseLerp(.25f,1.9f,span));
        }
    }
    void LateUpdate()
    {
        if(capturing) { Pose(); if(talking)System.Threading.Thread.Sleep(10); }
        float t=elapsed;
        var pivot=new Vector3(0,height,0);
        bool elevated=capturing&&!talking&&shots[step].name.Contains("elevated");
        if(elevated)pivot.z=.066f;
        if(capturing&&!talking&&step>=23&&height>1.44f)pivot.z=.055f;
        lens.transform.position=pivot+Quaternion.Euler(elevated?-10f:0,angle,0)*Vector3.forward*(span*2.9f);
        lens.transform.LookAt(pivot);
        gaze.position=lens.transform.position+Vector3.up*(1.4820f-height);
        if(capturing&&talking)gaze.position+=Vector3.right*.145f*Mathf.Sin(voice.time*1.35f);
        if(!capturing && Mouse.current!=null)
        {
            var xy=lens.ScreenToViewportPoint(Mouse.current.position.ReadValue());
            gaze.position+=lens.transform.right*(xy.x-.5f)*span*2.4f+Vector3.up*(xy.y-.5f)*span*2;
        }
        if(lens.GetUniversalAdditionalCameraData().renderPostProcessing)
        {
            var dof = stageProfile;
            if(dof!=null && dof.TryGet<DepthOfField>(out var focus)){
                focus.gaussianStart.value=span*2.9f+.075f;
                focus.gaussianEnd.value=span*2.9f+.55f;
            }
        }
        float turn=Mathf.Clamp(Mathf.DeltaAngle(0,angle),-32,32)* .19f;
        chest.localRotation=c0*Quaternion.Euler(.75f*Mathf.Sin(2*t),1.2f*Mathf.Sin(t),.4f*Mathf.Cos(t));
        head.localRotation=h0*Quaternion.Euler(.85f*Mathf.Sin(1.6f*t),turn,.65f*Mathf.Cos(t));
        if(capturing&&!talking&&(step>=23||selected==5||selected==8)){
            chest.localRotation=c0;head.localRotation=h0;
            if(elevated || step<=25 || shots[step].name.EndsWith("_compare") || shots[step].name.EndsWith("_closed") || step>=shots.Length-9)gaze.position=new Vector3(0,1.4820f,2);
            if(shots[step].name.StartsWith("test_")){
                string test=shots[step].name;
                gaze.position=new Vector3(test.Contains("_left_")?-.54f:test.Contains("_right_")?.54f:0,test.Contains("_up_")?1.99f:1.482f,.78f);
            }
            if(step>=shots.Length-2)gaze.position=new Vector3(step==shots.Length-2?.245f:-.245f,1.4820f,.78f);
        }
        armL.localRotation=l0;armR.localRotation=r0;
        float drop=capturing&&!talking&&shots[step].name=="65_raised"?-22f:capturing&&!talking&&shots[step].name=="66_T"?0f:65.6f;
        armL.Rotate(Vector3.forward,drop*Mathf.Sign(armL.position.x*-1)+.7f*Mathf.Sin(t),Space.World);
        armR.Rotate(Vector3.forward,drop*Mathf.Sign(armR.position.x*-1)-.7f*Mathf.Sin(t),Space.World);
        float yaw=Mathf.Max(Vector3.Angle(lens.transform.position-head.position,head.forward),Mathf.Abs(Mathf.DeltaAngle(0,angle)));
        bool depthOnly=(capturing&&step==8)||yaw>=54;
        float gain=transmission*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(46,54,yaw)));
        SetHair(fringeTransmission&&gain>.001f,gain);
        bool moving=!capturing||talking||shots[step].name.Contains("drift");

        lips.ApplyBlendShapes();
        var exp=model.Runtime.Expression;
        if(t>nextBlink+.19f)nextBlink=t+UnityEngine.Random.Range(2.4f,5.4f);
        float blink=Mathf.Clamp01(1-Mathf.Abs(t-nextBlink-.085f)/.085f);
        for(int i=0;i<15;i++)
        {
            float aim=selected==i?1:0;
            if(i<5 && talking && selected<0)
            {
                aim=lips.skinnedMeshRenderer.GetBlendShapeWeight(lips.blendShapes[i].index)*.01f;
                peaks[i]=Mathf.Max(aim,peaks[i]);
            }
            if(i==5&&(!capturing||talking)&&(selected<5||selected==13||selected==14)) aim=blink;
            weights[i]=capturing||i<=5?aim:Mathf.MoveTowards(weights[i],aim,Time.deltaTime*6);
            exp.SetWeight(keys[i],weights[i]);
        }
        model.Runtime.Process();
        AnimateReflection(t,glintMotion&&moving);
        Material target=depthOnly?naturalBrow:activeBrow;
        if(lastBrow!=target){
            var slots=lips.skinnedMeshRenderer.sharedMaterials;
            slots[browSlot]=target;
            lips.skinnedMeshRenderer.sharedMaterials=slots;
            lastBrow=target;
        }
        eyeDelta=Mathf.Max(eyeDelta,Quaternion.Angle(eye0,eye.localRotation));
        hairDelta=Mathf.Max(hairDelta,Quaternion.Angle(hair0,hair.localRotation));
        napeDelta=Mathf.Max(napeDelta,Quaternion.Angle(nape0,nape.localRotation));
        if(capturing)Check();
    }
    readonly (string name,int key,float angle,float span,float height)[] shots={
        ("01_neutral",-1,0,.53f,1.4080f),("02_profile",-1,90,.52f,1.4120f),("03_back",-1,180,.686f,1.3280f),
        ("04_happy",8,0,.41f,1.4520f),("05_angry",9,-11,.41f,1.4520f),("06_surprise",12,0,.41f,1.4520f),
        ("07_blink",5,0,.37f,1.4720f),("08_brows",9,6,.218f,1.4830f),("28_brows_depth_only",9,6,.218f,1.4830f),("09_costume",-1,0,.94f,1.207f),
        ("10_body",-1,0,1.87f,.82f),("11_quarter",-1,32,.51f,1.4120f),("12_pout",14,-16,.405f,1.4550f),
        ("13_wink",6,0,.39f,1.4620f),("14_sad",10,0,.4f,1.4570f),("15_relaxed",11,0,.4f,1.4570f),
        ("16_dim",13,0,.395f,1.4580f),("17_Aa",0,0,.35f,1.4620f),("18_Ih",1,0,.35f,1.4620f),("19_Uu",2,0,.35f,1.4620f),
        ("20_Ee",3,0,.35f,1.4620f),("21_Oh",4,0,.35f,1.4620f),("22_wink",7,0,.39f,1.4620f),
        ("29_anchor",-1,0,.195f,1.4827f),("30_quarter",-1,45,.245f,1.4827f),
        ("31_profile",-1,90,.30f,1.4827f),("32_nape",-1,-72,.388f,1.367f),
        ("33_collar",-1,0,.37f,1.372f),("34_weave",-1,-26,.605f,1.142f),
        ("35_belt",-1,11,.44f,.906f),("36_trousers",-1,-27,.808f,.482f),
        ("37_loafers",-1,47,.42f,.163f),("38_coat",-1,-158,1.03f,1.092f),
        ("39_closed",5,0,.195f,1.4827f),("40_closed",5,45,.245f,1.4827f),
        ("41_closed",5,90,.30f,1.4827f),("42_open",0,-40,.32f,1.4420f),
        ("43_profile",0,-90,.41f,1.3920f),("44_body",-1,-38,1.87f,.82f),
        ("59_body_side",-1,90,1.87f,.82f),("60_body_back",-1,180,1.87f,.82f),("61_body_left",-1,-90,1.87f,.82f),
        ("62_elevated_fringe",-1,12,.21f,1.4820f),("63_elevated_fringe",-1,-22,.21f,1.4820f),("64_elevated_fringe",-1,0,.21f,1.4820f),("47_front_compare",-1,0,.38f,1.4580f),("48_quarter_compare",-1,45,.38f,1.4580f),
        ("49_side_compare",-1,90,.38f,1.4580f),
        ("68_fade_fringe",-1,50,.245f,1.4827f),("69_cut_fringe",-1,55,.245f,1.4827f),
        ("65_raised",-1,0,1.665f,1.14f),("66_T",-1,0,1.60f,1.14f),("67_cap",-1,21,.285f,1.533f),
        ("test_joy_0",8,0,.195f,1.4827f),
        ("test_joy_45",8,45,.245f,1.4827f),
        ("test_joy_90",8,90,.30f,1.4827f),
        ("test_left_0",5,0,.195f,1.4827f),
        ("test_left_45",5,45,.245f,1.4827f),
        ("test_left_90",5,90,.30f,1.4827f),
        ("test_right_0",5,0,.195f,1.4827f),
        ("test_right_45",5,45,.245f,1.4827f),
        ("test_right_90",5,90,.30f,1.4827f),
        ("test_up_0",5,0,.195f,1.4827f),
        ("test_up_45",5,45,.245f,1.4827f),
        ("test_up_90",5,90,.30f,1.4827f),
        ("50_dim",13,0,.195f,1.4827f),("51_drift",-1,0,.195f,1.4827f),("52_drift",-1,0,.195f,1.4827f),
        ("53_fringe",-1,15,.195f,1.4827f),("54_fringe",-1,35,.195f,1.4827f),
        ("55_back",-1,180,.34f,1.4420f),("56_rest",-1,0,.195f,1.4827f),
        ("45_gaze_L",-1,0,.195f,1.4827f),("46_gaze_R",-1,0,.195f,1.4827f)
    };
    void Pose()
    {
        talking=step>=shots.Length;
        if(!talking){var p=shots[step];Wear(step>8&&step<23||p.name.Contains("body")||p.name=="01_neutral"||p.name=="02_profile"||p.name=="03_back");angle=p.angle;height=p.height;span=p.span;selected=p.key;}
        else{angle=0;height=1.4620f;span=.36f;selected=-1;}
    }
    Material lastBrow;
    bool live;
    int errors;
    void OnEnable(){Application.logMessageReceived+=CountErrors;}
    void OnDisable(){Application.logMessageReceived-=CountErrors;}
    void CountErrors(string message,string trace,LogType kind){
        if(kind==LogType.Error||kind==LogType.Exception||kind==LogType.Assert)errors++;
    }
    float peakBlink,peakGaze;
    readonly bool[] phonemeFrames=new bool[5];
    void Check()
    {
        frames++;
        if(frames<8)return;
        if(!talking&&frames==8&&step%5==0)System.GC.Collect();
        if(!talking&&shots[step].name=="51_drift")driftStart=elapsed;
        if(!talking&&shots[step].name=="52_drift"&&elapsed-driftStart<.79f)return;
        if(!talking)
        {
            string id=shots[step].name;
            Snap(id);
            if(id=="34_weave") {
                foreach(var m in model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.sharedMaterials.Any(m=>m.name.StartsWith("Twill"))).sharedMaterials) {
                    
                    Debug.Log($"PLAN grade {m.name} {m.shader.name} max={m.GetFloat("_LightMaxLimit")} wash={m.GetTexture("_MainTex")?.name} fold={m.GetTexture("_ShadowBorderMask")?.name}");
                }
            }
            if(id=="33_collar"||id=="67_cap"||id=="34_weave"||id=="35_belt"||id=="36_trousers"||id=="37_loafers")Meter(id);
            if((step>=23&&step<=25)||id.EndsWith("_compare")||id.EndsWith("_closed")){
                Wear(true);Snap(id+"_wear");Wear(false);
            }
            if((step>=23&&step<=25)||id.EndsWith("_compare"))Reference(id);
            if((step>=23&&step<=25)||id.EndsWith("_fringe")||id=="55_back"){
                Debug.Log($"PLAN fringe {id} split={split} alpha={fringe.GetColor("_Color").a:F4} head={head.forward}");
                DepthPair(id);
                if(step>=23&&step<=25||id=="55_back"||id=="68_fade_fringe"||id=="69_cut_fringe")OccluderTest(id);
            }
            if(step==23||step>=shots.Length-9)Witness(id);
            if(id.EndsWith("_drift")){
                AnimateReflection(elapsed,false);Snap(id+"_static");
                AnimateReflection(elapsed,true);
            }
            if(selected>=0){
                var r=selected==13?sheets:lips.skinnedMeshRenderer;
                int index=r.sharedMesh.GetBlendShapeIndex(Names[selected]);
                Debug.Log($"PLAN binding {Names[selected]}={r.GetBlendShapeWeight(index):F3}");
            }
            if(selected==5||selected==8||step==23||id=="50_dim"||id.EndsWith("_closed")){
                Occlusion(id,0);Occlusion(id,1);Occlusion(id,2);
            }
            if(id=="50_dim"){
                ApplyOptics(0);Snap("57_dim_no_glints");ApplyOptics(1);
            }
            if(step==23){
                ApplyOptics(0);Snap("58_glints_off");ApplyOptics(1);
            }

            step++;frames=0;
            if(step==shots.Length){nextBlink=elapsed+1.25f;voice.time=0;voice.Play();}
        }
        else
        {
            audioFrames++;
            float max=weights.Take(5).Max();
            peakBlink=Mathf.Max(peakBlink,lips.skinnedMeshRenderer.GetBlendShapeWeight(lips.skinnedMeshRenderer.sharedMesh.GetBlendShapeIndex("Blink")));
            peakGaze=Mathf.Max(peakGaze,Quaternion.Angle(eye0,eye.localRotation));
            for(int i=0;i<5;i++)
            {
                if(!phonemeFrames[i]&&weights[i]>.54f&&weights[5]<.1f&&voice.time>.15f&&analyzer.result.phoneme=="AIUEO"[i].ToString())
                {
                    Snap(i==0?"23_voice":(23+i)+"_live_"+Names[i]);phonemeFrames[i]=true;live=true;
                }
            }
            if(audioFrames%120==1)Debug.Log($"PLAN audio {voice.time:F3} {analyzer.result.phoneme} raw {analyzer.result.rawVolume:F4} max={max:F3}");
            if(voice.time>10.3f||audioFrames>22000||(!voice.isPlaying&&audioFrames>80))
            {
                Debug.Log($"PLAN END audioFrames={audioFrames} peaks={string.Join(",",peaks)} live={live} autoBlink={peakBlink} gazeDuringVoice={peakGaze} eye={eyeDelta} hair={hairDelta} nape={napeDelta} runtimeErrors={errors}");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(live&&errors==0?0:4);
#endif
                enabled=false;
            }
        }
    }
    GameObject anchor;
    void Reference(string id)
    {
        if(!anchor){
            using var f=new BinaryReader(File.OpenRead(Path.Combine(folder,"reference.bin")));
            int n=f.ReadInt32();
            var v=new Vector3[n];var uv=new Vector2[n];
            for(int i=0;i<n;i++){
                v[i]=new Vector3(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
                uv[i]=new Vector2(f.ReadSingle(),f.ReadSingle());
            }
            var mesh=new Mesh{indexFormat=IndexFormat.UInt32,vertices=v,uv=uv,triangles=Enumerable.Range(0,n).ToArray()};
            mesh.RecalculateNormals();
            var tex=new Texture2D(2,2);
            if(!tex.LoadImage(f.ReadBytes((int)(f.BaseStream.Length-f.BaseStream.Position))))throw new Exception("Anchor texture failed");
            anchor=new GameObject("part_head | original");
            anchor.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mat=new Material(Shader.Find("lilToon"));
            mat.SetTexture("_MainTex",tex);mat.SetFloat("_Cull",0);mat.SetFloat("_AsUnlit",1);mat.SetFloat("_UseShadow",0);
            anchor.AddComponent<MeshRenderer>().sharedMaterial=mat;
            Debug.Log($"PLAN reference vertices={n} texture={tex.width}x{tex.height}");
        }
        var rs=model.GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach(var r in rs)r.enabled=false;
        anchor.SetActive(true); Snap(id+"_source");
        anchor.SetActive(false);foreach(var r in rs)r.enabled=true;Wear(spectacles);
    }
    void Occlusion(string id,int layer)
    {
        var eyes=model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.name.Contains("Globe")).ToArray();
        if(eyes.Length!=1||!eyes[0].bones.Contains(eye)||!eyes[0].bones.Contains(Bone(HumanBodyBones.RightEye)))throw new Exception("Missing ocular bones");
        var renderer=layer==0?eyes[0]:sheets;
        var normal=renderer.sharedMaterial;
        var probe=new Material(normal);
        if(layer==0)probe.SetTexture("_MainTex",null);
        else probe.SetFloat("_Layer",layer);
        renderer.sharedMaterial=probe;
        string property=layer==0?"_Color":"_Probe";
        probe.SetColor(property,Color.magenta);
        var original=Snap(id+"_probeM",false);
        probe.SetColor(property,Color.green);
        var test=Snap(id+"_probeG",false);
        renderer.sharedMaterial=normal;
        DestroyImmediate(probe);
        int chroma=0,count=0,peak=0,x0=1920,y0=1600,x1=0,y1=0;
        for(int i=0;i<original.Length;i++){
            int d=Math.Max(Math.Abs(original[i].r-test[i].r),Math.Max(Math.Abs(original[i].b-test[i].b),Math.Abs(original[i].g-test[i].g)));
            if(d>2){count++;x0=Math.Min(x0,i%1920);x1=Math.Max(x1,i%1920);y0=Math.Min(y0,1599-i/1920);y1=Math.Max(y1,1599-i/1920);}
            peak=Math.Max(d,peak);
            if(original[i].r-test[i].r>2 && test[i].g-original[i].g>2 && original[i].b-test[i].b>2)chroma++;
        }
        Debug.Log($"PLAN occlusion {id} layer={layer} visible={chroma} changed={count} max={peak} bounds={x0},{y0}-{x1},{y1}");
    }
    // Linear readback with URP post disabled for a second exposure only.
    void Meter(string id){
        var cam=lens.GetUniversalAdditionalCameraData();
        bool pp=cam.renderPostProcessing;cam.renderPostProcessing=false;
        var bg=lens.backgroundColor;lens.backgroundColor=Color.black;
        var masks=model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled&&!r.sharedMaterials.Any(m=>m.name.StartsWith("Twill"))).ToArray();
        foreach(var r in masks)r.enabled=false;
        var rt=RenderTexture.GetTemporary(1920,1600,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear,4);
        var prev=RenderTexture.active;
        var req=new UniversalRenderPipeline.SingleCameraRequest{destination=rt};
        RenderPipeline.SubmitRenderRequest(lens,req);
        RenderTexture.active=rt;
        var rgb=new Texture2D(1920,1600,TextureFormat.RGBAHalf,false,true);
        rgb.ReadPixels(new Rect(0,0,1920,1600),0,0);rgb.Apply();
        File.WriteAllBytes(Path.Combine(folder,"tmp",id+".half"),rgb.GetRawTextureData());
        DestroyImmediate(rgb);RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
        cam.renderPostProcessing=pp;lens.backgroundColor=bg;
        foreach(var r in masks)r.enabled=true;
    }
    Color32[] Snap(string file,bool save=true)
    {
        var rt=RenderTexture.GetTemporary(1920,1600,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var prev=RenderTexture.active;
        var req=new UniversalRenderPipeline.SingleCameraRequest{destination=rt};
        RenderPipeline.SubmitRenderRequest(lens,req);
        RenderTexture.active=rt;
        var rgb=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        rgb.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);rgb.Apply();
        Debug.Log($"PLAN {file} brow={lips.skinnedMeshRenderer.sharedMaterials[browSlot].name} {rgb.GetPixel(960,800)} t={voice.time} phoneme={analyzer.result.phoneme} values={string.Join(",",weights.Take(5))}");
        var result=!save?rgb.GetPixels32():null;
        if(save)File.WriteAllBytes(Path.Combine(folder,file+".png"),rgb.EncodeToPNG());
        if(capturing)DestroyImmediate(rgb);else Destroy(rgb);RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);return result;
    }
    void OnDestroy(){if(hairMask)Destroy(hairMask);if(fringe)Destroy(fringe);if(activeBrow)Destroy(activeBrow);if(naturalBrow)Destroy(naturalBrow);}
    void OnGUI()
    {
        if(capturing)return;
        GUI.Box(new Rect(18,18,435,69),$"DARU    /    {(selected<0?"Neutral":Names[selected])}    /    {(talking?analyzer.result.phoneme:"Pause")}\n← →   Expression     Space   Voice     Drag   Orbit     Home   Reset\nG   Glints {glintMotion}     F   Fringe {fringeTransmission}     H   Glasses {spectacles}");
    }
}


}

