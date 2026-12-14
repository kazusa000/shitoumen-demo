using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using M1;
using UnityEngine;
using UnityEngine.InputSystem;

namespace M2
{
    [Serializable] public class Beat
    {
        public string id,motion,face,sound,text,next,ja;
        public string[] listeners;
        public KeyframeCue[] keys;
        public float seconds;
        public int who,shot,look,time;
    }
    [Serializable] public class Script { public Beat[] lines; }
    public enum Page { Closed, Mail, Reply, Draft, Ring, Talking }
    [Serializable] public class Record
    {
        public string id,route="";
        public int shot,light;
        public Page page;
        public bool called,automatic,held;
        public int clues;
        public Vector3 point,forward;
        public List<string> log=new();
    }

    [DefaultExecutionOrder(600)]
    public sealed partial class Sequence : MonoBehaviour
    {
        public LabPlay lab;
        public Record state=new();
        [NonSerialized] public Dictionary<string,Beat> script;
        public Beat Line => !string.IsNullOrEmpty(state.id) ? script[state.id] : null;
        public Page Phone=>state.page;
        public bool Busy=>MenuOpen || Phone!=Page.Closed || Line!=null || history || shifting || (prop && (prop.inspect || prop.sample!=0));
        public bool history,auto,fast,shifting;
        public int offset;
        public float warpTime;
        public string Number=>state.route=="A"?"0.571015":"0.571024";
        public string[] names={"冈部伦太郎","牧濑红莉栖","椎名真由理"};
        public MotionSlots[] bodies;
        public AudioSource[] voices;
        public Instruments prop;
        float age;
        public LabScore score {get; private set;}
        readonly Vector3[] portraitOrigins=new Vector3[3];
        public string SavePath=>Path.GetFullPath(Path.Combine(Application.dataPath,"../UserSettings",
            Application.isEditor && Application.isBatchMode?"canon-v04-test.json":Smoke ? "canon-smoke.json" : Application.isEditor?"canon-editor.json":"canon-slot.json"));

