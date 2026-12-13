using System;
using System.IO;
using UnityEngine;
using UnityEditor;

// Shared final pass for the three source stages and their existing Lab material GUIDs.
public static class AnimeMaterials
{
    static Texture2D Mask(string path)
    {
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);
        if(!imp) throw new FileNotFoundException(path);
        if(imp.textureCompression!=TextureImporterCompression.Uncompressed || imp.wrapMode!=TextureWrapMode.Clamp){
            imp.textureCompression=TextureImporterCompression.Uncompressed;
            imp.wrapMode=TextureWrapMode.Clamp;
            imp.mipmapEnabled=true;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    [MenuItem("Tools/Plan A/Apply cast lighting")]
    public static void Bake()
    {
        ShaderUtil.allowAsyncCompilation=false;
        foreach(string dir in new[]{"Assets/PlanA/","Assets/PlanA_Mayuri/","Assets/PlanA_Okabe/"})
            foreach(var path in Directory.GetFiles(dir,"*.mat"))
                Finish(AssetDatabase.LoadAssetAtPath<Material>(path),dir);
        AssetDatabase.SaveAssets();
        Debug.Log("R2 materials saved");
    }

    public static Material Finish(Material m,string dir)
    {
        string n=m.name;
        if(n is "Brow" or "Ink" or "Lash" or "Eye" or "Optics")return m;
        bool skin=n=="Face", hair=n=="Hair", ok=dir.Contains("Okabe"), may=dir.Contains("Mayuri");
        bool pale=(ok && n=="Coat") || n is "Lace" or "Shirt";
        bool blue=n is "Dress" or "Hat", tan=!ok && n=="Coat";
        int queue=m.renderQueue;
        m.shader=Shader.Find("Hidden/lilToonOutline");
        m.renderQueue=queue;
        if(!m.shader || !m.shader.isSupported || ShaderUtil.ShaderHasError(m.shader))
            throw new InvalidOperationException("Missing lilToon outline shader");
        void F(string name,float value)=>m.SetFloat("_"+name,value);
        void C(string name,Color value)=>m.SetColor("_"+name,value);
        F("UseOutline",1);
        F("OutlineWidth",skin?.082f:hair?.108f:n=="Lace"?.064f:.143f);
        F("OutlineFixWidth",.55f);
        F("OutlineEnableLighting",0);
        F("OutlineZTest",4);
        F("OutlineZBias",skin?.0006f:.00025f);
        m.SetTexture("_OutlineWidthMask",null);
        C("OutlineColor",skin?new Color(.285f,.148f,.145f):
            hair?(may?new Color(.053f,.046f,.084f):new Color(.076f,.036f,.039f)):
            blue?new Color(.066f,.077f,.166f):pale?new Color(.158f,.155f,.209f):
            tan?new Color(.171f,.085f,.06f):new Color(.084f,.063f,.094f));
        F("UseReflection",0); F("UseBumpMap",0);
        F("AsUnlit",skin?.055f:.025f);
        F("LightMinLimit",skin?.55f:hair?.38f:.41f);
        F("LightMaxLimit",skin?.88f:hair?.85f:pale?.79f:.9f);
        F("UseShadow",1); F("ShadowStrength",1);
        F("ShadowReceive",skin?0:hair?.1f:.21f);
        F("ShadowBorder",skin?.425f:hair?.474f:tan?.416f:blue?.473f:.518f);
        F("ShadowBlur",skin?.027f:.018f); F("ShadowBorderRange",0);
        F("Shadow2ndBorder",0); F("Shadow2ndBlur",.018f);
        C("Shadow2ndColor",Color.clear); C("Shadow3rdColor",Color.clear);
        C("ShadowColor",skin?new Color(.964f,.766f,.735f):
            hair?new Color(.628f,.589f,.697f):pale?new Color(.686f,.769f,.89f):
            tan?new Color(.797f,.656f,.561f):blue?new Color(.525f,.622f,.822f):
            new Color(.675f,.655f,.765f));
        if(skin)m.SetTexture("_ShadowStrengthMask",may?AssetDatabase.LoadAssetAtPath<Texture2D>(dir+"FacePenumbra.png"):null);
        m.SetVector("_LightDirectionOverride",skin?AnimePortrait.Fill(may):new Vector4(.001f,.002f,.001f,0));
        F("UseRim",1); F("RimDirStrength",1); F("RimDirRange",-.19f);
        F("RimBorder",skin?.385f:hair?.291f:.315f); F("RimBlur",.032f);
        F("RimFresnelPower",1.39f); F("RimShadowMask",0); F("RimBlendMode",1);
        F("RimEnableLighting",.68f); F("RimMainStrength",.2f);
        C("RimColor",new Color(1,.883f,.756f,skin?.156f:hair?.211f:pale?.114f:.162f));
        F("RimIndirRange",-.12f); F("RimIndirBorder",.451f); F("RimIndirBlur",.25f);
        C("RimIndirColor",new Color(.46f,.58f,.854f,hair?.111f:.067f));
        F("UseBacklight",1); F("BacklightDirectivity",2.5f);
        F("BacklightBorder",.57f); F("BacklightBlur",.29f);
        F("BacklightMainStrength",.47f); F("BacklightReceiveShadow",0);
        C("BacklightColor",new Color(.927f,.851f,.79f,hair?.067f:.081f));
        if(skin){
            F("UseMain2ndTex",1);
            m.SetTexture("_Main2ndTex",Mask(dir+"CheekFalloff.png"));
            F("Main2ndEnableLighting",1);F("Main2ndTexBlendMode",0);
            C("Color2nd",new Color(.97f,.28f,.33f,0));
        }
        if(hair){
            F("UseMatCap",1);
            m.SetTexture("_MatCapTex",Mask("Assets/PlanA/CrownBand.png"));
            F("MatCapBlendMode",1);F("MatCapEnableLighting",1);F("MatCapShadowMask",.28f);
            F("MatCapPerspective",0);F("MatCapBlend",may?.19f:ok?.28f:.217f);
            C("MatCapColor",may?new Color(.536f,.59f,.8f):
                ok?new Color(.63f,.574f,.636f):new Color(.8f,.365f,.275f));
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}