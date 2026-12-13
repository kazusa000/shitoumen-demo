using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UniVRM10;
using U = uLipSync;

namespace DaruStage
{
public static class PlanADaruSetup
{
    const string dir="Assets/PlanA_Daru/";
    // UniGLTF's URP metallic map stores 1 - glTF roughness (G) in A.
    // lilToon samples R in linear space. Keep the whole field, including wrinkles.
    static Texture2D Finish(Material source,string n)
    {
        var packed=source.GetTexture("_MetallicGlossMap");
        if(!packed)throw new Exception("Missing metallic-smoothness "+n);
        var prev=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(packed.width,packed.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        Graphics.Blit(packed,rt);
        RenderTexture.active=rt;
        var read=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false,true);
        read.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        read.Apply();RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
        var data=read.GetPixels32().Select(pixel=>pixel.a).ToArray();
        UnityEngine.Object.DestroyImmediate(read);
        var path=dir+n+"Finish.asset";
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(!tex){
            tex=new Texture2D(packed.width,packed.height,TextureFormat.R8,true,true);
            AssetDatabase.CreateAsset(tex,path);
        }
        if(tex.width!=packed.width||tex.height!=packed.height)tex.Reinitialize(packed.width,packed.height);
        tex.SetPixelData(data,0);tex.Apply();EditorUtility.SetDirty(tex);
        Debug.Log($"PLAN finish {n} A->R linear {data.Min()}..{data.Max()} mean={data.Average(x=>(double)x)/255:F4}");
        return tex;
    }
    static Material Toon(Material source)
    {
        string n=source.name;
        string path=dir+n+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("lilToon"));AssetDatabase.CreateAsset(m,path);}
        bool outline=new[]{"Hair","Shirt","Twill","Leather","Belt","Metal","Hat"}.Contains(n);
        if(n=="Glass"){
            m.shader=Shader.Find("PlanA_Daru/Eyewear");
            if(!m.shader||!m.shader.isSupported||ShaderUtil.ShaderHasError(m.shader))throw new Exception("Glass shader");
            m.renderQueue=3004;EditorUtility.SetDirty(m);return m;
        }
        m.shader=Shader.Find(outline?"Hidden/lilToonOutline":"lilToon");
        if(n=="Optics"){
            var optical=Shader.Find("PlanA_Daru/Optics");
            if(!optical||!optical.isSupported||ShaderUtil.ShaderHasError(optical))throw new Exception("Optics shader invalid");
            m.shader=optical;
            m.SetTexture("_MainTex",source.HasProperty("_BaseMap")?source.GetTexture("_BaseMap"):source.mainTexture);
            m.renderQueue=2006;
            if(m.GetTexture("_MainTex")==null)throw new Exception("Missing optics atlas");
            EditorUtility.SetDirty(m);
            Debug.Log("PLAN Optics shader supported, atlas="+m.GetTexture("_MainTex"));
            return m;
        }
        if(outline){
            m.SetColor("_OutlineColor",n=="Coat"||n=="Shirt"?new Color(.43f,.43f,.47f):new Color(.15f,.125f,.115f));
            m.SetFloat("_OutlineWidth",n=="Shirt"?.04f:.051f);
            m.SetFloat("_OutlineFixWidth",0);
            m.SetFloat("_OutlineEnableLighting",0);
            m.SetFloat("_OutlineZTest",4);
        }
        var tex=source.HasProperty("_BaseMap")?source.GetTexture("_BaseMap"):source.mainTexture;
        var col=source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source.color;
        Debug.Log($"PLAN mat {n} tex={tex} color={col}");
        m.SetTexture("_MainTex",tex);m.SetColor("_Color",col);
        bool skin=n=="Face",hair=n=="Hair",metal=n=="Metal",belt=n=="Belt",leather=n=="Leather";
        bool cloth=metal||belt||leather||n=="Coat"||n=="Twill"||n=="Shirt";
        m.SetFloat("_Cull",0);
        m.SetFloat("_AsUnlit",cloth?0:skin?.54f:hair?.18f:1);
        m.SetFloat("_LightMinLimit",cloth?.22f:.7f);m.SetFloat("_LightMaxLimit",n=="Shirt"?.96f:n=="Coat"?.985f:cloth?1.04f:1);
        m.SetFloat("_UseShadow",skin||cloth||hair?1:0);
        m.SetFloat("_ShadowBorder",skin?.47f:n=="Shirt"?.785f:cloth?.69f:.53f);
        m.SetFloat("_ShadowBlur",skin?.94f:n=="Shirt"?.34f:cloth?.42f:.19f);
        m.SetFloat("_ShadowStrength",skin?.4f:cloth?.92f:.78f);
        m.SetFloat("_ShadowReceive",cloth?.68f:0);m.SetFloat("_UseReflection",cloth?1:0);m.SetFloat("_UseBumpMap",0);
        m.SetColor("_ShadowColor",skin?new Color(.97f,.79f,.75f):hair?new Color(.51f,.54f,.60f):n=="Shirt"?new Color(.71f,.72f,.805f):new Color(.64f,.65f,.71f));
        m.SetColor("_Shadow2ndColor",new Color(.68f,.47f,.49f,0));
        m.SetColor("_ShadowBorderColor",cloth?new Color(.91f,.815f,.83f):new Color(1,.74f,.60f));
        m.SetFloat("_ShadowBorderRange",.035f);
        m.SetFloat("_UseRim",hair||belt||leather?1:0);
        m.SetColor("_RimColor",hair?new Color(.74f,.79f,.91f,.14f):new Color(.92f,.72f,.67f,belt?.124f:.074f));
        m.SetFloat("_RimBorder",hair?.57f:.45f);m.SetFloat("_RimBlur",hair?.4f:.68f);
        if(cloth){
            if(!metal){
                var normal=source.GetTexture("_BumpMap");
                if(!normal)throw new Exception("Missing normal "+n);
                m.SetTexture("_BumpMap",normal);m.SetFloat("_BumpScale",source.GetFloat("_BumpScale"));
                m.SetFloat("_UseBumpMap",1);
                m.SetTexture("_SmoothnessTex",Finish(source,n));
            }
            m.SetFloat("_Smoothness",metal?.76f:1);
            m.SetFloat("_Metallic",metal?.82f:0);
            m.SetFloat("_ApplySpecular",1);m.SetFloat("_SpecularToon",0);
            m.SetFloat("_Reflectance",metal?.09f:.04f);
            m.SetFloat("_ApplyReflection",metal||leather?1:0);
            m.SetFloat("_UseAnisotropy",belt||leather?1:0);
            m.SetFloat("_Anisotropy2Reflection",belt||leather?1:0);
            m.SetFloat("_AnisotropyScale",belt?.47f:.28f);
            m.SetColor("_ReflectionColor",new Color(1,.96f,.935f,metal?.95f:belt?.37f:leather?.48f:n=="Belt"?.33f:.2f));
            Debug.Log($"PLAN surface {n} normal={m.GetTexture("_BumpMap")} strength={m.GetFloat("_BumpScale")} smoothness={m.GetFloat("_Smoothness")} reflect={m.GetFloat("_UseReflection")} shadow={m.GetFloat("_ShadowReceive")}");
        }
        if(skin){
            m.SetColor("_ShadowColor",Hex("FFD3C5"));m.SetColor("_Shadow2ndColor",Hex("F49A99",.5f));
            m.SetFloat("_ShadowBorder",.315f);m.SetFloat("_ShadowBlur",.54f);m.SetFloat("_Shadow2ndBorder",.185f);m.SetFloat("_Shadow2ndBlur",.25f);
            m.SetFloat("_ShadowBorderRange",.02f);m.SetFloat("_ShadowStrength",.46f);m.SetFloat("_ShadowReceive",.08f);
            m.SetFloat("_LightMinLimit",.59f);m.SetFloat("_LightMaxLimit",.88f);m.SetFloat("_AsUnlit",.26f);
        }
        if(n=="Frame"||n=="Silver"){
            m.SetFloat("_AsUnlit",.28f);m.SetFloat("_UseShadow",1);m.SetFloat("_ShadowBlur",.12f);
            m.SetFloat("_UseRim",1);m.SetColor("_RimColor",Hex("CCDCE7",n=="Frame"?.32f:.48f));
            m.SetFloat("_RimBorder",.32f);m.SetFloat("_RimBlur",.21f);m.SetFloat("_LightMaxLimit",.88f);
        }
        if(cloth||n=="Hat") Grade(m,n);
        m.renderQueue=hair?2010:n=="Brow"?3001:2000;
        // Bit 2 is tagged only by visible eyes and lashes, after skin has written depth.
        if(n=="Eye"||n=="Lash"){
            m.renderQueue=n=="Eye"?2003:2004;
            m.SetFloat("_StencilRef",4);m.SetFloat("_StencilWriteMask",4);
            m.SetFloat("_StencilComp",8);m.SetFloat("_StencilPass",2);
            m.SetFloat("_ZTest",4);m.SetFloat("_ZWrite",1);
        }
        if(skin||hair||n=="Brow"){
            m.SetFloat("_StencilRef",hair?2:skin?1:0);m.SetFloat("_StencilWriteMask",3);m.SetFloat("_StencilReadMask",3);
            m.SetFloat("_StencilPass",n=="Brow"?0:2);m.SetFloat("_StencilComp",n=="Brow"?6:8);
            if(n=="Brow"){m.SetFloat("_ZTest",8);m.SetFloat("_ZWrite",0);}
        }
        EditorUtility.SetDirty(m);
        return m;
    }
    static Color Hex(string v,float a=1){ColorUtility.TryParseHtmlString("#"+v,out Color c);c.a=a;return c;}
    static void Grade(Material m,string n){
        var (ink,mid,shadow,deep,width)=n switch {
            "Hat"=>("8D5525","FBDD92","E9AA69","B0796A",.031f),
            "Shirt"=>("434932","DDE7BD","92BB9E","737E87",.029f),
            "Twill"=>("2A415E","CBDFF9","8BA4D8","656795",.028f),
            "Belt"=>("462F31","E7B690","B78075","80566B",.024f),
            "Leather"=>("49303A","E9BEA1","B88677","814E63",.027f),
            _=>("535563","D4D5DF","ABB1C7","777D96",.018f)};
        if(n!="Metal"){
            Texture2D Load(string kind)=>AssetDatabase.LoadAssetAtPath<Texture2D>(dir+n+kind+".png");
            var fold=Load("Fold");var wash=Load("Wash");
            if(!fold||!wash)throw new Exception(n+" bake");
            m.SetTexture("_MainTex",wash);m.SetTexture("_OutlineWidthMask",fold);m.SetTexture("_ShadowBorderMask",fold);
            m.SetColor("_Color",Color.white);
        }
        bool hard=n=="Metal"||n=="Leather"||n=="Belt";
        void F(string k,float v)=>m.SetFloat("_"+k,v);
        void C(string k,string v,float a=1)=>m.SetColor("_"+k,Hex(v,a));
        F("AsUnlit",.14f);F("LightMinLimit",.55f);F("LightMaxLimit",n=="Hat"||n=="Metal"?.60f:n=="Shirt"?.65f:n=="Leather"?.575f:.88f);
        F("UseShadow",1);C("ShadowColor",mid);C("Shadow2ndColor",shadow,.86f);C("Shadow3rdColor",deep,.73f);
        F("ShadowBorder",.597f);F("Shadow2ndBorder",.36f);F("Shadow3rdBorder",.18f);
        F("ShadowBlur",.083f);F("Shadow2ndBlur",.095f);F("Shadow3rdBlur",.105f);
        F("ShadowReceive",.19f);F("Shadow2ndReceive",.25f);F("Shadow3rdReceive",.34f);
        F("ShadowStrength",.91f);F("ShadowBorderRange",.012f);C("ShadowBorderColor","DBB4AB");
        F("ShadowNormalStrength",.31f);F("Shadow2ndNormalStrength",.25f);F("Shadow3rdNormalStrength",.21f);
        C("OutlineColor",ink);F("OutlineWidth",width);F("OutlineEnableLighting",.46f);F("OutlineFixWidth",.14f);
        F("UseRim",1);C("RimColor","FFE5C8",.042f);F("RimFresnelPower",3.1f);F("RimBorder",.46f);F("RimBlur",.32f);
        F("RimNormalStrength",.23f);F("RimMainStrength",.58f);F("RimEnableLighting",1);F("RimShadowMask",.68f);
        if(n=="Metal"){
            F("Metallic",.17f);F("AsUnlit",.26f);F("LightMinLimit",.45f);F("LightMaxLimit",.51f);
            F("ShadowStrength",.78f);C("ShadowColor","B7BCC7");C("Shadow2ndColor","828997",.84f);
        }
        F("UseReflection",hard?1:0);F("ApplyReflection",0);F("ApplySpecular",hard?1:0);F("Smoothness",n=="Metal"?.68f:.44f);
        F("Reflectance",.024f);F("SpecularToon",n=="Metal"?1:0);F("SpecularBlur",.19f);F("SpecularBorder",.52f);
        C("ReflectionColor","FFF3DD",n=="Metal"?.055f:.075f);m.SetVector("_LightDirectionOverride",new Vector4(.69f,.84f,.54f,1));
    }
    [MenuItem("Tools/Plan A/Daru/Rebuild stage")]
    public static void Run()
    {
        VerifyPocEnvironment.Run();

        var outlineShader=Shader.Find("Hidden/lilToonOutline");
        if(!outlineShader||!outlineShader.isSupported||ShaderUtil.ShaderHasError(outlineShader))throw new Exception("Outline shader invalid");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(dir+"Daru.vrm");
        var root=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var model=root.GetComponent<Vrm10Instance>();
        var anim=root.GetComponent<Animator>();
        Debug.Log($"PLAN Avatar valid={anim.avatar.isValid} human={anim.avatar.isHuman}");
        var map=new System.Collections.Generic.Dictionary<string,Material>();
        SkinnedMeshRenderer perf=null;
        foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Debug.Log($"PLAN mesh {r.name} {r.sharedMesh.vertexCount} keys={string.Join(",",Enumerable.Range(0,r.sharedMesh.blendShapeCount).Select(i=>r.sharedMesh.GetBlendShapeName(i)))}");
            if(r.sharedMesh.blendShapeCount>5)perf=r;
            r.sharedMaterials=r.sharedMaterials.Select(m=>map.ContainsKey(m.name)?map[m.name]:(map[m.name]=Toon(m))).ToArray();
            Debug.Log($"PLAN {r.name} tangents={r.sharedMesh.tangents.Length}");
            r.updateWhenOffscreen=true;r.receiveShadows=true;r.shadowCastingMode=ShadowCastingMode.TwoSided;r.enabled=true;
            if(r.sharedMaterial.name=="Optics"||r.name.Contains("Spectacles"))r.shadowCastingMode=ShadowCastingMode.Off;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        var demo=new GameObject("Plan A | Daru").AddComponent<PlanADaruDemo>();
        demo.fringeShader=Shader.Find("Hidden/lilToonOnePassTransparent");
        if(!demo.fringeShader||!demo.fringeShader.isSupported||ShaderUtil.ShaderHasError(demo.fringeShader))throw new Exception("lilToon transparency unavailable");
        demo.model=model;demo.brow=map["Brow"];demo.gaze=new GameObject("Gaze").transform;
        var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";
        camera.gameObject.AddComponent<AudioListener>();
        camera.transform.position=new Vector3(0,1.45f,1.537f);camera.transform.rotation=Quaternion.Euler(0,180,0);
        camera.fieldOfView=19.565f;camera.nearClipPlane=.04f;camera.farClipPlane=18;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.79f,.84f,.87f);
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        var volume=new GameObject("Soft light").AddComponent<Volume>();volume.isGlobal=true;
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(dir+"Light.asset");
        if(!profile){
            profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,dir+"Light.asset");
            var bloom=profile.Add<Bloom>();bloom.threshold.Override(.79f);bloom.intensity.Override(.045f);AssetDatabase.AddObjectToAsset(bloom,profile);
            var vignette=profile.Add<Vignette>();vignette.intensity.Override(.19f);vignette.smoothness.Override(.63f);AssetDatabase.AddObjectToAsset(vignette,profile);
            EditorUtility.SetDirty(profile);
        }
        if(!profile.TryGet<DepthOfField>(out var dof)){
            dof=profile.Add<DepthOfField>();AssetDatabase.AddObjectToAsset(dof,profile);
        }
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(1.70f);dof.gaussianEnd.Override(2.40f);dof.gaussianMaxRadius.Override(.58f);
        EditorUtility.SetDirty(profile);EditorUtility.SetDirty(dof);volume.sharedProfile=profile;
        demo.lens=camera;
        var sun=new GameObject("Apricot").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.1f;
        sun.transform.rotation=Quaternion.Euler(30,148,0);RenderSettings.sun=sun;sun.shadows=LightShadows.Soft;sun.shadowStrength=.69f;sun.shadowBias=.08f;sun.shadowNormalBias=.18f;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.64f,.64f,.66f);
        demo.voice=demo.gameObject.AddComponent<AudioSource>();demo.voice.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/PlanA/Voice.wav");demo.voice.playOnAwake=false;
        demo.analyzer=demo.gameObject.AddComponent<U.uLipSync>();
        demo.analyzer.profile=AssetDatabase.LoadAssetAtPath<U.Profile>("Packages/com.hecomi.ulipsync/Assets/Profiles/uLipSync-Profile-Sample-Female.asset");
        demo.lips=demo.gameObject.AddComponent<U.uLipSyncBlendShape>();
        demo.lips.updateMethod=U.UpdateMethod.External;demo.lips.skinnedMeshRenderer=perf;
        demo.lips.smoothness=.04f;demo.lips.minVolume=-2.7f;demo.lips.maxVolume=-1.42f;
        for(int i=0;i<5;i++){
            var bs=demo.lips.AddBlendShape("AIUEO"[i].ToString(),PlanADaruDemo.Names[i]);
            if(bs.index<0)throw new Exception("Missing "+PlanADaruDemo.Names[i]);
        }
        UnityEditor.Events.UnityEventTools.AddPersistentListener(demo.analyzer.onLipSyncUpdate,demo.lips.OnLipSyncUpdate);
        foreach(var path in AssetDatabase.FindAssets("",new[]{dir.TrimEnd('/')})) AssetDatabase.SaveAssetIfDirty(new GUID(path));
        EditorSceneManager.SaveScene(scene,dir+"Daru.unity");
        if(Application.isBatchMode){
            EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();
        }
    }
}


}

