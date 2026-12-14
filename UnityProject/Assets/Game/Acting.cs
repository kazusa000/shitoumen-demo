using UnityEngine;
using UniVRM10;

namespace M1
{
    public sealed partial class Performer
    {
        public AnimePortrait portrait {get;private set;}
        public float Pout=>channels[5];
        public float Dim=>channels[6];
        public float mouth {get;private set;}
        readonly ExpressionKey[] controls={ExpressionKey.Happy,ExpressionKey.Angry,ExpressionKey.Sad,ExpressionKey.Relaxed,
            ExpressionKey.Surprised,ExpressionKey.CreateCustom("Pout"),ExpressionKey.CreateCustom("Dim")};
        readonly float[] channels=new float[7],target=new float[7],origin=new float[7];
        float since,ease,avert,tilt,lift,nextScan,delay,headGoal,pitchGoal,nod,roll;
        Vector2 jitter;
        Vector3 eyeDir;
        public bool freeHead;
        bool winkRight;
        public void CueFace(string recipe,bool right=false)
        {
            portrait??=AnimePortrait.Bind(model);
            mood=recipe;
            winkRight=right;
            since=avert=tilt=lift=0;
            float flush=0;
            ease=.28f;
            System.Array.Copy(channels,origin,7);
            System.Array.Clear(target,0,7);
            switch(recipe)
            {
                case "chuuni_smirk":target[0]=.42f;target[3]=.25f;lift=-4;break;
                case "chuuni_manic":target[0]=.65f;target[4]=.35f;lift=-7;break;
                case "tsundere_pout":target[5]=.78f;target[1]=.22f;flush=.45f;avert=-.18f;break;
                case "snap_angry":target[1]=.72f;ease=.12f;lift=3;break;
                case "think_focused":target[3]=.28f;target[1]=.09f;lift=2;break;
                case "warm_smile":target[0]=.75f;tilt=4;break;
                case "tutturu_cheer":target[0]=.88f;tilt=-5;break;
                case "gentle_worry":target[2]=.42f;tilt=2.3f;break;
                case "science_shock":target[4]=.78f;ease=.12f;lift=-3;break;
                case "steins_shock":target[4]=.88f;target[6]=.85f;ease=.10f;break;
                case "blackout":target[4]=.88f;target[6]=1;ease=.1f;break;
                case "deadpan_dim":target[3]=.35f;target[6]=.55f;break;
                case "shy_blush":target[0]=.25f;target[5]=.3f;flush=.75f;avert=.23f;lift=5;break;
            }
            if(portrait)portrait.FadeTo(flush,flush>portrait.Blush?.36f:.55f);
            Pose(recipe);
            delay=.105f;
        }
        void DirectGaze(Vector3 ray)
        {
            float dt=Time.deltaTime;
            if(Time.time>=nextScan)
            {
                nextScan=Time.time+Random.Range(.46f,1.68f);
                jitter=new Vector2(Random.Range(-.035f,.035f),Random.Range(-.018f,.018f));
            }
            var aim=partner?partner.position-Eye.position:ray;
            var local=transform.InverseTransformDirection(aim.normalized);
            float yaw=Mathf.Clamp(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,-32,32)+avert*43;
            float pitch=Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y,-1,1))*Mathf.Rad2Deg,-12,16);
            var toward=transform.rotation*Quaternion.Euler(pitch+jitter.y*57,yaw+jitter.x*57,0)*Vector3.forward;
            eyeDir=eyeDir==Vector3.zero?toward:Vector3.Slerp(eyeDir,toward,1-Mathf.Exp(-29*dt));
            gaze.position=Eye.position+eyeDir*2.2f;
            if(!playingClip || freeHead)return;
            delay-=dt;
            if(delay<=0){headGoal=yaw*.32f;pitchGoal=pitch*.38f+lift;}
            float f=1-Mathf.Exp(-5.4f*dt);
            turn=Mathf.Lerp(turn,headGoal,f);
            nod=Mathf.Lerp(nod,pitchGoal,f);
            roll=Mathf.Lerp(roll,tilt,f);
            var headPose=head.localRotation*Quaternion.Euler(nod,turn,roll);
            head.localRotation=headPose;
            head.rotation=Quaternion.Slerp(head.rotation,transform.rotation*Quaternion.Euler(nod,turn,roll),.58f);
        }
        Vector3 lastRoot;
        void Act()
        {
            var exp=model.Runtime.Expression;
            since+=Time.deltaTime;
            if(Time.time>nextBlink+.2f)nextBlink=Time.time+Random.Range(2.6f,5.2f);
            if(target[4]>.7f && since<1.12f)nextBlink=Mathf.Max(nextBlink,Time.time+.22f);
            Blink=autoBlink?Mathf.SmoothStep(0,1,1-Mathf.Abs(Time.time-nextBlink-.087f)/.087f):0;
            // Happy also closes both eyelids in these VRMs. Let the independent
            // lid lead the smile and hold off reflex blinks during that beat.
            float wink=mood=="tutturu_cheer"?Mathf.SmoothStep(0,1,1-Mathf.Abs(since-.45f)/.25f):0;
            Blink*=1-wink;
            bool keyed=hand?.Active==true;
            if(keyed)Blink=hand.Lid;
            exp.SetWeight(ExpressionKey.Blink,Blink);
            exp.SetWeight(ExpressionKey.BlinkLeft,keyed?hand.Left:winkRight?0:wink*(1-Blink));
            exp.SetWeight(ExpressionKey.BlinkRight,keyed?hand.Right:winkRight?wink*(1-Blink):0);
            float open=0;
            if(useVoice)lips.ApplyBlendShapes();
            for(int i=0;i<5;i++)
            {
                float v=useVoice?.01f*lips.skinnedMeshRenderer.GetBlendShapeWeight(lips.blendShapes[i].index):0;
                phonemes[i]=Mathf.Clamp01(v*1.25f);
                open+=phonemes[i];
            }
            mouth=Mathf.Lerp(mouth,Mathf.Clamp01(open),1-Mathf.Exp(-(open>mouth?32:11)*Time.deltaTime));
            for(int i=0;i<5;i++)exp.SetWeight(vowels[i],phonemes[i]/Mathf.Max(1,open));
            for(int i=0;i<channels.Length;i++){
                channels[i]=Mathf.SmoothStep(origin[i],target[i],since/(target[i]>origin[i]?ease:.35f));
                exp.SetWeight(controls[i],i==6?channels[i]*(name=="Okabe"?.57f:.22f):0);
            }
            var eye=1-Mathf.Clamp01(Blink+wink);
            var lipsFree=1-Mathf.Clamp01(Mathf.Max(mouth,open));
            foreach(var c in shapes.Values){
                float intensity=Mathf.SmoothStep(c.from,c.to,since/ease);
                c.now=intensity;
                switch(c.region){
                    case 1:intensity*=eye;break;
                    case 2:intensity*=lipsFree;break;
                    case 3:intensity*=1-channels[6]*.22f;break;
                }
                exp.SetWeight(c.key,keyed?0:intensity);
            }
            if(keyed)hand.Expressions(lipsFree);
            if(name=="Mayuri"){
                // A cut between marks is not a physical acceleration. Drop the
                // skirt's previous velocity before solving the new seated pose.
                var hips=Bone(HumanBodyBones.Hips);
                if((hips.position-lastRoot).sqrMagnitude>.16f)
                    model.Runtime.SpringBone.RestoreInitialTransform();
                lastRoot=hips.position;
                float Flex(HumanBodyBones a,HumanBodyBones b){
                    Vector3 d=hips.InverseTransformDirection(Bone(b).position-Bone(a).position);
                    return Mathf.Atan2(d.z,-d.y)*Mathf.Rad2Deg;
                }
                float bend=Mathf.Min(Flex(HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg),
                    Flex(HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg));
                exp.SetWeight(drape,Mathf.InverseLerp(55,88,bend));
            }
            if(name=="Okabe"){
                float laugh=!keyed && mood=="chuuni_manic"?Mathf.SmoothStep(1,0,(since-1.6f)/.8f):0;
                exp.SetWeight(jaw,laugh*(.37f+.16f*Mathf.Sin(since*16))*(1-.65f*mouth));
            }
        }
        readonly float[] phonemes=new float[5];
        readonly ExpressionKey drape=ExpressionKey.CreateCustom("SeatDrape"),jaw=ExpressionKey.CreateCustom("JawOpen");
        class Shape {public ExpressionKey key;public int region;public float from,now,to;}
        readonly System.Collections.Generic.Dictionary<string,Shape> shapes=new();
        void Pose(string recipe){
            foreach(var c in shapes.Values){c.from=c.now;c.to=0;}
            void Set(string key,float amount,int region=0){
                if(!shapes.TryGetValue(key,out var c))shapes.Add(key,c=new Shape{key=ExpressionKey.CreateCustom(key),region=region});
                c.to=amount;
            }
            if(recipe=="neutral_alive" || string.IsNullOrEmpty(recipe))return;
            if(name=="Okabe"){
                var (look,corner)=recipe switch{
                    "chuuni_manic"=>("Laugh","CornersUp"),"chuuni_smirk"=>("Smirk","Crooked"),
                    "blackout"=>("Pain","CornersDown"),"steins_shock"=>("Fear","CornersDown"),
                    "science_shock"=>("Disbelief","CornersDown"),"snap_angry"=>("Rage","CornersDown"),
                    "warm_smile"=>("Joy","CornersUp"),"gentle_worry"=>("Worry","CornersDown"),
                    "resolve"=>("Resolve","Crooked"),"spent"=>("Exhausted","CornersDown"),
                    "deadpan_dim"=>("Hurt","CornersDown"),_=>("Serious","CornersDown")};
                Set(look+"Eyes",look is "Pain" or "Fear" or "Laugh"?.98f:.84f,1);
                Set(corner,look=="Serious"?.18f:.58f);
            }else if(name=="Kurisu"){
                var (key,mouthKey,iris)=recipe switch{
                    "tsundere_pout" or "deadpan_dim"=>("KDefiant","KPress",0f),
                    "shy_blush"=>("KBashful","KHalfSmile",0f),
                    "snap_angry"=>("KFury","KClench",.18f),
                    "science_shock"=>("KAstonished","KGasp",.43f),
                    "warm_smile"=>("KSmile","KSmileLip",0f),
                    "gentle_worry"=>("KHurt","KTremble",0f),
                    "steins_shock"=>("KTerror","KCry",1f),_=>("KFocus","KFrown",0f)};
                Set(key+"Brow",.94f);Set(key,key=="KSmile"?.72f:.88f,1);
                Set(mouthKey,.86f,2);Set("KIrisTight",iris,3);
            }else{
                string key=recipe switch{
                    "tutturu_cheer"=>"Joy","warm_smile"=>"Smile","gentle_worry"=>"Worry",
                    "science_shock"=>"Startle","steins_shock"=>"Fear","snap_angry"=>"Scowl",
                    "tsundere_pout"=>"Purse","deadpan_dim"=>"Hurt","think_focused"=>"Confused",_=>"Rest"};
                Set("Brow"+key,.93f);Set("Lid"+key,.89f,1);Set("Lip"+key,.85f,2);
                Set("IrisTight",key=="Fear"?1:key=="Startle"?.67f:0,3);
            }
        }
    }
}
