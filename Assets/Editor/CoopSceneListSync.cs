using System;
using System.Linq;
using PriorityVolumes;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;

// Read saved authoring only: registering a Scene must not save or edit its map.
[InitializeOnLoad]
public static class CoopSceneListSync
{
    static bool queued;

    static CoopSceneListSync()
    {
        EditorSceneManager.sceneSaved += scene => Queue();
        EditorApplication.projectChanged += Queue;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                Queue();
        };
        Queue();
    }

    internal static void Queue()
    {
        if (queued)
            return;
        queued = true;
        EditorApplication.delayCall += Flush;
    }

    static void Flush()
    {
        queued = false;
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            Queue();
            return;
        }
        try
        {
            Sync();
        }
        catch (Exception e)
        {
            Debug.LogWarning("Scene List 자동 등록: " + e.Message);
        }
    }

    [MenuItem("Coop/Bootstrap/Sync Stage Scene List")]
    public static void Sync()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            return;
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(CoopBootstrapSetup.Bootstrap))
            return;
        string[] paths;
        var preview = EditorSceneManager.OpenPreviewScene(CoopBootstrapSetup.Bootstrap);
        try
        {
            var managers = preview.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<GameSessionManager>(true)).ToArray();
            if (managers.Length != 1)
                throw new InvalidOperationException("Bootstrap에는 GameSessionManager가 하나 필요합니다.");
            paths = (managers[0].stages ?? Array.Empty<StageSceneEntry>())
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.scenePath))
                .Select(s => s.scenePath).Distinct().ToArray();
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        var missing = paths.Where(p => !AssetDatabase.LoadAssetAtPath<SceneAsset>(p)).ToArray();
        if (missing.Length > 0)
            Debug.LogWarning("Scene List: 아직 저장되지 않았거나 경로가 잘못된 Stage: " + string.Join(", ", missing));
        paths = new[] { CoopBootstrapSetup.Bootstrap }.Concat(paths.Except(missing)).Distinct().ToArray();
        var global = EditorBuildSettings.globalScenes;
        var merged = Merge(global, paths);
        if (!Same(global, merged))
            EditorBuildSettings.globalScenes = merged;

        // A custom active profile may override the shared Scene List.
        var profile = BuildProfile.GetActiveBuildProfile();
        if (profile && profile.overrideGlobalScenes)
        {
            merged = Merge(profile.scenes, paths);
            if (!Same(profile.scenes, merged))
            {
                profile.scenes = merged;
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssetIfDirty(profile);
            }
        }
    }

    internal static EditorBuildSettingsScene[] Merge(EditorBuildSettingsScene[] current, string[] required)
    {
        var result = current.Where(s => s.path != CoopBootstrapSetup.Bootstrap)
            .Select(s => new EditorBuildSettingsScene(s.path, s.enabled || required.Contains(s.path))).ToList();
        result.Insert(0, new EditorBuildSettingsScene(CoopBootstrapSetup.Bootstrap, true));
        foreach (var path in required)
            if (!result.Any(s => s.path == path))
                result.Add(new EditorBuildSettingsScene(path, true));
        return result.ToArray();
    }

    internal static bool Same(EditorBuildSettingsScene[] a, EditorBuildSettingsScene[] b) =>
        a.Length == b.Length && a.Zip(b, (x, y) => x.path == y.path && x.enabled == y.enabled).All(v => v);
}
