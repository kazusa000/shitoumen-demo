using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using V=UnityEngine.Vector3;

namespace M2 {
 public sealed partial class Instruments {
    [System.Serializable] class FinishList {public Coating[] slots=default;}
    [System.Serializable] class Coating {
        public string name="",tint="ffffff",tiles="",art="",mask="";
        public float roughness=.45f,metallic=0,emission=0,alpha=1;
    }
    const string Dir="Canon/Hero/";
    readonly Dictionary<string,Material> swatches=new();
    void Palette(){
        var defs=JsonUtility.FromJson<FinishList>(Resources.Load<TextAsset>(Dir+"finish").text);
        foreach(var c in defs.slots)Create(c);
        Create(new Coating{name="Peel",art="Peel_Base",roughness=.61f});
        Create(new Coating{name="Crown",art="Crown_Base"});
        Create(new Coating{name="Jelly",art="Jelly_Base",alpha=.34f,roughness=.09f});
        Create(new Coating{name="Pulp",tint="64ed32",art="Jelly_Glow",emission=.8f});
        Create(new Coating{name="Pearls",tint="d5ffdc",roughness=.08f});
        void Create(Coating c){
            var m=new Material(Resources.Load<Shader>("Canon/Patina")){name=c.name};
            swatches.Add(c.name,m);owned.Add(m);
            ColorUtility.TryParseHtmlString("#"+c.tint,out var col);
            col.a=c.alpha;m.color=col;
            if(c.name.StartsWith("Nixie") && c.emission>0)m.color=new Color(1,.217f,.033f);
            m.SetFloat("_Metal",c.metallic);m.SetFloat("_Rough",c.roughness);
            m.SetFloat("_Glow",c.name.StartsWith("Nixie")?15:c.emission);
            bool alpha=c.alpha<1;
            string tex=!string.IsNullOrEmpty(c.tiles)?c.tiles+"_BaseColor":c.art;
            if(!alpha && !string.IsNullOrEmpty(c.mask)){
                tex=c.mask;m.SetFloat("_Cut",.32f);m.SetFloat("_Cull",0);m.renderQueue=2450;
            }
            if(alpha){
                m.SetFloat("_Write",0);m.SetFloat("_Glass",1);m.renderQueue=3000;
            }
            if(c.name=="Screen_Link"){
                tex=null;m.color=new Color(.085f,.195f,.19f);m.SetFloat("_Glow",.36f);
            }
            if(!string.IsNullOrEmpty(tex))m.mainTexture=Resources.Load<Texture2D>(Dir+tex);
            if(!string.IsNullOrEmpty(c.tiles))m.SetTexture("_BumpMap",Resources.Load<Texture2D>(Dir+c.tiles+"_NormalGL"));
            if(c.name is "Peel" or "Crown" or "Jelly"){
                m.SetTexture("_BumpMap",Resources.Load<Texture2D>(Dir+c.name+"_N"));m.SetFloat("_NormalStrength",.52f);
            }
        }
    }
    Transform Hero(string file,Transform parent,V pos,float yaw=180){
        var t=Instantiate(Resources.Load<GameObject>(Dir+file),parent,false).transform;
        t.localPosition=pos;t.localRotation=Quaternion.Euler(0,yaw,0);
        foreach(var r in t.GetComponentsInChildren<Renderer>()){
            r.sharedMaterials=r.sharedMaterials.Select(m=>swatches[m.name]).ToArray();
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return t;
    }
    static Transform Node(Transform root,string label)=>root.GetComponentsInChildren<Transform>().First(t=>t.name==label);
    Transform backing;
    void Detector(){
        meter=Hero("H02_DivergenceMeter_v03",transform,V.zero);
        backing=Part(meter,PrimitiveType.Cube,new V(0,.09f,-.033f),new V(.416f,.113f,.005f),black);
        backing.gameObject.SetActive(false);
        SetDigits(s.Number);
    }
    void SetDigits(string value){
        if(value==digits)return;
        digits=value;
        for(int i=6;i<8;i++){
            foreach(char c in (i==6?"12":"45")){
                var m=swatches[$"Nixie_0{i}_{c}"];
                bool on=value[i]==c;
                m.color=on?new Color(1,.217f,.033f):new Color(.18f,.14f,.12f);
                m.SetFloat("_Glow",on?15:0);
            }
        }
    }
    Transform lcdFace;
    Quaternion flat;
    int typed;
    static readonly float[] typeAt={.366f,.442f,.507f,.561f,.629f,.688f};
    public V OptionPoint(int i)=>phone.TransformPoint(new V(0,.154f+(-443-i*218)*.00005f,-.0052f));
    public int PhoneKey(Vector2 pixel){
        if(raised<.95f)return 0;
        var plane=new Plane(phone.forward,OptionPoint(0));
        var ray=lens.ScreenPointToRay(pixel);
        if(!plane.Raycast(ray,out float distance))return 0;
        var local=phone.InverseTransformPoint(ray.GetPoint(distance));
        if(Mathf.Abs(local.x)>.019f)return 0;
        float y=(local.y-.154f)/.00005f;
        return Mathf.Abs(y+443)<100?1:Mathf.Abs(y+661)<100?2:0;
    }
 }
}