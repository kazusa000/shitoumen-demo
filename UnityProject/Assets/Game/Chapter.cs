using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using V=UnityEngine.Vector3;

namespace M2
{
    public enum Menu { None, Title, Help, Pause, Result }

    public sealed partial class Sequence
    {
        public Menu menu {get; private set;}
        public bool MenuOpen=>menu!=Menu.None;
        public bool AtCall=>Line?.next=="phone";
        public bool Smoke {get; private set;}
        public int choice;
        public bool HasSave=>File.Exists(SavePath);
        public string[] Options=>menu switch {
            Menu.Title=>new[]{"开始实验","继续存档","操作说明","退出游戏"},
            Menu.Pause=>new[]{"继续实验","保存进度","读取存档","重开本章","返回标题","退出游戏"},
            Menu.Help=>new[]{"返回标题"},
            _=>new[]{"回到发送选择","继续自由漫游","返回标题"}
        };
        V entry,forward,wide;
        Quaternion angle;
        float start;
        static readonly V[] stops={new(.22f,0,.70f),new(-.064f,0,-1.62f),new(-.045f,0,.94f)};
        static readonly string[] clues={"电话微波炉","沙发前茶几上的香蕉","微波炉左侧的绿屏电脑"};
        public bool Checked(int i)=>i>=0 && i<3 && state.route=="" && (state.clues & (1<<(i==1?2:i==2?1:0)))!=0;
        public int Goal=>(state.clues&1)==0?0:(state.clues&2)==0?1:2;
        public string Objective=>state.route!=""?"自由漫游  /  "+(state.route=="A"?"观察者":"守望之夜"):"调查  "+clues[Goal];
        public int Found=>(state.clues&1)+((state.clues>>1)&1)+((state.clues>>2)&1);
        public void Launch()
        {
            var t=lab.shots[0].transform;
            entry=t.position;forward=t.forward;
            var bench=lab.shots[1].transform;
            wide=bench.position;angle=bench.rotation;
            if(Application.isBatchMode && !Smoke)return;
            Application.targetFrameRate=Smoke?45:90;
            ResetChapter(true);
            Debug.Log("M3 TITLE ready / "+Application.platform+" / smoke="+Smoke);
            if(Smoke)gameObject.AddComponent<ReleaseSmoke>().Run(this);
        }
        void Pan()
        {
            if(menu!=Menu.Title && menu!=Menu.Help)return;
            var t=lab.shots[1].transform;
            float u=(Time.unscaledTime-start)*.26f;
            t.position=new V(.085f+.038f*Mathf.Sin(u),1.39f+.013f*Mathf.Cos(u),-2.27f+.054f*Mathf.Cos(u));
            t.LookAt(new V(-.056f,1.284f,.41f));
            lab.shots[1].Lens.FieldOfView=34;
        }
        void Cover(){
            lab.Period(0);
            string[] pose={"okabe_realization","arms_crossed_turn","standing_relax"};
            string[] mood={"chuuni_smirk","warm_smile","warm_smile"};
            V[] marks={new(.393f,0,.51f),new(-.142f,0,.055f),new(.827f,0,.211f)};
            for(int i=0;i<3;i++){
                var a=lab.actors[i];var mark=marks[i];mark.y=origin[i].y;
                a.transform.SetPositionAndRotation(mark,Quaternion.Euler(0,new[]{193,169,208}[i],0));
                a.CueFace(mood[i]);bodies[i].Cue(pose[i],new[]{1.12f,.18f,1.15f}[i],0,true);
            }
            Pan();
        }
        void ResetChapter(bool title)
        {
            auto=fast=history=shifting=prop.inspect=false;
            prop.raised=0; score.ResetMix();
            state=new Record();
            lab.Place(entry,forward); lab.Period(0);
            Begin(null);
            lab.shots[1].Lens.FieldOfView=33;
            if(title){start=Time.unscaledTime;Cover();lab.Select(1);}
            Show(title?Menu.Title:Menu.None);
            if(!title){auto=true;StartStory();score.Fx("title_start");}
        }
        public void Guide()
        {
            if(state.route!=""){lab.hud.Toast("本章已完成，Esc 可重开");return;}
            int i=new[]{0,2,1}[Goal];
            var pos=stops[Goal];
            lab.hud.Dissolve();
            lab.Place(pos,lab.targets[i].point-new V(pos.x,1.665f,pos.z));
            lab.Select(0);
        }
        public void Inspect(int shot)
        {
            int i=Array.FindIndex(lab.targets,t=>t.shot==shot);
            if(i<0 || Checked(i)){lab.Select(0);return;}
            score.Fx("ui_confirm");
            if(state.route!="")
            {
                lab.Select(0);
                if(i==0)Meter();
                else if(i==1)Open(Page.Mail);
                else {prop.Sample(1);Refresh();}
                return;
            }
            if(i>2){lab.Select(0);return;}
            Begin(new[]{"11","15","13"}[i]);
        }
        public void Show(Menu page)
        {
            bool paused=page==Menu.Pause;
            AudioListener.pause=paused;
            Time.timeScale=paused?0:1;
            menu=page;choice=0;
            if(page!=Menu.Title && page!=Menu.Help)
                lab.shots[1].transform.SetPositionAndRotation(wide,angle);
            if(!Smoke){
                bool free=MenuOpen || lab.Shot!=0;
                Cursor.lockState=free?CursorLockMode.None:CursorLockMode.Locked;
                Cursor.visible=free;
            }
            Refresh();
        }
        void MenuInput(Keyboard k)
        {
            if(k.escapeKey.wasPressedThisFrame)
            {
                if(menu==Menu.Pause)Show(Menu.None);
                else if(menu==Menu.Help)Show(Menu.Title);
                return;
            }
            var m=Mouse.current;
            bool click=m!=null && m.leftButton.wasPressedThisFrame;
            int hover=m==null?-1:lab.hud.Hover(m.position.ReadValue());
            int old=choice;
            if(hover>=0 && (click || m.delta.ReadValue().sqrMagnitude>.01f))choice=hover;
            if(k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame)choice=(choice+1)%Options.Length;
            if(k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame)choice=(choice+Options.Length-1)%Options.Length;
            if(choice!=old){score.Fx("ui_cursor");Refresh();}
            if(click && hover>=0 || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)Activate(choice);
        }
        public void Activate(int index)
        {
            switch(menu){
                case Menu.Help: Show(Menu.Title);break;
                case Menu.Title:
                    if(index==0)ResetChapter(false);
                    else if(index==1)Load();
                    else if(index==2)Show(Menu.Help);
                    else Quit();
                    break;
                case Menu.Pause:
                    if(index==0)Show(Menu.None);
                    if(index==1){Save();Refresh();}
                    if(index==2)Load();
                    if(index==3)ResetChapter(false);
                    if(index==4)ResetChapter(true);
                    if(index==5)Quit();
                    break;
                case Menu.Result:
                    if(index==2){ResetChapter(true);return;}
                    Show(Menu.None);
                    if(index==1){Begin(null);return;}
                    state.route="";
                    Begin("46",true);
                    Open(Page.Draft);
                    break;
            }
        }
        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
    }
}
