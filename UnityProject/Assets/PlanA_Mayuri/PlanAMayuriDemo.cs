using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UniVRM10;
using U = uLipSync;
namespace MayuriStage {

[DefaultExecutionOrder(500)]
public class PlanAMayuriDemo : MonoBehaviour
{
    public Camera lens;
    public Vrm10Instance model;
    public AudioSource voice;
    public U.uLipSync analyzer;
    public U.uLipSyncBlendShape lips;
    public Material brow;
    public Texture studioSkin;
    bool blush;
    public void SetBlush(bool active){
        AnimePortrait.Bind(model).Blush=active?1f:0f;
        blush=active;
    }
    public Shader fringeShader;
    public bool glintMotion=true, fringeTransmission=true;
    [Range(.15f,.25f)] public float transmission=.20f;
    Material hairMask, fringe;
    MaterialPropertyBlock reflection;
    SkinnedMeshRenderer tresses, sheets;
    Material[] opaqueHair, splitHair;
    bool split;
    Vector2 travel;
    void InitOptics(){
        var renderers=model.GetComponentsInChildren<SkinnedMeshRenderer>();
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
        Debug.Log($"PLAN motion {id} t={elapsed:F4} offset_um=({travel.x*24026:F2},{travel.y*29530:F2}) dim={sheets.GetBlendShapeWeight(0):F2}");
    }
    void DepthPair(string id){
        bool wasSplit=split;
        Color col=fringe.GetColor("_Color");
        SetHair(false,0);Snap(id+"_depth");
        SetHair(wasSplit,1-col.a);
        if(id=="55_back"||id=="31_profile"){
            Snap(id+"_restore");
            if(id=="55_back"){
                var r=lips.skinnedMeshRenderer;
                var mats=r.sharedMaterials;
                foreach(string layer in new[]{"Brow","Lash"}){
                    var ink=mats.First(m=>m.name.IndexOf(layer,StringComparison.OrdinalIgnoreCase)>=0);
                    var block=new MaterialPropertyBlock();
                    int slot=Array.IndexOf(mats,ink);
                    r.GetPropertyBlock(block,slot);
                    var witness=new MaterialPropertyBlock();
                    witness.SetColor("_Color",Color.magenta);witness.SetTexture("_MainTex",Texture2D.whiteTexture);
                    r.SetPropertyBlock(witness,slot);
                    var mag=Snap(id+layer+"Mag",false);
                    witness.SetColor("_Color",Color.green);r.SetPropertyBlock(witness,slot);
                    var green=Snap(id+layer+"Green",false);
                    r.SetPropertyBlock(block,slot);
                    int n=0;
                    for(int i=0;i<mag.Length;i++)
                        if(mag[i].r-green[i].r>2 && green[i].g-mag[i].g>2 && mag[i].b-green[i].b>2)n++;
                    Debug.Log($"PLAN rear {layer} visible={n}");
                }
            }
        }
    }
    Material activeBrow, naturalBrow;
    int browSlot=-1;
    public Transform gaze;
    public static readonly string[] Names = "Aa Ih Uu Ee Oh Blink BlinkLeft BlinkRight Happy Angry Sad Relaxed Surprised Dim Pout".Split(' ');
    readonly ExpressionKey[] keys = { ExpressionKey.Aa, ExpressionKey.Ih, ExpressionKey.Ou, ExpressionKey.Ee, ExpressionKey.Oh,
        ExpressionKey.Blink, ExpressionKey.BlinkLeft, ExpressionKey.BlinkRight, ExpressionKey.Happy, ExpressionKey.Angry, ExpressionKey.Sad, ExpressionKey.Relaxed, ExpressionKey.Surprised, ExpressionKey.CreateCustom("Dim"), ExpressionKey.CreateCustom("Pout") };
    Transform head, chest, armL, armR, eye, hair, hem;
    Quaternion h0,c0,l0,r0,eye0,hair0,hem0;
    float angle, height=1.31f, span=.53f, nextBlink=2, elapsed, eyeDelta,hairDelta,hemDelta;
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
        capturing=Application.isBatchMode && Environment.GetCommandLineArgs().Contains("MayuriStage.PlanAMayuriSetup.Run");
        InitOptics();
        activeBrow=new Material(brow){name="Gaze brow"};
        naturalBrow=new Material(brow){name="Depth brow",renderQueue=2001};
        naturalBrow.SetFloat("_ZTest",4); naturalBrow.SetFloat("_ZWrite",1);
        naturalBrow.SetFloat("_StencilComp",8);
        var mats=lips.skinnedMeshRenderer.sharedMaterials;
        int faceSlot=Array.FindIndex(mats,m=>m.name.StartsWith("Face"));
        for(int i=0;i<mats.Length;i++)if(mats[i]==brow||mats[i].name.StartsWith("Brow")){mats[i]=activeBrow; browSlot=i;}
        lips.skinnedMeshRenderer.sharedMaterials=mats;
        var studioBlock=new MaterialPropertyBlock();
        lips.skinnedMeshRenderer.GetPropertyBlock(studioBlock,faceSlot);
        studioBlock.SetTexture("_MainTex",studioSkin);
        lips.skinnedMeshRenderer.SetPropertyBlock(studioBlock,faceSlot);
        SetBlush(false);
        stageProfile=FindAnyObjectByType<Volume>().profile;
        // The F comparisons submit several independent camera requests within one pose.
        // Keep ambient occlusion active, with a static sampling pattern on this volume instance.
        if(capturing){
            if(!stageProfile.TryGet<ScreenSpaceAmbientOcclusionVolumeOverride>(out var occlusion))
                occlusion=stageProfile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(false);
            occlusion.parameters.OfType<ScreenSpaceAmbientOcclusionNoiseMethodParameter>().Single()
                .Override(ScreenSpaceAmbientOcclusionNoiseMethod.InterleavedGradient);
            Debug.Log($"PLAN paired SSAO sampling={occlusion.method}");
        }
        folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../verification/mayuri_v8"));
        model.UpdateType=Vrm10Instance.UpdateTypes.None;
        model.LookAtTargetType=VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
        model.LookAtTarget=gaze;
        head=Bone(HumanBodyBones.Head); chest=Bone(HumanBodyBones.Chest);
        armL=Bone(HumanBodyBones.LeftUpperArm); armR=Bone(HumanBodyBones.RightUpperArm);
        eye=Bone(HumanBodyBones.LeftEye);
        hair=model.GetComponentsInChildren<Transform>().First(t=>t.name=="leftHair2");
        hem=model.GetComponentsInChildren<Transform>().First(t=>t.name=="rightHem1");
        eye0=eye.localRotation;hair0=hair.localRotation;hem0=hem.localRotation;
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
            if(k.bKey.wasPressedThisFrame)SetBlush(!blush);
            if(k.gKey.wasPressedThisFrame)glintMotion=!glintMotion;
            if(k.fKey.wasPressedThisFrame)fringeTransmission=!fringeTransmission;
            if(k.homeKey.wasPressedThisFrame){angle=0;span=.53f;height=1.31f;}
        }
        var m=Mouse.current;
        if(m!=null)
        {
            if(m.leftButton.isPressed) angle+=m.delta.ReadValue().x*.32f;
            span=Mathf.Clamp(span-m.scroll.ReadValue().y*.00045f,.17f,2);
            height=Mathf.Lerp(1.35f,.76f,Mathf.InverseLerp(.25f,1.9f,span));
        }
    }
