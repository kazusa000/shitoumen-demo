using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace M2
{
    [Serializable] public class KeyframeCue {public string name;public float at;}
    [Serializable] public class Gesture {public string id,file,fallback;public string[] cues;}
    [Serializable] public class LibraryData {public Gesture[] slots;}
    public sealed partial class Sequence
    {
        public float Duration {get;private set;}
        public float Progress=>Duration>0?Mathf.Clamp01(age/Duration):0;
        public int slotCount;
        int key;
        bool insert,opening,ensemble,accented;
        public bool TwoShot=>lab.Shot==9 && Line?.id is "20" or "21" or "47" or "48";
        readonly Dictionary<string,string> motions=new();
        readonly V[] origin=new V[3];
        readonly Quaternion[] rotations=new Quaternion[3];
        public Transform Anchor(string id)=>transform.Find("Blocking/"+id);
        public bool DisplayPhone=>Phone!=Page.Closed || Line?.id is "19" or "29" or "43" or "47" or "55" or "58" && Progress>.34f && !(Line.id=="47" && Progress>.55f);
        public bool DisplayMeter=>Line?.id=="61" && Progress>.46f;
        AnimationClip[] Library()
        {
            var library=Resources.LoadAll<AnimationClip>("Canon/Flow").Where(c=>c.humanMotion).ToList();
            library.AddRange(Resources.LoadAll<AnimationClip>("M2/Motion").Where(c=>c.name=="standing_relax"));
            var data=JsonUtility.FromJson<LibraryData>(Resources.Load<TextAsset>("Canon/slots").text);
            slotCount=data.slots.Length;
            foreach(var slot in data.slots)
            {
                string clip=library.Any(c=>c.name==slot.file)?slot.file:slot.fallback;
                foreach(string id in slot.cues)motions.Add(id,library.Any(c=>c.name==clip)?clip:"standing_relax");
            }
            return library.ToArray();
        }
        void InitStage()
        {
            for(int i=0;i<3;i++)
            {
                bodies[i].director=this;bodies[i].role=i;
                origin[i]=bodies[i].transform.position;
                rotations[i]=bodies[i].transform.rotation;
            }
            lab.targets[2].point=Anchor("Table").position+V.up*.07f;
            lab.targets[2].label="Bananas";
            lab.targets[2].range=2.45f;
        }
        bool sofaGesture,prepareTable;
        float sofaStart;
        void Cast(Beat beat)
        {
            key=0;ensemble=accented=sofaGesture=prepareTable=false;
            opening=beat?.id=="01";
            string id=beat?.id;
            int n=id==null?0:int.Parse(id.Substring(0,2));

            for(int i=0;i<3;i++)
            {
                var a=lab.actors[i];
                bool lead=beat!=null && i==beat.who;
                a.partner=beat==null?null:lab.actors[lead?beat.look:beat.who].Eye;
                if(n is 18 or 20 or 22 or 23)a.partner=prop.ovenTarget;
                if(n is 13 or 24)a.partner=Anchor("Table");
                a.CueFace(beat==null?"neutral_alive":lead?beat.face:beat.listeners[i],n%2==0);
                string cue=lead?id:id+":"+i;
                string move=cue!=null && motions.TryGetValue(cue,out var take)?take:"standing_relax";
                if(beat!=null && !lead && move=="standing_relax"){
                    move=(i,n) switch {
                        (1,6 or 10 or 32 or 34 or 41 or 46)=>"kurisu_skeptical",
                        (1,4 or 7 or 17 or 22 or 42)=>"listen_fold_arms",
                        (2,1 or 2 or 8 or 10 or 17 or 36 or 42)=>"listen_nod",
                        (0,4 or 6 or 34 or 36 or 41 or 46)=>"listen_nod",
                        (2,44 or 45 or 48 or 49)=>"mayuri_recoil",
                        (1,19 or 20 or 47 or 49)=>"kurisu_impatient",
                        _=>"standing_relax"
                    };
                }
                // The sofa take also animates the torso into the waist bow. Sit
                // on the base pose and bring in speaking gestures only after settling.
                if(i==2 && n is 13 or 14 or 18 or 41 or 54 or 60)move="standing_relax";
                bool reads=move=="okabe_read_message";
                if(reads)a.partner=a.Bone(HumanBodyBones.RightMiddleProximal);
                float life=move is "phone_call" or "okabe_read_message" && id!="64"?.38f:lead?.90f:.78f;
                bool pair=move.StartsWith("p0",StringComparison.Ordinal);
                a.freeHead=move is "lead_search" or "lead_gasp" || pair;
                if(pair){
                    a.partner=prop.ovenTarget;
                    bodies[i].Cue(id=="47"?"listen_nod":"standing_relax");
                }else if(move=="lead_big_reveal")bodies[i].Cue("lead_hips_laugh",0,5.6f);
                else bodies[i].Cue(move,0,Duration*life);
                string place=(i,n) switch {
                    (2,13 or 14 or 18 or 41 or 54 or 60) or (1,27)=>"Sofa",
                    (2,19)=>"Oven",
                    (1,37 or 38)=>"Whiteboard",
                    (1,13 or 14)=>"Icebox",
                    (2,63 or 64)=>"Window",
                    _=>null
                };
                var body=bodies[i];
                body.rise=i==2 && place=="Sofa" ? (body.seated?body.rise:1) : 0;
                body.seated=place=="Sofa";
                if(i==2)sofaStart=body.rise;
                var mark=place==null?null:Anchor(place);
                a.transform.SetPositionAndRotation(mark?mark.position+V.up*origin[i].y:origin[i],mark?mark.rotation:rotations[i]);
                if(pair){
                    var actorPos=i==1?new V(.97f,origin[i].y,1.235f):new V(.83f,origin[i].y,-.028f);
                    a.transform.SetPositionAndRotation(actorPos,Quaternion.Euler(0,i==1?-96:-53,0));
                }
                if(i==0 && id is "49" or "50")a.CueFace("blackout");
                var cam=lab.shots[i+2];
                cam.Lens.FieldOfView=id switch {
                    "07" or "09" or "28" or "32" or "39" or "50" or "52"=>46,
                    "28" or "29" or "43" or "55" or "58"=>35,
                    "23" or "25" or "49" or "59" or "62"=>18,
                    "01" or "02" or "04" or "07" or "17" or "19" or "26" or "32" or "39" or "42"=>39,
                    _=>25
                };
                var position=mark?a.transform.position+a.transform.forward*1.14f+V.up*(bodies[i].seated?1.14f:1.55f):portraitOrigins[i];
                cam.transform.position=position;
                if(mark)cam.transform.LookAt(a.transform.position+V.up*(bodies[i].seated?1.05f:1.42f));
            }
            if(id is "20" or "21" or "47" or "48"){
                View(9,new V(-1.20f,1.23f,.788f),new V(.906f,id=="48"?1.070f:1.166f,.60f),43);
                lab.focus[9]=2.3f;
            }
            if(id=="18")lab.actors[2].transform.position+=new V(.114f,0,.061f);
            if(id=="27"){
                lab.actors[1].transform.position+=new V(.109f,0,.033f);
                lab.shots[3].transform.position+=new V(.1f,0,.028f);
            }
            View(8,new V(-.42f,.75f,-1.34f),Anchor("Table").position-V.up*.016f,35);
            if(id is "37" or "38" or "45" or "54")
                View(7,new V(-1.24f,1.47f,-.43f),new V(-2.16f,1.36f,-.47f),42);
            if(id=="15")View(7,new V(-.16f,1.29f,1.14f),new V(-.70f,.96f,2.13f),36);
            if(id=="61")View(6,new V(.37f,1.48f,1.14f),new V(.49f,1.27f,1.98f),39);
            if(id=="18"){
                View(6,new V(.514f,1.074f,1.337f),new V(.465f,.913f,2.127f),35);
                View(8,new V(-.559f,.938f,-1.417f),Anchor("Table").position+V.up*.033f,35);
            }
            if(id is "22" or "23")View(6,new V(.474f,1.075f,1.435f),new V(.472f,.91f,2.13f),34);
            if(id is "20" or "11")View(6,new V(.21f,1.27f,1.06f),new V(.49f,1.001f,2.11f),52);
            if(opening)View(1,new V(-.097f,.67f,-2.83f),new V(.04f,1.14f,.22f),51);
            if(id=="48")View(1,wide,wide+angle*V.forward,33);
            if(id is "63" or "64")View(1,new V(-.51f,1.42f,-3.02f),new V(.82f,1.16f,.12f),47);
            else if(beat?.shot==1)View(1,wide,wide+angle*V.forward,33);
        }
        void View(int index,V pos,V aim,float fov)
        {
            var camera=lab.shots[index];
            camera.transform.position=pos;
            camera.transform.LookAt(aim);
            camera.Lens.FieldOfView=fov;
        }
        void Direct()
        {
            var b=Line;
            while(key+1<b.keys.Length && Progress>=b.keys[key+1].at)
            { key++;lab.actors[b.who].CueFace(b.id=="49"?"blackout":b.keys[key].name); }
            if(opening && lab.Shot==1)
            {
                float u=Mathf.SmoothStep(0,1,Progress/.25f);
                View(1,new V(-.097f+.16f*u,.67f+.25f*u,-2.83f+.35f*u),new V(.04f+.23f*u,1.14f,.22f),51-5*u);
                if(u>=1){opening=false;lab.Select(3);}
            }
            if(b.id=="64")
            {
                float u=Mathf.SmoothStep(0,1,Progress);
                View(1,new V(-.51f,1.42f,-3.02f),new V(.82f,1.16f,.12f),47+9*u);
            }
            if(b.id is "20" or "21" or "47" or "48"){
                float start=b.id switch{"20"=>.30f,"47"=>Duration*.66f,_=>0};
                if(!ensemble && age>=start){
                    ensemble=true;
                    for(int i=1;i<=2;i++){
                        string cue=b.who==i?b.id:b.id+":"+i;
                        bodies[i].Cue(motions[cue]);
                    }
                    lab.Select(9);
                }
                if(lab.Shot==9){
                    float t=age-start;
                    lab.shots[9].transform.position=new V(-1.20f+.056f*t,1.23f,.788f)+new V(Mathf.Cos(68*age),Mathf.Sin(53*age),0)*.006f;
                    if(t>2.66f){
                        lab.Select(b.id switch{"20"=>4,"21"=>3,"48"=>1,_=>2});
                    }
                }
            }
            if(b.id=="20" && lab.Shot==6 || b.id=="48" && lab.Shot==1 && !insert)
            {
                var shot=lab.shots[lab.Shot];
                var pos=b.id=="20"?new V(.21f,1.27f,1.06f):wide;
                shot.transform.position=pos+new V(Mathf.Cos(68*age),Mathf.Sin(53*age),0)*(b.id=="20"?.0022f:.009f);
            }
            var mayuri=bodies[2];
            if(b.id=="17" && age>Duration-1.42f){
                if(!prepareTable){
                    prepareTable=true;
                    lab.Select(2);
                }
                if(age>Duration-1.01f && !mayuri.seated){
                    var sofa=Anchor("Sofa");
                    mayuri.transform.SetPositionAndRotation(sofa.position+V.up*origin[2].y+new V(.114f,0,.061f),sofa.rotation);
                    mayuri.Cue("standing_relax");mayuri.seated=true;mayuri.rise=1;
                }
            }
            if(mayuri.seated){
                float outTime=b.id is "14" or "41" or "54" or "60"?Duration-age:10;
                if(outTime<1)mayuri.rise=Mathf.SmoothStep(1,0,outTime);
                else mayuri.rise=b.id=="17"?Mathf.SmoothStep(1,0,age+1.01f-Duration):Mathf.SmoothStep(sofaStart,0,b.id=="18"?age/.53f:age);
                if(!sofaGesture && age>1.12f && b.id is "13" or "54" or "60"){
                    sofaGesture=true;
                    mayuri.Cue(motions[b.id],0,Duration-2.4f);
                }
            }
            if(b.id=="18"){
                if(Progress>=.25f && lab.Shot==8){
                    var a=lab.actors[2];bodies[2].seated=false;
                    bodies[2].Cue(motions["18"],Duration*.25f,Duration*.65f);
                    a.transform.SetPositionAndRotation(new V(.765f,origin[2].y,1.638f),Quaternion.Euler(0,-46,0));
                    lab.Select(6);
                }
                if(Progress>.86f && lab.Shot==6){
                    lab.shots[4].transform.position=new V(.038f,1.428f,1.086f);
                    lab.Select(4);
                }
            }
            if(b.id=="27"){
                if(Progress>.16f && Progress<.33f && lab.Shot==3)lab.Select(8);
                if(Progress>=.33f && lab.Shot==8)lab.Select(3);
            }
            if(b.id=="22" && Progress>.51f && lab.Shot==2)lab.Select(6);
            if(b.id=="23" && Progress>.16f && lab.Shot==6)lab.Select(3);

            if(b.id=="38" && Progress>.68f && lab.Shot==3)lab.Select(7);
            if(b.id=="45" && Progress>.72f && lab.Shot==2)lab.Select(7);
            if(b.id=="32" && Progress>.61f && !insert){
                lab.actors[0].CueFace("resolve");bodies[0].Cue("lead_big_reveal",0,Duration*.36f);insert=true;
            }
            if(b.id=="41" && Progress>.83f){
                var may=lab.actors[2];

                may.partner=lab.actors[0].Eye;
            }
            if(b.id=="42" && Progress<.205f){
                var a=lab.actors[2];float u=Mathf.SmoothStep(0,1,Progress/.205f);
                var start=Anchor("Sofa").position+V.up*origin[2].y;
                if(HandLens)start+=Anchor("Sofa").forward*.345f;
                a.transform.position=V.Lerp(start,origin[2],u)+V.forward*(.82f*Mathf.Sin(u*Mathf.PI));
                a.transform.rotation=Quaternion.Slerp(Anchor("Sofa").rotation,rotations[2],u);
            }
            if(!accented && Progress>.48f){
                accented=true;
                switch(b.id){
                    case "06":case "34":
                        lab.actors[0].partner=lab.actors[1].Eye;
                        bodies[1].Cue("kurisu_shy",0,Duration*.45f);break;
                    case "17":bodies[2].Cue("mayuri_offer_banana");lab.actors[2].partner=Anchor("Table");break;
                    case "28":bodies[0].Cue("okabe_read_message",0,Duration*.49f);break;
                    case "39":lab.actors[0].partner=lab.actors[2].Eye;break;
                    case "45":bodies[2].Cue("mayuri_plead");break;
                }
            }
            if(insert)return;
            switch(b.id)
            {
                case "15" when Progress>.55f:
                case "48" when Progress>.60f:
                    var tv=Anchor("Lifter").position;
                    View(7,tv+new V(-.13f,.06f,-1.68f),tv-V.up*.07f,42);
                    lab.Select(7);break;
                case "61" when Progress>.37f:lab.Select(6);break;
                case "54" when Progress>.77f:lab.Select(4);break;
                case "37" when Progress>.43f:lab.Select(3);break;
                case "01" or "02" or "04" or "07" or "19" or "24" or "34" when Progress>.55f:
                    lab.Select(b.who+2);break;
                default:return;
            }
            insert=true;
        }
        void FrameShot()
        {
            if(lab.Shot<2 || lab.Shot>4)return;
            var actor=lab.actors[lab.Shot-2];
            var shot=lab.shots[lab.Shot];
            var t=shot.transform;
            if(Line?.id=="50"){
                float down=Mathf.SmoothStep(0,1,Progress/.12f)*(1-Mathf.SmoothStep(0,1,(Progress-.54f)/.34f));
                t.position=portraitOrigins[0]+new V(.16f,-.79f,-.16f)*down;
            }
            var eye=(actor.Eye.position+actor.Bone(HumanBodyBones.RightEye).position)*.5f;
            float height=2*V.Distance(t.position,eye)*Mathf.Tan(shot.Lens.FieldOfView*Mathf.Deg2Rad*.5f);
            var bias=Line==null?0:DisplayPhone?.30f:lab.Shot==2?-.106f:.106f;
            bool broad=Line?.id is "07" or "09" or "28" or "32" or "39" or "50" or "52";
            if(broad)bias=Line.id=="07"?.13f:0;
            V aim=eye-V.up*(height*(broad?.205f:.113f))+t.right*height*bias;
            var rotation=Quaternion.LookRotation(aim-t.position);
            t.rotation=Quaternion.Slerp(t.rotation,rotation,age<.08f?1:1-Mathf.Exp(-7*Time.deltaTime));
            if(Line!=null)
            {
                if(Line.id=="41" && Progress>.68f){
                    shot.Lens.FieldOfView=Mathf.Lerp(25,42,Mathf.SmoothStep(0,1,(Progress-.68f)/.22f));
                    t.position=lab.actors[2].transform.position+lab.actors[2].transform.forward*1.14f+V.up*(1.14f+.26f*bodies[2].rise);
                }
                float dest=insert && Line.id is "01" or "02" or "04" or "07" or "19"?23:17;
                if(broad)dest=Line.id=="32" && Progress>.56f?52:39;
                shot.Lens.FieldOfView=Mathf.MoveTowards(shot.Lens.FieldOfView,dest,Time.deltaTime*(insert?4:.49f));
            }
            lab.focus[lab.Shot]=V.Distance(t.position,eye)+.13f;
        }
    }
}
