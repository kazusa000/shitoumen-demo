using V=UnityEngine.Vector3;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using H=UnityEngine.HumanBodyBones;

namespace M1
{
    // One stationary base, two alternating gesture ports. Even a retrigger of the
    // same action gets a new clock, so the outgoing pose never jumps to frame zero.
    [DefaultExecutionOrder(430)]
    public sealed class MotionSlots : MonoBehaviour
    {
        public Performer performer;
        public AnimationClip[] clips;
        PlayableGraph graph;
        AnimationMixerPlayable mix;
        AnimationLayerMixerPlayable layers;
        AvatarMask upper;
        readonly AnimationClipPlayable[] tracks=new AnimationClipPlayable[2];
        readonly float[] start=new float[2];
        readonly H[] planted={H.Hips,H.LeftUpperLeg,H.RightUpperLeg,H.LeftLowerLeg,H.RightLowerLeg,
            H.LeftFoot,H.RightFoot,H.LeftToes,H.RightToes};
        Transform[] bones;
        Quaternion[] rest;
        Vector3 pelvis;
        int port;
        float age,span;
        public bool seated;
        public M2.Sequence director;
        public int role;
        float rate=1;
        public float rise;
        readonly Quaternion[] initial=new Quaternion[(int)H.LastBone];
        Quaternion shoulderFrame,handFrame;
        public string Current {get;private set;}="standing_relax";
        public double TakeTime=>tracks[port].IsValid()?tracks[port].GetTime():0;
        public float Elapsed=>age;
        public float Blend=>layers.IsValid()?layers.GetInputWeight(1):0;
        public void StartHand(string path,int index,float seconds)=>performer.hand.Start(path,index,seconds,pelvis);
        public void Bind(AnimationClip[] library)
        {
            bones=planted.Select(performer.Bone).ToArray();
            rest=bones.Select(b=>b?b.localRotation:Quaternion.identity).ToArray();
            pelvis=bones[0].localPosition;
            clips=library;
            performer.hand=new HandTake(performer);
            for(int i=0;i<initial.Length;i++){
                var t=performer.Bone((H)i);
                initial[i]=t?t.localRotation:Quaternion.identity;
            }
            var upperArm=performer.Bone(H.RightUpperArm);
            shoulderFrame=Quaternion.Inverse(upperArm.rotation)*Quaternion.LookRotation(
                performer.Bone(H.RightLowerArm).position-upperArm.position,transform.forward);
            var hand=performer.Bone(H.RightHand);
            handFrame=Quaternion.Inverse(hand.rotation)*Quaternion.LookRotation(
                performer.Bone(H.RightMiddleProximal).position-hand.position,
                performer.Bone(H.RightIndexProximal).position-performer.Bone(H.RightLittleProximal).position);
            BindArms();
            graph=PlayableGraph.Create(name+" / Body");
            var output=AnimationPlayableOutput.Create(graph,"Humanoid",performer.body);
            layers=AnimationLayerMixerPlayable.Create(graph,2);
            var basePose=AnimationClipPlayable.Create(graph,library.First(c=>c.name=="standing_relax"));
            basePose.SetSpeed(0);
            basePose.SetTime(performer.phase*.45);
            layers.ConnectInput(0,basePose,0,1);
            mix=AnimationMixerPlayable.Create(graph,2);
            layers.ConnectInput(1,mix,0,0);
            upper=new AvatarMask();
            for(int i=0;i<(int)AvatarMaskBodyPart.LastBodyPart;i++)
            {
                var part=(AvatarMaskBodyPart)i;
                upper.SetHumanoidBodyPartActive(part,part is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or
                    AvatarMaskBodyPart.LeftArm or AvatarMaskBodyPart.RightArm or
                    AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers);
            }
            layers.SetLayerMaskFromAvatarMask(1,upper);
            output.SetSourcePlayable(layers);
            performer.playingClip=true;
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            graph.Play();
        }
        public void Cue(string motion,float time=0,float duration=0,bool pose=false)
        {

            if(motion=="standing_relax" && Current==motion)return;
            var clip=System.Array.Find(clips,c=>c.name==motion);
            if(!clip)throw new System.ArgumentException(motion);
            Current=motion;
            age=0;
            for(int i=0;i<2;i++)start[i]=mix.GetInputWeight(i)*Blend;
            span=0;
            if(motion=="standing_relax")return;
            port=start[0]<start[1]?0:1;
            if(tracks[port].IsValid()){mix.DisconnectInput(port);tracks[port].Destroy();}
            folded[port]=role==1 && motion is "arms_crossed_turn" or "listen_fold_arms";
            tracks[port]=AnimationClipPlayable.Create(graph,clip);
            tracks[port].SetTime(time);
            mix.ConnectInput(port,tracks[port],0,0);
            rate=duration>0?Mathf.Clamp((clip.length-time)/duration,.49f,1.18f):1;
            if(pose)rate=0;
            tracks[port].SetSpeed(rate);
            span=pose?999999:(clip.length-time)/rate;

        }
        public bool Play(int index)
        {
            if(!graph.IsValid() || index<0 || index>=clips.Length)return false;
            Cue(clips[index].name);
            return true;
        }
        void Update()
        {
            if(!graph.IsValid())return;
            if(performer.hand.Active)return;
            age+=Time.deltaTime;
            if(span>0 && tracks[port].IsValid()){
                bool paused=director && (director.history || director.Phone!=M2.Page.Closed);
                tracks[port].SetSpeed(paused?0:rate);
                if(paused)age-=Time.deltaTime;
            }
            float enter=Mathf.SmoothStep(0,1,age/(Current.StartsWith("p0",System.StringComparison.Ordinal)?.14f:.41f));
            float exit=Mathf.SmoothStep(0,1,(span-age)/.48f);
            float Weight(int i)=>Mathf.Lerp(start[i],port==i?exit:0,enter);
            float l=Weight(0),r=Weight(1),sum=l+r;
            fold=(folded[0]?l:0)+(folded[1]?r:0);
            layers.SetInputWeight(1,Mathf.Clamp01(sum));
            mix.SetInputWeight(0,sum>0?l/sum:0);
            mix.SetInputWeight(1,sum>0?r/sum:0);
            graph.Evaluate(Time.deltaTime);
        }
        bool fitted;
        public float Sole()
        {
            var cloth=performer.skins.Single(r=>r.name=="Wardrobe");
            var mesh=new Mesh();
            cloth.BakeMesh(mesh);
            var vertices=mesh.vertices;
            float y=float.MaxValue;
            foreach(var v in vertices)y=Mathf.Min(y,cloth.transform.TransformPoint(v).y);
            Destroy(mesh);
            return y;
        }
        void LateUpdate()
        {
            if(!graph.IsValid())return;
            // Keep the entire support chain independent of retargeted human scale.
            bones[0].localPosition=pelvis;
            for(int i=0;i<bones.Length;i++)if(bones[i])bones[i].localRotation=rest[i];
            if(!fitted && !seated)
            {
                // Correct the imported costume and avatar at their live hierarchy scale.
                float floor=Sole();
                if(Mathf.Abs(floor)<.04f)
                {
                    bones[0].position+=Vector3.up*(.0005f-floor);
                    pelvis=bones[0].localPosition;
                }
                fitted=true;
                Debug.Log($"S2 planted {name} before={floor:F5} after={Sole():F5}");
            }
            if(performer.hand.Active){performer.hand.Apply(director.TakeAge,pelvis);return;}
            if(seated)
            {
                var axis=transform.right;
                for(int i=1;i<=2;i++)
                {
                    bones[i].Rotate(axis,-87*(1-rise),Space.World);
                    bones[i+2].Rotate(axis,92*(1-rise),Space.World);
                    bones[i+4].Rotate(axis,-5*(1-rise),Space.World);
                }
                bones[0].position+=Vector3.up*(.536f-bones[0].position.y)*(1-rise);
            }
            RestArms();
            if(Current is "p04_tremor_B" or "lead_gasp"){
                float sampleTime=age*rate;
                float down=Mathf.SmoothStep(0,1,sampleTime/.66f)*Mathf.SmoothStep(0,1,(2.75f-sampleTime)/1.08f)*Blend;
                float bend=(Current=="lead_gasp"?28:42)*Mathf.Sqrt(down);
                Vector3 sole=(bones[5].position+bones[6].position)*.5f;
                for(int i=1;i<=2;i++){
                    bones[i].Rotate(transform.right,-bend,Space.World);
                    bones[i+2].Rotate(transform.right,2*bend,Space.World);
                    bones[i+4].Rotate(transform.right,-bend,Space.World);
                }
                bones[0].position+=sole-(bones[5].position+bones[6].position)*.5f;
            }
            Marks();
            Contacts();
            float t=Time.time+performer.phase;
            performer.Bone(H.Chest).localRotation*=Quaternion.Euler(.95f*Mathf.Sin(1.65f*t),1.2f*Mathf.Sin(t),.51f*Mathf.Cos(t));
            performer.hand.Release();
        }
        // Correct a small source skeleton's reach against the actual costume.
        // Keep the sampled wrist rotation and elbow motion, constrain hand targets only.
        void Reach(bool right,Vector3 target,Vector3 pole,float weight)
        {
            var a=performer.Bone(right?H.RightUpperArm:H.LeftUpperArm);
            var b=performer.Bone(right?H.RightLowerArm:H.LeftLowerArm);
            var c=performer.Bone(right?H.RightHand:H.LeftHand);
            float upperLength=Vector3.Distance(a.position,b.position),lowerLength=Vector3.Distance(b.position,c.position);
            var vector=target-a.position;
            float d=Mathf.Clamp(vector.magnitude,Mathf.Abs(upperLength-lowerLength)+.001f,upperLength+lowerLength-.003f);
            var axis=vector.normalized;
            float x=(upperLength*upperLength-lowerLength*lowerLength+d*d)/(2*d);
            float y=Mathf.Sqrt(Mathf.Max(0,upperLength*upperLength-x*x));
            var bend=Vector3.ProjectOnPlane(transform.TransformDirection(pole),axis).normalized;
            var elbow=axis*x+bend*y;
            var ra=a.localRotation;var rb=b.localRotation;
            a.rotation=Quaternion.FromToRotation(b.position-a.position,elbow)*a.rotation;
            b.rotation=Quaternion.FromToRotation(c.position-b.position,a.position+axis*d-b.position)*b.rotation;
            a.localRotation=Quaternion.Slerp(ra,a.localRotation,weight);
            b.localRotation=Quaternion.Slerp(rb,b.localRotation,weight);
        }
        // Use the upper thorax as the reference for the fold, including turns.
        // Capture the palm plane from the actual avatar before the graph samples fingers.
        readonly bool[] folded=new bool[2];
        readonly Quaternion[] palmFrame=new Quaternion[2];
        Quaternion ribFrame;
        float fold;
        void BindArms(){
            ribFrame=Quaternion.Inverse(performer.Bone(H.UpperChest).rotation)*transform.rotation;
            for(int i=0;i<2;i++){
                var hand=performer.Bone(i==0?H.RightHand:H.LeftHand);
                var axis=performer.Bone(i==0?H.RightMiddleProximal:H.LeftMiddleProximal).position-hand.position;
                var side=performer.Bone(i==0?H.RightIndexProximal:H.LeftIndexProximal).position-
                         performer.Bone(i==0?H.RightLittleProximal:H.LeftLittleProximal).position;
                palmFrame[i]=Quaternion.Inverse(hand.rotation)*Quaternion.LookRotation(axis,side);
            }
        }
        
