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
namespace MayuriStage {

public static class PlanAMayuriSetup
{
    const string dir="Assets/PlanA_Mayuri/";
    // Keep the silhouette ink, but don't extrude the inverted hull of the
    // mobile mouth patch through the cheeks at full Joy / LipGrin.
    [MenuItem("Tools/Plan A/Mayuri lip outline")]
    public static void ApplyLipOutline()
    {
        const int size=128;
        const string path=dir+"LipOutline.asset";
        var face=AssetDatabase.LoadAssetAtPath<Material>(dir+"Face.mat");
        if(!face || !face.HasProperty("_OutlineWidthMask"))
            throw new InvalidOperationException("Mayuri face outline material missing");
        var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(!mask){
            mask=new Texture2D(size,size,TextureFormat.R8,true,true){name="LipOutline",wrapMode=TextureWrapMode.Clamp};
            AssetDatabase.CreateAsset(mask,path);
        }
        var data=new byte[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            float u=((x+.5f)/size-.5f)/.151f,v=((y+.5f)/size-.41f)/.073f;
            data[x+y*size]=(byte)Mathf.RoundToInt(255*Mathf.SmoothStep(0,1,(u*u+v*v-.55f)*1.6f));
        }
        mask.SetPixelData(data,0);
        mask.Apply();
        face.SetTexture("_OutlineWidthMask",mask);
        EditorUtility.SetDirty(mask);
        EditorUtility.SetDirty(face);
        AssetDatabase.SaveAssetIfDirty(mask);
        AssetDatabase.SaveAssetIfDirty(face);
    }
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
        // Keep authored R1 palette and stencil slots across reimport. Refresh the v8 hair, eye and brow maps from the imported VRM.
        if(n is "Dress" or "Tie" or "Hat" or "Hose" or "Lace" or "Leather" or "Face"){
            Texture baseMap=source.HasProperty("_BaseMap")?source.GetTexture("_BaseMap"):source.mainTexture;
            if(n=="Face"){
                // v5 bakes the nasal accent into the skin. Lab needs the matching atlas.
                var skin=AssetDatabase.LoadAssetAtPath<Texture2D>(dir+"FaceWash.png");
                if(!skin || !baseMap || skin.width!=baseMap.width || skin.height!=baseMap.height)
                    throw new Exception("Mayuri v8 skin atlas mismatch");
                m.SetTexture("_MainTex",skin);
                m.SetTexture("_ShadowStrengthMask",AssetDatabase.LoadAssetAtPath<Texture2D>(dir+"FacePenumbra.png"));
                m.SetColor("_Color",new Color(1.141f,1.145f,1.15f));
                m.SetColor("_ShadowColor",new Color(.754f,.714f,.701f));
                m.SetColor("_Shadow2ndColor",new Color(.63f,.56f,.54f,.5f));
                m.SetFloat("_LightMaxLimit",.718f);
                m.SetFloat("_AsUnlit",.18f);
                m.SetFloat("_ShadowStrength",.62f);
                m.SetFloat("_ShadowReceive",0);
            }else{
                bool lace=n=="Lace";
                m.shader=Shader.Find(lace?"lilToon":"Hidden/lilToonOutline");
                m.SetTexture("_BumpMap",source.GetTexture("_BumpMap"));
                m.SetFloat("_BumpScale",source.GetFloat("_BumpScale"));
                m.SetTexture("_SmoothnessTex",Finish(source,n));
                if(lace){
                    m.SetTexture("_MainTex",Texture2D.whiteTexture);
                    m.SetColor("_Color",new Color(.989f,.988f,1));
                }else if(n=="Leather")m.SetTexture("_MainTex",baseMap);
                else{
                    var wash=AssetDatabase.LoadAssetAtPath<Texture2D>(dir+n+"Wash.png");
                    var fold=AssetDatabase.LoadAssetAtPath<Texture2D>(dir+n+"Fold.png");
                    if(!wash||!fold)throw new Exception("Missing R1 atlas "+n);
                    m.SetTexture("_MainTex",wash);
                    if(n=="Dress"||n=="Hat"){
                        m.SetColor("_ShadowColor",new Color(.658f,.752f,.811f));
                        m.SetColor("_Shadow2ndColor",new Color(.55f,.644f,.70f,.86f));
                        m.SetColor("_OutlineColor",new Color(.294f,.36f,.42f));
                    }
                    m.SetTexture("_ShadowBorderMask",fold);
                    m.SetTexture("_OutlineWidthMask",fold);
                }
            }
            Debug.Log($"PLAN R1 {n} texture={m.GetTexture("_MainTex")} shadow={m.GetFloat("_ShadowStrength")} shader={m.shader.name}");
            EditorUtility.SetDirty(m);
            return m;
        }
        bool outline=n=="Hair";
        m.shader=Shader.Find(outline?"Hidden/lilToonOutline":"lilToon");
        if(n=="Optics"){
            var optical=Shader.Find("PlanA_Mayuri/Optics");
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
            m.SetColor("_OutlineColor",n=="Dress"?new Color(.30f,.39f,.49f):new Color(.073f,.082f,.078f));
            m.SetFloat("_OutlineWidth",.037f);
            m.SetFloat("_OutlineFixWidth",0);
            m.SetFloat("_OutlineEnableLighting",0);
            m.SetFloat("_OutlineZTest",4);
        }
        var tex=source.HasProperty("_BaseMap")?source.GetTexture("_BaseMap"):source.mainTexture;
        var col=source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source.color;
        if(n is "Brow" or "Eye" or "Lash" or "Hair"){
            if(!tex || (n=="Hair" && (tex.width!=2048 || tex.height!=2048)) || (n=="Brow" && (tex.width!=1024 || tex.height!=128)))
                throw new Exception($"Mayuri v8 missing or mismatched {n} atlas");
            Debug.Log($"PLAN v8 atlas {n} {tex.width}x{tex.height}");
        }
        Debug.Log($"PLAN mat {n} tex={tex} color={col}");
        bool hair=n=="Hair";
        m.SetTexture("_MainTex",tex);
        m.SetColor("_Color",n=="Ink"?new Color(.947f,.947f,.947f):col);
        m.SetFloat("_Cull",0);
        m.SetFloat("_AsUnlit",hair?.18f:1);
        m.SetFloat("_LightMinLimit",.7f);
        m.SetFloat("_LightMaxLimit",1);
        m.SetFloat("_UseShadow",hair?1:0);
        m.SetFloat("_ShadowReceive",0);
        m.SetFloat("_UseReflection",0);
        m.SetFloat("_UseBumpMap",0);
        m.SetFloat("_UseRim",hair?1:0);
        if(hair){
            m.SetFloat("_ShadowBorder",.53f);
            m.SetFloat("_ShadowBlur",.19f);
            m.SetFloat("_ShadowStrength",.78f);
            m.SetColor("_ShadowColor",new Color(.487f,.525f,.556f));
            m.SetColor("_RimColor",new Color(.27f,.28f,.26f,.12f));
            m.SetFloat("_RimBorder",.57f);
            m.SetFloat("_RimBlur",.4f);
        }
        m.renderQueue=hair?2010:2000;
        // Bit 2 is tagged only by visible eyes, lashes and brows, after skin has written depth.
        if(n=="Eye"||n=="Lash"||n=="Brow"){
            m.renderQueue=n=="Eye"?2003:n=="Lash"?2004:2005;
            m.SetFloat("_StencilRef",4);m.SetFloat("_StencilWriteMask",4);
            m.SetFloat("_StencilComp",8);m.SetFloat("_StencilPass",2);
            m.SetFloat("_ZTest",4);m.SetFloat("_ZWrite",1);
        }
        if(hair){
            m.SetFloat("_StencilRef",2);m.SetFloat("_StencilWriteMask",3);m.SetFloat("_StencilReadMask",3);
            m.SetFloat("_StencilPass",2);m.SetFloat("_StencilComp",8);
        }
        EditorUtility.SetDirty(m);
        return m;
    }
    [MenuItem("Tools/Plan A/Mayuri stage")]
    public static void Run()
    {
        VerifyPocEnvironment.Run();

        var outlineShader=Shader.Find("Hidden/lilToonOutline");
        if(!outlineShader||!outlineShader.isSupported||ShaderUtil.ShaderHasError(outlineShader))throw new Exception("Outline shader invalid");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(dir+"Mayuri.vrm");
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
            r.sharedMaterials=r.sharedMaterials.Select(m=>map.ContainsKey(m.name)?map[m.name]:(map[m.name]=AnimeMaterials.Finish(Toon(m),dir))).ToArray();
            Debug.Log($"PLAN {r.name} tangents={r.sharedMesh.tangents.Length}");
            r.updateWhenOffscreen=true;r.receiveShadows=true;r.shadowCastingMode=ShadowCastingMode.TwoSided;r.enabled=true;
            if(r.sharedMaterial.name=="Optics")r.shadowCastingMode=ShadowCastingMode.Off;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        ApplyLipOutline();
        var demo=new GameObject("Plan A").AddComponent<PlanAMayuriDemo>();
        demo.fringeShader=Shader.Find("Hidden/lilToonOnePassTransparent");
        if(!demo.fringeShader||!demo.fringeShader.isSupported||ShaderUtil.ShaderHasError(demo.fringeShader))throw new Exception("lilToon transparency unavailable");
        // The studio key uses the original face atlas. The Lab key uses its window-compensated wash.
        var original=AssetDatabase.LoadAllAssetsAtPath(dir+"Mayuri.vrm").OfType<Material>().First(m=>m.name=="Face");
        demo.studioSkin=original.HasProperty("_BaseMap")?original.GetTexture("_BaseMap"):original.mainTexture;
        if(!demo.studioSkin)throw new Exception("Missing original face atlas");
        demo.model=model;demo.brow=map["Brow"];demo.gaze=new GameObject("Gaze").transform;
        var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";
        camera.gameObject.AddComponent<AudioListener>();
        camera.transform.position=new Vector3(0,1.31f,1.537f);camera.transform.rotation=Quaternion.Euler(0,180,0);
        camera.fieldOfView=19.565f;camera.nearClipPlane=.04f;camera.farClipPlane=18;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.79f,.84f,.87f);
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        var volume=new GameObject("Soft light").AddComponent<Volume>();volume.isGlobal=true;
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(dir+"Light.asset");
        if(!profile){
            profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,dir+"Light.asset");
            var bloom=profile.Add<Bloom>();bloom.threshold.Override(.95f);bloom.intensity.Override(.045f);AssetDatabase.AddObjectToAsset(bloom,profile);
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
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.66f,.62f,.62f);
        demo.voice=demo.gameObject.AddComponent<AudioSource>();demo.voice.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/PlanA/Voice.wav");demo.voice.playOnAwake=false;
        demo.analyzer=demo.gameObject.AddComponent<U.uLipSync>();
        demo.analyzer.profile=AssetDatabase.LoadAssetAtPath<U.Profile>("Packages/com.hecomi.ulipsync/Assets/Profiles/uLipSync-Profile-Sample-Female.asset");
        demo.lips=demo.gameObject.AddComponent<U.uLipSyncBlendShape>();
        demo.lips.updateMethod=U.UpdateMethod.External;demo.lips.skinnedMeshRenderer=perf;
        demo.lips.smoothness=.04f;demo.lips.minVolume=-2.7f;demo.lips.maxVolume=-1.42f;
        for(int i=0;i<5;i++){
            var bs=demo.lips.AddBlendShape("AIUEO"[i].ToString(),PlanAMayuriDemo.Names[i]);
            if(bs.index<0)throw new Exception("Missing "+PlanAMayuriDemo.Names[i]);
        }
        UnityEditor.Events.UnityEventTools.AddPersistentListener(demo.analyzer.onLipSyncUpdate,demo.lips.OnLipSyncUpdate);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene,dir+"Mayuri.unity");
        if(Application.isBatchMode){
            EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();
        }
    }
}

}

