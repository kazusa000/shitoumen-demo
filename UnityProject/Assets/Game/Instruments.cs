using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using V=UnityEngine.Vector3;

namespace M2
{
    [DefaultExecutionOrder(900)]
    public sealed partial class Instruments : MonoBehaviour
    {
        Sequence s;
        M1.Prompt ui;
        Transform phone,hinge,meter,lcd;
        Camera lens,display;
        RenderTexture screen;
        Material black,ivory;
        readonly List<Object> owned=new();
        public float raised;
        public string digits;
        public bool inspect;
        public int passes;
        public RenderTexture LCD=>screen;
        Warp pass,focus;
        class Warp : ScriptableRenderPass
        {
            public Instruments owner;
            public Material mat;
            public Warp()
            {
                renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture=true;
            }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
            {
                var ctx=frame.Get<UniversalResourceData>();
                if(ctx.isActiveTargetBackBuffer)return;
                var src=ctx.activeColorTexture;
                var desc=graph.GetTextureDesc(src);
                desc.name=mat.name; desc.clearBuffer=false;
                var dest=graph.CreateTexture(desc);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(src,dest,mat,0),mat.name);
                ctx.cameraColor=dest;
                if(this==owner.pass)owner.passes++;
            }
        }
        void Schedule(ScriptableRenderContext ctx,Camera cam)
        {
            if(cam!=lens)return;
            if(s.Line!=null && s.lab.Shot>=2 && s.lab.Shot<=4 && !s.MenuOpen && !s.history)
            {
                focus.mat.SetFloat("_Focus",s.lab.Focus);
                cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(focus);
            }
            if(!s.shifting || s.warpTime>2.52f)return;
            pass.mat.SetFloat("_Clock",s.warpTime);
            cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }
        Material Finish(Color color,int mode=0)
        {
            var m=new Material(Resources.Load<Shader>("M2/Shell"));
            m.color=color;m.SetFloat("_Mode",mode); owned.Add(m);return m;
        }
        Transform Group(Transform parent,string label,V pos)
        {
            var t=new GameObject(label).transform;t.SetParent(parent,false);t.localPosition=pos;return t;
        }
        Transform Part(Transform parent,PrimitiveType type,V pos,V size,Material paint)
        {
            var o=GameObject.CreatePrimitive(type);
            var col=o.GetComponent<Collider>();col.enabled=false;Destroy(col);
            o.transform.SetParent(parent,false);o.transform.localPosition=pos;o.transform.localScale=size;
            Coat(o.GetComponent<Renderer>(),paint);return o.transform;
        }
        void Coat(Renderer r,Material m)
        {
            r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        }
        public void Init(Sequence seq)
        {
            s=seq;ui=s.lab.hud;lens=s.lab.lens;
            pass=new Warp{owner=this,mat=new Material(Resources.Load<Shader>("M2/Steiner"))};
            owned.Add(pass.mat);
            // Resolve the background before the HUD and phone glass are drawn.
            focus=new Warp {owner=this,mat=new Material(Resources.Load<Shader>("Canon/Focus")),
                renderPassEvent=RenderPassEvent.BeforeRenderingTransparents};
            focus.ConfigureInput(ScriptableRenderPassInput.Depth);
            owned.Add(focus.mat);
            RenderPipelineManager.beginCameraRendering+=Schedule;
            black=Finish(new Color(.068f,.094f,.137f));
            ivory=Finish(new Color(.84f,.87f,.82f));
            Palette();
            Handset();Detector();
        }
        void Handset()
        {
            phone=Group(lens.transform,"D-Mail",V.zero);
            var device=Hero("H04_FlipPhone_Hero_v03",phone,V.zero);
            hinge=Node(device,"Flip_Hinge");flat=hinge.localRotation;
            lcdFace=Node(device,"Flip_Hinge_LCD");
            // Only the LCD camera sees layer 30. The display is a real emissive quad.
            screen=new RenderTexture(800,1600,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            screen.Create();
            display=Group(transform,"LCD capture",new V(0,-1850,0)).gameObject.AddComponent<Camera>();
            display.orthographic=true;display.orthographicSize=800;display.cullingMask=1<<30;
            display.nearClipPlane=.1f;display.farClipPlane=8;display.clearFlags=CameraClearFlags.SolidColor;
            display.backgroundColor=ui.ink;display.depth=-50;display.targetTexture=screen;
            lens.cullingMask&=~(1<<30);
            lcd=new GameObject("LCD",typeof(RectTransform)).transform;
            lcd.SetParent(display.transform,false);lcd.localPosition=V.forward*2;lcd.gameObject.layer=30;
            var cv=lcd.gameObject.AddComponent<Canvas>();cv.renderMode=RenderMode.WorldSpace;cv.worldCamera=display;
            ((RectTransform)lcd).sizeDelta=new Vector2(800,1600);
            var panel=Finish(Color.white,1);panel.mainTexture=screen;
            lcdFace.GetComponent<Renderer>().sharedMaterial=panel;
            phone.gameObject.SetActive(false);
        }
        public void Screen()
        {
            display.enabled=s.DisplayPhone;
            if(!display.enabled)return;
            ui.Clear(lcd);
            var (header,sub,body,one,two)=s.Line?.id switch{
                "43"=>("D-Mail","岡部倫太郎（1週間前）","LOTO6\n"+string.Join(" ",new[]{"02","12","19","34","35","37"},0,typed)+"\n\n24 / 36 B   ·   草稿","",""),
                "46" when s.AtCall=>("D-Mail   /   24 of 36 B","岡部倫太郎（1週間前）","LOTO6\n02 12 19 34 35 37\n\nTIMER   168 s    /   CRT ON","送信する   ·   发送","送信を中止する   ·   暂缓"),
                "47"=>("送信済み","岡部倫太郎（1週間前）","LOTO6\n02 12 19 34 35 37\n\n168 s   /   SENT","",""),
                "19"=>("遠隔操作","PHONE WAVE     /     08","120#\n\nREMOTE START","",""),
                "29" or "30"=>("受信箱","桶子    /    5 days ago","测试邮件的收件时间\n居然是五天前！\n是 Bug 吗？","",""),
                "58" or "59"=>("受信箱","桶子    /    LOTO6","买错了一个号码！\n三等奖，太可惜了。","",""),
                _=>("送信履歴","OUTBOX    /    00",s.state.route=="A"?"无发送记录。":"暂无邮件。",s.Phone==Page.Closed?"":"收起手机","")
            };
            ui.Box(lcd,0,0,800,1600,new Color(.078f,.087f,.096f));
            ui.Box(lcd,0,710,800,180,ui.rule);
            ui.Write(lcd,header,-99,710,555,132,header.Length>12?46:68,ui.white).horizontalOverflow=UnityEngine.HorizontalWrapMode.Overflow;
            ui.Write(lcd,(int)s.lab.lab.activeTime==2?"23:42":"17:26",268,710,180,114,49,ui.gold,TextAnchor.MiddleRight);
            ui.Write(lcd,sub,0,516,711,120,54,ui.gold);
            ui.Box(lcd,0,422,710,4,ui.rule);
            ui.Write(lcd,body,0,39,710,686,65,ui.white,TextAnchor.UpperLeft);
            for(int i=0;i<2;i++){
                if(one=="" || i==1 && two=="")break;
                int y=-443-218*i;
                ui.Box(lcd,0,y,744,189,i==0?ui.mint:ui.rule);
                ui.Write(lcd,(i==0?"1   "+one:"2   "+two),0,y,710,174,i==0?60:52,i==0?ui.ink:ui.white,TextAnchor.MiddleCenter);
            }
        }
        void LateUpdate()
        {
            Experiment();
            if(s.Line?.id!="43")typed=0;
            else if(typed<6 && s.Progress>=typeAt[typed]){
                typed++;s.score.Fx("phone_key");Screen();
            }
            if(display.enabled!=s.DisplayPhone)Screen();
            float px=Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f)*2/1080;
            raised=Mathf.MoveTowards(raised,s.DisplayPhone?1:0,Time.deltaTime*2.15f);
            phone.gameObject.SetActive(raised>0);
            if(raised>0)
            {
                float a=Mathf.SmoothStep(0,1,raised);
                bool peek=s.Phone==Page.Closed;
                float unit=.24f*px*(peek?.69f:1);
                phone.localScale=new V(6200,4670,4670)*unit;
                phone.localPosition=new V((peek?920:0)*unit,((peek?-272:-450)-935*(1-a))*unit,.24f);
                phone.localRotation=Quaternion.Euler(0,0,12*(1-a));
                hinge.localRotation=flat*Quaternion.Euler(-159*(1-a),0,0);
            }
            float t=s.warpTime;
            if(s.shifting && t<3.36f)SetDigits(((int)(t*15))%2==0?"0.571024":"0.571015");
            else SetDigits(s.Number);
            bool mounted=inspect || s.DisplayMeter || s.shifting && t>1.82f;
            backing.gameObject.SetActive(mounted);
            if(mounted)
            {
                float a=inspect||s.DisplayMeter?1:Mathf.SmoothStep(0,1,(t-1.82f)*1.5f);
                if(meter.parent!=lens.transform)meter.SetParent(lens.transform,false);
                meter.localPosition=new V(0,(1-a)*-.37f-.41f*px*235,.41f);
                meter.localScale=V.one*(.41f*px*(2470+550*a));
                meter.localRotation=Quaternion.Euler(-7,181,0);
            }
            else
            {
                if(meter.parent!=transform)meter.SetParent(transform,false);
                meter.position=new V(.51f,1.315f,2.053f);
                meter.localScale=V.one;
                meter.rotation=Quaternion.Euler(0,180,0);
            }
        }
        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering-=Schedule;
            if(display)display.targetTexture=null;
            if(screen){screen.Release();Destroy(screen);}
            foreach(var o in owned)if(o)Destroy(o);
        }
    }
}
