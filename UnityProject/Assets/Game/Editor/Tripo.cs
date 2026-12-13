using System.Linq;
using UnityEditor;
using UnityEngine;
namespace M2
{
    class Tripo : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if(!assetPath.StartsWith("Assets/Game/Resources/M2/Motion/")) return;
            var model=(ModelImporter)assetImporter;
            model.materialImportMode=ModelImporterMaterialImportMode.None;
            model.animationType=ModelImporterAnimationType.Human;
            model.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            model.importAnimation=true;
        }
        static void Configure(ModelImporter model)
        {
            var clips=model.defaultClipAnimations;
            foreach(var c in clips)
            {
                c.name=System.IO.Path.GetFileNameWithoutExtension(model.assetPath);
                c.loopTime=true;
                c.loopPose=true;
                c.lockRootRotation=c.lockRootHeightY=c.lockRootPositionXZ=true;
                c.keepOriginalOrientation=false;
                c.keepOriginalPositionY=false;
                c.heightFromFeet=true;
            }
            model.clipAnimations=clips;
        }
        public static void Rebuild()
        {
            foreach(var id in AssetDatabase.FindAssets("t:Model",new[]{"Assets/Game/Resources/M2/Motion"}))
            {
                var m=(ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(id));
                Configure(m);
                m.SaveAndReimport();
            }
        }
        public static void Check()
        {
            Rebuild();
            var clips=Resources.LoadAll<AnimationClip>("M2/Motion");
            foreach(var c in clips) Debug.Log($"TRIPO {c.name} {c.humanMotion} {c.length} loop={c.isLooping}");
            EditorApplication.Exit(clips.Count(c=>c.humanMotion && c.isLooping)==10?0:1);
        }
    }
}
