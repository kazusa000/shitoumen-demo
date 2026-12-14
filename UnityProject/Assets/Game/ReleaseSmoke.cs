using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;

namespace M2
{
    // Instantiated only by the explicit standalone -m3-smoke argument.
    public sealed class ReleaseSmoke:MonoBehaviour
    {
        Sequence s;
        string folder;
        int snaps;
        RenderTexture target;
        public void Run(Sequence seq)
        {
            s=seq;
            Application.runInBackground=true;
            target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.Create();
            s.lab.lens.targetTexture=target;
            s.lab.lens.aspect=16f/9;
            folder=Path.GetFullPath(Application.dataPath+"/../../../verification/v1_review/player");
            Directory.CreateDirectory(folder);
            Application.logMessageReceived+=Fail;
            StartCoroutine(Play());
        }
        void Fail(string line,string stack,LogType kind)
        {
            if(kind is LogType.Exception or LogType.Error or LogType.Assert)Application.Quit(2);
        }
        void OnDestroy(){
            Application.logMessageReceived-=Fail;
            if(s && s.lab.lens)s.lab.lens.targetTexture=null;
            if(target){target.Release();Destroy(target);}
        }
        void Check(bool ok,string label)
        {
            if(!ok)throw new InvalidOperationException(label);
            Debug.Log("M3 PASS "+label);
        }
        IEnumerator Snap(string name,float delay=.2f)
        {
            if(delay>0)yield return new WaitForSecondsRealtime(delay);
            for(int i=0;i<10 && s.lab.actors.Any(a=>a.Blink>.06f);i++)yield return null;
            yield return new WaitForEndOfFrame();
            var cam=s.lab.lens;
            int frames=cam.GetComponent<LabEnvironment.LabPhotography>().Frames;
            Debug.Log($"M3 CAMERA {name} film={frames} enabled={cam.isActiveAndEnabled} target={cam.targetTexture==target} time={Time.time} frame={Time.frameCount} focus={Application.isFocused} batch={Application.isBatchMode}");
            // A hidden Windows player can suspend presentation. Force this frame's
            // real LCD, then the active game camera, before reading its target.
            Canvas.ForceUpdateCanvases();
            foreach(var c in Camera.allCameras)if(c.targetTexture==s.prop.LCD)c.Render();
            cam.Render();
            Check(cam.GetComponent<LabEnvironment.LabPhotography>().Frames>frames,"render "+name);
            var prev=RenderTexture.active;
            RenderTexture.active=target;
            var img=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            img.ReadPixels(new Rect(0,0,img.width,img.height),0,0);
            img.Apply();RenderTexture.active=prev;
            Check(img.GetPixels32().Where((c,i)=>i%199==0).Any(c=>c.g>90),"visible "+name);
            Check(img.width==1920 && img.height==1080,"1080p "+name);
            File.WriteAllBytes(Path.Combine(folder,name+".jpg"),img.EncodeToJPG(94));
            Destroy(img);snaps++;
        }
        readonly System.Collections.Generic.HashSet<string> motions=new();
        readonly System.Collections.Generic.HashSet<string> voices=new();
        readonly float[] floorMax=new float[3];
        int weak;
        bool full,relaxedSeat;
        readonly float[] output=new float[1024];
        IEnumerator Present()
        {
            // Batch playback has no presentation surface. Keep rendering the scene
            // between readbacks as well, including the phone's offscreen camera.
            var wait=new WaitForSecondsRealtime(.095f);
            while(s)
            {
                yield return wait;
                foreach(var c in Camera.allCameras)if(c.targetTexture==s.prop.LCD)c.Render();
                s.lab.lens.Render();
            }
        }
        void CheckBoard(){
            if(!string.IsNullOrEmpty(s.prop.board.text))throw new InvalidOperationException("Board must be empty after shift");
        }
        IEnumerator Play()
        {
            full=Array.IndexOf(Environment.GetCommandLineArgs(),"-canon-full")>=0;
            var lab=s.lab;
            double begin=AudioSettings.dspTime;
            Debug.Log($"S2 PLAYER {Application.unityVersion} {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} audio={AudioSettings.outputSampleRate} full={full}");
            yield return Snap("Title",1.3f);
            s.Show(Menu.Help);yield return Snap("Help",.2f);s.Show(Menu.Title);
            if(full)
            {
                StartCoroutine(Present());
                // Audition the two manual-only UI inputs outside the story run.
                s.score.Fx("ui_error");yield return new WaitForSecondsRealtime(.6f);
                s.score.Fx("ui_page");yield return new WaitForSecondsRealtime(.4f);
            }
            Check(s.menu==Menu.Title && s.script.Count==68 && s.slotCount==52,"title, lines and slots");
            var actors=lab.gameObject.scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Component>(true)).ToArray();
            Check(actors.All(c=>c),"scene components="+actors.Length);
            var shaders=actors.OfType<Renderer>().SelectMany(r=>r.sharedMaterials).Where(m=>m).Select(m=>m.shader)
                .Concat(Resources.LoadAll<Shader>("M2")).Concat(Resources.LoadAll<Shader>("Canon")).Distinct().ToArray();
            Check(shaders.All(h=>h && h.isSupported && !h.name.Contains("ErrorShader")),"supported shaders="+shaders.Length);
            Check(lab.actors.All(a=>a.portrait && a.lips.blendShapes.Count==5 && a.body.avatar.isHuman),"VRM portrait and uLipSync x3");
            Check(s.bodies.All(b=>b.clips.Count(c=>c.humanMotion)==53),"52 humanoids + standing");
            var lines=s.script.Values;
            var clips=lines.Select(b=>Resources.Load<AudioClip>("Canon/Voice/"+b.id)).ToArray();
            Check(clips.All(c=>c && c.samples>100 && c.frequency==44100),"voices="+clips.Length);
            var greeting=clips.Single(c=>c.name=="04");
            Check(greeting.samples==238140 && greeting.channels==1,"04 original greeting PCM");
            Check(lines.All(b=>b.text.All(lab.hud.font.HasCharacter)),"dialogue glyph coverage");
            if(Environment.GetCommandLineArgs().Contains("-hand-check")){
                Check(Application.version=="1.0" && IntPtr.Size==8,"Windows x64 v1.0");
                foreach(var beat in lines){
                    foreach(var part in new[]{"Okabe","Kurisu","Mayuri","camera"}){
                        var path=Sequence.HandPath(beat.id)+"/"+part;
                        var track=Resources.Load<TextAsset>(path);
                        if(!track)throw new InvalidOperationException(path);
                        Resources.UnloadAsset(track);
                    }
                }
                Check(lines.Count()==68,"204 actor tracks and 68 cameras");
                s.Activate(0);
                yield return Snap("Start",.83f);
                Check(s.auto && s.Line?.id=="01" && s.voices[1].isPlaying && s.HandLens &&
                    lab.actors.All(a=>a.hand.Active),"opening playback");
                s.auto=false;
                float t=s.TakeAge;
                s.Backlog();yield return null;yield return null;
                Check(s.TakeAge==t,"backlog freeze");s.Backlog();
                s.Open(Page.Mail);yield return null;yield return null;
                Check(s.TakeAge==t,"mail freeze");s.Open(Page.Closed);
                s.Show(Menu.Pause);yield return null;yield return null;
                Check(s.TakeAge==t,"pause freeze");s.Show(Menu.None);
                yield return null;yield return null;
                Check(s.TakeAge>t,"resume");
                s.Next();Check(s.Line.id=="02" && s.HandLens,"early skip");
                s.Begin("10");s.Next();Check(!s.Busy && lab.Shot==0,"investigation");
                foreach(int i in new[]{0,2,1}){
                    s.Guide();yield return new WaitForSecondsRealtime(.8f);
                    Check(lab.Selected==i,"guide "+i);lab.Interact();
                    s.Next();s.Next();
                }
                Check(s.Line?.id=="17" && s.Found==3,"all clues");
                s.Begin("46");s.Next();yield return Snap("Choice",.75f);
                s.Save();Check(s.Load() && s.Phone==Page.Draft && s.AtCall,"choice restore");
                s.Choose(2);Check(s.Line.id=="47B" && s.HandLens,"hold branch");
                s.Begin("50B");s.Next();s.Activate(0);s.Choose(1);
                Check(s.Line.id=="47" && s.HandLens,"send branch");
                s.Begin("49");yield return Snap("Shift",.85f);
                Check(Mathf.Abs(s.Duration-5.91f)<.01f && lab.actors.All(a=>a.hand.Active),"retimed 49");
                s.Begin("64");yield return Snap("Call",1.56f);
                s.Next();Check(s.menu==Menu.Result,"result");
                Debug.Log("HAND CHECK COMPLETE");
                Application.Quit(0);yield break;
            }
            var hud=lab.GetComponentsInChildren<Canvas>(true).Single(c=>c.renderMode==RenderMode.ScreenSpaceCamera);
            // Short standalone check for the v0.5 clothing revision. Stop before story traversal.
            if(Environment.GetCommandLineArgs().Contains("-kurisu-check"))
            {
                var k=lab.actors[1];
                var wardrobe=k.skins.Single(r=>r.name=="Wardrobe");
                var mesh=wardrobe.sharedMesh;
                long tris=Enumerable.Range(0,mesh.subMeshCount).Sum(i=>(long)mesh.GetIndexCount(i))/3;
                Check(tris==33122 && mesh.subMeshCount==7,$"Kurisu outfit {tris} triangles, {mesh.subMeshCount} slots");
                Debug.Log("Kurisu materials "+string.Join(",",wardrobe.sharedMaterials.Select(m=>m.name)));
                s.Activate(0);s.auto=false;
                yield return Snap("Opening",2.05f);
                Check(s.Line?.id=="01" && s.voices[1].isPlaying,"opening dialogue");
                hud.enabled=false;
                s.Begin(null);
                lab.Select(1);
                var shot=lab.shots[1];
                void Frame(float yaw){
                    var pivot=k.transform.position+Vector3.up*1.39f;
                    shot.transform.position=pivot+Quaternion.AngleAxis(yaw,Vector3.up)*k.transform.forward*.94f+Vector3.up*.08f;
                    shot.transform.LookAt(pivot);
                    shot.Lens.FieldOfView=29;
                }
                Frame(0);yield return Snap("Collar",.83f);
                s.bodies[1].Cue("listen_fold_arms");
                yield return Snap("Transition",.17f);
                yield return Snap("Folded",.46f);
                Frame(126);yield return Snap("Shoulder",.27f);
                s.bodies[1].Cue("standing_relax");
                yield return Snap("Relaxed",.64f);
                Frame(-24);
                lab.Period(1);yield return Snap("Dusk",.54f);
                lab.Period(2);yield return Snap("Night",.54f);
                Debug.Log("KURISU CHECK COMPLETE");
                Application.Quit(0);
                yield break;
            }
            hud.enabled=false;
            for(int i=0;i<3;i++)
            {
                lab.Period(i);lab.Select(1);yield return Snap("Period"+i,.62f);
                lab.Select(i==0?2:i==1?4:3);yield return Snap("Portrait"+i,.72f);
            }
            hud.enabled=true;
            lab.Period(0);
            s.Activate(0);s.auto=false;
            s.Show(Menu.Pause);yield return Snap("Pause",.2f);s.Show(Menu.None);
            var monitor=FindAnyObjectByType<AudioListener>().gameObject.AddComponent<SmokeMonitor>();
            int visited=0;
            for(int step=0;step<85;step++)
            {
                if(s.menu==Menu.Result)
                {
                    bool branch=s.state.route=="B";
                    Check(s.Number==(branch?"0.571024":"0.571015") && s.prop.gel==branch,"ending "+s.state.route);
                    yield return Snap("End"+s.state.route,.73f);
                    if(!branch)break;
                    s.Activate(0);yield return Snap("Retry",.63f);
                    Check(s.AtCall && s.Phone==Page.Draft,"return to trigger");
                    s.Choose(1);continue;
                }
                if(s.shifting)
                {
                    yield return Snap("Steiner",1.04f);
                    while(s.warpTime<3.68f)yield return null;
                    yield return Snap("Divergence",.03f);
                    Check(s.prop.passes>0 && s.prop.digits=="0.571015","Steiner pass and meter");
                    while(s.shifting)yield return null;
                    continue;
                }
                if(s.Phone==Page.Draft)
                {
                    yield return Snap("Phone",.82f);

                    for(int i=0;i<2;i++)
                    {
                        var pixel=lab.lens.WorldToScreenPoint(s.prop.OptionPoint(i));
                        Check(s.prop.PhoneKey(pixel)==i+1,"3D handset button "+i);
                    }
                    s.auto=true;s.Save();s.auto=false;
                    Check(s.Load() && s.auto && s.Phone==Page.Draft,"choice reload auto");
                    s.Open(Page.Closed);s.AdvancePlayback(true);
                    Check(s.state.held && s.Phone==Page.Closed,"hold after P");
                    s.Next();s.Choose(2);Check(s.auto,"B keeps auto");s.auto=false;continue;
                }
                if(s.Line==null)
                {
                    s.Guide();yield return Snap("Guide"+visited,.85f);
                    Check(lab.Selected==new[]{0,2,1}[visited],"guide "+visited);
                    if(visited==1){
                        s.auto=true;s.Save();s.auto=false;
                        Check(s.Load() && s.auto && s.Found==1,"restore 1/3 and playback");
                        s.auto=false;yield return new WaitForSecondsRealtime(.8f);
                    }
                    lab.Interact();visited++;continue;
                }
                var b=s.Line;
                var source=s.voices[b.who];
                if(b.id is "04" or "37" or "42" or "48B" or "50" or "57")monitor.Begin();
                float peak=0,raw=0,minDuck=1,master=0;
                float greetingPeak=0,wink=0,lipBudget=0;
                var skin=lab.actors[b.who].lips.skinnedMeshRenderer;
                int joy=skin.sharedMesh.GetBlendShapeIndex("LipJoy");
                var startMeter=s.score.MusicMeter();
                bool metering=false;
                int samples=0,frames=0,open=0;
                var vowels=new System.Collections.Generic.HashSet<string>();
                float elapsed=Time.time;
                bool photo=false;
                float marker=b.id switch{
                    "01"=>.43f,"19" or "29" or "43" or "47" or "55" or "58" or "61"=>.56f,
                    "24"=>.34f,"35"=>.29f,"48" or "54"=>.66f,"37"=>.29f,
                    _=>Mathf.Min(.47f,1.53f/s.Duration)
                };
                int extra=0;
                float[] cuts=b.id switch{
                    "04"=>new[]{.08f,.84f},"18"=>new[]{.19f,.43f,.75f},"19"=>new[]{.20f},"20"=>new[]{.54f,.80f},
                    "22"=>new[]{.53f,.84f},"23"=>new[]{.46f},"27"=>new[]{.24f,.52f},
                    "32"=>new[]{.75f},"41"=>new[]{.93f},"43"=>new[]{.43f,.73f},
                    "45"=>new[]{.84f},"47"=>new[]{.86f},"48"=>new[]{.33f,.83f},"49"=>new[]{.55f},"50"=>new[]{.30f},
                    _=>Array.Empty<float>()};
                bool insert=false;
                float until=full?s.Duration+.65f:Mathf.Max(.72f,(b.id is "32" or "47"?.89f:marker)*s.Duration+.09f);
                while(Time.time-elapsed<until || full && source.isPlaying)
                {
                    if(Time.time-elapsed>s.Duration+5)throw new TimeoutException(b.id);
                    yield return null;
                    foreach(var body in s.bodies)if(body.Blend>.18f && body.Current!="standing_relax")motions.Add(body.Current);
                    if(!metering){startMeter=s.score.MusicMeter();metering=true;}
                    if(b.id=="41" && s.bodies[2].Current=="standing_relax" && s.bodies[2].seated && s.bodies[2].rise<.01f)relaxedSeat=true;
                    if(source.isPlaying)
                    {
                        frames++;
                        for(int ch=0;ch<2;ch++){
                            AudioListener.GetOutputData(output,ch);
                            for(int j=0;j<output.Length;j++)master=Mathf.Max(master,Mathf.Abs(output[j]));
                        }
                        if(b.id=="04" && source.time<1.6f){
                            float vowelsNow=0;
                            foreach(var map in lab.actors[2].lips.blendShapes)vowelsNow+=skin.GetBlendShapeWeight(map.index);
                            greetingPeak=Mathf.Max(greetingPeak,vowelsNow);
                            lipBudget=Mathf.Max(lipBudget,vowelsNow+skin.GetBlendShapeWeight(joy));
                            wink=Mathf.Max(wink,skin.GetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex("BlinkRight")));
                        }
                        samples=Mathf.Max(samples,source.timeSamples);
                        var actor=lab.actors[b.who];
                        peak=Mathf.Max(peak,actor.mouth);
                        var lip=actor.lips.GetComponent<uLipSync.uLipSync>().result;
                        if(lip.rawVolume>.002f){raw=Mathf.Max(raw,lip.rawVolume);vowels.Add(lip.phoneme);}
                        if(actor.mouth>.07f)open++;
                        minDuck=Mathf.Min(minDuck,s.score.duck);
                    }
                    if(b.id=="54")CheckBoard();
                    if(!photo && s.Progress>=marker)
                    {
                        photo=true;
                        yield return Snap("Line"+b.id,0);
                        for(int i=0;i<3;i++)
                        {
                            var m=s.bodies[i];
                            if(!m.seated)floorMax[i]=Mathf.Max(floorMax[i],Mathf.Abs(m.Sole()));
                            if(m.Current!="standing_relax")motions.Add(m.Current);
                        }
                    }
                    if(extra<cuts.Length && s.Progress>=cuts[extra]){
                        extra++;yield return Snap("Cut"+b.id+"_"+extra,0);
                    }
                    if(full && !insert && s.Progress>.76f && b.id is "35" or "37" or "41" or "62")
                    {
                        insert=true;yield return Snap("Late"+b.id,0);
                    }
                }
                var ratio=(float)samples/source.clip.samples;
                monitor.Finish(Path.Combine(folder,"Mix"+b.id+".wav"));
                var meter=s.score.MusicMeter();
                var rms=10*Math.Log10(Math.Max(1e-12,(meter.energy-startMeter.energy)/Math.Max(1,meter.samples-startMeter.samples)));
                Debug.Log($"V4 MIX {b.id} theme={s.score.Theme} musicRms={rms:F2} listenerPeak={master:F4} duckEnd={s.score.duck:F3}");
                if(b.id=="04"){
                    Debug.Log($"V4 GREETING first1.60s peakVowels={greetingPeak:F2} mouthBudget={lipBudget:F2} wink={wink:F2}");
                    Check(greetingPeak>20 && lipBudget<101 && wink>50,"greeting performance");
                }
                if(b.time==2)Check(s.score.Theme==(s.state.route=="B"?"branch_b":s.state.route=="A"?"worldline_0571015":"midnight_loto6") && rms>-85,"night music "+b.id);
                Debug.Log($"S2 LINE {b.id} actor={b.who} clip={source.clip.name} length={source.clip.length:F3} progress={ratio:F4} raw={raw:F4} mouth={peak:F4} open={open}/{frames} vowels={vowels.Count} duck={20*Mathf.Log10(minDuck):F2} gesture={s.bodies[b.who].Current} theme={s.score.Theme}");
                if(peak>.1f && raw>.002f && samples>0 && (!full || ratio>.925f) && source.clip.name==b.id)voices.Add(b.id);
                else weak++;
                s.Next();
            }
            s.score.LogPeaks();
            Debug.Log($"S2 SUMMARY lines={s.state.log.Distinct().Count()} voices={voices.Count} weak={weak} motions={motions.Count} ground={string.Join(",",floorMax)} seconds={AudioSettings.dspTime-begin:F2} screenshots={snaps}");
            Check(s.menu==Menu.Result && s.Number=="0.571015" && s.state.log.Distinct().Count()==68,"both routes");
            Debug.Log("M3 sampled "+string.Join(",",motions));
            var expected=s.bodies[0].clips.Select(c=>c.name).Where(n=>n!="standing_relax" && n!="mayuri_sit_sofa");
            Check(relaxedSeat && !motions.Contains("mayuri_sit_sofa"),"relaxed sofa replaces baked seat");
            if(full)Check(!expected.Except(motions).Any(),"51 gesture clips plus procedural seat");
            Check(floorMax.All(f=>f<.006f),"feet within 6mm");
            if(full)Check(voices.Count==68,"voice playback 68/68");
            s.Activate(1);
            Check(s.state.route=="A" && lab.Shot==0 && !s.Busy,"A roam");
            s.Inspect(8);yield return Snap("Specimen",.68f);
            s.prop.Sample(2);lab.hud.Draw();yield return Snap("Cluster",.44f);
            s.prop.Sample(0);s.Meter();yield return Snap("Readout",.56f);
            Check(s.prop.digits=="0.571015" && !s.prop.gel && s.prop.board.text=="","roam preserves world");
            Debug.Log("S2 COMPLETE");
            Application.Quit(0);
        }
    }
}