#if UNITY_EDITOR
    // Capture only. Compare deformed triangles in a common moving frame.
    void SampleBob()
    {
        if(talking ? (audioFrames%48!=0 || audioFrames>=864)
                   : (frames!=4 || (step>3 && step!=23 && step!=40)))return;
        var hat=model.GetComponentsInChildren<SkinnedMeshRenderer>()
                 .Single(r=>r.sharedMaterial.name=="Hat");
        string dir=Path.Combine(folder,"tmp");
        Directory.CreateDirectory(dir);
        string label=talking?"voice"+audioFrames.ToString("D4"):"pose"+step.ToString("D2");
        using var writer=new BinaryWriter(File.Create(Path.Combine(dir,label+".mesh")));
        writer.Write(elapsed);
        writer.Write(Quaternion.Angle(hair0,hair.localRotation));
        var mesh=new Mesh();
        foreach(var renderer in new[]{tresses,hat}){
            renderer.BakeMesh(mesh);
            var matrix=head.worldToLocalMatrix*renderer.localToWorldMatrix;
            var points=mesh.vertices;
            writer.Write(points.Length);
            foreach(var p in points){
                var q=matrix.MultiplyPoint3x4(p);
                writer.Write(q.x);writer.Write(q.y);writer.Write(q.z);
            }
            var triangles=mesh.triangles;
            writer.Write(triangles.Length);
            foreach(int index in triangles)writer.Write(index);
            mesh.Clear();
        }
        Destroy(mesh);
    }
