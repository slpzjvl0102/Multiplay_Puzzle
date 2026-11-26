using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class CoopSceneListSyncTests
{
    // Batch entry point without -quit: verify the Editor delayCall path as well.
    public static void RunQueued()
    {
        Run();
        var original = EditorBuildSettings.globalScenes;
        EditorBuildSettings.globalScenes = original.Where(s => s.path != "Assets/Stage02.unity").ToArray();
        CoopSceneListSync.Queue();
        EditorApplication.delayCall += () =>
        {
            int exitCode = 0;
            try
            {
                if (!EditorBuildSettings.globalScenes.Any(s => s.path == "Assets/Stage02.unity" && s.enabled))
                    throw new Exception("Queued sync did not restore Stage02");
                File.AppendAllText("Verification/scene-list-sync.txt", "PASS Editor delayCall automatically restores missing Stage02\n");
            }
            catch (Exception e)
            {
                exitCode = 1;
                File.AppendAllText("Verification/scene-list-sync.txt", "FAIL " + e + "\n");
            }
            finally
            {
                EditorBuildSettings.globalScenes = original;
                EditorApplication.Exit(exitCode);
            }
        };
    }

    [MenuItem("Coop/Verification/Stage Scene List Sync")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play first");
        var original = EditorBuildSettings.globalScenes;
        var active = UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile();
        if (active && active.overrideGlobalScenes)
            throw new InvalidOperationException("Run test using a platform profile");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var files = Directory.GetFiles("Assets", "*.unity", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles("Assets", "*.prefab", SearchOption.AllDirectories))
            .ToDictionary(p => p, File.ReadAllBytes);
        int count = 0;
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok)
                throw new Exception(text);
            File.AppendAllText("Verification/scene-list-sync.txt", "PASS " + text + "\n");
            count++;
        };
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/scene-list-sync.txt", "");
        try
        {
            string bootstrap = CoopBootstrapSetup.Bootstrap;
            string[] required = { bootstrap, "Assets/Stage01.unity", "Assets/Stage02.unity" };
            var extra = "Assets/Tests/InventoryFixtures/InventoryFixture.unity";
            var input = new[] { new EditorBuildSettingsScene(extra, false), new EditorBuildSettingsScene(required[1], false) };
            var merged = CoopSceneListSync.Merge(input, required);
            check(merged[0].path == bootstrap && merged[0].enabled, "Bootstrap first and enabled");
            check(merged.Any(s => s.path == extra && !s.enabled), "Unrelated disabled Scene preserved");
            check(required.All(p => merged.Count(s => s.path == p && s.enabled) == 1), "Missing Stage added and disabled registered Stage enabled");
            check(CoopSceneListSync.Same(merged, CoopSceneListSync.Merge(merged, required)), "Repeated sync is idempotent");
            EditorBuildSettings.globalScenes = input;
            CoopSceneListSync.Sync();
            check(required.All(p => EditorBuildSettings.globalScenes.Any(s => s.path == p && s.enabled)), "Saved Bootstrap registers actual Stage01 and Stage02");
            check(EditorBuildSettings.globalScenes.Any(s => s.path == extra && !s.enabled), "Actual settings retain unrelated Scene");
            var before = EditorBuildSettings.globalScenes;
            CoopSceneListSync.Sync();
            check(CoopSceneListSync.Same(before, EditorBuildSettings.globalScenes), "Actual second sync makes no change");
            check(files.All(pair => pair.Value.SequenceEqual(File.ReadAllBytes(pair.Key))), "All Scene and Prefab bytes preserved");
            var after = EditorSceneManager.GetSceneManagerSetup();
            check(setup.Length == after.Length && setup.Zip(after, (a, b) => a.path == b.path && a.isActive == b.isActive && a.isLoaded == b.isLoaded).All(v => v), "Open Scene setup preserved");
            File.AppendAllText("Verification/scene-list-sync.txt", "TOTAL " + count + " passed\n");
        }
        finally
        {
            EditorBuildSettings.globalScenes = original;
        }
    }
}
