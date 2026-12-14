using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using V=UnityEngine.Vector3;

namespace M2
{
    public sealed partial class Instruments
    {
        public Transform ovenTarget,drink;
        public bool gel;
        public Text board;
        Transform specimen,cluster;
        public int sample;
        Transform fresh,four,returned,pick,single,receiver,fan,door,tray,taste;
        Quaternion closed,pickRest,still;
        readonly V dish=new(.472f,.8785f,2.152f);
        
        Text remote;
        Light discharge;
        readonly LineRenderer[] arcs=new LineRenderer[8];
        readonly V[] path=new V[21];
        Text Sign(Transform p,V pos,float width,string label,Color ink)
        {
            var r=new GameObject("Inscription",typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(p,false);r.localPosition=pos;r.localScale=V.one*width/960;
            r.sizeDelta=new Vector2(960,600);
            var c=r.gameObject.AddComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;c.worldCamera=lens;
            return ui.Write(r,label,0,0,904,580,59,ink,TextAnchor.MiddleCenter);
        }
        public void Stage()
        {
            receiver=Hero("H04_FlipPhone_Hero_v03",transform,V.zero);
            receiver.localScale=V.one*.89f;
            fan=Group(transform,"Oscillator",new V(1.793f,1.779f,-1.396f));
            var enamel=Finish(new Color(.42f,.51f,.53f));
            for(int i=0;i<3;i++)
            {
                var arm=Group(fan,"Rotor",V.zero);
                arm.localRotation=Quaternion.Euler(i*120,0,0);
                Part(arm,PrimitiveType.Sphere,V.up*.085f,new V(.006f,.143f,.053f),enamel);
            }
            var table=s.Anchor("Table");
            fresh=Hero("01_FreshBunch",table,V.zero,151);
            pick=Node(fresh,"Pick_Fresh");pickRest=pick.localRotation;
            four=Hero("05_FourLeft",table,V.zero,151);
            returned=Hero("06_GelReturn",table,V.zero,151);
            specimen=Hero("03_GelSingle",table,V.zero,151);
            cluster=Hero("04_GelBunch",table,V.zero,151);
            single=Hero("02_FreshSingle",transform,dish);
            taste=Part(transform,PrimitiveType.Sphere,V.zero,new V(.015f,.013f,.017f),swatches["Pulp"]);
            s.lab.targets[2].parts=fresh.GetComponentsInChildren<Renderer>();
            drink=Hero("H05_Cherry_Soda_v03",table,V.zero,120);
            Hero("H05_Field_book_v03",table,new V(.033f,0,-.309f),88);
            Hero("H05_Ballpoint_v03",table,new V(.012f,.026f,-.351f),36);
            Hero("H05_Bone_china_v03",table,new V(.139f,0,.137f),67);
            var old=s.lab.targets[0].parts;
            foreach(var r in old)r.enabled=false;
            foreach(var t in s.lab.lab.GetComponentsInChildren<Transform>())
                if(t.name=="F11_LabMugs")t.gameObject.SetActive(false);
            Hero("H05_Lapis_v03",transform,new V(-.139f,.744f,1.935f));
            Hero("H05_Shoyu_v03",transform,new V(1.121f,.744f,1.952f));
            Hero("H05_SpareTray_v03",transform,new V(1.492f,.744f,2.132f));
            var oven=Hero("H01_PhoneWave_v03",transform,new V(.543f,.744f,2.181f));
            door=Node(oven,"Door_axis_L");closed=door.rotation;
            tray=Node(oven,"Carousel");still=tray.rotation;
            s.lab.targets[0].parts=oven.GetComponentsInChildren<Renderer>();
            var link=Node(oven,"Link_Hinge_LCD").GetComponent<Renderer>();
            link.sharedMaterial=black;
            remote=Sign(transform,new V(.171f,1.080f,1.915f),.039f,"",ui.gold);
            remote.fontSize=147;
            var slate=Group(transform,"Lab notes",new V(-2.141f,1.46f,-.47f));
            slate.rotation=Quaternion.Euler(0,-90,0);
            Part(slate,PrimitiveType.Cube,V.zero,new V(.74f,.439f,.008f),ivory);
            board=Sign(slate,new V(0,0,-.008f),.72f,"",new Color(.024f,.088f,.148f));
            ovenTarget=Group(transform,"Wave / ionization",new V(.47f,.995f,1.843f));
            var tv=s.Anchor("Lifter");
            Part(tv,PrimitiveType.Cube,new V(0,0,1),new V(7,4,.1f),Finish(new Color(.053f,.066f,.078f)));
            Hero("H03_CRT_42inch_v03",tv,new V(0,-.406f,0));
            Part(tv,PrimitiveType.Cube,new V(0,-.612f,0),new V(1.31f,.41f,1),black);
            discharge=Group(transform,"Induction",V.zero).gameObject.AddComponent<Light>();
            discharge.type=LightType.Point;discharge.range=2.7f;discharge.color=new Color(.39f,.66f,1);
            var spark=Finish(Color.white,2);spark.SetColor("_Color",new Color(2,5,12,1));
            for(int i=0;i<arcs.Length;i++)
            {
                var l=arcs[i]=Group(transform,"Arc",V.zero).gameObject.AddComponent<LineRenderer>();
                l.useWorldSpace=true;l.positionCount=path.Length;l.widthMultiplier=i%2==0?.0032f:.0014f;
                Coat(l,spark);l.enabled=false;
            }
            Arrange();
        }
        public void Arrange()
        {
            int n=s.Line==null?0:int.Parse(s.Line.id.Substring(0,2));
            bool shifted=s.state.route=="A";
            gel=(n>=24 || s.state.route=="B") && !shifted;
            board.text=shifted?"":n>=37 || s.state.route=="B"?
                "42 inch CRT    /    Lifter"+(n>=38 || n==0?"\n1 s    =    1 h\n36 Bytes":"")+
                (n>=43 || n==0?"\nLOTO6":"")+(n>=45 || n==0?"    /    168 s":""):
                "未来道具 8 号机\n运作记录\n\nPhoneWave    (仮)";
            remote.text="LINK\n"+(n>=37 || s.state.route!=""?"23:42":"17:26");
            drink.localPosition=shifted?new V(.146f,0,.39f):new V(-.136f,0,.151f);
            sample=0;specimen.gameObject.SetActive(false);cluster.gameObject.SetActive(false);
            fresh.gameObject.SetActive(!gel && (shifted || n<=18));
            four.gameObject.SetActive(!shifted && n>18 && n<24);
            returned.gameObject.SetActive(gel);
            single.gameObject.SetActive(n>=19 && n<=21 && s.state.route=="");
            single.position=dish;
            door.rotation=closed;tray.rotation=still;
            pick.localRotation=pickRest;
        }
        public void Sample(int index){
            if(index==0){Arrange();s.lab.Select(0);return;}
            sample=index;fresh.gameObject.SetActive(false);returned.gameObject.SetActive(false);
            specimen.gameObject.SetActive(index==1);cluster.gameObject.SetActive(index==2);
            s.lab.Select(8);
        }
        void Experiment()
        {
            fan.localRotation=Quaternion.Euler(Time.time*234,0,0);
            var b=s.bodies[0];
            // FK playback freezes the legacy mixer. Use the authored grip frames instead.
            float frame=1+s.TakeAge*30;
            bool holding=b.performer.hand.Active ? s.Line?.id switch {
                "19"=>frame>=26,
                "28"=>frame>=174,
                "29" or "43" or "58" or "64"=>true,
                "55"=>frame<243,
                "57"=>frame>=66,
                "63"=>frame>=235,
                "46"=>frame>=137,
                "54"=>frame>=230,
                "47"=>frame<127,
                "47B"=>frame<84,
                _=>false
            } : (b.Current is "phone_call" or "okabe_read_message") && b.Blend>.04f;
            // During a read-only close-up the hand is still visible beside the LCD.
            bool calling=holding && s.Phone==Page.Closed &&
                (!s.DisplayPhone || b.performer.hand.Active && s.Line?.id!="19");
            receiver.gameObject.SetActive(calling);
            if(calling){
                var a=s.lab.actors[0];
                var wrist=a.Bone(HumanBodyBones.RightHand);
                var palm=a.Bone(HumanBodyBones.RightMiddleProximal).position-wrist.position;
                var side=a.Bone(HumanBodyBones.RightIndexProximal).position-a.Bone(HumanBodyBones.RightLittleProximal).position;
                var inward=V.Cross(palm,side).normalized;
                receiver.rotation=Quaternion.LookRotation(inward,palm);
                // The hinge sits diagonally across the hand. Align the little
                // finger with the outer edge, leaving space for the thumb on the keypad.
                receiver.position=wrist.position+palm*.20f+inward*.032f+
                    receiver.rotation*(new V(.021f,.005f,.0026f)*.89f);
                receiver.rotation*=Quaternion.Euler(3,0,6);
            }
            var id=s.Line?.id;
            float u=s.Progress;
            float Ramp(float a,float z)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,z,u));
            float swing=id switch{"18"=>1-Ramp(.68f,.86f),"22"=>Ramp(.58f,.78f),"23" or "24"=>1,_=>0};
            door.rotation=Quaternion.AngleAxis(101*swing,V.up)*closed;
            if(id=="18"){
                pick.localRotation=Quaternion.AngleAxis(21*Ramp(.11f,.245f),V.forward)*pickRest;
                fresh.gameObject.SetActive(u<.25f);four.gameObject.SetActive(u>=.25f);
                single.gameObject.SetActive(u>=.25f);
                single.position=V.Lerp(new V(.47f,.938f,1.734f),dish,Ramp(.27f,.55f));
            }
            if(id is "19" or "20" or "21"){
                var q=Quaternion.AngleAxis(Time.time*61,V.up);
                tray.rotation=q*still;single.rotation=q;
            }
            taste.gameObject.SetActive(id=="27" && u>.236f && u<.51f);
            if(taste.gameObject.activeSelf){
                var finger=s.lab.actors[1].Bone(HumanBodyBones.RightIndexDistal);
                taste.position=finger.position+(finger.position-finger.parent.position).normalized*.016f;
                taste.position+=s.lab.actors[1].Bone(HumanBodyBones.Head).forward*(.004f*Ramp(.38f,.44f));
                taste.localScale=new V(.015f,.013f,.017f)*(1-Ramp(.44f,.51f));
            }
            bool active=!s.shifting && (id=="20" || id=="21" && u<.37f || id=="48" || id is "19" or "47" && s.Progress>.72f);
            bool tv=s.lab.Shot==7 && id=="48";
            var p=tv?s.Anchor("Lifter").position+new V(-.07f,0,-.31f):ovenTarget.position-V.forward*.06f;
            float clock=Mathf.Floor(Time.time*26);
            discharge.transform.position=p-V.forward*.19f;
            discharge.intensity=active?2.2f+.95f*Mathf.Sin(clock*8.4f):0;
            for(int i=0;i<arcs.Length;i++)
            {
                var l=arcs[i];l.enabled=active;
                if(!active)continue;
                float a=i*.7854f+clock*.12f;
                for(int j=0;j<path.Length;j++)
                {
                    float t=j/20f;
                    float dist=(tv?.58f:.38f)*t;
                    float noise=Mathf.PerlinNoise(clock+i*5,j*2.15f+.4f)-.5f;
                    path[j]=p+new V(Mathf.Cos(a)*dist,Mathf.Sin(a)*dist*.77f+.112f*noise,-.073f*Mathf.Sin(t*3));
                }
                l.SetPositions(path);
            }
        }
    }
}
