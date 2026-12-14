using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.Rendering;
namespace M3
{
    static class Release
    {
        public static void Build()
        {
            const string version="1.0";
            string root=Path.GetFullPath(Application.dataPath+"/../../Builds/SteinsGate3D_CanonDemo_v"+version);
            // The original M2 fixtures are editor-only after the new voice cast is installed.
            if(AssetDatabase.IsValidFolder("Assets/Game/Resources/M2/Voice")){
                string issue=AssetDatabase.MoveAsset("Assets/Game/Resources/M2/Voice","Assets/Game/Editor/LegacyVoice");
                if(!string.IsNullOrEmpty(issue))throw new BuildFailedException(issue);
            }
            M2.CanonImport.ValidateDelivery();
            Directory.CreateDirectory(root);
            var script=JsonUtility.FromJson<M2.Script>(Resources.Load<TextAsset>("Canon/script").text);
            string text=string.Concat(script.lines.Select(b=>b.text))+"送信を中止する岡部倫太郎週間前送信履歴仮受信箱命运石之门沙发前茶几微波炉左侧绿屏电脑凝胶样品档案单根果簇收起已查回到发送选择";
            var font=Resources.Load<Font>("M2/LabSignal");
            var chars=text.Where(c=>!char.IsControl(c)).Distinct().ToArray();
            var missing=new string(chars.Where(c=>!font.HasCharacter(c)).ToArray());
            Debug.Log("M3 Font unique="+chars.Length+" missing="+missing.Length+" "+missing);
            if(missing.Length>0)throw new BuildFailedException("Incomplete font");
            foreach(var b in script.lines)
            {
                if(!Resources.Load<AudioClip>("Canon/Voice/"+b.id)) throw new BuildFailedException("Missing voice "+b.id);
                var path=M2.Sequence.HandPath(b.id);
                foreach(string file in new[]{"Okabe","Kurisu","Mayuri","camera"}){
                    var asset=Resources.Load<TextAsset>(path+"/"+file);
                    if(!asset)throw new BuildFailedException("Missing hand take "+path+"/"+file);
                    Resources.UnloadAsset(asset);
                }
            }
            var sheet=JsonUtility.FromJson<M2.MixSheet>(Resources.Load<TextAsset>("Canon/mix").text);
            if(sheet.tracks.Length!=44 || sheet.tracks.Count(t=>t.music)!=6)throw new BuildFailedException("Expected 44 tracks including six cues");
            foreach(var t in sheet.tracks)
                if(!File.Exists("../assets/audio/original_game/"+t.path))throw new BuildFailedException(t.path);
            var win=NamedBuildTarget.Standalone;
            PlayerSettings.SetScriptingBackend(win,ScriptingImplementation.Mono2x);
            PlayerSettings.companyName="FutureGadgetLab";
            PlayerSettings.productName="LabMem 004";
            PlayerSettings.bundleVersion=version;
            PlayerSettings.SplashScreen.show=false;
            PlayerSettings.defaultScreenWidth=1920;
            PlayerSettings.defaultScreenHeight=1080;
            PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;
            var target=BuildTarget.StandaloneWindows64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
            PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Direct3D11});
            AssetDatabase.Refresh();
            const string entry="Assets/Scenes/Lab_Playable.unity";
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(entry,true)};
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(entry);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{entry},
                locationPathName=root+"/SteinsGate3D.exe",target=target,
                options=BuildOptions.CompressWithLz4|BuildOptions.StrictMode});
            var info=report.summary;
            Debug.Log($"M3 BUILD {info.result} bytes={info.totalSize} warnings={info.totalWarnings} errors={info.totalErrors}");
            if(info.result!=BuildResult.Succeeded || info.totalErrors!=0)throw new BuildFailedException("Build failed");
            foreach(var track in sheet.tracks)
            {
                string to=Path.Combine(root,"SteinsGate3D_Data/Sound",track.path);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                string src="../assets/audio/original_game/"+track.path;
                File.Copy(src,to,true);
            }
            var custom=Path.Combine(root,"CustomBGM");
            Directory.CreateDirectory(custom);
            File.WriteAllText(Path.Combine(custom,"README.txt"),
                "将自选音乐放在此处，文件名见下表。仅支持 16 位整数 PCM WAV，单声道或立体声，16–192 kHz，单文件不超过 256 MiB。\r\n"+
                "本幕播放时每秒检查一次文件变更。保存后从头播放，删除后恢复原曲。替换曲采用首尾交叠整曲循环。\r\n"+
                "请使用可播放的本地音乐文件，避免覆盖程序数据目录。\r\n\r\n"+
                "title.wav    标题\r\nsummer_afternoon.wav    盛夏\r\ndusk_gel_banana.wav    黄昏\r\n"+
                "midnight_loto6.wav    深夜实验\r\nbranch_b.wav    暂缓结局\r\nworldline_0571015.wav    变动后\r\n",
                new System.Text.UTF8Encoding(true));
            Debug.Log($"S2 packed {sheet.tracks.Length} original tracks, six music files");
        }
    }
}
