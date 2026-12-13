using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace M2
{
    [Serializable] public class MixSheet {public Track[] tracks;}
    [Serializable] public class Track {public string id,path;public int[] loop;public float db;public bool music;}

    // Kept as native PCM16 outside Resources: neither the audio importer nor the
    // output device gets to round an original source-frame loop boundary.
    public sealed class LabScore : MonoBehaviour
    {
        public sealed class Wave
        {
            readonly byte[] bytes;
            readonly int offset,stride;
            public readonly int hz,first,end,overlap;
            public Wave(string path,Track t,bool external=false)
            {
                if(new FileInfo(path).Length>256L*1024*1024)throw new InvalidDataException("WAV exceeds 256 MiB");
                bytes=File.ReadAllBytes(path);
                using var f=new BinaryReader(new MemoryStream(bytes));
                if(f.ReadUInt32()!=0x46464952)throw new InvalidDataException("RIFF");
                f.ReadUInt32();
                if(f.ReadUInt32()!=0x45564157)throw new InvalidDataException("WAVE");
                int frames=0;
                while(f.BaseStream.Position+8<=bytes.Length)
                {
                    uint id=f.ReadUInt32(),size=f.ReadUInt32();
                    long next=f.BaseStream.Position+size;
                    if(next>bytes.Length)throw new InvalidDataException("Truncated WAV");
                    if(id==0x20746d66)
                    {
                        if(f.ReadInt16()!=1)throw new InvalidDataException("Use integer PCM");
                        int channels=f.ReadUInt16();hz=f.ReadInt32();f.ReadInt32();stride=f.ReadUInt16();
                        if(f.ReadUInt16()!=16 || channels<1 || channels>2 || stride!=channels*2 || hz<16000 || hz>192000)
                            throw new InvalidDataException("Use PCM16 mono or stereo");
                    }
                    if(id==0x61746164 && stride>0){offset=(int)f.BaseStream.Position;frames=(int)size/stride;break;}
                    f.BaseStream.Position=next+(size&1);
                }
                if(frames<2)throw new InvalidDataException("No samples");
                if(!external && t.loop.Length==2){first=t.loop[0];end=t.loop[1];}
                else
                {
                    first=t.music?0:-1;end=frames;
                    if(t.music)overlap=Math.Min(frames/4,hz*(external?1:2));
                }
                if(end>frames || end<=first)throw new InvalidDataException("Loop outside WAV");
            }
            float Sample(int i,int channel)
            {
                int p=offset+i*stride+(stride==2?0:channel*2);
                return (short)(bytes[p]|(bytes[p+1]<<8))*(1f/32768);
            }
            public float Read(double cursor,int channel)
            {
                int i=(int)cursor;
                float a=Sample(i,channel);
                int j=i+1<end?i+1:first<0?i:first;
                float x=a+(Sample(j,channel)-a)*(float)(cursor-i);
                if(overlap>0 && i>=end-overlap)
                {
                    int k=i-end+overlap;
                    x+=(Sample(k,channel)-x)*((float)k/overlap);
                }
                return x;
            }
        }

        // Main thread changes targets. Only the audio thread advances cursors.
        sealed class Part
        {
            public Wave wave;
            public Track track;
            public volatile float target,fade;
            public volatile int generation;
            public float level;
            public int observed,wraps;
            public volatile float peak;
            public double frame;
            public float gain;
            public bool Active=>target>0;
            public void Start(float ramp,float db=0)
            {
                fade=ramp;target=gain*Mathf.Pow(10,db*.05f);
                Interlocked.Increment(ref generation);
            }
            public void Stop(float ramp){fade=ramp;target=0;}
            public void Mix(float[] buffer,int channels,int rate,float duck)
            {
                if(observed!=generation)
                {
                    observed=generation;frame=0;level=0;
                }
                float goal=target;
                if(level<=0 && goal<=0 || frame>=wave.end)return;
                float step=gain/Math.Max(1f,fade*rate);
                double speed=(double)wave.hz/rate;
                float scale=track.music?duck:1;
                float max=peak;
                for(int i=0;i<buffer.Length;i+=channels)
                {
                    level=goal>level?Math.Min(goal,level+step):Math.Max(goal,level-step);
                    if(level==0 && goal==0)break;
                    float left=wave.Read(frame,0)*level*scale;
                    float right=wave.Read(frame,1)*level*scale;
                    if(channels==1)buffer[i]+=(left+right)*.5f;
                    else {buffer[i]+=left;buffer[i+1]+=right;}
                    max=Math.Max(max,Math.Max(Math.Abs(left),Math.Abs(right)));
                    frame+=speed;
                    if(frame>=wave.end)
                    {
                        if(wave.first<0){level=0;break;}
                        frame-=wave.end-wave.first-wave.overlap;
                        wraps++;
                    }
                }
                peak=max;
            }
        }
        readonly Dictionary<string,Part> parts=new();
        readonly List<(float at,string key,bool stop)> events=new();
        Part[] mix;
        Part custom;
        public string Theme {get;private set;}
        Sequence s;
        int rate;
        AudioClip silence;
        volatile bool speech,night;
        bool measure;
        double musicEnergy;
        long musicSamples;
        public (double energy,long samples) MusicMeter()=>
            (Volatile.Read(ref musicEnergy),Interlocked.Read(ref musicSamples));
        public volatile float duck=1;
        string folder,overrideName;
        long stamp;
        Task<Wave> loading;
        float poll;
        string loadingId;
        public void Init(Sequence seq)
        {
            s=seq;rate=AudioSettings.outputSampleRate;
            var sheet=JsonUtility.FromJson<MixSheet>(Resources.Load<TextAsset>("Canon/mix").text);
            string root=Application.isEditor?Application.dataPath+"/../../assets/audio/original_game":Application.dataPath+"/Sound";
            foreach(var t in sheet.tracks)
            {
                var wave=new Wave(Path.Combine(root,t.path),t);
                parts.Add(t.id,new Part {wave=wave,track=t,gain=Mathf.Pow(10,t.db*.05f)});
                if(t.music)Debug.Log($"S2 PCM {t.id} hz={wave.hz} first={wave.first} end={wave.end} overlap={wave.overlap}");
            }
            mix=new List<Part>(parts.Values).ToArray();
            measure=seq.Smoke;
            if(measure)
            {
                foreach(var p in mix)
                {
                    if(p.wave.first<0)continue;
                    var check=new Part {wave=p.wave,track=p.track,gain=1,level=1,target=1,frame=p.wave.end-8};
                    var samples=new float[64];
                    check.Mix(samples,2,p.wave.hz,1);
                    int expected=p.wave.first+p.wave.overlap;
                    if(check.wraps!=1 || check.frame!=expected+24 ||
                        Math.Abs(samples[16]-p.wave.Read(expected,0))>.00001f)
                        throw new InvalidDataException("Native loop "+p.track.id);
                    Debug.Log($"S2 LOOP {p.track.id} {p.wave.end-1}->{expected} passed");
                }
            }
            folder=Path.GetFullPath(Application.dataPath+"/../CustomBGM");
            var channel=gameObject.AddComponent<AudioSource>();
            silence=AudioClip.Create("Score bus",rate,2,rate,false);
            channel.clip=silence;channel.spatialBlend=0;channel.loop=true;channel.priority=1;channel.Play();
        }
        void OnAudioFilterRead(float[] data,int channels)
        {
            if(mix==null || rate==0)return;
            float seconds=(float)data.Length/(channels*rate);
            float target=speech?(night?.66f:.435f):1;
            duck=target+(duck-target)*(float)Math.Exp(-seconds/(speech?.065:night?.38:1.04));
            foreach(var part in mix)if(part.track.music)part.Mix(data,channels,rate,duck);
            Volatile.Read(ref custom)?.Mix(data,channels,rate,duck);
            if(measure){
                double sum=0;
                foreach(float sample in data)sum+=sample*sample;
                musicEnergy+=sum;
                musicSamples+=data.Length;
            }
            foreach(var part in mix)if(!part.track.music)part.Mix(data,channels,rate,duck);
        }
        public void LogPeaks()
        {
            foreach(var p in mix)
                Debug.Log($"S2 BUS {p.track.id} plays={p.generation} peak={p.peak:F6} wraps={p.wraps}");
        }
        void OnDestroy(){if(silence)Destroy(silence);}
        float release,decision,stepEnd;
        public void Step(){parts["footsteps"].Start(.02f,-5);stepEnd=Time.time+.38f;}
        public void Fx(string key)
        {
            var p=parts[key];p.Start(.004f);
        }
        void Bed(string id,bool on,float fade=.42f)
        {
            var p=parts[id];
            if(on && !p.Active)p.Start(fade);
            else if(!on && p.Active)p.Stop(fade);
        }
        void Music(string id)
        {
            if(Theme==id)return;
            if(Theme!=null)parts[Theme].Stop(id==null?.16f:1.5f);
            custom?.Stop(.55f);stamp=0;poll=0;
            Theme=id;
            if(id!=null)parts[id].Start(1.5f);
        }
        void CheckExternal()
        {
            if(loading!=null)
            {
                if(!loading.IsCompleted)return;
                if(loading.IsFaulted)Debug.LogWarning("CustomBGM: "+loading.Exception.GetBaseException().Message);
                else if(Theme==loadingId)
                {
                    var p=parts[Theme];
                    var next=new Part{wave=loading.Result,track=p.track,gain=Theme=="worldline_0571015"?.50f:p.gain};
                    next.Start(.6f);
                    Volatile.Write(ref custom,next);
                    p.Stop(.6f);
                    Debug.Log("S2 external "+Theme);
                }
                loading=null;
            }
            if(Theme==null || Time.unscaledTime<poll)return;
            poll=Time.unscaledTime+1;
            var file=Path.Combine(folder,Theme+".wav");
            long changed=File.Exists(file)?File.GetLastWriteTimeUtc(file).Ticks:0;
            if(changed==stamp && overrideName==Theme)return;
            stamp=changed;overrideName=Theme;
            if(changed==0)
            {
                if(custom!=null && custom.Active){custom.Stop(.6f);parts[Theme].Start(.6f);Debug.Log("M3 restored "+Theme);}
                return;
            }
            var track=parts[Theme].track;
            loadingId=Theme;
            loading=Task.Run(()=>new Wave(file,track,true));
        }
        void Queue(string id,float when,bool stop=false)=>events.Add((when,id,stop));
        public void Cue(string id)
        {
            events.Clear();
            if(id==null)return;
            switch(id)
            {
                case "01":Fx("lab_door");Queue("footsteps",.3f);Queue("footsteps",.85f,true);break;
                case "13":Fx("cloth");break;
                case "18":Fx("cloth");Queue("banana_break",.165f);Queue("banana_break",.24f,true);Queue("microwave_door",.68f);break;
                case "19":
                    Fx("phone_open");for(int i=0;i<4;i++)Queue("phone_key",.39f+i*.052f);
                    Queue("microwave_key",.69f);Queue("phone_send",.78f);break;
                case "20":Fx("crt_discharge");break;
                case "22":Fx("timer_done");Queue("microwave_door",.58f);break;
                case "24":Fx("gel");Queue("gel",.065f,true);break;
                case "28":Queue("phone_vibrate",.54f);Queue("phone_sms",.72f);Queue("phone_open",.86f);break;
                case "29":case "58":Fx("phone_inbox");break;
                case "31":Fx("phone_close");break;
                case "34":case "59":Fx("cloth");break;
                case "43":Fx("phone_open");break;
                case "47":Fx("phone_send");Queue("microwave_key",.32f);break;
                case "47B":Fx("ui_back");Fx("phone_close");break;
                case "48":Fx("arc_surge");Queue("crt_discharge",.44f);break;
                case "55":Fx("phone_open");Queue("phone_inbox",.34f);break;
                case "56":Queue("phone_vibrate",.82f);break;
                case "57":Fx("phone_ring");Queue("phone_ring",.38f,true);Queue("phone_open",.41f);break;
            }
        }
        public void ResetMix()
        {
            events.Clear();
            release=0;speech=false;
            foreach(var part in mix)if(!part.track.music)part.Stop(.1f);
        }
        void LateUpdate()
        {
            if(!s || s.menu==Menu.Pause || s.history)return;
            if(stepEnd>0 && Time.time>=stepEnd){parts["footsteps"].Stop(.12f);stepEnd=0;}
            string id=s.Line?.id;
            int n=id==null?0:(id[0]-'0')*10+id[1]-'0';
            bool title=s.menu is Menu.Title or Menu.Help;
            bool branch=s.state.route=="B",ending=s.state.route=="A";
            // The shift marks route A at the light change. Crossfade there,
            // keeping an audible bed under the heartbeat on both sides of the cut.
            night=!title && (branch || ending || n>=37);
            if(s.Line!=null && s.voices[s.Line.who].isPlaying)release=Time.time+(night?.16f:1.26f);
            speech=Time.time<release && !title;
            Music(title?"title":branch?"branch_b":ending?"worldline_0571015":
                n<17?"summer_afternoon":n<37?"dusk_gel_banana":"midnight_loto6");
            CheckExternal();
            if(Theme!=null && parts[Theme].Active)
            {
                float db=(!branch && n>=22 && n<28)?-6:n>=32 && n<=36?-3:s.shifting?-5:
                    id=="49"?-3:n>=37 && n<=41 || n==57?-1:0;
                parts[Theme].target=parts[Theme].gain*Mathf.Pow(10,.05f*db);
            }
            Bed("street",id=="01" && s.Progress<.68f);
            Bed("cicadas",Theme=="summer_afternoon",1.3f);
            if(parts["cicadas"].Active)parts["cicadas"].target=parts["cicadas"].gain*(.83f+.08f*Mathf.Sin(Time.time*.684f)+.09f*Mathf.Sin(Time.time*.315f));
            Bed("fan_day",Theme is "summer_afternoon" or "dusk_gel_banana",1.65f);
            Bed("fan_night",!title && !s.shifting && (n>=37 && n!=49 || branch || ending),1.65f);
            Bed("timer_reverse",id=="14");
            Bed("crt_static",id is "15" or "37" or "45");
            Bed("microwave_hum",id=="19" && s.Progress>.72f || id is "20" or "21" or "47" or "48");
            Bed("microwave_arc",id is "20" or "21" or "48" || id=="47" && s.Progress>.72f,.12f);
            if(s.shifting && s.warpTime>3.32f)parts["reading_steiner"].Stop(.86f);
            decision=s.Phone==Page.Draft?decision+Time.deltaTime:0;
            Bed("heartbeat",s.Phone==Page.Draft && decision<7 || id=="49" && !s.shifting,1.1f);
            Bed("nixie_roll",s.shifting && s.warpTime<3.36f,.055f);
            if(s.Phone!=Page.Closed || s.shifting)return;
            for(int i=events.Count-1;i>=0;i--)
            {
                var e=events[i];if(s.Progress<e.at)continue;
                if(e.stop)parts[e.key].Stop(.095f);else Fx(e.key);
                events.RemoveAt(i);
            }
        }
    }
}