        public void Init(LabPlay play)
        {
            Smoke=!Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(),"-m3-smoke")>=0;
            lab=play;
            var clips=Library();
            script=JsonUtility.FromJson<Script>(Resources.Load<TextAsset>("Canon/script").text).lines.ToDictionary(l=>l.id);
            bodies=lab.actors.Select(a=>a.GetComponent<MotionSlots>()).ToArray();
            voices=lab.actors.Select(a=>a.lips.GetComponent<AudioSource>()).ToArray();
            foreach(var b in bodies)b.Bind(clips);
            foreach(var v in voices){v.spatialBlend=0; v.loop=false;}
            for(int i=0;i<3;i++)portraitOrigins[i]=lab.shots[i+2].transform.position;
            lab.shots[2].Lens.FieldOfView=35;
            lab.shots[3].Lens.FieldOfView=35;
            lab.shots[4].Lens.FieldOfView=38;
            InitStage();
            var bus=new GameObject("PCM / Lab");
            bus.transform.SetParent(transform,false);
            score=bus.AddComponent<LabScore>();score.Init(this);
            lab.hud.Init(this);
            prop=gameObject.AddComponent<Instruments>();
            prop.Init(this);
            prop.Stage();
            Refresh();
        }
        void Refresh()
        {
            lab.hud.Draw();
            prop.Screen();
        }
        void Speak(Beat beat)
        {
            foreach(var v in voices){v.Stop();v.clip=null;}
            if(beat==null)return;
            var source=voices[beat.who];
            source.clip=Edited(beat.id,Resources.Load<AudioClip>("Canon/Voice/"+beat.id));
            Duration=beat.seconds;
            if(source.clip)
            {
                if(source.clip.loadState==AudioDataLoadState.Unloaded)source.clip.LoadAudioData();
                Duration=source.clip.length;
                source.priority=0;
                source.volume=.86f; // Dialogue headroom for the parallel PCM bus.
                source.Play();
            }
        }
        public void Begin(string id,bool restore=false)
        {
            state.id=id;
            state.page=Page.Closed;
            age=0;
            state.held=false;
            Speak(Line);
            Cast(Line);
            HandCue(id);
            insert=false;
            if(Line!=null)
            {
                lab.Select(opening?1:Line.shot);
                if(Line.time>=0 && !restore && (int)lab.lab.activeTime!=Line.time)lab.Period(Line.time);
                if(!restore){state.log.Add(id);}
            }
            else lab.Select(0);
            HandCamera();
            score.Cue(id);
            prop.Arrange();
            Refresh();
        }
        public void StartStory()
        {
            state.route=""; state.called=false;
            Begin("01");
        }
        public void Next()
        {
            if(shifting || history)return;
            if(Phone!=Page.Closed){Choose(1);return;}
            if(Line==null){StartStory();return;}
            if(AtCall){Open(Page.Draft);return;}
            if(Line.next=="clue")
            {
                if(Line.id!="10")state.clues|=1<<((int.Parse(Line.id)-12)/2);
                if(Found==3)Begin("17");else Begin(null);
                return;
            }
            if(Line.id=="49")
            {
                shifting=true;warpTime=0;score.Fx("reading_steiner");
                lab.Select(1);Refresh();return;
            }
            if(Line.next=="end"){fast=false;Begin(null);lab.Select(1);Show(Menu.Result);return;}
            Begin(Line.next);
        }
        public void Open(Page page)
        {
            if(shifting)return;
            if(page!=Page.Closed)
            {
                foreach(var v in voices)v.Pause();
                state.shot=lab.Shot;
                history=false;
            }
            else foreach(var v in voices)v.UnPause();
            if(AtCall)state.held=page==Page.Closed;
            state.page=page;
            score.Fx(page==Page.Closed?"phone_close":"phone_open");
            Refresh();
        }
        public void Choose(int n)
        {
            if(Phone!=Page.Draft || !AtCall){Open(Page.Closed);return;}
            if(n==1){Begin("47");}
            else {state.route="B";Begin("47B");}
        }
        public void Backlog()
        {
            if(shifting || Phone!=Page.Closed)return;
            history=!history; offset=0;
            foreach(var v in voices)if(history)v.Pause();else v.UnPause();
            Refresh();
        }
        public void Save()
        {
            if(shifting)return;
            try {
            var t=lab.shots[0].transform;
            state.automatic=auto;
            state.point=t.position; state.forward=t.forward;
            if(Phone!=Page.Talking)state.shot=lab.Shot;
            state.light=(int)lab.lab.activeTime;
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
            File.WriteAllText(SavePath,JsonUtility.ToJson(state,true));
            lab.hud.Toast("进度已保存");
            } catch(Exception e) when(e is IOException or UnauthorizedAccessException){lab.hud.Toast("无法写入存档目录");}
        }
        public bool Load()
        {
            if(!File.Exists(SavePath)){score.Fx("ui_error");lab.hud.Toast("尚无存档");return false;}
            Record r;
            try { r=JsonUtility.FromJson<Record>(File.ReadAllText(SavePath)); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException)
            {lab.hud.Toast("无法读取存档");return false;}
            if(r==null || r.forward.sqrMagnitude<.1f || !Enum.IsDefined(typeof(Page),r.page) || r.log==null || r.shot<0 || r.shot>=lab.shots.Length ||
                r.light<0 || r.light>2 || r.log.Any(x=>!script.ContainsKey(x)) ||
                (!string.IsNullOrEmpty(r.id) && !script.ContainsKey(r.id)))
            {lab.hud.Toast("存档版本不匹配");return false;}
            Show(Menu.None);
            auto=fast=history=shifting=prop.inspect=false;
            score.ResetMix();
            state=r; auto=r.automatic; bool wasHeld=r.held;var page=r.page;
            lab.Place(r.point,r.forward); lab.Period(r.light);
            Begin(r.id,true); state.held=wasHeld;lab.Select(r.shot);
            if(page!=Page.Closed)Open(page);
            lab.hud.Toast("进度已恢复");return true;
        }
        // Keep the eye line clear of the dialogue pane as retargeted clips bend and turn.
        void LateUpdate()
        {
            Pan();
            if(!HandLens)FrameShot();
            else {
                // A priority change can reach the brain a frame after Cast resets all portrait FOVs.
                // Keep the rendered cut on the same frame as the subtitle and the actor clocks.
                var cam=lab.shots[lab.Shot];
                lab.lens.transform.SetPositionAndRotation(cam.transform.position,cam.transform.rotation);
                lab.lens.fieldOfView=cam.Lens.FieldOfView;
            }
        }
        public void Meter()
        {
            prop.inspect=!prop.inspect;
            Refresh();
        }
        public bool Input(Keyboard k)
        {
            if(MenuOpen){MenuInput(k);return true;}
            if(prop.sample!=0){
                bool close=k.escapeKey.wasPressedThisFrame;
                if(close || k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame){
                    prop.Sample(close?0:(prop.sample+1)%3);Refresh();
                }
                return true;
            }
            if(shifting)return true;
            if(k.escapeKey.wasPressedThisFrame && !history && !prop.inspect)
            {Show(Menu.Pause);return true;}
            if(prop.inspect || k.gKey.wasPressedThisFrame && Phone==Page.Closed && !history && Line==null)
            {
                if(k.gKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame)
                {
                    Meter();
                    if(k.pKey.wasPressedThisFrame)Open(Page.Mail);
                }
                return true;
            }
            if(k.f5Key.wasPressedThisFrame){Save();return true;}
            if(k.f9Key.wasPressedThisFrame){Load();return true;}
            if(k.bKey.wasPressedThisFrame){Backlog();return true;}
            if(history)
            {
                int move=(k.upArrowKey.wasPressedThisFrame?1:k.downArrowKey.wasPressedThisFrame?-1:0)
                    +(Mouse.current==null?0:Math.Sign(Mouse.current.scroll.y.ReadValue()));
                if(move!=0){offset=Mathf.Clamp(offset+move,0,Math.Max(0,state.log.Count-6));Refresh();}
                if(k.escapeKey.wasPressedThisFrame)Backlog();
                else if(k.pKey.wasPressedThisFrame){Backlog();Open(Page.Mail);}
                return true;
            }
            if(k.pKey.wasPressedThisFrame){Open(Phone==Page.Closed ? AtCall?Page.Draft:Page.Mail : Page.Closed);return true;}
            bool next=k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame ||
                Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame;
            if(Phone!=Page.Closed)
            {
                if(!AtCall){if(next || k.digit1Key.wasPressedThisFrame)Open(Page.Closed);return true;}
                if(Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame)
                {
                    int option=prop.PhoneKey(Mouse.current.position.ReadValue());
                    if(option>0)Choose(option);
                }
                else if(k.digit2Key.wasPressedThisFrame)Choose(2);
                else if(next || k.digit1Key.wasPressedThisFrame)Choose(1);
                return true;
            }
            if(Line==null)
            {
                if(k.enterKey.wasPressedThisFrame){Guide();return true;}
                return false;
            }
            
            if(k.aKey.wasPressedThisFrame){auto=state.held || !auto;state.held=false;Refresh();}
            if(next){if(!auto)score.Fx("ui_page");Next();}
            return true;
        }
        void Update()
        {
            if(MenuOpen)return;
            if(shifting)
            {
                float old=warpTime;warpTime+=Time.deltaTime;
                if(old<3.36f && warpTime>=3.36f)score.Fx("nixie_lock");
                if(warpTime>=1.55f && state.route!="A"){state.route="A";prop.Arrange();lab.Period(2);}
                if(warpTime>=5.74f){shifting=false;Begin("50");}
                return;
            }
            if(Line==null || Phone!=Page.Closed || history)return;
            age+=Time.deltaTime;
            Direct();
            HandCamera();
            AdvancePlayback(Keyboard.current!=null && Keyboard.current.ctrlKey.isPressed);
        }
        public void AdvancePlayback(bool skip)
        {
            if(Line==null || Phone!=Page.Closed || history || shifting)return;
            if(skip!=fast){fast=skip;Refresh();}
            if(!state.held && (fast && age>.27f || auto && age>Duration+.65f && !voices[Line.who].isPlaying))Next();
        }
    }
}