#endif
    void LateUpdate()
    {
        if(capturing) { Pose(); if(talking)System.Threading.Thread.Sleep(10); }
        float t=elapsed;
        var pivot=new Vector3(0,height,0);
        lens.transform.position=pivot+Quaternion.Euler(0,angle,0)*Vector3.forward*(span*2.9f);
        lens.transform.LookAt(pivot);
        gaze.position=lens.transform.position+Vector3.up*(1.3580f-height);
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
        if(capturing&&!talking&&step>=23){
            chest.localRotation=c0;head.localRotation=h0;
            if(shots[step].name.EndsWith("_full") || step<=25 || shots[step].name.EndsWith("_compare") || shots[step].name.EndsWith("_closed") || step>=shots.Length-9)gaze.position=new Vector3(0,1.3580f,2);
            if(step>=shots.Length-2)gaze.position=new Vector3(step==shots.Length-2?.245f:-.245f,1.3580f,.78f);
        }
        armL.localRotation=l0;armR.localRotation=r0;
        armL.Rotate(Vector3.forward,61.3f*Mathf.Sign(armL.position.x*-1)+.7f*Mathf.Sin(t),Space.World);
        armR.Rotate(Vector3.forward,61.3f*Mathf.Sign(armR.position.x*-1)-.7f*Mathf.Sin(t),Space.World);
        float yaw=Vector3.Angle(lens.transform.position-head.position,head.forward);
        bool depthOnly=(capturing&&step==8)||yaw>=54;
        float gain=transmission*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(46,54,yaw)));
        SetHair(fringeTransmission&&gain>.001f,gain);
        bool moving=!capturing||talking||shots[step].name.Contains("drift");

        lips.ApplyBlendShapes();
        var exp=model.Runtime.Expression;
        if(t>nextBlink+.19f)nextBlink=t+UnityEngine.Random.Range(2.4f,5.4f);
        float blink=Mathf.Clamp01(1-Mathf.Abs(t-nextBlink-.085f)/.085f);
        // Sample the exact apex of an idle blink as a separate positive closure case.
        if(capturing&&!talking&&shots[step].name=="61_idle")blink=1;
        for(int i=0;i<15;i++)
        {
            float aim=selected==i?1:0;
            if(i<5 && talking && selected<0)
            {
                aim=lips.skinnedMeshRenderer.GetBlendShapeWeight(lips.blendShapes[i].index)*.01f;
                peaks[i]=Mathf.Max(aim,peaks[i]);
            }
            if(i==5&&(!capturing||talking||shots[step].name=="61_idle")&&(selected<5||selected==13||selected==14)) aim=blink;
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
        hemDelta=Mathf.Max(hemDelta,Quaternion.Angle(hem0,hem.localRotation));
#if UNITY_EDITOR
        if(capturing)SampleBob();
#endif
        if(capturing)Check();
    }
    readonly (string name,int key,float angle,float span,float height)[] shots={
        ("01_neutral",-1,0,0.49f,1.31f),("02_profile",-1,90,0.5f,1.31f),("03_back",-1,180,0.65f,1.25f),
        ("04_happy",8,0,0.36f,1.339f),("05_angry",9,-11,0.36f,1.339f),("06_surprise",12,0,0.36f,1.339f),
        ("07_blink",5,0,0.36f,1.339f),("08_brows",9,6,0.253f,1.356f),("28_brows_depth_only",9,6,0.253f,1.356f),("09_costume",-1,0,1f,1.08f),
        ("10_body",-1,0,1.72f,0.76f),("11_quarter",-1,32,0.51f,1.31f),("12_pout",14,-16,0.36f,1.339f),
        ("13_wink",6,0,0.36f,1.339f),("14_sad",10,0,0.36f,1.339f),("15_relaxed",11,0,0.36f,1.339f),
        ("16_dim",13,0,0.36f,1.339f),("17_Aa",0,0,0.36f,1.339f),("18_Ih",1,0,0.36f,1.339f),("19_Uu",2,0,0.36f,1.339f),
        ("20_Ee",3,0,0.36f,1.339f),("21_Oh",4,0,0.36f,1.339f),("22_wink",7,0,0.36f,1.339f),
        ("29_anchor",-1,0,0.261f,1.3456f),("30_quarter",-1,45,0.3074f,1.3456f),
        ("31_profile",-1,90,0.3712f,1.333f),("32_nape",-1,-72,0.388f,1.24f),
        ("33_collar",-1,0,0.32f,1.22f),("34_weave",-1,-26,0.55f,1.02f),
        ("35_pleats",-1,11,0.61f,0.812f),("36_hose",-1,-27,0.68f,0.301f),
        ("37_maryjanes",-1,47,0.3f,0.104f),("38_dress",-1,-158,1.04f,1.055f),
        ("39_closed",5,0,0.261f,1.3456f),("40_closed",5,45,0.3074f,1.3456f),
        ("41_closed",5,90,0.3712f,1.333f),("42_open",0,-40,0.36f,1.339f),
        ("43_profile",0,-90,0.36f,1.339f),("44_body",-1,-38,1.72f,0.76f),
        ("47_front_compare",-1,0,0.355f,1.374f),("48_quarter_compare",-1,45,0.355f,1.374f),
        ("49_side_compare",-1,90,0.355f,1.374f),
        ("59_side_full",-1,90,1.72f,.76f),("60_back_full",-1,180,1.72f,.76f),
        ("62_control",-1,0,0.36f,1.339f),("61_idle",-1,0,0.261f,1.3456f),
        ("50_dim",13,0,0.261f,1.3456f),("51_drift",-1,0,0.261f,1.3456f),("52_drift",-1,0,0.261f,1.3456f),
        ("53_fringe",-1,15,0.261f,1.3456f),("54_fringe",-1,35,0.261f,1.3456f),
        ("55_back",-1,180,0.34f,1.35f),("56_rest",-1,0,0.261f,1.3456f),
        ("45_gaze_L",-1,0,0.261f,1.3456f),("46_gaze_R",-1,0,0.261f,1.3456f)
    };
    void Pose()
    {
        talking=step>=shots.Length;
        if(!talking){var p=shots[step];angle=p.angle;height=p.height;span=p.span;selected=p.key;}
        else{angle=0;height=1.339f;span=.36f;selected=-1;}
    }
    Material lastBrow;
    bool live;
    float peakBlink,peakGaze;
    readonly bool[] phonemeFrames=new bool[5];
    void Check()
    {
        frames++;
        if(frames<8)return;
        // Let the hair settle after the last animated face shot.
        if(step==23 && frames<110)return;
        if(!talking&&shots[step].name=="51_drift")driftStart=elapsed;
        if(!talking&&shots[step].name=="52_drift"&&elapsed-driftStart<.79f)return;
        if(!talking)
        {
            string id=shots[step].name;
            if(id=="31_profile"||id=="55_back")Snap(id+"_warmup",false);
            Snap(id);
            if((step>=23&&step<=25)||id.EndsWith("_fringe")||id=="55_back"){
                Debug.Log($"PLAN fringe {id} split={split} alpha={fringe.GetColor("_Color").a:F4} head={head.forward}");
                DepthPair(id);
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
            if(selected==5||selected==8||step==23||id=="50_dim"||id=="61_idle"||id=="55_back"){
                Occlusion(id,0);Occlusion(id,1);Occlusion(id,2);
            }
            if(id=="50_dim"){
                ApplyOptics(0);Snap("57_dim_no_glints");
                int key=sheets.sharedMesh.GetBlendShapeIndex("Dim");
                sheets.SetBlendShapeWeight(key,0);
                Snap("64_no_dim_no_glints");
                sheets.SetBlendShapeWeight(key,100);
                ApplyOptics(1);
            }
            if(step==23){
                ApplyOptics(0);Snap("58_glints_off");ApplyOptics(1);
                SetBlush(true);
                var portrait=AnimePortrait.Bind(model);
                if(portrait.Blush!=1f)throw new System.InvalidOperationException("Blush did not engage");
                Snap("63_blush");SetBlush(false);
                if(portrait.Blush!=0f)throw new System.InvalidOperationException("Blush did not reset");
                Debug.Log("PLAN v8 Blush 1 -> 0");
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
                Debug.Log($"PLAN END audioFrames={audioFrames} peaks={string.Join(",",peaks)} live={live} autoBlink={peakBlink} gazeDuringVoice={peakGaze} eye={eyeDelta} hair={hairDelta} hem={hemDelta}");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(live?0:4);
#endif
                enabled=false;
            }
        }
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
        var revGreen=Snap(id+"_reverseG",false);
        probe.SetColor(property,Color.magenta);
        var revMagenta=Snap(id+"_reverseM",false);
        renderer.sharedMaterial=normal;
        Destroy(probe);
        int chroma=0,reverse=0,count=0,peak=0,x0=1920,y0=1600,x1=0,y1=0;
        for(int i=0;i<original.Length;i++){
            int d=Math.Max(Math.Abs(original[i].r-test[i].r),Math.Max(Math.Abs(original[i].b-test[i].b),Math.Abs(original[i].g-test[i].g)));
            if(d>2){count++;x0=Math.Min(x0,i%1920);x1=Math.Max(x1,i%1920);y0=Math.Min(y0,1599-i/1920);y1=Math.Max(y1,1599-i/1920);}
            peak=Math.Max(d,peak);
            if(revMagenta[i].r-revGreen[i].r>2 && revGreen[i].g-revMagenta[i].g>2 && revMagenta[i].b-revGreen[i].b>2)reverse++;
            if(original[i].r-test[i].r>2 && test[i].g-original[i].g>2 && original[i].b-test[i].b>2)chroma++;
        }
        Debug.Log($"PLAN occlusion {id} layer={layer} visible={chroma} reverse={reverse} changed={count} max={peak} bounds={x0},{y0}-{x1},{y1}");
    }
    RenderTexture sampleBuffer;
    Color32[] Snap(string file,bool save=true)
    {
        // Four independent spatial samples per pixel. Each request starts from
        // a cleared depth/stencil buffer and rerenders the entire camera.
        if(!sampleBuffer){
            sampleBuffer=RenderTexture.GetTemporary(3840,3200,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,1);
            sampleBuffer.filterMode=FilterMode.Bilinear;
        }
        var rt=RenderTexture.GetTemporary(1920,1600,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,1);
        var prev=RenderTexture.active;
        RenderTexture.active=sampleBuffer;
        GL.Clear(true,true,Color.clear);
        RenderTexture.active=prev;
        var req=new UniversalRenderPipeline.SingleCameraRequest{destination=sampleBuffer};
        RenderPipeline.SubmitRenderRequest(lens,req);
        Graphics.Blit(sampleBuffer,rt);
        RenderTexture.active=rt;
        var rgb=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        rgb.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);rgb.Apply();
        Debug.Log($"PLAN {file} brow={lips.skinnedMeshRenderer.sharedMaterials[browSlot].name} {rgb.GetPixel(960,800)} t={voice.time} phoneme={analyzer.result.phoneme} values={string.Join(",",weights.Take(5))}");
        var result=!save?rgb.GetPixels32():null;
        if(save)File.WriteAllBytes(Path.Combine(folder,file+".png"),rgb.EncodeToPNG());
        Destroy(rgb);RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);return result;
    }
    void OnDestroy(){
        if(sampleBuffer)RenderTexture.ReleaseTemporary(sampleBuffer);
        if(hairMask)Destroy(hairMask);if(fringe)Destroy(fringe);if(activeBrow)Destroy(activeBrow);if(naturalBrow)Destroy(naturalBrow);
    }
    void OnGUI()
    {
        if(capturing)return;
        GUI.Box(new Rect(18,18,435,69),$"MAYURI    /    {(selected<0?"Neutral":Names[selected])}    /    {(talking?analyzer.result.phoneme:"Pause")}\n← →   Expression     Space   Voice     Drag   Orbit     Home   Reset\nG   Glints {glintMotion}     F   Fringe {fringeTransmission}     B   Blush {blush}");
    }
}

}
