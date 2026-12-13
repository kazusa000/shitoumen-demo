using System;
using System.Linq;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class VerifyPocEnvironment
{
    public static void Run()
    {
        Require(Application.unityVersion == "6000.7.0f1", Application.unityVersion);
        Require(!EditorUtility.scriptCompilationFailed, "Script compilation failed.");
        var packages = PackageInfo.GetAllRegisteredPackages();
        foreach (var name in new[] { "com.unity.render-pipelines.universal", "com.vrmc.vrm", "com.vrmc.gltf", "jp.lilxyzw.liltoon", "com.hecomi.ulipsync" })
        {
            var package = packages.Single(p => p.name == name);
            Debug.Log($"[PoC] {name} {package.version} ({package.source})");
        }

        var defaultAsset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        var activeAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        Require(defaultAsset != null && activeAsset != null, "URP is not configured in Graphics and Quality settings.");
        Require(activeAsset.scriptableRenderer is UniversalRenderer, "The active URP renderer is invalid.");
        Debug.Log($"[PoC] URP default={defaultAsset.name}; active={activeAsset.name}; renderer={activeAsset.scriptableRenderer.GetType().Name}; graphics={SystemInfo.graphicsDeviceType}");

        foreach (var typeName in new[] { "UniVRM10.Vrm10Instance", "uLipSync.uLipSync" })
        {
            var type = TypeCache.GetTypesDerivedFrom<MonoBehaviour>().FirstOrDefault(t => t.FullName == typeName);
            Require(type != null, $"Compiled type {typeName} is missing.");
            Debug.Log($"[PoC] Compiled {typeName} in {type.Assembly.GetName().Name}");
        }

        foreach (var name in new[] { "Universal Render Pipeline/Lit", "VRM10/Universal Render Pipeline/MToon10", "lilToon" })
        {
            var shader = Shader.Find(name);
            Require(shader != null && shader.isSupported, $"Unsupported or missing shader {name}.");
            var errors = ShaderUtil.GetShaderMessages(shader).Where(message => message.severity.ToString() == "Error").ToArray();
            Require(errors.Length == 0, $"{name}: {string.Join("; ", errors.Select(error => error.message))}");
            Debug.Log($"[PoC] Shader {name}: supported, no errors");
        }

        Debug.Log("[PoC] PASS: package compilation and URP configuration");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
