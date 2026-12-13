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

namespace OkabeStage
{
public static class PlanAOkabeSetup
{
    const string dir="Assets/PlanA_Okabe/";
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
        bool outline=n=="Hair"||n=="Coat"||n=="Leather"||n=="Belt"||n=="Shirt";
        m.shader=Shader.Find(outline?"Hidden/lilToonOutline":"lilToon");
        if(n=="Optics"){
            var optical=Shader.Find("PlanA_Okabe/Optics");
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
    [MenuItem("Tools/Plan A/Okabe/Rebuild stage")]
    public static void Run()
    {
        VerifyPocEnvironment.Run();
        ShaderUtil.allowAsyncCompilation=false;

        var outlineShader=Shader.Find("Hidden/lilToonOutline");
        if(!outlineShader||!outlineShader.isSupported||ShaderUtil.ShaderHasError(outlineShader))throw new Exception("Outline shader invalid");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(dir+"Okabe.vrm");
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
        // The serialized Lab prefab overrides materials by submesh index.
        if(!perf || !perf.sharedMaterials.Select(m=>m.name).SequenceEqual(new[]{"Face","Brow","Ink","Lash"}))
            throw new Exception("Okabe Performance submesh order no longer matches Lab");
        foreach(var n in new[]{"Brow","Ink","Lash","Eye","Optics"}){
            var tex=map[n].GetTexture("_MainTex");
            if(!tex)throw new Exception("Missing Okabe R2 atlas "+n);
            Debug.Log($"PLAN R2 atlas {n} {tex.name} {tex.width}x{tex.height}");
        }
        if(!map["Face"].GetTexture("_Main2ndTex")||!map["Hair"].GetTexture("_MatCapTex"))
            throw new Exception("Missing cheek falloff or crown band");
        // A single shared hair draw must keep the Lab stencil contract.
        var locks=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r=>r.name=="Tresses");
        var hairMaterial=map["Hair"];
        var atlas=hairMaterial.GetTexture("_MainTex");
        if(!atlas || atlas.width!=512 || atlas.height!=512 || locks.sharedMesh.subMeshCount!=1 ||
           hairMaterial.GetFloat("_UseOutline")<.5f || hairMaterial.GetFloat("_UseRim")<.5f ||
           hairMaterial.GetFloat("_UseMatCap")<.5f || hairMaterial.GetFloat("_StencilRef")!=2 ||
           locks.bones.Count(b=>b && b.name.Contains("Hair"))<4)
            throw new Exception("Invalid Okabe R3 hair atlas, material or spring rig");
        Debug.Log($"PLAN R3 hair atlas={atlas.name} triangles={locks.sharedMesh.triangles.Length/3} outline={hairMaterial.GetFloat("_OutlineWidth")} rim={hairMaterial.GetFloat("_UseRim")} crown={hairMaterial.GetFloat("_MatCapBlend")}");
        var demo=new GameObject("Plan A | Okabe").AddComponent<PlanAOkabeDemo>();
        demo.transmission=.20f;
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
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.64f,.64f,.66f);
        demo.voice=demo.gameObject.AddComponent<AudioSource>();demo.voice.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/PlanA/Voice.wav");demo.voice.playOnAwake=false;
        demo.analyzer=demo.gameObject.AddComponent<U.uLipSync>();
        demo.analyzer.profile=AssetDatabase.LoadAssetAtPath<U.Profile>("Packages/com.hecomi.ulipsync/Assets/Profiles/uLipSync-Profile-Sample-Female.asset");
        demo.lips=demo.gameObject.AddComponent<U.uLipSyncBlendShape>();
        demo.lips.updateMethod=U.UpdateMethod.External;demo.lips.skinnedMeshRenderer=perf;
        demo.lips.smoothness=.04f;demo.lips.minVolume=-2.7f;demo.lips.maxVolume=-1.42f;
        for(int i=0;i<5;i++){
            var bs=demo.lips.AddBlendShape("AIUEO"[i].ToString(),PlanAOkabeDemo.Names[i]);
            if(bs.index<0)throw new Exception("Missing "+PlanAOkabeDemo.Names[i]);
        }
        UnityEditor.Events.UnityEventTools.AddPersistentListener(demo.analyzer.onLipSyncUpdate,demo.lips.OnLipSyncUpdate);
        foreach(var path in AssetDatabase.FindAssets("",new[]{dir.TrimEnd('/')})) AssetDatabase.SaveAssetIfDirty(new GUID(path));
        EditorSceneManager.SaveScene(scene,dir+"Okabe.unity");
        if(Application.isBatchMode){
            EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();
        }
    }
}


}
