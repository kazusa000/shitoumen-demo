#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;

// Editor-only captures for triangle tests on the skinned surfaces, after VRM evaluation.
// Store topology once. Vertices are written in avatar space, in metres.
public static class KurisuHairProbe
{
    static int samples;
    static readonly string[] Names={"Tresses","Wardrobe","Performance"};
    public static void Record(Transform root,string folder,string tag){
        var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var pose=root.GetComponentsInChildren<Transform>(true);
        using var output=new BinaryWriter(File.Open(Path.Combine(folder,"mesh_samples.bin"),samples==0?FileMode.Create:FileMode.Append));
        var temp=new Mesh();
        foreach(var name in Names){
            var r=skins.Single(s=>s.name==name);
            var src=r.sharedMesh;
            if(samples==0){
                output.Write(src.vertexCount);
                var mats=r.sharedMaterials;
                output.Write(src.subMeshCount);
                for(int i=0;i<src.subMeshCount;i++){
                    var tri=src.GetTriangles(i);
                    output.Write(name=="Tresses"?"Hair":mats[i].name.Split(' ')[0]);
                    output.Write(tri.Length);
                    foreach(var j in tri)output.Write(j);
                }
            }
            r.BakeMesh(temp);
            var mat=root.worldToLocalMatrix*r.localToWorldMatrix;
            foreach(var v in temp.vertices){
                var q=mat.MultiplyPoint3x4(v);
                output.Write(q.x);output.Write(q.y);output.Write(q.z);
            }
            temp.Clear();
        }
        UnityEngine.Object.Destroy(temp);
        var rotations=string.Join(" ",new[]{"leftHair2","rightHair2","ForeHair2"}.Select(n=>n+"="+pose.First(t=>t.name==n).localRotation.ToString("F7")));
        Debug.Log($"KURISU R11 frame {samples++} {tag} {rotations}");
    }
}
#endif
