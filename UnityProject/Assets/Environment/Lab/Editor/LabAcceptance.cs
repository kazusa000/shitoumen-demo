using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Profiling;
using LabEnvironment;
using V=UnityEngine.Vector3;

public static partial class LabBuild
{
    const string Key="LabEnvironment.Capture";
    static int index, frames, last, drawn;
    static NavMeshAgent walker;
    static int profile, next, ticks;
    static float journey;
    static V previous;
    static double started;
    static void Walk(int person)
    {
        profile=person; next=1; ticks=0; journey=0; previous=d.route[0];
        started=Time.realtimeSinceStartupAsDouble;
        var go=Add("Temporary moving agent");
        go.transform.position=d.route[0];
        walker=go.AddComponent<NavMeshAgent>();
        walker.height=person==0?1.60f:1.75f; walker.radius=person==0?.25f:.28f;
        walker.speed=1.65f; walker.acceleration=10; walker.angularSpeed=300;
        walker.stoppingDistance=.01f;
        if(!walker.SetDestination(d.route[next]))throw new Exception("Cannot start walking");
    }
    static void CheckStep()
    {
        if(Time.realtimeSinceStartupAsDouble-started>20) throw new Exception("Navigation timeout at "+next);
        if(!walker.isOnNavMesh)throw new Exception("Agent left the mesh");
        if(walker.pathPending)return;
        if(walker.pathStatus!=NavMeshPathStatus.PathComplete)throw new Exception("Path interrupted");
        var p=walker.transform.position; p.y=0;
        journey+=V.Distance(p,previous); previous=p;
        float r=walker.radius;
        if(Physics.CheckCapsule(p+V.up*(r+.01f),p+V.up*(walker.height-r),r))throw new Exception("Agent clipped "+p);
        ticks++;
        if(V.Distance(p,d.route[next])>.03f)return;
        if(++next<d.route.Length){if(!walker.SetDestination(d.route[next]))throw new Exception("No route");return;}
        string line=FormattableString.Invariant($"{walker.height:F2},{r:F2},{journey:F3},{ticks},{V.Distance(p,d.route.Last()):F4},PASS");
        Debug.Log("LAB WALK "+line); File.AppendAllText(Out+"traversal.csv",line+"\n");
        walker.enabled=false;
        UnityEngine.Object.Destroy(walker.gameObject);
        walker=null;
        if(profile==0)Walk(1); else Select();
    }
    static RenderTexture target;
    static Texture2D read;
    static double clock;
    static List<double> samples;
    static ProfilerRecorder[] stats;
    static string[] folders={"summer_afternoon","dusk_twilight","midnight_experiment"};
    [Serializable] class Map
    {
        public V[] vertices, route;
        public int[] indices;
        public Footprint[] boxes;
        public int[] checks=new int[2];
        public float[] distance=new float[2];
        public int navTriangles;
    }
    [Serializable] class Footprint
    {
        public string id;
        public V min,max;
    }
    static void CheckNavigation()
    {
        Physics.SyncTransforms();
        var mesh=NavMesh.CalculateTriangulation();
        var map=new Map{vertices=mesh.vertices,indices=mesh.indices,navTriangles=mesh.indices.Length/3,
            boxes=d.collisionRoot.GetComponentsInChildren<BoxCollider>().Select(c=>new Footprint{id=c.name,min=c.bounds.min,max=c.bounds.max}).ToArray()};
        Debug.Log($"LAB NavMesh {map.navTriangles} triangles, {map.boxes.Length} boxes");
        if(map.navTriangles<1) throw new Exception("Missing NavMesh");
        for(int i=0;i<2;i++)
        {
            float h=i==0?1.60f:1.75f,r=i==0?.25f:.28f;
            var go=Add("Temporary path validation");
            go.transform.position=d.route[0];
            var agent=go.AddComponent<NavMeshAgent>();
            agent.height=h; agent.radius=r;
            if(!agent.Warp(d.route[0])) throw new Exception("Entry point unavailable");
            var knots=new List<V>();
            for(int j=1;j<d.route.Length;j++)
            {
                var path=new NavMeshPath();
                if(!agent.CalculatePath(d.route[j],path) || path.status!=NavMeshPathStatus.PathComplete ||
                    V.Distance(path.corners.Last(),d.route[j])>.06f) throw new Exception("Path failed "+j);
                var pts=path.corners;
                if(j==1) knots.Add(pts[0]);
                for(int k=1;k<pts.Length;k++)
                {
                    var delta=pts[k]-pts[k-1]; delta.y=0;
                    map.distance[i]+=delta.magnitude;
                    int count=Mathf.CeilToInt(delta.magnitude/.025f);
                    for(int step=0;step<=count;step++)
                    {
                        var loc=V.Lerp(pts[k-1],pts[k],(float)step/count); loc.y=0;
                        var bottom=loc+V.up*(r+.01f); var top=loc+V.up*(h-r);
                        if(Physics.CheckCapsule(bottom,top,r)) throw new Exception($"Capsule {h} hit {Physics.OverlapCapsule(bottom,top,r)[0].name} at {loc}");
                        if(step==0 && Physics.CapsuleCast(bottom,top,r,delta.normalized,out var hit,delta.magnitude))
                            throw new Exception($"Sweep hit {hit.collider.name}");
                        if(!agent.Warp(loc) || V.Distance(agent.nextPosition,loc)>.06f)throw new Exception("NavMeshAgent off route "+loc);
                        map.checks[i]++;
                    }
                    knots.Add(pts[k]);
                }
            }
            map.route=knots.ToArray();
            Debug.Log($"LAB PASS H{h} R{r} 5 segments, {map.distance[i]:F3} m, {map.checks[i]} capsule checks");
            agent.enabled=false; UnityEngine.Object.Destroy(go);
        }
        File.WriteAllText(Out+"navigation.json",JsonUtility.ToJson(map,true));
    }
    public static void RebuildAndTest(){ Build(); Play(); }
    public static void Play()
    {
        Directory.CreateDirectory(Out+"_tmp");
        foreach(var folder in folders) Directory.CreateDirectory(Out+"renders/"+folder);
        EditorSceneManager.OpenScene(ScenePath);
        SessionState.SetBool(Key,true);
        Arm();
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]
    static void Arm()
    {
        if(!SessionState.GetBool(Key,false))return;
        EditorApplication.update-=Tick;
        EditorApplication.update+=Tick;
    }
    static void Begin()
    {
        d=UnityEngine.Object.FindAnyObjectByType<LabDirector>();
        if(!d) throw new Exception("No LabDirector");
        ShaderUtil.allowAsyncCompilation=false;
        var pipeline=GraphicsSettings.currentRenderPipeline;
        var renderers=d.GetComponentsInChildren<MeshRenderer>(true);
        var matsInUse=renderers.SelectMany(r=>r.sharedMaterials).Distinct().ToArray();
        if(pipeline==null || pipeline.name!="PC_RPAsset" || matsInUse.Any(m=>!m || !m.shader.isSupported || !m.shader.name.Contains("lilToon")))
            throw new Exception("Rendering setup mismatch");
        int triangles=d.GetComponentsInChildren<MeshFilter>(true).Sum(x=>x.sharedMesh.triangles.Length/3);
        // The old 1884-triangle skyline is now a two-triangle painted plate.
        if(triangles!=94187-1884+2) throw new Exception("Triangle count after reload "+triangles);
        Debug.Log($"LAB PLAY {Application.unityVersion} {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName} {pipeline.name} {triangles} tris / {matsInUse.Length} materials / {renderers.Length} renderers");
        CheckNavigation();
        stats=new[]{"Triangles Count","SetPass Calls Count","Draw Calls Count","SRP Batcher Draw Calls Count","Dynamic Batches Count","Static Batches Count","Instanced Batches Count","SRPBatcher.Flush","RenderLoop.DrawSRPBatcher","Shadows.DrawSRPBatcher"}.Select(k=>ProfilerRecorder.StartNew(ProfilerCategory.Render,k,1)).ToArray();
        samples=new List<double>();
        target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        target.Create(); read=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        File.WriteAllText(Out+"performance.csv","preset,camera,triangles,setpass,drawcalls,srp_drawcalls,dynamic_batches,static_batches,instanced_batches,srp_flushes,srp_loops,srp_shadow_loops,mean_ms,fps,median_ms,p95_ms,samples,rendered_frames\n");
        RenderPipelineManager.endCameraRendering+=OnDraw;
        index=0;
        File.WriteAllText(Out+"traversal.csv","height_m,radius_m,travel_m,frames_checked,final_error_m,result\n");
        Walk(0);
    }
    static void OnDraw(ScriptableRenderContext context,Camera c)
    {
        if(c.targetTexture==target) drawn++;
    }
    static void Select()
    {
        d.SetTime((LabDirector.TimeOfDay)(index/5));
        d.SetShot(index%5);
        var c=d.shots[d.activeShot];
        c.targetTexture=target;
        c.aspect=16f/9;
        samples.Clear(); frames=drawn=0; last=Time.frameCount;
        Debug.Log($"LAB select {index} {c.name}");
    }
    static void Tick()
    {
        if(!EditorApplication.isPlaying || !Application.isPlaying || EditorApplication.isCompiling)return;
        try
        {
            if(!target){Begin();return;}
            if(Time.frameCount==last)return;
            last=Time.frameCount;
            if(walker){CheckStep();return;}
            frames++;
            var camera=d.shots[d.activeShot];
            if(frames==10) Debug.Log($"LAB warmup rendered {drawn} frames");
            if(frames>=10 && drawn==0) throw new Exception("Game camera did not render");
            var now=Time.realtimeSinceStartupAsDouble;
            if(frames>25) samples.Add(1000*(now-clock));
            clock=now;
            if(frames<85)return;
            var vals=stats.Select(s=>s.Valid?s.LastValue:-1).ToArray();
            for(int k=7;k<stats.Length;k++) vals[k]=stats[k].Count==0?0:stats[k].GetSample(0).Count;
            samples.Sort();
            double avg=samples.Average();
            Debug.Log($"LAB {index} {string.Join("/",vals)} / UnityStats {UnityStats.triangles}/{UnityStats.setPassCalls}/{UnityStats.drawCalls} {avg:F2}ms frames {drawn}");
            File.AppendAllText(Out+"performance.csv",FormattableString.Invariant($"{d.activeTime},{camera.name},{vals[0]},{vals[1]},{vals[2]},{vals[3]},{vals[4]},{vals[5]},{vals[6]},{vals[7]},{vals[8]},{vals[9]},{avg:F3},{1000/avg:F2},{samples[30]:F3},{samples[56]:F3},{samples.Count},{drawn}\n"));
            var lens=camera.GetComponent<LabPhotography>();
            if(!lens || lens.Frames==0 || !lens.photography.shader.isSupported || ShaderUtil.ShaderHasError(lens.photography.shader))throw new Exception("Missing Lab photography on "+camera.name);
            Capture(Out+"renders/"+folders[index/5]+"/"+camera.name+".png");
            camera.targetTexture=null;
            if(++index<15){Select();return;}
            TestFaces();
            var c=d.shots[4];
            d.SummerAfternoon();
            c.transform.position=new V(0,11,0); c.transform.rotation=Quaternion.Euler(90,0,0);
            c.orthographicSize=4.2f;
            c.targetTexture=target;
            for(int j=0;j<3;j++) c.Render();
            Capture(Out+"_tmp/nav_top.png");
            c.targetTexture=null;
            Done(0);
        }
        catch(Exception ex){Debug.LogException(ex);Done(1);}
    }
    // Neutral stand-in at eye level. It is not included in the scene or measured shots.
    static void TestFaces()
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.transform.localScale=new V(.16f,.215f,.17f);
        var skin=new Material(Shader.Find("lilToon"));
        skin.SetColor("_Color",new Color(.92f,.73f,.62f));
        skin.SetFloat("_UseShadow",1); skin.SetFloat("_ShadowReceive",1); skin.SetFloat("_ShadowBlur",.25f);
        g.GetComponent<Renderer>().sharedMaterial=skin;
        d.SetShot(0);
        var cam=d.shots[0];
        var small=new RenderTexture(160,160,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var tex=new Texture2D(160,160,TextureFormat.RGB24,false);
        cam.targetTexture=small;cam.aspect=1;cam.fieldOfView=36;cam.transform.rotation=Quaternion.identity;
        var lines=new List<string>{"preset,waypoint,eye_y,proxy_srgb_luma_255"};
        for(int i=0;i<3;i++)
        {
            d.SetTime((LabDirector.TimeOfDay)i);
            foreach(int j in new[]{0,2,3,4,5})
            foreach(float h in new[]{1.49f,1.64f})
            {
                var p=d.route[j]+V.up*h;
                g.transform.position=p;cam.transform.position=p-V.forward*.36f;
                cam.Render();cam.Render();
                var old=RenderTexture.active;RenderTexture.active=small;
                tex.ReadPixels(new Rect(0,0,160,160),0,0);tex.Apply();RenderTexture.active=old;
                var pixels=tex.GetPixels(60,60,40,40);
                float y=pixels.Average(c=>.2126f*c.r+.7152f*c.g+.0722f*c.b)*255;
                lines.Add(FormattableString.Invariant($"{d.activeTime},{j+1},{h:F2},{y:F1}"));
            }
        }
        File.WriteAllLines(Out+"lighting_check.csv",lines);
        g.SetActive(false);cam.targetTexture=null;small.Release();d.SetShot(4);
        UnityEngine.Object.Destroy(small);UnityEngine.Object.Destroy(g);UnityEngine.Object.Destroy(tex);UnityEngine.Object.Destroy(skin);
    }
    static void Capture(string path)
    {
        var old=RenderTexture.active; RenderTexture.active=target;
        read.ReadPixels(new Rect(0,0,target.width,target.height),0,0); read.Apply();
        RenderTexture.active=old; File.WriteAllBytes(path,read.EncodeToPNG());
    }
    static void Done(int result)
    {
        SessionState.SetBool(Key,false); EditorApplication.update-=Tick;
        RenderPipelineManager.endCameraRendering-=OnDraw;
        if(stats!=null) foreach(var rec in stats)rec.Dispose();
        if(target)target.Release();
        Debug.Log("LAB finished "+result);
        EditorApplication.Exit(result);
    }
}
