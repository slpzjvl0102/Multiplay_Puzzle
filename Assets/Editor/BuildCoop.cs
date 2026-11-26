using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;
public static class BuildCoop
{
    public static void Build()
    {
        PlayerSettings.productName = "Priority Volumes CO-OP";
        PlayerSettings.companyName = "Spatial Prototype Lab";
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.runInBackground = true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        if (EditorApplication.isPlaying)
            throw new System.InvalidOperationException("Stop Play Mode before building.");
        EditorSceneManager.SaveOpenScenes();
        if (!File.Exists("Assets/Stage01.unity"))
            throw new System.IO.FileNotFoundException("Author the Stage01 scene before building.");
        Directory.CreateDirectory("../Deliverables/Windows-Coop-MouseXZ");
        var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Stage01.unity" }, locationPathName = "../Deliverables/Windows-Coop-MouseXZ/PriorityVolumesCoop.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        File.WriteAllText("../Deliverables/coop-mouse-build-result.txt", result.summary.result + " errors=" + result.summary.totalErrors);
        if (result.summary.result != BuildResult.Succeeded)
            throw new System.Exception("Build failed");
    }
}
