using System.Collections.Generic;
using UnityEngine;
namespace M2 {
 public sealed partial class Sequence {
    readonly Dictionary<string,AudioClip> revisions=new();
    AudioClip Edited(string id,AudioClip clip){
        if(!clip || id is not ("02" or "06" or "09" or "23" or "27" or "34" or "38" or "43" or "49"))return clip;
        if(revisions.TryGetValue(id,out var cached))return cached;
        int hz=clip.frequency,ch=clip.channels;
        float[] data=new float[clip.samples*ch];
        if(!clip.GetData(data,0))return clip;
        int At(float sec)=>Mathf.Clamp(Mathf.RoundToInt(sec*hz),0,clip.samples)*ch;
        void Gain(float start,float end,float db){
            int a=At(start),b=At(end);
            for(int i=a;i<b;i++){
                float mix=Mathf.Clamp01(Mathf.Min(i-a,b-i)/(.046f*hz*ch));
                float x=data[i]*Mathf.Lerp(1,Mathf.Pow(10,.05f*db),mix);
                data[i]=Mathf.Clamp(x,-.95f,.95f);
            }
        }
        var result=new List<float>(data.Length);
        int cursor=0;
        // Edit only within measured gaps. Keep the original PCM and lip analyser in sync.
        void Gap(float start,float end,float silence=0){
            int a=At(start),b=At(end),fade=At(.004f);
            for(int i=0;i<fade;i++){
                if(a>i)data[a-1-i]*=(float)i/fade;
                if(b+i<data.Length)data[b+i]*=(float)i/fade;
            }
            for(int i=cursor;i<a;i++)result.Add(data[i]);
            for(int i=0;i<At(silence);i++)result.Add(0);
            cursor=b;
        }
        switch(id){
            case "02":Gain(.95f,1.66f,-2);Gap(0,.78f);Gap(1.73f,2.01f);Gap(3.60f,3.8f);break;
            case "06":case "34":
                for(int i=ch;i<data.Length;i++)data[i]=.68f*data[i]+.32f*data[i-ch];
                if(id=="06"){Gain(1.37f,2.67f,-2.7f);Gap(4.12f,4.32f);Gap(6.32f,6.6f);}
                else {Gain(2.42f,2.88f,-3);Gain(8.09f,8.48f,-3);Gap(1.81f,2.42f);Gap(8.53f,9.03f);}
                break;
            case "09":Gain(4.98f,5.67f,9);break;
            case "23":Gap(0,1.97f);Gap(2.71f,3.58f);Gap(5.2f,5.7f);break;
            case "27":Gap(2.39f,2.39f,1.06f);break;
            case "38":Gap(7.23f,7.58f);Gap(8.22f,8.84f);Gap(9.63f,9.94f);break;
            case "43":
                Gain(4.64f,6.56f,-2);Gain(7.22f,7.9f,1);Gain(9.05f,9.91f,-3);
                Gap(5.46f,5.46f,.215f);Gap(6.076f,6.076f,.215f);
                Gap(6.65f,7.16f);Gap(7.97f,8.13f);Gap(8.86f,8.92f);break;
            case "49":Gain(0,.97f,-2);break;
        }
        for(int i=cursor;i<data.Length;i++)result.Add(data[i]);
        var edit=AudioClip.Create(id,result.Count/ch,ch,hz,false);
        edit.SetData(result.ToArray(),0);
        revisions.Add(id,edit);return edit;
    }
    void OnDestroy(){foreach(var clip in revisions.Values)Destroy(clip);}
 }
}