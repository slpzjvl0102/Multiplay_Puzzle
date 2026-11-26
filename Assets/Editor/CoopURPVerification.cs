using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PriorityVolumes;
public static class CoopURPVerification
{
    [MenuItem("Coop/Verification/URP Assets and Geometry")]
    public static void Run()
    {
        if (!(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset))
            throw new Exception("Default pipeline is not URP");
        for (int i = 0; i < QualitySettings.names.Length; i++)
            if (!(QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset))
                throw new Exception("Quality level does not use URP: " + i);
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m.shader || !m.shader.name.StartsWith("Universal Render Pipeline/") || !m.HasProperty("_BaseColor"))
                throw new Exception("Incompatible material: " + path);
        }
        CoopBoundaryTests.Run();
        CoopPlaytestFixTests.Run();
        CoopRenderPriorityTests.Run();
        CoopSceneObjectiveTests.Run();
        Directory.CreateDirectory("Verification/URP");
        File.WriteAllText("Verification/URP/assets-and-geometry.txt", "PASS URP default and Quality pipelines\nPASS All Materials use URP shaders and BaseColor\nPASS Boundary, seam, priority and objective regression checks\n");
    }
}
