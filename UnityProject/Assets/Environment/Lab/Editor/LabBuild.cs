using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabEnvironment;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

sealed class LabTextures : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if(!assetPath.StartsWith(LabBuild.Dir+"Textures/")) return;
        var t=(TextureImporter)assetImporter;
        if(assetPath.EndsWith("_Normal.png")) t.textureType=TextureImporterType.NormalMap;
        if(assetPath.Contains("/Textures/City/")) { t.npotScale=TextureImporterNPOTScale.None; t.wrapMode=TextureWrapMode.Clamp; }
        t.sRGBTexture=!assetPath.EndsWith("_Mask.png") && !assetPath.EndsWith("_Normal.png");
        t.maxTextureSize=2048;
        t.mipmapEnabled=true;
        t.anisoLevel=4;
        t.textureCompression=TextureImporterCompression.CompressedHQ;
        t.alphaIsTransparency=false;
    }
}

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static partial class LabBuild
{
    public const string Dir="Assets/Environment/Lab/", ScenePath="Assets/Scenes/Lab/Lab.unity";
    static string Source => Path.GetFullPath(Application.dataPath+"/../../assets/environment/lab/stage3_assembled/export/");
    public static string Out => Path.GetFullPath(Application.dataPath+"/../../assets/environment/lab/stage4_unity/");
    // Reader for the stage 3 uncompressed, tightly packed glTF export only.
#pragma warning disable 0649
    [Serializable] class Document
    {
        public SceneInfo[] scenes;
        public Node[] nodes;
        public MeshInfo[] meshes;
        public Accessor[] accessors;
        public View[] bufferViews;
        public Blob[] buffers,images;
        public Tex[] textures;
        public MatInfo[] materials;
    }
    [Serializable] class SceneInfo { public int[] nodes; }
    [Serializable] class Node { public string name; public float[] translation,rotation; public int[] children; public int mesh; }
    [Serializable] class MeshInfo { public Part[] primitives; }
    [Serializable] class Part { public int indices, material; public Attr attributes; }
    [Serializable] class Attr { public int POSITION,NORMAL,TEXCOORD_0; }
    [Serializable] class Accessor { public int componentType,count,bufferView,byteOffset; }
    [Serializable] class View { public int buffer,byteOffset,byteStride; }
    [Serializable] class Blob { public string uri; }
    [Serializable] class Tex { public int source; }
    [Serializable] class MatInfo { public string name; public Pbr pbrMetallicRoughness; }
    [Serializable] class Pbr { public float[] baseColorFactor; public Slot baseColorTexture; }
    [Serializable] class Slot { public int index; }
#pragma warning restore 0649
    static Document doc;
    static byte[][] buffers;
    static Material[] mats;
    static Dictionary<string,GameObject> modules;
    static LabDirector d;
    static Transform root;
    static GameObject Add(string name,Transform p=null)
    {
        var g=new GameObject(name);
        if(p) g.transform.SetParent(p,false);
        return g;
    }
    static T Asset<T>(T obj,string path) where T:Object
    {
        var old=AssetDatabase.LoadAssetAtPath<T>(Dir+path);
        if(old)
        {
            EditorUtility.CopySerialized(obj,old);
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(obj);
            return old;
        }
        AssetDatabase.CreateAsset(obj,Dir+path);
        return obj;
    }
    static Texture2D TextureAt(string path)
    {
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"Textures/"+Path.GetFileName(path));
        if(!tex) throw new Exception(path);
        return tex;
    }
    static bool Outside(string name)=>name=="Haze" || name.StartsWith("Distant");
    static void Emission(Material m, Color rgb, Texture tex=null)
    {
        m.SetFloat("_UseEmission",1);
        m.SetColor("_EmissionColor",rgb);
        if(tex) m.SetTexture("_EmissionMap",tex);
    }
    static Material Surface(MatInfo info)
    {
        string n=info.name;
        bool glass=n=="Street glass", organic=n.EndsWith("_Matte");
        var shader=Shader.Find(glass?"Hidden/lilToonOnePassTransparent":"lilToon");
        if(!shader || !shader.isSupported) throw new Exception("lilToon unavailable "+n);
        var m=new Material(shader){name=n};
        var a=info.pbrMetallicRoughness;
        var c=a.baseColorFactor;
        Texture2D tex=null;
        if(c!=null && c.Length==4)
        {
            var col=new Color(c[0],c[1],c[2],c[3]).gamma;
            m.SetColor("_Color",col);
        }
        else
        {
            tex=TextureAt(doc.images[doc.textures[a.baseColorTexture.index].source].uri);
            m.SetTexture("_MainTex",tex);
            m.SetColor("_Color",Color.white);
        }
        m.SetFloat("_UseShadow",1);
        m.SetFloat("_ShadowBorder",.57f); m.SetFloat("_ShadowBlur",organic?.36f:.48f);
        m.SetFloat("_Shadow2ndBorder",.26f); m.SetFloat("_Shadow2ndBlur",.34f);
        m.SetFloat("_ShadowReceive",1); m.SetFloat("_Shadow2ndReceive",1);
        m.SetColor("_ShadowColor",new Color(.82f,.79f,.79f,1));
        m.SetColor("_Shadow2ndColor",new Color(.63f,.65f,.73f,1));
        m.SetFloat("_ShadowBorderRange",.015f);
        m.SetColor("_ShadowBorderColor",new Color(1,.79f,.53f,1));
        m.SetFloat("_ShadowEnvStrength",.16f);
        m.SetFloat("_LightMinLimit",.022f); m.SetFloat("_LightMaxLimit",1.65f);
        m.SetFloat("_UseReflection",0); m.SetFloat("_UseRim",0);
        m.SetFloat("_Cull",0);
        if(glass)
        {
            m.SetFloat("_ZWrite",0); m.SetFloat("_Cutoff",.001f);
            m.renderQueue=3000;
        }
        if(organic)
        {
            m.SetFloat("_UseBumpMap",1);
            m.SetFloat("_BumpScale",.28f);
            m.SetTexture("_BumpMap",TextureAt(n.Replace("_Matte","_Normal.png")));
        }
        if(Outside(n))
        {
            m.SetFloat("_AsUnlit",1); m.SetFloat("_UseShadow",0);
            m.SetColor("_Color",Color.black);
            Emission(m,n=="Haze"?new Color(1.48f,1.78f,2.1f):RGB(new[]{"A4BFD1","B8CDDB","CCDDE9"}[n[8]-'0']).linear);
        }
        if(n=="15 Tube") Emission(m,new Color(1.65f,1.77f,1.75f));
        if(n=="16 Phosphor") Emission(m,new Color(.25f,1.8f,1.39f));
        if(n=="counter" || n=="phone" || n=="terminal" || n=="standby")
            Emission(m,Color.white*(n=="counter"?3.2f:n=="phone"?1.8f:n=="terminal"?1.22f:.46f),tex);
        return Asset(m,"Materials/"+n+".mat");
    }
    static byte[] Data(int id,int type,int stride,out int start,out int count)
    {
        var a=doc.accessors[id]; var view=doc.bufferViews[a.bufferView];
        if(a.componentType!=type || (view.byteStride!=0 && view.byteStride!=stride)) throw new Exception("Layout "+id);
        start=view.byteOffset+a.byteOffset; count=a.count;
        return buffers[view.buffer];
    }
    static float F(byte[] b,int at)=>BitConverter.ToSingle(b,at);
    static V G(byte[] b,int at)=>new V(F(b,at),F(b,at+4),-F(b,at+8));
    static void Geometry(GameObject go,int index,string module)
    {
        var parts=doc.meshes[index].primitives;
        var vs=new List<V>(); var ns=new List<V>(); var uv=new List<Vector2>(); var tris=new List<int[]>();
        foreach(var p in parts)
        {
            int offset=vs.Count;
            var pos=Data(p.attributes.POSITION,5126,12,out int a,out int len);
            var normals=Data(p.attributes.NORMAL,5126,12,out int b,out _);
            var uv0=Data(p.attributes.TEXCOORD_0,5126,8,out int u,out _);
            for(int i=0;i<len;i++,a+=12,b+=12,u+=8)
            {
                vs.Add(G(pos,a)); ns.Add(G(normals,b).normalized); uv.Add(new Vector2(F(uv0,u),1-F(uv0,u+4)));
            }
            var buf=Data(p.indices,5123,2,out int at,out int size);
            var indices=new int[size];
            for(int i=0;i<size;i+=3,at+=6)
            {
                indices[i]=offset+BitConverter.ToUInt16(buf,at);
                indices[i+1]=offset+BitConverter.ToUInt16(buf,at+4);
                indices[i+2]=offset+BitConverter.ToUInt16(buf,at+2);
            }
            tris.Add(indices);
        }
        var mesh=new Mesh{name=index.ToString("D2")+"_"+module+"_"+go.name};
        if(vs.Count>=65535) mesh.indexFormat=IndexFormat.UInt32;
        mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetUVs(0,uv);
        mesh.subMeshCount=tris.Count;
        for(int i=0;i<tris.Count;i++) mesh.SetTriangles(tris[i],i,false);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        go.AddComponent<MeshFilter>().sharedMesh=Asset(mesh,"Meshes/"+mesh.name+".asset");
        var r=go.AddComponent<MeshRenderer>();
        r.sharedMaterials=parts.Select(p=>mats[p.material]).ToArray();
        r.shadowCastingMode=module.StartsWith("A06")?ShadowCastingMode.Off:ShadowCastingMode.TwoSided;
        r.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }
    static void Pose(Transform t,Node n)
    {
        var x=n.translation; var q=n.rotation;
        if(x!=null && x.Length==3) t.localPosition=new V(x[0],x[1],-x[2]);
        if(q!=null && q.Length==4) t.localRotation=new Quaternion(-q[0],-q[1],q[2],q[3]);
    }
    static void AddNode(int i,GameObject go,string module)
    {
        var node=doc.nodes[i];
        // Mesh zero belongs to the floor body. JsonUtility uses zero for omitted integers as well.
        if(i==1 || node.mesh>0) Geometry(go,node.mesh,module);
        if(node.children!=null) foreach(int j in node.children)
        {
            var child=Add(doc.nodes[j].name,go.transform);
            Pose(child.transform,doc.nodes[j]);
            AddNode(j,child,module);
        }
    }
    static void Import()
    {
        doc=JsonUtility.FromJson<Document>(File.ReadAllText(Source+"Lab_Assembled.gltf"));
        if(doc.meshes.Length!=78 || doc.nodes[1].name!="Body") throw new Exception("Unexpected glTF revision");
        buffers=doc.buffers.Select(b=>File.ReadAllBytes(Source+b.uri)).ToArray();
        mats=doc.materials.Select(Surface).ToArray();
        modules=new Dictionary<string,GameObject>();
        var prefabs=new Dictionary<string,GameObject>();
        var art=Add("01   Architecture & props",root).transform;
        foreach(int i in doc.scenes[0].nodes)
        {
            var n=doc.nodes[i];
            string id=n.name.Split('•')[0].Trim();
            if(!prefabs.TryGetValue(id,out var prefab))
            {
                var g=Add(id);
                AddNode(i,g,id);
                prefab=PrefabUtility.SaveAsPrefabAsset(g,Dir+"Prefabs/"+id+".prefab");
                Object.DestroyImmediate(g);
                prefabs[id]=prefab;
            }
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,art);
            instance.name=n.name; Pose(instance.transform,n);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            modules[n.name]=instance;
        }
        buffers=null;
        var faces=art.GetComponentsInChildren<MeshFilter>().Sum(f=>f.sharedMesh.triangles.Length/3);
        Debug.Log($"LAB imported {prefabs.Count} prefabs / {modules.Count} instances / {mats.Length} materials / {faces} tris");
        if(faces!=94187) throw new Exception("Triangle mismatch "+faces);
    }
    static void CollisionAndNavigation()
    {
        d.collisionRoot=Add("02   Collision & walkable floor",root).transform;
        void Box(string name,float x,float z,float w,float depth,float top,float bottom=0)
        {
            var g=Add(name,d.collisionRoot);
            g.transform.position=new V(x,(bottom+top)/2,z);
            var col=g.AddComponent<BoxCollider>(); col.size=new V(w,top-bottom,depth);
        }
        Box("Floor",0,0,4.5f,7.5f,0,-.12f);
        Box("North",0,3.81f,4.5f,.12f,2.7f);
        Box("West",-2.31f,0,.12f,7.5f,2.7f);
        Box("South W",-1.35f,-3.81f,1.8f,.12f,2.7f);
        Box("South E",1.35f,-3.81f,1.8f,.12f,2.7f);
        Box("Door - closed",0,-3.78f,.9f,.09f,2.06f);
        Box("Door lintel",0,-3.81f,.9f,.12f,2.7f,2.06f);
        Box("East S",2.31f,-3.325f,.12f,.85f,2.7f);
        Box("East N",2.31f,1.945f,.12f,3.61f,2.7f);
        Box("Sill",2.305f,-1.38f,.14f,3.04f,.80f);
        Box("Window",2.31f,-1.38f,.11f,3.04f,2.28f,.8f);
        Box("Window head",2.31f,-1.38f,.12f,3.04f,2.7f,2.28f);
        Box("Wet screen",-2.2f,-2.55f,.13f,.92f,2.22f);
        Box("Beam",0,.75f,4.5f,.34f,2.7f,2.34f);
        foreach(int s in new[]{-1,1})
        {
            Box("Pier "+s,s*2.107f,.75f,.286f,.34f,2.34f);
            Box("Drapery "+s,s*1.66f,.75f,.64f,.16f,2.34f);
        }
        Box("Sink",-1.35f,-3.458f,1.68f,.584f,.86f);
        Box("Cupboard",-1.35f,-3.56f,1.68f,.38f,2.26f,1.58f);
        Box("Books",1.73f,-3.566f,.856f,.35f,1.84f);
        Box("Sofa",-1.84f,-1.1f,.81f,1.81f,.92f);
        Box("Coffee table",-.795f,-1.1f,.605f,1.23f,.404f);
        Box("Plush",-1.47f,-2.20f,.34f,.34f,.36f);
        Box("Icebox",-1.922f,.213f,.67f,.555f,1.10f);
        Box("Boxes A",-1.288f,.265f,.49f,.477f,.64f);
        Box("Boxes B",-.881f,.38f,.309f,.311f,.34f);
        Box("Boxes C",-1.08f,-.134f,.345f,.27f,.43f);
        Box("Window desk",1.838f,-.688f,.745f,1.643f,.734f);
        Box("Window chair",1.042f,-.692f,.60f,.60f,.98f);
        Box("Window shelving",1.984f,-.688f,.46f,1.643f,1.56f,.734f);
        Box("TV and cart",1.94f,-2.253f,.61f,.788f,1.04f);
        Box("Lab chair",-.711f,1.367f,.60f,.60f,.98f);
        Box("Work bench",0,2.193f,2.52f,.87f,.744f);
        Box("Coat rail",1.932f,2.356f,.52f,.64f,1.90f);
        Box("Tall locker",-1.905f,2.192f,.614f,1.3f,1.97f);
        Box("Crates",-1.81f,1.169f,.524f,.43f,.57f);
        Box("Stock W",-1.457f,3.415f,1.21f,.529f,2.20f);
        Box("Stock C",-.151f,3.415f,1.286f,.529f,2.20f);
        Box("Stock E",1.283f,3.415f,1.452f,.529f,2.20f);
        foreach(var id in new[]{"H01_Wave08","H02a_LabPC","H02b_WindowPC","F08_Fan","03_hanging_labcoat • Coat"})
        {
            var b=modules[id].GetComponentsInChildren<Renderer>().Select(r=>r.bounds).Aggregate((x,y)=>{x.Encapsulate(y);return x;});
            Box(id,b.center.x,b.center.z,b.size.x,b.size.z,b.max.y,b.min.y);
        }
        Physics.SyncTransforms();
        var sources=d.collisionRoot.GetComponentsInChildren<BoxCollider>().Select(c=>new NavMeshBuildSource{
            shape=NavMeshBuildSourceShape.Box,transform=c.transform.localToWorldMatrix,
            size=c.size,area=c.name=="Floor"?0:1,component=c
        }).ToList();
        var settings=NavMesh.GetSettingsByID(0);
        settings.agentHeight=1.75f; settings.agentRadius=.28f; settings.agentClimb=.14f;
        settings.overrideVoxelSize=true; settings.voxelSize=.025f; settings.minRegionArea=.13f;
        settings.overrideTileSize=true; settings.tileSize=384;
        var data=UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(new V(0,1.4f,0),new V(5,3.5f,8)),V.zero,Quaternion.identity);
        if(!data) throw new Exception("Navigation failed to bake");
        data.name="Lab_H175_R028";
        d.navigation=Asset(data,"Navigation/Lab_H175_R028.asset");
        d.route=new[]{new V(0,0,-3.32f),new V(-.06f,0,-2.04f),new V(.06f,0,-1.13f),new V(.35f,0,-.62f),new V(.12f,0,.75f),new V(.44f,0,1.34f)};
    }
    static void Cameras()
    {
        var group=Add("03   Staging   •   16 x 9",root).transform;
        Camera Shot(string name,V eye,V at,float lens)
        {
            var g=Add(name,group); g.tag="MainCamera"; g.transform.position=eye; g.transform.LookAt(at);
            var c=g.AddComponent<Camera>(); c.clearFlags=CameraClearFlags.SolidColor;
            c.nearClipPlane=.025f; c.farClipPlane=65; c.allowHDR=true; c.allowMSAA=false;
            
            if(lens>0) c.fieldOfView=2*Mathf.Atan(10.125f/lens)*Mathf.Rad2Deg;
            else { c.orthographic=true; c.orthographicSize=12.15f*9/32; }
            var urp=c.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing=true;
            urp.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality=AntialiasingQuality.High;
            return c;
        }
        d.shots=new[]{
            Shot("01_lounge",new V(.02f,.72f,-3.673f),new V(.035f,1.267f,.68f),16.5f),
            Shot("02_entrance",new V(-.979f,1.258f,.502f),new V(-.02f,.872f,-3.12f),19),
            Shot("03_window",new V(-1.344f,1.361f,-.229f),new V(1.866f,1.031f,-1.382f),23),
            Shot("04_experiment",new V(.068f,1.385f,.095f),new V(.115f,1.067f,2.218f),25),
            Shot("05_circulation",new V(11,14,-1.1f),new V(0,1.28f,0),0)
        };
        var cut=new[]{"A01b_Ceiling","A01c_Pendant","A02c_South","A02d_East","A02e_Beam","A03_Genkan","A06a_SlidingWindow","A06b_Skyline"};
        d.cutaway=cut.SelectMany(id=>modules[id].GetComponentsInChildren<Renderer>()).Concat(
          new[]{modules["A07_Galley"].transform.Find("Upper cabinets").GetComponent<Renderer>()}).ToArray();
        d.skylineRenderer=modules["A06b_Skyline"].GetComponentInChildren<Renderer>();
        d.fixtures=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterials.Any(m=>m.name=="15 Tube")).Cast<Renderer>().ToArray();
    }
    static Color RGB(string hex)
    {
        if(!ColorUtility.TryParseHtmlString("#"+hex,out var c)) throw new Exception(hex);
        return c;
    }
    static void Lighting()
    {
        var group=Add("04   Light & grade",root).transform;
        d.rigs=new LabDirector.Rig[3];
        for(int i=0;i<3;i++)
        {
            string key=((LabDirector.TimeOfDay)i).ToString();
            var g=Add(key,group);
            bool day=i==0, dusk=i==1;
            var rig=d.rigs[i]=new LabDirector.Rig();
            rig.sky=RGB(day?"AECCE5":dusk?"BD9DD4":"6081BF");
            rig.equator=RGB(day?"B6ABA1":dusk?"A27B97":"505E8B");
            rig.ground=RGB(day?"937563":dusk?"77475C":"39314B");
            rig.background=RGB(day?"94AEBD":dusk?"704466":"192748");
            Light Lamp(string name,LightType type,string color,float power,V pos,float range)
            {
                var obj=Add(name,g.transform); obj.transform.position=pos;
                var l=obj.AddComponent<Light>(); l.type=type;
                l.color=RGB(color); l.intensity=power; l.range=range;
                l.shadows=LightShadows.None; l.renderMode=LightRenderMode.ForcePixel;
                l.GetUniversalAdditionalLightData().usePipelineSettings=false;
                return l;
            }
            rig.sun=Lamp("Window key",LightType.Directional,day?"FFF0D0":dusk?"FFA16B":"6E9FF8",
                day?1.50f:dusk?.96f:.31f,new V(3,3,0),10);
            rig.sun.transform.forward=day?new V(-1,-.53f,.31f):dusk?new V(-1,-.27f,-.41f):new V(-1,-.68f,.36f);
            rig.sun.shadows=LightShadows.Soft; rig.sun.shadowStrength=.95f;
            rig.sun.shadowBias=.12f; rig.sun.shadowNormalBias=.19f; rig.sun.shadowNearPlane=.1f;
            Lamp("Street bounce",LightType.Point,day?"FFEDCC":dusk?"FF7027":"468DFF",
                day?1.42f:dusk?1.40f:.67f,new V(1.34f,1.90f,-1.62f),4.6f);
            Lamp("Lounge fill",LightType.Point,day?"FFECCC":dusk?"F5B59F":"C8CAFF",
                day?.71f:dusk?.53f:.48f,new V(-.60f,2.15f,-1.42f),3.7f);
            Lamp("Pendant",LightType.Point,day?"FFE6C6":dusk?"FFC384":"FFE6AE",
                day?1.18f:dusk?1.23f:1.55f,new V(.02f,1.95f,1.87f),3.2f);
            Lamp("Terminal spill",LightType.Point,"61E8EC",day?.055f:dusk?.085f:.20f,new V(-.70f,1.19f,1.63f),1.2f);
            Lamp("Counter spill",LightType.Point,"FF7B24",day?.025f:dusk?.058f:.115f,new V(.54f,1.38f,1.68f),1.04f);
            var volume=g.AddComponent<Volume>(); volume.isGlobal=true; volume.priority=20;
            var path=Dir+"Lighting/"+key+".asset";
            var p=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if(!p) {p=ScriptableObject.CreateInstance<VolumeProfile>(); p.name=key; AssetDatabase.CreateAsset(p,path);}
            T Effect<T>() where T:VolumeComponent
            {
                if(!p.TryGet<T>(out var e))
                {
                    e=p.Add<T>(true); e.name=typeof(T).Name; AssetDatabase.AddObjectToAsset(e,p);
                }
                EditorUtility.SetDirty(e);
                return e;
            }
            Effect<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var bloom=Effect<Bloom>(); bloom.threshold.Override(day?1.02f:.90f); bloom.intensity.Override(day?.27f:dusk?.30f:.38f);
            bloom.scatter.Override(.59f);
            var grade=Effect<ColorAdjustments>(); grade.postExposure.Override(day?.05f:dusk?-.10f:-.17f);
            grade.contrast.Override(day?9f:dusk?10f:8f); grade.saturation.Override(day?5f:dusk?2f:1f);
            var vignette=Effect<Vignette>(); vignette.intensity.Override(day?.14f:dusk?.19f:.23f); vignette.smoothness.Override(.58f);
            EditorUtility.SetDirty(p); volume.sharedProfile=p;
            rig.tube=mats.First(m=>m.name=="15 Tube");
            rig.skyline=d.skylineRenderer.sharedMaterials;
            if(!day)
            {
                var tube=new Material(rig.tube){name="15 Tube "+key};
                Emission(tube,dusk?new Color(.14f,.10f,.12f):new Color(.025f,.055f,.1f));
                rig.tube=Asset(tube,"Lighting/"+tube.name+".mat");
                for(int j=0;j<rig.skyline.Length;j++)
                {
                    var orig=rig.skyline[j]; if(!Outside(orig.name))continue;
                    var m=new Material(orig){name=orig.name+" "+key};
                    int k=orig.name=="Haze"?3:orig.name[8]-'0';
                    var colors=dusk?new[]{"63506A","AF6F78","ED915F","FFBE76"}:new[]{"11192C","1E325C","32487B","577EB2"};
                    Emission(m,RGB(colors[k]).linear*(dusk&&k==3?2.45f:1f));
                    rig.skyline[j]=Asset(m,"Lighting/"+m.name+".mat");
                }
            }
        }
    }
    public static void Build()
    {
        Debug.Log("LAB " + Application.unityVersion+" / "+SystemInfo.graphicsDeviceName+" / "+GraphicsSettings.currentRenderPipeline.name);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        RenderSettings.skybox=null; RenderSettings.fog=false;
        root=Add("LAB   /   Time and cameras").transform;
        d=root.gameObject.AddComponent<LabDirector>(); d.enabled=false;
        Import(); CollisionAndNavigation(); Cameras(); Lighting();
        new Occlusion().Bake(); ApplyOcclusion(); PaintScene();
        d.enabled=true;
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,ScenePath)) throw new Exception("Save scene");
        Debug.Log("LAB saved "+ScenePath);
    }
}
