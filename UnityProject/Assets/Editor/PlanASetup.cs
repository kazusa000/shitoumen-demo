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

public static class PlanASetup
{
    const string dir="Assets/PlanA/";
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
        // Keep the R1 Wash/Fold textures, calibrated two-step shadows, outlines
        // and exposure limits. Refresh the lower garment and trim atlases along with the portrait.
        if(m && (n is "Coat" or "Shirt" or "Tie" or "Shorts" or "Leather" or "Metal" or "Hose")){
            if(n is "Coat" or "Shirt" or "Tie"){
                if(!m.GetTexture("_MainTex").name.EndsWith("Wash") ||
                   !m.GetTexture("_ShadowBorderMask").name.EndsWith("Fold"))
                    throw new Exception("Missing R1 atlas for "+n);
            }
            if(n is "Shorts" or "Hose" or "Leather"){
                m.SetTexture("_MainTex",source.GetTexture("_BaseMap"));
                m.SetColor("_Color",Color.white);
                if(n=="Shorts"){
                    m.SetColor("_OutlineColor",new Color(.085f,.069f,.125f));
                    m.SetColor("_ShadowColor",new Color(.81f,.82f,.9f));
                    m.SetColor("_Shadow2ndColor",new Color(.59f,.61f,.72f,.86f));
                }
                if(n=="Hose"){
                    // Continuous UVs from boot to hem. The old fold mask encoded a stocking band.
                    m.SetTexture("_ShadowBorderMask",null);
                    m.SetColor("_ShadowColor",new Color(.81f,.79f,.86f));
                    m.SetColor("_Shadow2ndColor",new Color(.68f,.65f,.73f,.86f));
                    m.SetColor("_RimColor",new Color(.74f,.72f,.84f,.06f));
                    m.SetFloat("_UseRim",1);
                }
                if(n=="Leather"){
                    m.SetColor("_ShadowColor",new Color(.88f,.89f,.94f));
                    m.SetColor("_OutlineColor",new Color(.133f,.095f,.125f));
                    m.SetFloat("_LightMaxLimit",.97f);
                }
                EditorUtility.SetDirty(m);
            }
            if(n=="Metal"){
                m.SetColor("_Color",new Color(200f/255,176f/255,107f/255));
                m.SetFloat("_Metallic",.58f);
                m.SetFloat("_Smoothness",.43f);
                m.SetFloat("_AsUnlit",.38f);
                EditorUtility.SetDirty(m);
            }
            if(n=="Coat"){
                m.SetColor("_Color",new Color(149f/222f,124f/174f,97f/122f));
                m.SetColor("_ShadowColor",new Color(.906f,.81f,.756f));
                m.SetColor("_Shadow2ndColor",new Color(.725f,.604f,.56f,.86f));
                EditorUtility.SetDirty(m);
            }
            Debug.Log($"PLAN R1 {n} tex={m.GetTexture("_MainTex")} limit={m.GetFloat("_LightMaxLimit")}");
            return m;
        }
        if(m && n=="Face"){
            var portrait=source.GetTexture("_BaseMap");
            if(!portrait || portrait.width!=1024 || portrait.height!=1024)throw new Exception("Invalid R9 face atlas");
            m.SetTexture("_MainTex",portrait);
            Debug.Log("PLAN R9 portrait atlas="+portrait);
            // Object-space fill keeps the facial plane together under the Lab window key.
            m.SetVector("_LightDirectionOverride",new Vector4(-.18f,.45f,1.8f,1f));
            m.SetFloat("_ShadowBorder",.295f);
            m.SetFloat("_ShadowBlur",.115f);
            m.SetFloat("_LightMaxLimit",1f);
            m.SetFloat("_AsUnlit",.48f);
            m.SetColor("_ShadowColor",new Color(176f/239f,153f/221f,144f/208f));
            m.SetColor("_Shadow2ndColor",Color.clear);
            m.SetColor("_ShadowBorderColor",Color.white);
            m.SetFloat("_ShadowBorderRange",0);
            m.SetFloat("_ShadowReceive",0);
            m.SetFloat("_ShadowStrength",1f);
            EditorUtility.SetDirty(m);
            return m;
        }
        if(!m){m=new Material(Shader.Find("lilToon"));AssetDatabase.CreateAsset(m,path);}
        bool outline=n=="Hair"||n=="Coat"||n=="Shorts"||n=="Leather"||n=="Tie"||n=="Shirt";
        m.shader=Shader.Find(outline?"Hidden/lilToonOutline":"lilToon");
        if(n=="Optics"){
            var optical=Shader.Find("PlanA/Optics");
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
            m.SetColor("_OutlineColor",n=="Coat"||n=="Shirt"?new Color(.41f,.314f,.32f):new Color(.211f,.097f,.11f));
            m.SetFloat("_OutlineWidth",n=="Shirt"?.04f:.051f);
            m.SetFloat("_OutlineFixWidth",0);
            m.SetFloat("_OutlineEnableLighting",0);
            m.SetFloat("_OutlineZTest",4);
        }
        var tex=source.HasProperty("_BaseMap")?source.GetTexture("_BaseMap"):source.mainTexture;
        var col=source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source.color;
        Debug.Log($"PLAN mat {n} tex={tex} color={col}");
        m.SetTexture("_MainTex",tex);m.SetColor("_Color",col);
        if(n=="Eye" && (tex.width!=4096 || tex.height!=4096)) throw new Exception($"Iris resolution {tex.width} x {tex.height}");
        bool skin=n=="Face",hair=n=="Hair",metal=n=="Metal",hose=n=="Hose",leather=n=="Leather";
        bool cloth=metal||hose||leather||n=="Coat"||n=="Shorts"||n=="Shirt"||n=="Tie";
        m.SetFloat("_Cull",0);
        m.SetFloat("_AsUnlit",cloth?0:skin?.54f:hair?.18f:1);
        m.SetFloat("_LightMinLimit",cloth?.22f:.7f);m.SetFloat("_LightMaxLimit",n=="Shirt"?.93f:cloth?1.04f:1);
        m.SetFloat("_UseShadow",skin||cloth||hair?1:0);
        m.SetFloat("_ShadowBorder",skin?.47f:n=="Shirt"?.785f:cloth?.69f:.53f);
        m.SetFloat("_ShadowBlur",skin?.94f:n=="Shirt"?.34f:cloth?.42f:.19f);
        m.SetFloat("_ShadowStrength",skin?.4f:cloth?.92f:.64f);
        m.SetFloat("_ShadowReceive",cloth?.68f:0);m.SetFloat("_UseReflection",cloth?1:0);m.SetFloat("_UseBumpMap",0);
        m.SetColor("_ShadowColor",skin?new Color(.97f,.79f,.75f):hair?new Color(.66f,.49f,.56f):n=="Shirt"?new Color(.71f,.72f,.805f):new Color(.69f,.62f,.64f));
        m.SetColor("_Shadow2ndColor",new Color(.68f,.47f,.49f,0));
        m.SetColor("_ShadowBorderColor",cloth?new Color(.91f,.815f,.83f):new Color(1,.74f,.60f));
        m.SetFloat("_ShadowBorderRange",.035f);
        m.SetFloat("_UseRim",hair||hose||leather?1:0);
        m.SetColor("_RimColor",hair?new Color(1,.58f,.4f,.18f):new Color(.92f,.72f,.67f,hose?.124f:.074f));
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
            m.SetFloat("_UseAnisotropy",hose||leather?1:0);
            m.SetFloat("_Anisotropy2Reflection",hose||leather?1:0);
            m.SetFloat("_AnisotropyScale",hose?.47f:.28f);
            m.SetColor("_ReflectionColor",new Color(1,.96f,.935f,metal?.95f:hose?.37f:leather?.48f:n=="Tie"?.33f:.2f));
            Debug.Log($"PLAN surface {n} normal={m.GetTexture("_BumpMap")} strength={m.GetFloat("_BumpScale")} smoothness={m.GetFloat("_Smoothness")} reflect={m.GetFloat("_UseReflection")} shadow={m.GetFloat("_ShadowReceive")}");
        }
        if(hair){
            m.SetFloat("_UseRim",0);
            m.SetFloat("_AsUnlit",.40f);
            m.SetVector("_LightDirectionOverride",new Vector4(-.21f,.31f,1.05f,1f));
            m.SetFloat("_ShadowBorder",.41f);
            m.SetColor("_ShadowColor",new Color(45f/86f,19f/34f,13f/24f));
            m.SetFloat("_ShadowBlur",.075f);
            m.SetFloat("_ShadowBorderRange",0);
            m.SetColor("_OutlineColor",new Color(.068f,.032f,.028f));
        }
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
    [MenuItem("Tools/Plan A/Rebuild stage")]
    public static void Run()
    {
        VerifyPocEnvironment.Run();
        if(Application.isBatchMode && Environment.GetEnvironmentVariable("KURISU_BASELINE")=="1"){
            EditorSceneManager.OpenScene(dir+"Kurisu.unity");
            EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();
            return;
        }

        var outlineShader=Shader.Find("Hidden/lilToonOutline");
        if(!outlineShader||!outlineShader.isSupported||ShaderUtil.ShaderHasError(outlineShader))throw new Exception("Outline shader invalid");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(dir+"Kurisu.vrm");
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
        // Keep the crown red even when AnimePortrait sets the rim alpha at runtime.
        // Apply after the shared finish pass, only on the Kurisu material.
        var crown=map["Hair"];
        crown.SetFloat("_MatCapBlend",.085f);
        crown.SetFloat("_RimMainStrength",.78f);
        crown.SetFloat("_RimBorder",.38f);
        crown.SetFloat("_RimBlur",.15f);
        EditorUtility.SetDirty(crown);
        // Validate the refreshed eye stack without altering the shared R2 pass.
        var atlas=map["Optics"].GetTexture("_MainTex");
        if(!atlas || atlas.width!=1536 || atlas.height!=768 ||
            map["Lash"].GetTexture("_MainTex")?.width!=256 ||
            map["Hair"].GetFloat("_UseRim")!=1 || map["Hair"].GetFloat("_UseOutline")!=1 ||
            map["Hair"].GetTexture("_MainTex")?.width!=2048 ||
            !root.GetComponentsInChildren<Transform>().Any(t=>t.name=="ForeHair4") ||
            map["Hair"].GetFloat("_UseMatCap")!=1 || !map["Hair"].GetTexture("_MatCapTex") ||
            !map["Face"].GetTexture("_Main2ndTex") ||
            map["Face"].GetFloat("_UseRim")!=1 || map["Face"].GetFloat("_UseOutline")!=1)
            throw new InvalidOperationException("R11 portrait or optics binding failed");
        Debug.Log($"PLAN R11 optics {atlas.width}x{atlas.height} R2 MatCap, outline, rim, blush checked");
        var demo=new GameObject("Plan A").AddComponent<PlanADemo>();
        demo.fringeShader=Shader.Find("Hidden/lilToonOnePassTransparent");
        if(!demo.fringeShader||!demo.fringeShader.isSupported||ShaderUtil.ShaderHasError(demo.fringeShader))throw new Exception("lilToon transparency unavailable");
        demo.model=model;demo.brow=map["Brow"];demo.gaze=new GameObject("Gaze").transform;
        var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";
        camera.gameObject.AddComponent<AudioListener>();
        camera.transform.position=new Vector3(0,1.55f,1.537f);camera.transform.rotation=Quaternion.Euler(0,180,0);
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
        demo.voice=demo.gameObject.AddComponent<AudioSource>();demo.voice.clip=AssetDatabase.LoadAssetAtPath<AudioClip>(dir+"Voice.wav");demo.voice.playOnAwake=false;
        demo.analyzer=demo.gameObject.AddComponent<U.uLipSync>();
        demo.analyzer.profile=AssetDatabase.LoadAssetAtPath<U.Profile>("Packages/com.hecomi.ulipsync/Assets/Profiles/uLipSync-Profile-Sample-Female.asset");
        demo.lips=demo.gameObject.AddComponent<U.uLipSyncBlendShape>();
        demo.lips.updateMethod=U.UpdateMethod.External;demo.lips.skinnedMeshRenderer=perf;
        demo.lips.smoothness=.04f;demo.lips.minVolume=-2.7f;demo.lips.maxVolume=-1.42f;
        for(int i=0;i<5;i++){
            var bs=demo.lips.AddBlendShape("AIUEO"[i].ToString(),PlanADemo.Names[i]);
            if(bs.index<0)throw new Exception("Missing "+PlanADemo.Names[i]);
        }
        UnityEditor.Events.UnityEventTools.AddPersistentListener(demo.analyzer.onLipSyncUpdate,demo.lips.OnLipSyncUpdate);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene,dir+"Kurisu.unity");
        if(Application.isBatchMode){
            EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();
        }
    }
}
