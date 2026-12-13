using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabEnvironment;
using V=UnityEngine.Vector3;

public static partial class LabBuild
{
    // One static UV1 layout, shared by every time of day. It contains visibility only.
    sealed class Occlusion
    {
        const int W=4096, Batch=32768;
        struct Face
        {
            public V a,b,c;
            public V Center=>a+(b+c)/3;
        }
        struct TreeNode {public V lo; public int end; public V hi; public int first,count;}
        struct Sample {public V p,n; public int pixel;}
        List<Face> faces=new List<Face>();
        List<TreeNode> tree=new List<TreeNode>();
        Sample[] points=new Sample[Batch];
        float[] values=new float[Batch];
        int used,texels;
        byte[] image=new byte[W*W];
        ComputeShader kernel;
        ComputeBuffer rays,result;
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-b.x*a.y;
        void Node(int start,int count)
        {
            int id=tree.Count;
            var bounds=new Bounds(faces[start].a,V.zero);
            for(int j=start;j<start+count;j++)
            {
                var t=faces[j];
                bounds.Encapsulate(t.a); bounds.Encapsulate(t.a+t.b); bounds.Encapsulate(t.a+t.c);
            }
            var b=new TreeNode{lo=bounds.min-V.one*.0001f,hi=bounds.max+V.one*.0001f};
            tree.Add(b);
            if(count<=6){ b.first=start;b.count=count; }
            else
            {
                var size=bounds.size;
                int axis=size.x>size.y?(size.x>size.z?0:2):(size.y>size.z?1:2);
                faces.Sort(start,count,Comparer<Face>.Create((a,c)=>a.Center[axis].CompareTo(c.Center[axis])));
                int split=count/2;
                Node(start,split); Node(start+split,count-split);
            }
            b.end=tree.Count; tree[id]=b;
        }
        void Flush()
        {
            if(used==0)return;
            kernel.SetInt("count",used);
            rays.SetData(points,0,0,used);
            kernel.Dispatch(0,(used+63)/64,1,1);
            result.GetData(values,0,0,used);
            for(int i=0;i<used;i++) image[points[i].pixel]=(byte)Mathf.Clamp(Mathf.RoundToInt(values[i]*255),1,255);
            texels+=used; used=0;
        }
        void Rasterize(MeshFilter obj,RectInt box)
        {
            var mesh=obj.sharedMesh;
            Vector2[] uv;
            {
                UnwrapParam.SetDefaults(out var options);
                options.hardAngle=72; options.packMargin=3f/box.width;
                Unwrapping.GenerateSecondaryUVSet(mesh,options);
                uv=mesh.uv2;
            }
            if(uv.Length!=mesh.vertexCount) throw new Exception("Cannot unwrap "+mesh.name);
            for(int i=0;i<uv.Length;i++) uv[i]=new Vector2(box.x+4+uv[i].x*(box.width-8),box.y+4+uv[i].y*(box.height-8))/W;
            mesh.uv2=uv; EditorUtility.SetDirty(mesh);
            var vertices=mesh.vertices.Select(obj.transform.TransformPoint).ToArray();
            var normals=mesh.normals.Select(obj.transform.TransformDirection).ToArray();
            var tri=mesh.triangles;
            for(int i=0;i<tri.Length;i+=3)
            {
                int a=tri[i],b=tri[i+1],c=tri[i+2];
                Vector2 u=uv[a]*W-Vector2.one*.5f, v=uv[b]*W-Vector2.one*.5f, w=uv[c]*W-Vector2.one*.5f;
                Vector2 lo=Vector2.Min(u,Vector2.Min(v,w)), hi=Vector2.Max(u,Vector2.Max(v,w));
                v-=u; w-=u;
                float det=Cross(v,w); if(Mathf.Abs(det)<.00001f)continue;
                for(int y=Mathf.CeilToInt(lo.y);y<=hi.y;y++)
                for(int x=Mathf.CeilToInt(lo.x);x<=hi.x;x++)
                {
                    Vector2 q=new Vector2(x,y)-u;
                    float m=Cross(q,w)/det,n=Cross(v,q)/det,l=1-m-n;
                    if(m<0||n<0||l<0)continue;
                    points[used++]=new Sample{pixel=x+y*W,p=vertices[a]*l+vertices[b]*m+vertices[c]*n,n=normals[a]*l+normals[b]*m+normals[c]*n};
                    if(used==Batch)Flush();
                }
            }
        }
        void Save()
        {
            // Extend islands and soften very small seams before BC compression.
            var other=new byte[image.Length];
            for(int k=0;k<6;k++)
            {
                for(int i=W+1;i<image.Length-W-1;i++)
                {
                    int sum=0,count=0;
                    if(image[i]>0 && k<5) {other[i]=image[i]; continue;}
                    for(int offset=-W;offset<=W;offset+=W)for(int dx=-1;dx<=1;dx++)
                    {
                        byte v=image[i+offset+dx]; if(v==0)continue;
                        sum+=v;count++;
                    }
                    other[i]=(byte)(count>0?sum/count:0);
                }
                (other,image)=(image,other);
            }
            var raw=new byte[image.Length*3];
            for(int i=0;i<image.Length;i++)raw[3*i]=raw[3*i+1]=raw[3*i+2]=image[i]==0?(byte)255:image[i];
            var tex=new Texture2D(W,W,TextureFormat.RGB24,false,true);
            tex.LoadRawTextureData(raw); tex.Apply();
            const string path=Dir+"Lighting/Lab_AO.png";
            File.WriteAllBytes(path,tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=false; importer.maxTextureSize=W; importer.anisoLevel=4;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            Debug.Log($"LAB baked {texels} samples on {faces.Count} faces");
        }
        public void Bake()
        {
            var meshes=d.GetComponentsInChildren<MeshFilter>(true).Where(m=>!m.sharedMesh.name.Contains("A06b_")).ToArray();
            foreach(var o in meshes)
            {
                if(o.sharedMesh.name.Contains("A06a_"))continue;
                var verts=o.sharedMesh.vertices.Select(o.transform.TransformPoint).ToArray();
                var tri=o.sharedMesh.triangles;
                for(int k=0;k<tri.Length;k+=3)
                {
                    V a=verts[tri[k]];
                    faces.Add(new Face{a=a,b=verts[tri[k+1]]-a,c=verts[tri[k+2]]-a});
                }
            }
            Node(0,faces.Count);
            kernel=AssetDatabase.LoadAssetAtPath<ComputeShader>(Dir+"Editor/LabOcclusion.compute");
            using(var ts=new ComputeBuffer(tree.Count,36))
            using(var fs=new ComputeBuffer(faces.Count,36))
            using(var r=new ComputeBuffer(Batch,28))
            using(var o=new ComputeBuffer(Batch,4))
            {
                ts.SetData(tree); fs.SetData(faces);
                rays=r;result=o;
                kernel.SetBuffer(0,"tree",ts); kernel.SetBuffer(0,"faces",fs);
                kernel.SetBuffer(0,"samples",r); kernel.SetBuffer(0,"visibility",o);
                kernel.SetInt("nodes",tree.Count);
                var layout=meshes.GroupBy(m=>m.sharedMesh).Select(g=>g.First()).Select(o=>{
                    var size=o.sharedMesh.bounds.size;
                    float area=size.x*size.z+size.y*(size.x+size.z);
                    float weight=Mathf.Sqrt(area);
                    return (obj:o,weight:Mathf.Clamp(weight,.8f,6f));
                }).OrderByDescending(x=>x.weight).ToList();
                var boxes=new List<RectInt>();
                for(float scale=280;scale>=50;scale-=5)
                {
                    int x=0,y=0,height=0; boxes.Clear();
                    foreach(var item in layout)
                    {
                        int n=16*Mathf.CeilToInt(item.weight*scale/16);
                        if(x+n>W){x=0;y+=height;height=0;}
                        if(y+n>W)break;
                        boxes.Add(new RectInt(x,y,n,n)); x+=n; height=Math.Max(n,height);
                    }
                    if(boxes.Count==layout.Count)break;
                }
                for(int i=0;i<layout.Count;i++)
                {
                    if(i%10==0)Debug.Log($"LAB AO {i}/{layout.Count}, {texels} texels");
                    Rasterize(layout[i].obj,boxes[i]);
                }
                Flush();
            }
            Save();
        }
    }
    static void ApplyOcclusion()
    {
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"Lighting/Lab_AO.png");
        foreach(var m in mats)
        {
            if(Outside(m.name)||m.name=="Street glass"||m.name=="15 Tube") continue;
            m.SetFloat("_UseMain2ndTex",1); m.SetTexture("_Main2ndTex",tex);
            m.SetFloat("_Main2ndTexBlendMode",3); m.SetFloat("_Main2ndTex_UVMode",1);
            m.SetColor("_Color2nd",new Color(1,1,1,.93f)); EditorUtility.SetDirty(m);
        }
    }
    public static void BakeAndTest()
    {
        EditorSceneManager.OpenScene(ScenePath);
        d=UnityEngine.Object.FindAnyObjectByType<LabDirector>();
        mats=d.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials).Distinct().ToArray();
        new Occlusion().Bake(); ApplyOcclusion(); AssetDatabase.SaveAssets(); Play();
    }
}
