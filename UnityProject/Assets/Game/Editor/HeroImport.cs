using UnityEngine;
using UnityEditor;
using System.Linq;
using System.IO;
namespace M3 {
public class HeroImport:AssetPostprocessor {
 const string path="Assets/Game/Resources/Canon/Hero/";
 void OnPreprocessTexture(){
    if(!assetPath.StartsWith(path))return;
    var a=(TextureImporter)assetImporter;
    a.maxTextureSize=assetPath.EndsWith("Peel_Base.png")?4096:2048;
    if(assetPath.EndsWith("_N.png")||assetPath.EndsWith("NormalGL.png"))a.textureType=TextureImporterType.NormalMap;
    if(assetPath.EndsWith("_MS.png")||assetPath.EndsWith("Glow.png"))a.sRGBTexture=false;
    a.mipmapEnabled=true;a.anisoLevel=6;a.npotScale=TextureImporterNPOTScale.None;
 }
 void OnPreprocessModel(){
    if(!assetPath.StartsWith(path))return;
    var a=(ModelImporter)assetImporter;
    a.importAnimation=false;a.preserveHierarchy=true;a.importNormals=ModelImporterNormals.Import;
 }
 public static void Check(){
   UnityEditor.SceneManagement.EditorSceneManager.OpenScene(M1.Assemble.Destination);
   using var w=new StreamWriter("../verification/canon_v03/geometry.txt");
   void Describe(Transform t){
     var rr=t.GetComponentsInChildren<Renderer>();
     if(rr.Length==0)return;
     var b=rr.First().bounds; foreach(var r in rr)b.Encapsulate(r.bounds);
     w.WriteLine($"{t.name} p={t.position:F4} r={t.eulerAngles:F1} c={b.center:F4} size={b.size:F4} {string.Join(" ",rr.SelectMany(r=>r.sharedMaterials).Where(m=>m).Select(m=>m.name).Distinct())}");
   }
   foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
     if(t.parent && t.parent.name.StartsWith("01   Architecture"))Describe(t);
   foreach(var file in Directory.GetFiles(path,"*.fbx")){
    var t=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(file)).transform;
    Describe(t);
    foreach(var c in t.GetComponentsInChildren<Transform>()) Describe(c);
   }
 }
}}
