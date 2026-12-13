using M2;

using UnityEngine;
using UnityEngine.UI;

namespace M1
{
    // All coordinates are in the 1920 x 1080 reference frame.
    public sealed partial class Prompt : MonoBehaviour
    {
        public Font font;
        Canvas canvas;
        Sequence story;
        RectTransform card,aim,page;
        Text title,toast;
        float expires;
        readonly string[] labels={"调查电话微波炉","调查绿屏电脑","检查茶几上的香蕉"};
        public readonly Color ink=new(.078f,.09f,.106f,.978f),gold=new(1,.667f,.31f),
            mint=new(1,.538f,.16f),white=new(.96f,.945f,.882f),muted=new(.73f,.72f,.68f),
            rule=new(.34f,.35f,.36f,.91f);
        Text keyCap;
        RectTransform Rect(Transform p,string label,float x,float y,float w,float h)
        {
            var r=new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
            r.gameObject.layer=p.gameObject.layer;
            r.SetParent(p,false);r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);
            return r;
        }
        public RectTransform Box(Transform p,float x,float y,float w,float h,Color c)
        {
            var r=Rect(p,"Panel",x,y,w,h);
            var im=r.gameObject.AddComponent<Image>(); im.color=c; im.raycastTarget=false;
            return r;
        }
        public Text Write(Transform p,string s,float x,float y,float w,float h,int size,Color c,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var t=Rect(p,"Type",x,y,w,h).gameObject.AddComponent<Text>();
            t.font=font;t.fontSize=size;t.alignment=align;t.color=c;t.text=s;t.supportRichText=false;
            t.verticalOverflow=VerticalWrapMode.Overflow;t.lineSpacing=1.05f;t.raycastTarget=false;
            return t;
        }
        public void Clear(Transform p)
        {
            foreach(Transform child in p){child.gameObject.SetActive(false);Destroy(child.gameObject);}
        }
        public void Init(Sequence seq)
        {
            story=seq;Stationery();
            font=Resources.Load<Font>("M2/LabSignal");
            canvas=new GameObject("信号 / HUD",typeof(RectTransform)).AddComponent<Canvas>();
            canvas.transform.SetParent(transform,false);
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            var lens=seq.lab.lens;
            canvas.worldCamera=lens; canvas.planeDistance=.05f;
            var scale=canvas.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1920,1080);
            scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var root=canvas.transform;
            page=Rect(root,"Layout",0,0,1920,1080);
            aim=Box(root,0,0,12,12,ink);
            aim.localRotation=Quaternion.Euler(0,0,45);
            Box(aim,0,0,7,7,mint);
            card=Art(root,round,0,-141,418,74,ink);
            Box(card,-172,0,49,48,gold);
            keyCap=Write(card,"E",-172,1,46,46,28,ink,TextAnchor.MiddleCenter);
            title=Write(card,"",35,1,320,58,25,white);
            Box(card,0,-37,418,3,gold);
            toast=Write(Box(root,0,383,570,62,ink),"",0,0,550,58,26,mint,TextAnchor.MiddleCenter);
            toast.transform.parent.gameObject.SetActive(false);
        }
        public void Toast(string text)
        {
            toast.text=text;toast.transform.parent.gameObject.SetActive(true);expires=Time.unscaledTime+1.5f;
        }
        public void Display(bool visible,LabPlay.Target target)
        {
            page.gameObject.SetActive(story.Busy || story.lab.Shot==LabPlay.Explore);
            if(Time.unscaledTime>expires)toast.transform.parent.gameObject.SetActive(false);
            aim.gameObject.SetActive(visible);
            card.gameObject.SetActive(visible && target!=null);
            if(target!=null){
                int i=System.Array.IndexOf(story.lab.targets,target);
                bool done=story.Checked(i);
                keyCap.text=done?"已":"E";
                keyCap.transform.parent.GetChild(0).GetComponent<Image>().color=done?muted:gold;
                title.color=done?muted:white;
                title.text=story.state.route!=""?new[]{"查看探测仪","查看邮件","查看凝胶样品"}[i]:done?"已查   /   "+labels[i].Substring(2):labels[i];
            }
        }
        public void Dissolve(){
            var veil=Box(canvas.transform,0,0,6000,4000,ink);
            veil.GetComponent<Image>().CrossFadeAlpha(0,.29f,true);
            Destroy(veil.gameObject,.32f);
        }
        void Stamp()
        {
            Nixie(page,-759,459,33,story.Number);
        }
        // A balanced two-line subtitle keeps the punctuation with its clause.
        public static string Subtitle(string text)
        {
            if(text.Length<=43)return text;
            int cut=0,best=int.MaxValue;
            const string stop="，。？！、：；）》」”……—,.!?%";
            for(int i=1;i<text.Length;i++)
            {
                if(i>43 || text.Length-i>43 || stop.Contains(text[i]) || "《「（“".Contains(text[i-1]))continue;
                if(text[i]<128 && char.IsLetterOrDigit(text[i]) && text[i-1]<128 && char.IsLetterOrDigit(text[i-1]))continue;
                int cost=System.Math.Abs(i*2-text.Length)+(stop.Contains(text[i-1])?0:12);
                if(cost<best){best=cost;cut=i;}
            }
            return cut==0?text:text.Insert(cut,"\n");
        }
        public void Draw()
        {
            Clear(page);
            var s=story;
            buttons.Clear();
            if(s.MenuOpen){MenuPage();return;}
            if(s.shifting)return;
            if(s.prop.sample>0){
                var caption=Plate(page,0,-432,980,90,ink,rule);
                Write(caption,s.prop.sample==1?"样品档案    01    凝胶单根":"样品档案    02    凝胶果簇",-207,0,490,62,29,gold);
                Write(caption,s.prop.sample==1?"E   下一件       Esc   返回":"E   /   Esc   返回",243,0,409,62,24,white,TextAnchor.MiddleRight);
                return;
            }
            if(s.prop.inspect){Write(Box(page,0,-439,390,64,ink),"G   /   Esc     收起探测仪",0,0,350,55,24,mint,TextAnchor.MiddleCenter);return;}
            if(s.history)
            {
                Box(page,0,0,4200,2400,new Color(.048f,.05f,.052f,.86f));
                var pane=Plate(page,0,0,1560,910,ink,rule);Tape(pane,708,429,-27);
                Write(pane,"通信记录   /   对话回看",-332,382,790,74,39,white);
                Write(pane,$"已记录   {s.state.log.Count:D2}   条",492,380,460,58,24,mint,TextAnchor.MiddleRight);
                Box(pane,0,322,1450,2,mint);
                int end=s.state.log.Count-s.offset;
                if(end==0)Write(pane,"暂无对话",0,0,800,80,30,muted,TextAnchor.MiddleCenter);
                for(int i=Mathf.Max(0,end-6),j=0;i<end;i++,j++)
                {
                    var b=s.script[s.state.log[i]];
                    int y=267-j*108;
                    Write(pane,$"{i+1:D2}",-688,y,70,62,23,muted);
                    Write(pane,s.names[b.who],-516,y,202,62,29,b.who==0?gold:mint);
                    Write(pane,b.text,160,y,1120,94,29,white);
                    Box(pane,0,y-53,1450,1,rule);
                }
                Write(pane,"滚轮  /  上下键     翻阅                      B  /  Esc     返回",0,-386,1446,68,24,muted,TextAnchor.MiddleRight);
                return;
            }
            Stamp();
            if(s.Phone!=Page.Closed)
            {
                var paper=Art(page,stock,537,27,563,454,new Color(.89f,.85f,.74f),-7);
                Write(paper,s.AtCall?"D-MAIL   /   TEST   08":"FUTURE GADGET LAB",0,133,440,64,32,ink);
                Box(paper,0,89,440,2,ink);
                Write(paper,s.AtCall?"42 INCH CRT    +    168 s\n\nLOTO 6   /   24 B":"LAB MEM   001\n\n冈部伦太郎",0,-13,430,210,29,ink);
                Tape(paper,32,207,4);
                var guide=Plate(page,-618,-369,540,184,ink,rule);
                Box(guide,-267,0,5,184,mint);
                Write(guide,"移动终端    /    "+(s.Phone switch{Page.Talking=>"通话中",Page.Ring=>"来电",Page.Draft=>"延时发送",_=>"短信"}),0,49,462,64,30,white);
                Write(guide,!s.AtCall?"1    收起手机":s.Phone==Page.Talking?"1    挂断":"1  /  2    或点击手机选项",0,-5,462,42,24,mint);
                Write(guide,"P    收起手机          F5 / F9    存读档",0,-51,462,42,21,muted);
                return;
            }
            if(s.Line==null)
            {
                var goal=Plate(page,573,448,650,112,ink,rule);
                Box(goal,322,0,5,103,gold);
                Write(goal,s.Objective,-49,17,493,54,28,white);
                Write(goal,$"{s.Found} / 3",224,15,115,48,25,gold,TextAnchor.MiddleRight);
                Write(goal,s.state.route==""?"回车   直达目标     /     E   互动":"Esc   暂停或重开本章",0,-24,582,42,21,gold);
                var hud=Box(page,0,-458,1530,68,ink);
                Box(hud,-761,0,6,68,gold);
                Write(hud,"WASD   移动       鼠标   环视       E   互动       Esc   暂停       P   手机       G   探测仪       B   回看       F5 / F9   存读档",0,1,1510,60,24,white,TextAnchor.MiddleCenter);
                return;
            }
            var line=s.Line;
            Art(page,stock,-820,556,450,117,new Color(.88f,.85f,.75f),9);
            var panel=Plate(page,0,-371,1624,235,ink,rule);
            Box(panel,-802,-3,3,200,mint);
            var name=Plate(panel,-614,116,302,70,new Color(.192f,.135f,.105f),gold);
            Write(name,s.names[line.who],0,1,290,64,33,gold,TextAnchor.MiddleCenter);
            Tape(panel,756,110,-32);
            string route=s.state.route=="B"?"B   /   守望之夜":s.state.route=="A"?"IV   /   观察者":
                line.time==2?"III   /   D-Mail":line.time==1?"II   /   LabMem 004":"I   /   未来道具 8 号机";
            Write(panel,route,489,87,410,48,21,gold,TextAnchor.MiddleRight);
            Write(panel,Subtitle(line.text),0,9,1508,136,34,white);
            Box(panel,0,-59,1510,1,rule);
            Write(panel,s.state.held?"已暂停    P  /  空格重开选择":s.fast?"正在快进":s.auto?"自动播放中":"空格    继续",-542,-86,424,52,24,mint);
            Write(panel,"A   自动      Ctrl   快进      B   回看      P   手机      F5   保存      F9   读取      Esc   暂停",275,-86,960,54,22,muted,TextAnchor.MiddleRight);
        }
    }
}
