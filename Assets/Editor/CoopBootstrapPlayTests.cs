using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using PriorityVolumes;

[InitializeOnLoad]
public static class CoopBootstrapPlayTests
{
    const string Key = "Coop.BootstrapSmoke", Report = "Verification/bootstrap-play.txt";
    static double deadline;

    static CoopBootstrapPlayTests()
    {
        EditorApplication.playModeStateChanged += Changed;
    }

    static void Check(bool ok, string text)
    {
        File.AppendAllText(Report, (ok ? "PASS " : "FAIL ") + text + "\n");
        if (!ok)
            throw new Exception(text);
    }

    static string Digest() => string.Join("|", Directory.GetFiles("Assets/Prefabs", "*.prefab", SearchOption.AllDirectories).Concat(new[] { "Assets/Stage01.unity" }).Select(p => p + Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(p)))));

    [MenuItem("Coop/Bootstrap/Verify Production Play Stop")]
    public static void Run()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Run with a saved Scene and Play stopped");
        Directory.CreateDirectory("Verification");
        File.WriteAllText(Report, "");
        SessionState.SetBool(Key, true);
        SessionState.SetString(Key + "files", Digest());
        SessionState.SetString(Key + "scene", SceneManager.GetActiveScene().path);
        SessionState.SetString(Key + "start", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(CoopBootstrapSetup.Bootstrap);
        EditorApplication.isPlaying = true;
    }

    static void Changed(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(Key, false))
            return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            deadline = EditorApplication.timeSinceStartup + 12;
            EditorApplication.update += Verify;
        }
        if (change == PlayModeStateChange.EnteredEditMode)
        {
            try
            {
                Check(Digest() == SessionState.GetString(Key + "files", ""), "Production Scene and Prefab bytes preserved through Play/Stop");
                Check(SceneManager.GetActiveScene().path == SessionState.GetString(Key + "scene", "") && !SceneManager.GetActiveScene().isDirty, "Original Editor Scene restored");
                Check(GameSessionManager.Instance == null && !UnityEngine.Object.FindAnyObjectByType<CoopPrototype>(), "Runtime singleton and generated objects removed after Stop");
            }
            finally
            {
                SessionState.SetBool(Key, false);
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Key + "start", ""));
            }
        }
    }

    static void Verify()
    {
        var manager = GameSessionManager.Instance;
        if ((!manager || !manager.Runtime || manager.Transitioning) && EditorApplication.timeSinceStartup < deadline)
            return;
        EditorApplication.update -= Verify;
        try
        {
            Check(manager && manager.Runtime && !manager.Transitioning, "Production Bootstrap initializes session runtime");
            Check(manager.CurrentScene.path == "Assets/Stage01.unity" && manager.CurrentScene.isLoaded, "Stage01 Scene loaded as first Stage");
            Check(SceneManager.sceneCount == 2 && SceneManager.GetSceneByPath(CoopBootstrapSetup.Bootstrap).isLoaded, "Only Bootstrap and production Stage are loaded");
            Check(SceneManager.GetActiveScene() == manager.CurrentScene, "Stage is active Scene for Lighting");
#if UNITY_6000_6_OR_NEWER
            var runtimeCount = UnityEngine.Object.FindObjectsByType<CoopPrototype>().Length;
#else
            var runtimeCount = UnityEngine.Object.FindObjectsByType<CoopPrototype>(FindObjectsSortMode.None).Length;
#endif
            Check(runtimeCount == 1, "Authoring Start does not create duplicate runtime");
            Check(manager.Runtime.SessionWorld.positions.Length == 3, "Existing three authored blocks captured");
        }
        catch (Exception e)
        {
            File.AppendAllText(Report, e + "\n");
            Debug.LogException(e);
        }
        finally
        {
            EditorApplication.isPlaying = false;
        }
    }
}
