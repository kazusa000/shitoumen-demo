using UnityEngine;
using UnityEngine.UI;

namespace M1 {
 public sealed partial class Prompt {
    Sprite round,stock,tube,fade,grain;
    Sprite Surface(int w,int h,System.Func<int,int,Color> paint,int inset=0){
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,true);
        tex.wrapMode=TextureWrapMode.Clamp;
        var pixels=new Color32[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)pixels[x+y*w]=paint(x,y);
        tex.SetPixels32(pixels);tex.Apply(true,true);
        return Sprite.Create(tex,new Rect(0,0,w,h),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,Vector4.one*inset);
    }
    void Stationery(){
        var rng=new System.Random(24015);
        float Noise()=>(float)rng.NextDouble();
        round=Surface(48,48,(x,y)=>{
            float a=Mathf.Max(0,Mathf.Abs(x-23.5f)-9),b=Mathf.Max(0,Mathf.Abs(y-23.5f)-9);
            return new Color(1,1,1,Mathf.Clamp01(14.8f-Mathf.Sqrt(a*a+b*b)));
        },16);
        stock=Surface(480,256,(x,y)=>{
            float v=.89f+.11f*Noise()-((x%21==0 || y%21==0)?.135f:0);
            float edge=Mathf.PerlinNoise(x*.036f,7)*18+Noise()*5+Mathf.PerlinNoise(x*.01f,12)*13;
            return new Color(v,v,v,y<edge || y>251-Noise()*6?0:1);
        });
        grain=Surface(384,192,(x,y)=>new Color(1,1,1,Noise()*.06f));
        fade=Surface(512,4,(x,y)=>new Color(1,1,1,1-Mathf.SmoothStep(0,1,(x-118)/394f)));
        tube=Surface(96,196,(x,y)=>{
            float u=(x-47.5f)/46,v=(y-98)/92f;
            float d=Mathf.Sqrt(u*u+Mathf.Pow(2.4f*Mathf.Max(0,Mathf.Abs(v)-.57f),2));
            if(d>1)return Mathf.Abs(u)<.065f?new Color(.68f,.57f,.44f):Color.clear;
            float light=.18f+.13f*Noise()+.38f*Mathf.Pow(d,9)+.55f*Mathf.Exp(-350*(u+.73f)*(u+.73f));
            float glow=Mathf.Max(0,.95f-d)*(.98f-v*v);
            if(y<29 || y>166)light*=y%7==0?1.1f:.54f;
            if((x+y)%9==0 || (x-y)%9==0)light+=.066f;
            return new Color(light+glow*.7f,light*.82f+glow*.19f,light*.69f,.95f);
        });
    }
    RectTransform Art(Transform p,Sprite asset,float x,float y,float w,float h,Color tint,float rotation=0){
        var o=Box(p,x,y,w,h,tint);
        var im=o.GetComponent<Image>();im.sprite=asset;
        if(asset==round)im.type=Image.Type.Sliced;
        o.localRotation=Quaternion.Euler(0,0,rotation);
        return o;
    }
    RectTransform Plate(Transform p,float x,float y,float w,float h,Color color,Color line){
        Art(p,round,x+3,y-7,w+3,h+4,new Color(0,0,0,.37f));
        Art(p,round,x,y,w,h,line);
        var face=Art(p,round,x,y,w-4,h-4,color);
        Art(face,grain,0,0,w-14,h-14,new Color(1,.93f,.81f,.58f));
        return face;
    }
    void Tape(Transform p,float x,float y,float tilt){
        Art(p,stock,x,y,166,55,new Color(.87f,.80f,.64f,.77f),tilt);
    }
    void Nixie(Transform p,float x,float y,float pitch,string number){
        float width=(number.Length+1)*pitch;
        var baseplate=Plate(p,x,y,width+pitch*.71f,pitch*2.15f,ink,rule);
        for(int i=0;i<=number.Length;i++){
            float pos=(i-number.Length*.5f)*pitch;
            Art(baseplate,tube,pos,0,pitch*.90f,pitch*1.83f,Color.white);
            string glyph=i==number.Length?"%":number[i].ToString();
            int size=(int)(pitch*(i==number.Length?.91f:1.28f));
            var label=Write(baseplate,glyph,pos,pitch*.06f,pitch*1.6f,pitch*1.82f,size,new Color(1,.77f,.41f),TextAnchor.MiddleCenter);
            var aura=label.gameObject.AddComponent<Outline>();aura.effectColor=new Color(1,.29f,.015f,.58f);
            aura.effectDistance=new Vector2(pitch*.038f,pitch*.038f);
        }
    }
    void OnDestroy(){
        foreach(var a in new[]{round,stock,tube,fade,grain})if(a){Destroy(a.texture);Destroy(a);}
    }
 }
}