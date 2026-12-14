using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UniVRM10;
using H=UnityEngine.HumanBodyBones;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;

namespace M1
{
    // FK01 is evaluated relative to the avatar's bind frame, not its Humanoid muscle limits.
    public sealed class HandTake
    {
        const int Count=54;
        readonly Performer actor;
        readonly Transform[] bones=new Transform[Count];
        readonly Q[] bind=new Q[Count], basis=new Q[Count], source=new Q[Count], pose=new Q[Count];
        readonly Dictionary<string,float> face=new();
        readonly Dictionary<string,float> from=new();
        readonly List<string> names=new();
        readonly List<ExpressionKey> expressions=new();
        readonly List<bool> lip=new();
        readonly V[] restOffset=new V[Count];
        readonly V shiftBasisX,shiftBasisY,shiftBasisZ;
        V offset;
        V previousMark;
        bool newMark;
        float[] data;
        string[] channels;
        int fps,frames,width;
        float alpha;
        public bool Active=>data!=null;
        public float Lid {get;private set;}
        public float Left {get;private set;}
        public float Right {get;private set;}
        public HandTake(Performer performer)
        {
            actor=performer;
            var root=actor.Bone(H.Hips).parent;
            V Axis(V v)=>root.InverseTransformVector(actor.transform.TransformVector(v));
            shiftBasisX=Axis(V.right);shiftBasisY=Axis(V.up);shiftBasisZ=Axis(V.forward);
            for(int i=0;i<Count;i++){
                var bone=actor.Bone(Id(i));
                bones[i]=bone;
                bind[i]=bone.localRotation;
                restOffset[i]=bone.localPosition;
                basis[i]=Q.Inverse(actor.transform.rotation)*bone.rotation;
            }
        }
        static readonly string[] core={"hips","spine","chest","upperChest","neck","head"};
        static readonly string[] limb={"UpperLeg","LowerLeg","Foot","Toes","Shoulder","UpperArm","LowerArm","Hand"};
        static readonly string[] digits={"Thumb","Index","Middle","Ring","Little"};
        static readonly string[] joints={"Proximal","Intermediate","Distal"};
        static string Name(int i,bool unity)
        {
            if(i<6)return core[i];
            if(i>=52)return i==52?"leftEye":"rightEye";
            string side=i<29?"left":"right";
            int j=(i-6)%23;
            if(j<8)return side+limb[j];
            j-=8;
            return side+digits[j/3]+(!unity && j<3?new[]{"Metacarpal","Proximal","Distal"}[j]:joints[j%3]);
        }
        static H Id(int i)=>Enum.Parse<H>(Name(i,true),true);
        static string Label(BinaryReader r){
            var s=new StringBuilder();
            byte b;
            while((b=r.ReadByte())!=0)s.Append((char)b);
            return s.ToString();
        }
        void Read(TextAsset file,int role,float seconds)
        {
            var bytes=file.bytes;
            using var stream=new MemoryStream(bytes);
            using var r=new BinaryReader(stream);
            if(Encoding.ASCII.GetString(r.ReadBytes(4))!="FK01" || r.ReadInt32()!=role)throw new InvalidDataException(file.name);
            fps=r.ReadInt32();frames=r.ReadInt32();
            int k=r.ReadInt32();
            if(fps!=30 || frames<2 || frames>3600 || k<1 || k>64 || Mathf.Abs(r.ReadSingle()-seconds)>.04f)
                throw new InvalidDataException("Stale take "+file.name);
            for(int i=0;i<Count;i++)if(Label(r)!=Name(i,false))throw new InvalidDataException("Bone "+i);
            channels=new string[k];
            for(int i=0;i<k;i++){
                string n=channels[i]=Label(r);
                if(face.ContainsKey(n))continue;
                face[n]=from[n]=0;
                if(n is "Blink" or "BlinkLeft" or "BlinkRight")continue;
                names.Add(n);
                expressions.Add(ExpressionKey.CreateCustom(n));
                lip.Add(n.StartsWith("Lip",StringComparison.Ordinal) || n is "KPress" or "KClench" or "KGasp" or
                    "KFrown" or "KHalfSmile" or "KSmileLip" or "KTremble" or "KCry" or "CornersUp" or "CornersDown" or "Crooked");
            }
            width=3+Count*4+k;
            var samples=new float[frames*width];
            if(stream.Length-stream.Position!=samples.Length*4)throw new InvalidDataException("Frame size");
            Buffer.BlockCopy(bytes,(int)stream.Position,samples,0,samples.Length*4);
            data=samples;
        }
        public void Start(string path,int role,float seconds,V pelvis)
        {
            bool outgoing=Active;
            if(outgoing){
                foreach(var n in names)actor.model.Runtime.Expression.SetWeight(ExpressionKey.CreateCustom(n),0);
            }
            data=null;
            var asset=path==null?null:Resources.Load<TextAsset>(path+"/"+actor.name);
            if(asset){
                try{Read(asset,role,seconds);}
                catch(Exception e){Debug.LogException(e);}
                finally{Resources.UnloadAsset(asset);}
            }
            exiting=outgoing && !Active;
            fade=0;
            if(!Active && !exiting)return;
            for(int i=0;i<Count;i++)source[i]=bones[i].localRotation;
            offset=bones[0].localPosition-pelvis;
            // A whole-room blocking cut (18) is baked into the outgoing pelvis.
            // Never replay that translation and turn on top of a new stage mark.
            newMark=(actor.transform.position-previousMark).sqrMagnitude>.16f || offset.sqrMagnitude>1f;
            if(exiting && newMark)exiting=false;
            foreach(var pair in face)from[pair.Key]=outgoing?pair.Value:0;
        }
        bool exiting;
        float fade;
        public void Release(){
            if(!exiting)return;
            fade+=Time.deltaTime;
            float w=Mathf.SmoothStep(0,1,fade/.22f);
            for(int i=0;i<Count-2;i++)bones[i].localRotation=Q.Slerp(source[i],bones[i].localRotation,w);
            bones[0].localPosition+=offset*(1-w);
            exiting=w<1;
        }
        Q Rotation(int index)=>new Q(data[index],data[index+1],data[index+2],data[index+3]);
        public void Apply(float age,V pelvis)
        {
            float frame=Mathf.Clamp(age*fps,0,frames-1);
            int i=Mathf.Min((int)frame,frames-2);
            int a=i*width;
            float t=frame-i;
            alpha=Mathf.SmoothStep(0,1,age/.2f);
            float At(int j)=>Mathf.Lerp(data[j],data[j+width],t);
            previousMark=actor.transform.position;
            bones[0].localPosition=pelvis+V.Lerp(offset,shiftBasisX*At(a)+shiftBasisY*At(a+1)+shiftBasisZ*At(a+2),newMark?1:alpha);
            a+=3;
            for(int j=0;j<Count;j++,a+=4){
                var q=Q.Slerp(Rotation(a),Rotation(a+width),t);
                bool support=j==0 || j>=6 && j<=9 || j>=29 && j<=32;
                pose[j]=Q.Slerp(source[j],bind[j]*Q.Inverse(basis[j])*q*basis[j],newMark && support?1:alpha);
                // Restore offsets as well as rotations after Humanoid IK has owned the legs.
                if(j>0)bones[j].localPosition=restOffset[j];
                if(j<Count-2)bones[j].localRotation=pose[j];
            }
            foreach(var n in names)face[n]=from[n]*(1-alpha);
            face["BlinkLeft"]=face["BlinkRight"]=0;
            foreach(string n in channels)face[n]=Mathf.Lerp(from[n],At(a++),alpha);
            Lid=face["Blink"];Left=face["BlinkLeft"];Right=face["BlinkRight"];
        }
        public void Eyes(){
            bones[52].localRotation=pose[52];bones[53].localRotation=pose[53];
        }
        public void Expressions(float free){
            for(int i=0;i<names.Count;i++){
                string n=names[i];
                // Okabe's corner controls are independent of his vowel aperture.
                float weight=lip[i]?(actor.name=="Okabe"?.62f+.38f*free:free):n.StartsWith("Lid",StringComparison.Ordinal) || n.EndsWith("Eyes",StringComparison.Ordinal) ||
                    n is "KFocus" or "KDefiant" or "KAstonished" or "KBashful" or "KFury" or "KSmile" or "KHurt" or "KTerror"?1-Lid:1;
                actor.model.Runtime.Expression.SetWeight(expressions[i],face[n]*weight);
            }
        }
    }
}
namespace M2
{
    public sealed partial class Sequence
    {
        public float TakeAge=>age;
        [Serializable] class LensPlan{public LensKey[] keys;}
        [Serializable] class LensKey{public int f,role;public float x,y,z,aimX,aimY,aimZ,fov;}
        LensKey[] lensKeys;
        public static string HandPath(string id){
            int n=int.Parse(id.Substring(0,2));
            string lane=n<17?"summer":n<37?"dusk":n<47?"night":"endings";
            return "Canon/Hand/"+lane+"/"+id;
        }
        void HandCue(string id){
            string path=null;
            lensKeys=null;
            if(id!=null){
                path=HandPath(id);
                var cam=Resources.Load<TextAsset>(path+"/camera");
                if(cam){
                    lensKeys=JsonUtility.FromJson<LensPlan>(cam.text).keys;
                    Resources.UnloadAsset(cam);
                }
            }
            for(int i=0;i<bodies.Length;i++)bodies[i].StartHand(path,i,Duration);
        }
        public bool HandLens=>lensKeys!=null && !shifting;
        bool HandCamera(){
            if(!HandLens)return false;
            float f=1+age*30;
            int j=0;
            while(j+1<lensKeys.Length && lensKeys[j+1].f<=f)j++;
            var a=lensKeys[j];var b=lensKeys[Math.Min(j+1,lensKeys.Length-1)];
            int index=2+a.role;
            if(lab.Shot!=index)lab.Select(index);
            float u=b.role==a.role?Mathf.SmoothStep(0,1,Mathf.InverseLerp(a.f,b.f,f)):0;
            var pos=V.Lerp(new V(a.x,a.y,a.z),new V(b.x,b.y,b.z),u);
            var aim=V.Lerp(new V(a.aimX,a.aimY,a.aimZ),new V(b.aimX,b.aimY,b.aimZ),u);
            View(index,pos,aim,Mathf.Lerp(a.fov,b.fov,u));
            lab.focus[index]=V.Distance(pos,aim);
            return true;
        }
    }
}
