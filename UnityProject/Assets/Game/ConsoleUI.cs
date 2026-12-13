using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using M2;

namespace M1
{
    public sealed partial class Prompt
    {
        readonly List<RectTransform> buttons=new();
        public int Hover(Vector2 position)=>buttons.FindIndex(b=>RectTransformUtility.RectangleContainsScreenPoint(b,position,canvas.worldCamera));
        void MenuPage()
        {
            var s=story;
            bool ending=s.menu==Menu.Result, pause=s.menu==Menu.Pause, help=s.menu==Menu.Help;
            bool night=s.state.route=="A";
            Color key=gold;
            Color dark=ink;
            Box(page,0,0,6000,4000,new Color(.035f,.04f,.045f,pause||help||ending?.64f:.03f));
            if(help){
                var sheet=Plate(page,0,0,1260,834,dark,rule);Tape(sheet,-577,391,31);
                Box(sheet,0,414,1260,6,mint);
                Write(sheet,"操作说明",-290,320,480,88,52,white);
                Write(sheet,"FIELD MANUAL    /    01",317,316,420,60,21,mint,TextAnchor.MiddleRight);
                string[] left={"W A S D    /    鼠标","回车    /    E","空格    /    左键","A    /    Ctrl","P    /    1、2","G    /    B","F5    /    F9    /    Esc"};
                string[] right={"移动与环视，靠近物件并对准目标","直达下一处线索，按 E 调查。查完三处后进入实验","推进对话，回车也可继续","切换自动播放，按住 Ctrl 快进","开合手机，按数字键选择发送或暂缓","查看探测仪或回看对话，再按一次返回","保存、读取或暂停。保存会覆盖当前存档"};
                for(int i=0;i<left.Length;i++){
                    int y=201-i*71;
                    Box(sheet,0,y+35,1060,1,rule);
                    Write(sheet,left[i],-379,y,304,58,25,gold);
                    Write(sheet,right[i],158,y,740,58,26,white);
                }
                Rows(0,-325,430,key);
                return;
            }
            float x=pause?0:-594;
            if(pause){
                Plate(page,x,0,670,882,dark,rule);Tape(page,245,433,-23);
                Box(page,x,439,670,4,key);
                Write(page,"实验暂停",x,317,510,91,59,white);
                Write(page,"PAUSE    //    "+s.Number,x,245,510,51,21,key);
                Rows(x,152,510,key);
            } else if(ending){
                Art(page,stock,0,-25,1374,875,new Color(.91f,.86f,.76f),3.7f);
                var file=Plate(page,0,0,1320,784,ink,rule);
                Tape(file,561,370,-34);
                Write(file,"WORLDLINE  DETECTION     //     EXPERIMENT  08",0,319,1130,51,23,muted);
                Nixie(file,0,164,103,s.Number);
                Box(file,-513,-49,80,74,gold);
                Write(file,night?"A":"B",-513,-49,73,71,51,ink,TextAnchor.MiddleCenter);
                Write(file,night?"观察者":"守望之夜",-197,-49,432,105,56,white);
                Write(file,night?"D-Mail 已送达一周前":"暂缓发送",300,-51,495,82,33,gold,TextAnchor.MiddleRight);
                Write(file,night?"发件箱空了。只有我还记得那封邮件。":"秋叶原的灯还亮着。明天再一起想办法吧。",0,-156,1100,74,31,muted);
                Box(file,0,-218,1100,2,rule);
                Rows(-375,-300,346,key);
            } else {
                Art(page,fade,-595,0,1160,2100,new Color(.052f,.058f,.07f,.985f));
                Art(page,stock,-830,554,719,155,new Color(.9f,.86f,.75f),7);
                Box(page,-879,0,2,834,rule);
                Write(page,"FUTURE GADGET LAB     /     08",-543,384,534,72,25,muted);
                var word=Write(page,"命运石之门",-505,268,625,181,108,new Color(1,.76f,.47f));
                var glow=word.gameObject.AddComponent<Outline>();glow.effectColor=new Color(1,.28f,.03f,.39f);
                glow.effectDistance=new Vector2(3,3);
                Write(page,"首次 D-Mail     //     LabMem 004",-535,160,554,72,33,white);
                Box(page,-569,103,490,2,mint);
                Rows(-578,19,475,key);
                Write(page,"AKIHABARA     /     2010.07",-553,-382,518,60,21,muted);
                Nixie(page,666,453,45,s.Number);
                Tape(page,896,518,-42);
            }
            if(!ending)Write(Box(page,653,-454,489,53,ink),"上下键   选择       回车   确认       鼠标   点击",0,0,469,51,21,muted,TextAnchor.MiddleCenter);
        }
        void Rows(float x,float y,float width,Color accent)
        {
            var labels=story.Options;
            for(int i=0;i<labels.Length;i++)
            {
                bool on=i==story.choice;
                bool result=story.menu==Menu.Result;
                var row=Plate(page,result?x+i*375:x,result?y:y-i*88,width,70,on?new Color(.227f,.156f,.113f):ink,on?accent:rule);
                if(on)Box(row,-width*.5f-9,0,6,66,mint);
                buttons.Add(row);
                Write(row,$"0{i+1}",42-width/2,1,52,52,19,on?gold:muted,TextAnchor.MiddleCenter);
                Write(row,labels[i],23,1,width-110,68,29,on?gold:white);
                if(on)Write(row,">",width/2-34,1,35,48,25,gold,TextAnchor.MiddleCenter);
                else if(!story.HasSave && labels[i] is "继续存档" or "读取存档")
                    Write(row,"空",width/2-40,0,35,48,21,muted);
            }
        }
    }
}