        void RestArms(){
            if(role!=1 && role!=2)return;
            bool may=role==2;
            float weight=Mathf.Clamp01(1-Blend+fold);
            if(weight<.0001f)return;
            float f=Mathf.Clamp01(fold/weight);
            var ribs=performer.Bone(H.UpperChest);
            var frame=ribs.rotation*ribFrame;
            V chest=ribs.position-frame*V.up*.1293f;
            for(int i=0;i<2;i++){
                bool right=i==0;
                float side=right?1:-1;
                var shoulder=performer.Bone(right?H.RightShoulder:H.LeftShoulder);
                var a=performer.Bone(right?H.RightUpperArm:H.LeftUpperArm);
                var b=performer.Bone(right?H.RightLowerArm:H.LeftLowerArm);
                var c=performer.Bone(right?H.RightHand:H.LeftHand);
                var qs=shoulder.localRotation;var qa=a.localRotation;var qb=b.localRotation;var qc=c.localRotation;
                shoulder.localRotation=initial[(int)(right?H.RightShoulder:H.LeftShoulder)];
                a.localRotation=initial[(int)(right?H.RightUpperArm:H.LeftUpperArm)];
                b.localRotation=initial[(int)(right?H.RightLowerArm:H.LeftLowerArm)];
                c.localRotation=initial[(int)(right?H.RightHand:H.LeftHand)];
                float len=V.Distance(a.position,b.position)+V.Distance(b.position,c.position);
                float drift=.006f*Mathf.Sin(1.47f*Time.time+performer.phase+i);
                V idle=a.position+frame*new V(side*(right?.083f:.064f),-len+(right?.031f:.021f),(right?.096f:.060f)+drift);
                V pole=new V(side*.48f,-.28f,-1);
                V aim=new V(-side*.032f,-1,.22f);
                V thumb=new V(-side*.15f,.04f,1);
                V target=idle;
                if(may){
                    // Right fingers resting diagonally over the back of the left hand.
                    float sit=seated?1-rise:0;
                    V mark=new V(side*0.055f,0.028f+(right?0.018f:0),0.225f+(right?0.049f:0)+drift*.2f);
                    V lap=new V(side*0.065f,0.136f+(right?0.031f:0),0.308f);
                    float clear=Mathf.Sin(Mathf.PI*Mathf.Sqrt(sit));
                    V lift=new V(side*.048f,right?.036f:.008f,right?.020f:0);
                    target=bones[0].position+transform.rotation*(V.Lerp(mark,lap,sit)+lift*clear);
                    pole=new V(side*.92f,-.41f,-.42f);
                    aim=Quaternion.Inverse(frame)*transform.rotation*V.Slerp(new V(-side*0.81f,-1,-.03f),new V(-side*.71f,-.21f,1),sit);
                    thumb=Quaternion.Inverse(frame)*transform.rotation*V.Slerp(new V(-side*.8f,1,.12f),V.left*side,sit);
                }
                if(f>0){
                    // Separate the two arcs on approach. The lower palm cups the elbow.
                    V wrist=right?new V(-.062f,-.043f,.192f):new V(.062f,.091f,.209f);
                    float arc=4*f*(1-f);
                    target=V.Lerp(idle,chest+frame*wrist,f)+frame*new V(side*.07f,right?-.024f:.066f,.18f)*arc;
                    pole=V.Slerp(pole,right?new V(.42f,-.66f,.55f):new V(-1.25f,-.46f,.14f),f);
                    aim=V.Slerp(aim,right?new V(-1,.148f,-.86f):new V(1,-.18f,-.33f),f);
                    thumb=V.Slerp(thumb,right?new V(0,-.57f,1):new V(0,1,.24f),f);
                }
                Reach(right,target,transform.InverseTransformDirection(frame*pole),1);
                var fore=(c.position-b.position).normalized;
                var palm=V.RotateTowards(fore,(frame*aim).normalized,.89f,0);
                var across=V.ProjectOnPlane(frame*thumb,palm).normalized;
                var oldSide=c.rotation*palmFrame[i]*V.up;
                float twist=V.SignedAngle(V.ProjectOnPlane(oldSide,fore),V.ProjectOnPlane(across,fore),fore);
                b.Rotate(fore,twist*.60f,Space.World);
                c.rotation=Quaternion.LookRotation(palm,across)*Quaternion.Inverse(palmFrame[i]);
                var first=(int)(right?H.RightThumbProximal:H.LeftThumbProximal);
                for(int d=0;d<15;d++){
                    var joint=performer.Bone((H)(first+d));
                    var old=joint.localRotation;
                    joint.localRotation=initial[first+d];
                    if(d==0)joint.Rotate(V.Cross(across,palm),18,Space.World);
                    if(d==1)joint.Rotate(across,-side*9,Space.World);
                    if(d>=3){
                        float bend=(d%3) switch{0=>9,1=>14,_=>7};
                        float curl=Mathf.Lerp((may?.38f:1.04f)+.13f*(d/3-1),.65f+.08f*(d/3-1),f);
                        joint.Rotate(across,-side*bend*curl,Space.World);
                    }
                    joint.localRotation=Quaternion.Slerp(old,joint.localRotation,weight);
                }
                shoulder.localRotation=Quaternion.Slerp(qs,shoulder.localRotation,weight);
                a.localRotation=Quaternion.Slerp(qa,a.localRotation,weight);
                b.localRotation=Quaternion.Slerp(qb,b.localRotation,weight);
                c.localRotation=Quaternion.Slerp(qc,c.localRotation,weight);
            }
        }
        void Marks()
        {
            var head=performer.Bone(H.Head).position;
            var chest=performer.Bone(H.Chest).position;
            Vector3 D(float x,float y,float z)=>transform.TransformDirection(new Vector3(x,y,z));
            float w=Blend*Mathf.SmoothStep(0,1,(age-.12f)/.66f)*Mathf.SmoothStep(0,1,(span-age-.13f)/.56f);
            // The hand can still be carrying H04 during the arm's ease-out.
            if(w<=0 && !(Blend>.04f && (Current is "phone_call" or "okabe_read_message")))return;
            switch(Current)
            {
                case "okabe_read_message":
                    Arm(chest+D(.098f,.169f,.367f),D(.52f,-1,.16f),D(-.14f,1,.28f),D(1,0,0),w,.28f);
                    break;
                case "chuuni_facepalm":
                    Arm(head+D(.192f,-.06f,.19f),D(.82f,-1,.49f),D(-.21f,1,-.28f),D(0,0,-1),w,.22f);
                    break;
                case "phone_call":
                    Arm(head+D(.143f,-.118f,.094f),D(.46f,-1,.59f),D(-.15f,1,-.28f),D(0,0,-1),w,.19f);
                    break;
                case "cheerful_wave":
                    performer.Bone(H.RightShoulder).Rotate(transform.forward,9*w,Space.World);
                    Arm(head+D(.341f+.035f*Mathf.Sin(7*age),.045f,.158f),D(.83f,-1,.1f),
                        D(.20f*Mathf.Sin(7*age),1,.10f),D(-1,0,0),w,0);
                    break;
                case "dramatic_speech":
                    Arm(chest+D(.447f,.173f+.055f*Mathf.Sin(age*2.7f),.343f),D(.62f,-1,.05f),
                        D(.48f,.65f,.73f),D(-1,0,0),w,0);
                    break;

            }
        }
        void Palm(bool right,V aim,float weight){
            var hand=performer.Bone(right?H.RightHand:H.LeftHand);
            var joint=performer.Bone(right?H.RightMiddleProximal:H.LeftMiddleProximal);
            hand.rotation=Quaternion.Slerp(hand.rotation,Quaternion.FromToRotation(joint.position-hand.position,aim)*hand.rotation,weight);
        }
        // Solve in the elbow plane, not by inheriting axial twist from the source wrist.
        void Arm(V target,V pole,V direction,V thumb,float blend,float grip){
            
            var a=performer.Bone(H.RightUpperArm);var b=performer.Bone(H.RightLowerArm);var c=performer.Bone(H.RightHand);
            var qa=a.localRotation;var qb=b.localRotation;var qc=c.localRotation;
            float l=V.Distance(a.position,b.position),m=V.Distance(b.position,c.position);
            V axis=(target-a.position).normalized;
            float d=Mathf.Clamp(V.Distance(target,a.position),Mathf.Abs(l-m)+.055f,l+m-.009f);
            float along=(d*d+l*l-m*m)/(2*d);
            V upper=axis*along+V.ProjectOnPlane(pole,axis).normalized*Mathf.Sqrt(Mathf.Max(0,l*l-along*along));
            V fore=axis*d-upper;
            a.rotation=Quaternion.LookRotation(upper,fore)*Quaternion.Inverse(shoulderFrame);
            b.localRotation=initial[(int)H.RightLowerArm];
            b.rotation=Quaternion.FromToRotation(c.position-b.position,fore)*b.rotation;
            var palm=V.RotateTowards(fore.normalized,direction.normalized,1.04f,0);
            c.rotation=Quaternion.LookRotation(palm,thumb)*Quaternion.Inverse(handFrame);
            var inward=V.Cross(palm,thumb).normalized;
            V curl=V.Cross(palm,inward).normalized;
            bool phone=Current is "phone_call" or "okabe_read_message";
            if(phone){
                for(int i=(int)H.RightThumbProximal;i<=(int)H.RightThumbDistal;i++){
                    var digit=performer.Bone((H)i);
                    
                    digit.localRotation=initial[i];
                    if(i==(int)H.RightThumbProximal){
                        digit.Rotate(palm,17,Space.World);
                        digit.Rotate(inward,-17.5f,Space.World);
                    }
                    
                }
            }
            for(int i=(int)H.RightIndexProximal;i<=(int)H.RightLittleDistal;i++){
                var joint=performer.Bone((H)i);
                var was=joint.localRotation;
                joint.localRotation=initial[i];
                float angle=((i-(int)H.RightIndexProximal)%3) switch {0=>14f,1=>41f,_=>26f};
                if(phone){
                    float bend=i<=(int)H.RightIndexDistal?.04f:i<=(int)H.RightMiddleDistal?.08f:i<=(int)H.RightRingDistal?.25f:.60f;
                    float spread=(H)i switch {H.RightMiddleProximal=>-6.5f,H.RightRingProximal=>-15.5f,_=>0};
                    joint.Rotate(curl,bend*angle+spread,Space.World);
                    if(i==(int)H.RightLittleProximal)joint.Rotate(inward,8,Space.World);
                }
                else joint.Rotate(curl,(grip<0 && i>(int)H.RightIndexDistal?1:Mathf.Max(0,grip))*angle,Space.World);
                if(!phone)joint.localRotation=Quaternion.Slerp(was,joint.localRotation,blend);
            }
            a.localRotation=Quaternion.Slerp(qa,a.localRotation,blend);
            b.localRotation=Quaternion.Slerp(qb,b.localRotation,blend);
            c.localRotation=Quaternion.Slerp(qc,c.localRotation,blend);
        }
        void Contacts(){
            var id=director?.Line?.id;
            float u=director?director.Progress:0;
            float Ramp(float a,float z)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,z,u));
            V D(float x,float y,float z)=>transform.TransformDirection(new V(x,y,z));
            var head=performer.Bone(H.Head);
            if(seated && (id=="18" && role==2 || id=="27" && role==1)){
                float lean=id=="18"?60:56*Ramp(.04f,.16f)*(1-Ramp(.3f,.45f));
                performer.Bone(H.Spine).Rotate(transform.right,lean,Space.World);
            }
            if(role==1 && seated){
                var hips=bones[0].position;
                Reach(true,hips+D(.087f,.099f,.311f),new V(.9f,-.41f,-.3f),1);
                Reach(false,hips+D(-.087f,.099f,.311f),new V(-.9f,-.41f,-.3f),1);
                Palm(true,D(-.11f,-.18f,1),1);Palm(false,D(.11f,-.18f,1),1);
            }
            if(role==0 && id=="49"){
                float w=id=="49"?Ramp(0,.14f):1-Ramp(.17f,.68f);
                Arm(head.position+D(.151f,-.045f,.17f),D(.54f,-1,.78f),D(-.54f,.80f,-.19f),D(0,0,-1),w,.32f);
                head.Rotate(transform.right,w*(12+2*Mathf.Sin(Time.time*11)),Space.World);
            }
            if(role==2 && id=="18"){
                if(u<.25f){
                    Arm(new V(-.917f,.481f,-1.113f)+V.up*.065f*Ramp(.13f,.24f),D(1,-1,.2f),
                        new V(.85f,-.58f,.33f),V.forward,Ramp(0,.1f),.65f);
                }else{
                    var mark=V.Lerp(new V(.47f,.938f,1.734f),new V(.472f,.8785f,2.152f),Ramp(.27f,.55f));
                    Arm(mark+new V(.054f,.063f,-.084f),D(1,-1,-.3f),new V(-.42f,-.33f,1),V.left,1-Ramp(.52f,.70f),.36f);
                }
            }
            if(role==1 && id=="27"){
                float w=Ramp(.04f,.20f)*(1-Ramp(.60f,.80f));
                float a=Ramp(.29f,.49f);
                var lips=(performer.Eye.position+performer.Bone(H.RightEye).position)*.5f+head.TransformDirection(new V(0,-.034f,.028f));
                var aim=V.Lerp(new V(-.835f,.486f,-1.176f),lips,a);
                var dir=V.Slerp(D(.39f,-1.46f,1),D(-.30f,.93f,-.19f),a).normalized;
                Arm(aim-dir*.111f,D(.83f,-1,.13f),dir,D(0,0,-1),w,-1);
                var tip=performer.Bone(H.RightIndexDistal);
                var wrist=performer.Bone(H.RightHand);
                var point=tip.position+(tip.position-tip.parent.position).normalized*.016f;
                wrist.rotation=Quaternion.Slerp(wrist.rotation,Quaternion.FromToRotation(point-wrist.position,aim-wrist.position)*wrist.rotation,w);

            }
        }
        void OnDisable()
        {
            if(graph.IsValid())graph.Destroy();
            if(upper)Destroy(upper);
            if(performer)performer.playingClip=false;
        }
    }
}
