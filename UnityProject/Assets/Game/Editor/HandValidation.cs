using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;

namespace M2 {
    public static partial class StageZero {
        static bool Review=>Environment.GetEnvironmentVariable("HAND_REVIEW")=="1";
        static IEnumerator review;
        static void Check(bool ok,string what){
            if(!ok)throw new InvalidOperationException(what);
        }
        static void Photo(string name){
            Canvas.ForceUpdateCanvases();
            foreach(var cam in Camera.allCameras)if(cam.targetTexture==story.prop.LCD)cam.Render();
            lab.lens.Render();
            var prev=RenderTexture.active;RenderTexture.active=target;
            rgb.ReadPixels(new Rect(0,0,W,H),0,0,false);RenderTexture.active=prev;
            File.WriteAllBytes(Path.Combine(Folder,name+".jpg"),rgb.EncodeToJPG(90));
            var m=lab.actors[2];
            if(name.StartsWith("18_")){
                var pick=story.prop.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Pick_Fresh");
                var finger=m.Bone(HumanBodyBones.RightIndexDistal);
                var banana=pick.GetComponentInChildren<Renderer>();
                Debug.Log($"CONTACT {name} fruit={banana.bounds} index={finger.position:F4} mid={m.Bone(HumanBodyBones.RightMiddleDistal).position:F4}");
            }
            if(name is "13_082" or "14_187" or "41_148" or "41_289" or "54_127" or "60_145"){
                var t=lab.lens.transform;
                var pos=t.position;var rot=t.rotation;var fov=lab.lens.fieldOfView;
                t.position=new Vector3(-.72f,.81f,-2.62f);
                t.LookAt(new Vector3(-1.48f,.45f,-1.27f));
                lab.lens.fieldOfView=48;
                Photo("seat"+name);
                t.SetPositionAndRotation(pos,rot);lab.lens.fieldOfView=fov;
            }
            var r=story.prop.transform.Find("H04_FlipPhone_Hero_v03(Clone)");
            Debug.Log($"REVIEW {name} hip={m.Bone(HumanBodyBones.Hips).position:F3} wrist={m.Bone(HumanBodyBones.RightHand).position:F3} phone={r.gameObject.activeSelf} screen={story.DisplayPhone} mouth={lab.actors[story.Line.who].mouth:F3}");
        }
        static IEnumerator ReviewTakes(){
            var samples=("06:48,152,229,304 11:22,66,119,189,238 12:39,80,123,170 13:15,42,81,132,165,208,234 14:29,113,187 15:18,82,163,228 "+
                "17:247 18:12,18,24,31,36,45,57,72,93,136 19:3,45,60,101,201 20:40,97,135 21:38,114 22:123,172 23:17,52 "+
                "27:45,57,87,98,105,114,134,176 28:202,260 29:35,133 30:54 36:222 37:3,63 41:26,47,146,224,261,288 42:18,67 "+
                "43:45,101,167,210,270,352 45:123 46:36,181 47B:21,57,122 47:21,63,109,144 48:81,163 49:29,94,152 50:24 "+
                "54:28,55,125,179,226,275 55:34,88,123,194,249 57:91 58:36,117,185,276,425 60:33,66,143,203,260,295 63:245 64:12,27,64,96,124")
                .Split(' ').ToDictionary(x=>x.Split(':')[0],x=>x.Split(':')[1].Split(',').Select(int.Parse).ToArray());
            var selected=Environment.GetEnvironmentVariable("HAND_IDS")?.Split(',');
            Time.captureFramerate=10;
            foreach(string id in story.script.Keys){
                if(selected!=null && !selected.Contains(id))continue;
                if(id=="47" && story.state.route=="B"){
                    story.Begin("50B");story.Next();Check(story.menu==Menu.Result,"B result");
                    story.Activate(0);Check(story.Phone==Page.Draft,"B replay");story.Choose(1);
                }else if(id=="47B" && story.AtCall){
                    story.Next();
                    for(int i=0;i<8;i++)yield return null;
                    Check(story.Phone==Page.Draft && story.prop.raised>.95f,"decision");
                    Photo("46_draft");
                    for(int i=0;i<2;i++)Check(story.prop.PhoneKey(lab.lens.WorldToScreenPoint(story.prop.OptionPoint(i)))==i+1,"button "+i);
                    story.Choose(2);
                }else if(id=="50" && story.Line?.id=="49"){
                    story.Next();Check(story.shifting,"shift");
                    for(int i=1;i<=65 && story.shifting;i++){
                        yield return null;
                        if(i==10 || i==28 || i==45)Photo("49_warp"+i);
                    }
                    Check(story.Number=="0.571015" && story.prop.board.text=="","worldline");
                }else if(story.Line?.next==id)story.Next();
                else story.Begin(id);
                Check(story.Line?.id==id && story.HandLens && lab.actors.All(a=>a.hand.Active),"missing "+id);
                Time.captureFramerate=id=="27"?30:10;
                float mouth=0;
                int j=0;
                samples.TryGetValue(id,out var keys);
                do{
                    yield return null;
                    Compare();frame++;
                    mouth=Mathf.Max(mouth,lab.actors[story.Line.who].mouth);
                    int f=1+Mathf.RoundToInt(story.TakeAge*30);
                    if(keys!=null && j<keys.Length && f>=keys[j]){
                        Photo(id+"_"+f.ToString("D3"));j++;
                    }
                }while(story.TakeAge<(keys==null?1.85f:story.Duration+.55f));
                Debug.Log($"REVIEW LINE {id} mouth={mouth:F3} maxmm={deviations.Max():F5}");
                Check(mouth>.08f,"lip sync "+id);
            }
            Check(deviations.Max()<=.5f,"joint drift "+deviations.Max());
            story.Begin(null);
            for(int i=0;i<10;i++)yield return null;
            Check(lab.actors.All(a=>!a.hand.Active),"release");
            Debug.Log($"REVIEW PASS frames={frame} mm="+string.Join(",",deviations));
        }
    }
}
