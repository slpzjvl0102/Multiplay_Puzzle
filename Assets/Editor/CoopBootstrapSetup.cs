using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;
using PriorityVolumes;

public static class CoopBootstrapSetup
{
    public const string Bootstrap = "Assets/Bootstrap.unity";
    public static bool VerificationBuild;

    public static StageSceneEntry[] VerificationStages() => new[]{
  new StageSceneEntry{stageId="scene-test-1",displayName="Scene Test 1",scenePath=CoopPrototype2Assets.Fixture},
  new StageSceneEntry{stageId="scene-test-2",displayName="Scene Test 2",scenePath=CoopInventoryTests.Fixture},
  new StageSceneEntry{stageId="scene-test-3",displayName="Scene Test 3",scenePath=CoopPrototype2Assets.Fixture}};

    [MenuItem("Coop/Bootstrap/Create Bootstrap (preserve open Scene)")]
    public static void Create()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play first");
        if (!File.Exists(Bootstrap))
        {
            var original = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var g = new GameObject("GameSessionManager");
                SceneManager.MoveGameObjectToScene(g, scene);
                var m = g.AddComponent<GameSessionManager>();
                m.stages = new[] { new StageSceneEntry { stageId = "coop", displayName = "Stage01", scenePath = "Assets/Stage01.unity" } };
                m.loadingPresentation = new GameObject("Loading Camera and Light");
                m.loadingPresentation.transform.SetParent(g.transform, false);
                var camera = new GameObject("Loading Camera").AddComponent<Camera>();
                camera.transform.SetParent(m.loadingPresentation.transform, false);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                var light = new GameObject("Loading Light").AddComponent<Light>();
                light.transform.SetParent(m.loadingPresentation.transform, false);
                light.type = LightType.Directional;
                EditorSceneManager.SaveScene(scene, Bootstrap);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                SceneManager.SetActiveScene(original);
            }
        }
        var existing = EditorBuildSettings.scenes.Where(s => s.path != Bootstrap).ToList();
        if (!existing.Any(s => s.path == "Assets/Stage01.unity"))
            existing.Add(new EditorBuildSettingsScene("Assets/Stage01.unity", true));
        existing.Insert(0, new EditorBuildSettingsScene(Bootstrap, true));
        EditorBuildSettings.scenes = existing.ToArray();
    }

    public static string[] CurrentStageScenes()
    {
        if (!File.Exists(Bootstrap))
            throw new BuildFailedException("Bootstrap Scene이 없습니다.");
        var preview = EditorSceneManager.OpenPreviewScene(Bootstrap);
        string[] paths;
        try
        {
            var managers = preview.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameSessionManager>(true)).ToArray();
            if (managers.Length != 1)
                throw new BuildFailedException("Bootstrap에는 GameSessionManager가 하나 필요합니다.");
            var stages = managers[0].stages;
            if (stages.Length == 0 || stages.Any(s => s == null || string.IsNullOrWhiteSpace(s.stageId) || string.IsNullOrWhiteSpace(s.scenePath)) || stages.Select(s => s.stageId).Distinct().Count() != stages.Length)
                throw new BuildFailedException("Bootstrap의 Stage 목록, 고유 ID, Scene Path를 확인하세요.");
            paths = stages.Select(s => s.scenePath).Distinct().ToArray();
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
        foreach (var path in paths)
        {
            if (path == Bootstrap || !AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                throw new BuildFailedException("잘못된 Stage Scene: " + path);
            var stage = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var maps = stage.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CoopMapAuthoring>()).ToArray();
                if (maps.Length != 1)
                    throw new BuildFailedException(path + ": CoopMapAuthoring이 하나 필요합니다.");
                try
                {
                    maps[0].Capture();
                }
                catch (Exception e)
                {
                    throw new BuildFailedException(path + ": " + e.Message);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(stage);
            }
        }
        return new[] { Bootstrap }.Concat(paths).ToArray();
    }

    [MenuItem("Coop/Bootstrap/Build Current Stage Player")]
    public static void BuildCurrentStages()
    {
        if (EditorApplication.isPlaying)
            throw new BuildFailedException("Play를 종료한 뒤 Build하세요.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new BuildFailedException("현재 Scene 변경사항을 저장한 뒤 Build하세요. 저장된 Stage를 사용합니다.");
        AssetDatabase.SaveAssets();
        var scenes = CurrentStageScenes();
        CoopSceneListSync.Sync();
        var solid = CoopRenderAssets.Solid;
        const string output = "work/StagePlayer/Coop.exe";
        Directory.CreateDirectory("work/StagePlayer");
        Directory.CreateDirectory("Verification");
        VerificationBuild = false;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, target = BuildTarget.StandaloneWindows64, locationPathName = output, options = BuildOptions.Development });
        File.WriteAllText("Verification/current-stage-build.txt", report.summary.result + " errors=" + report.summary.totalErrors + "\n" + string.Join("\n", scenes));
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("현재 Stage Build 실패: Console을 확인하세요.");
        Debug.Log("현재 Stage Build 완료: " + Path.GetFullPath(output) + "\n" + string.Join("\n", scenes));
    }

    [MenuItem("Coop/Bootstrap/Verification Only/Build Test Maps Player")]
    public static void BuildVerification()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play first");
        Directory.CreateDirectory("work/BootstrapVerificationPlayer");
        Directory.CreateDirectory("Verification");
        VerificationBuild = true;
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Bootstrap, CoopPrototype2Assets.Fixture, CoopInventoryTests.Fixture }, target = BuildTarget.StandaloneWindows64, locationPathName = "work/BootstrapVerificationPlayer/Coop.exe", options = BuildOptions.Development });
            File.WriteAllText("Verification/bootstrap-build.txt", report.summary.result + " errors=" + report.summary.totalErrors);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Bootstrap test Build failed");
        }
        finally
        {
            VerificationBuild = false;
        }
    }
}
public sealed class CoopBootstrapTestBuildProcessor : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (!CoopBootstrapSetup.VerificationBuild || scene.path != CoopBootstrapSetup.Bootstrap)
            return;
        foreach (var m in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameSessionManager>()))
            m.stages = CoopBootstrapSetup.VerificationStages();
    }
}
