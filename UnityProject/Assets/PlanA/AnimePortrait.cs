using UnityEngine;
using UnityEngine.SceneManagement;
using UniVRM10;

// Installed on the VRM, never on a shared material. Owns only the face slot and hair.
// The renderer-wide hair override also covers the temporary two-pass fringe.
[DisallowMultipleComponent, DefaultExecutionOrder(610)]
public sealed class AnimePortrait : MonoBehaviour
{
    public static Vector4 Fill(bool windowSide)=>new Vector4(0,.085f,windowSide?.91f:.49f,1);
    Vector4 fill;
    Material lace;
    SkinnedMeshRenderer face,hair,cloth,hat;
    int slot;
    MaterialPropertyBlock block;
    Transform head;
    float value,from,to,duration,elapsed;
    float lastScale=-1;
    Light lastSun;

    public float Blush
    {
        get=>value;
        set { duration=0; Write(Mathf.Clamp01(value)); }
    }

    public void FadeTo(float target,float seconds)
    {
        if(seconds<=0){Blush=target;return;}
        from=value;to=Mathf.Clamp01(target);duration=seconds;elapsed=0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded-=BindScene;
        SceneManager.sceneLoaded+=BindScene;
    }

    static void BindScene(Scene s,LoadSceneMode mode)
    {
        foreach(var root in s.GetRootGameObjects())
            foreach(var model in root.GetComponentsInChildren<Vrm10Instance>(true))
                Bind(model);
    }

    public static AnimePortrait Bind(Vrm10Instance model)
    {
        if(model.TryGetComponent<AnimePortrait>(out var existing))return existing;
        SkinnedMeshRenderer skin=null,locks=null,outfit=null,bonnet=null;
        int index=-1;
        foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            if(r.name=="Wardrobe")outfit=r;
            if(r.name=="Sunhat")bonnet=r;
            if(r.name=="Tresses")locks=r;
            if(r.name!="Performance")continue;
            var materials=r.sharedMaterials;
            for(int i=0;i<materials.Length;i++){
                var m=materials[i];
                if(m && m.name.StartsWith("Face") && m.HasProperty("_Main2ndTex") &&
                    m.GetTexture("_Main2ndTex") is Texture mask && mask.name=="CheekFalloff"){
                    skin=r;index=i;break;
                }
            }
        }
        if(!skin || !locks)return null;
        var driver=model.gameObject.AddComponent<AnimePortrait>();
        driver.face=skin;driver.hair=locks;driver.slot=index;
        driver.cloth=outfit;driver.hat=bonnet;
        driver.head=model.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        driver.block=new MaterialPropertyBlock();
        driver.fill=Fill(skin.sharedMaterials[index].GetTexture("_ShadowStrengthMask")!=null);
        driver.Write(0);
        driver.Strokes(1);
        return driver;
    }

    void Write(float weight)
    {
        value=weight;
        face.GetPropertyBlock(block,slot);
        block.SetColor("_Color2nd",new Color(.97f,.28f,.33f,.49f*weight));
        face.SetPropertyBlock(block,slot);
    }

    // Lab grading still drives the base pigment and light limits in each period.
    // Reassert just the cel settings it otherwise replaces on live face copies.
    void Strokes(float scale)
    {
        var sun=RenderSettings.sun;
        if(lastSun==sun && Mathf.Abs(lastScale-scale)<.018f)return;
        lastSun=sun;
        Color key=sun?Color.Lerp(new Color(.82f,.83f,.96f),sun.color,.72f):Color.white;
        lastScale=scale;
        face.GetPropertyBlock(block,slot);
        block.SetFloat("_OutlineWidth",.082f*scale);
        block.SetFloat("_AsUnlit",.055f);
        block.SetVector("_LightDirectionOverride",fill);
        block.SetColor("_ShadowColor",new Color(.964f,.766f,.735f));
        block.SetFloat("_ShadowBorder",.425f);
        key.a=.156f;block.SetColor("_RimColor",key);
        block.SetFloat("_ShadowBlur",.027f);
        block.SetFloat("_ShadowStrength",1);
        face.SetPropertyBlock(block,slot);
        hair.GetPropertyBlock(block);
        block.SetFloat("_OutlineWidth",.108f*scale);
        block.SetFloat("_AsUnlit",.025f);
        block.SetFloat("_ShadowReceive",.1f);
        key.a=.211f;block.SetColor("_RimColor",key);
        hair.SetPropertyBlock(block);
    }

    void GarmentStroke(SkinnedMeshRenderer renderer,float width)
    {
        if(!renderer)return;
        renderer.GetPropertyBlock(block);
        if(Mathf.Abs(block.GetFloat("_OutlineWidth")-width)<.003f)return;
        block.SetFloat("_OutlineWidth",width);
        renderer.SetPropertyBlock(block);
    }

    void Start()
    {
        // Performer has cloned these materials in Awake. Leave source-stage assets alone.
        var actor=GetComponentInParent<M1.Performer>();
        if(!actor)return;
        foreach(var r in actor.skins)
            if(r.name=="Wardrobe")
                foreach(var m in r.sharedMaterials)
                    if(m && m.name.StartsWith("Lace"))lace=m;
    }

    void LateUpdate()
    {
        if(duration>0){
            elapsed+=Time.deltaTime;
            Write(Mathf.SmoothStep(from,to,elapsed/duration));
            if(elapsed>=duration)duration=0;
        }
        // Grade resets this particular trim with legacy skin values even when the
        // same period is selected again. Do not mask the wardrobe selection block.
        if(lace && lace.GetFloat("_ShadowBlur")>.2f){
            lace.SetFloat("_ShadowBlur",.018f);
            lace.SetFloat("_ShadowStrength",1);
            lace.SetFloat("_ShadowBorder",.518f);
            lace.SetColor("_ShadowColor",new Color(.686f,.769f,.89f));
            lace.SetVector("_LightDirectionOverride",new Vector4(.001f,.002f,.001f,0));
        }
        var cam=Camera.main;
        if(!cam || !head)return;
        float span=2*Vector3.Distance(cam.transform.position,head.position)*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f);
        Strokes(Mathf.Clamp(.65f+span*.728f,.78f,2.75f));
        // A 1.4 mm coat silhouette drops below one pixel in a group shot.
        // Match lens coverage while leaving close portrait seams at authored width.
        float width=Mathf.Clamp(span*.161f,.135f,.448f);
        GarmentStroke(cloth,width);
        GarmentStroke(hat,width*.87f);
    }
}