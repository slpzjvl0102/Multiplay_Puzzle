using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PriorityVolumes;

[InitializeOnLoad]
public static class CoopInventoryPlayTests
{
    const string Key = "Coop.InventoryPlayTest", Report = "Verification/inventory-play-verification.txt";
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static double deadline;

    static CoopInventoryPlayTests()
    {
        EditorApplication.playModeStateChanged += Changed;
    }

    static void Check(bool ok, string name)
    {
        if (!ok)
            throw new Exception("FAIL " + name);
        File.AppendAllText(Report, "PASS " + name + "\n");
    }

    static string Files() => string.Join("|", Directory.GetFiles("Assets/Prefabs/Blocks", "*.prefab").Concat(new[] { "Assets/Stage01.unity" }).Select(p => p + Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(p)))));

    static string SceneState() => string.Join("|", SceneManager.GetActiveScene().GetRootGameObjects().Select(g => EditorJsonUtility.ToJson(g.transform))) + SceneManager.GetActiveScene().isDirty;

    [MenuItem("Coop/Tests/Inventory Play Stop (isolated)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play first.");
        File.WriteAllText(Report, "");
        SessionState.SetString(Key + ".files", Files());
        SessionState.SetString(Key + ".scene", SceneState());
        SessionState.SetString(Key + ".start", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetBool(Key, true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(CoopInventoryTests.Fixture);
        EditorApplication.isPlaying = true;
    }

    static void Changed(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(Key, false))
            return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            deadline = EditorApplication.timeSinceStartup + 2;
            EditorApplication.update += Verify;
        }
        if (change == PlayModeStateChange.EnteredEditMode)
        {
            try
            {
                Check(Files() == SessionState.GetString(Key + ".files", ""), "Scene and original Prefab bytes unchanged");
                Check(SceneState() == SessionState.GetString(Key + ".scene", ""), "User Scene roots, transforms and dirty state restored");
                Check(!Resources.FindObjectsOfTypeAll<CoopPrototype>().Any(o => !EditorUtility.IsPersistent(o)), "No runtime controller remains after Stop");
                Check(!Resources.FindObjectsOfTypeAll<CoopPieceOwner>().Any(o => !EditorUtility.IsPersistent(o)), "No clipping fragments remain after Stop");
                Check(!Resources.FindObjectsOfTypeAll<GameObject>().Any(o => !EditorUtility.IsPersistent(o) && o.name == "Placement Preview (local only)"), "No Preview remains after Stop");
            }
            catch (Exception e)
            {
                File.AppendAllText(Report, e + "\n");
                Debug.LogException(e);
            }
            finally
            {
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Key + ".start", ""));
                SessionState.SetBool(Key, false);
            }
        }
    }

    static object Get(CoopPrototype r, string name) => typeof(CoopPrototype).GetField(name, Flags).GetValue(r);

    static void Set(CoopPrototype r, string name, object value) => typeof(CoopPrototype).GetField(name, Flags).SetValue(r, value);

    static object Call(CoopPrototype r, string name, params object[] args) => typeof(CoopPrototype).GetMethod(name, Flags).Invoke(r, args);

    static void Verify()
    {
        if (EditorApplication.timeSinceStartup < deadline)
            return;
        EditorApplication.update -= Verify;
        try
        {
            Check(SceneManager.GetActiveScene().path == CoopInventoryTests.Fixture, "Play uses isolated Fixture, not user's map");
            var runtime = UnityEngine.Object.FindAnyObjectByType<CoopPrototype>();
            Check(runtime != null, "Fixture starts actual runtime");
            var source = UnityEngine.Object.FindAnyObjectByType<CoopMapAuthoring>();
            var transforms = source.blocksRoot.GetComponentsInChildren<Transform>(true);
            var baseline = transforms.Select(t => EditorJsonUtility.ToJson(t)).ToArray();
            var state = (CoopWorld)Get(runtime, "state");
            var server = (CoopLink)Get(runtime, "link");
            var reserve = new TcpListener(IPAddress.Loopback, 0);
            reserve.Start();
            int port = ((IPEndPoint)reserve.LocalEndpoint).Port;
            reserve.Stop();
            using (var client = new CoopLink())
            {
                server.Host(port);
                client.Join("127.0.0.1", port);
                var until = DateTime.UtcNow.AddSeconds(3);
                while (!server.Connected && DateTime.UtcNow < until)
                {
                    server.PollAccept();
                    Thread.Sleep(10);
                }
                Check(server.Connected, "Editor test connects real TCP peer");
                Set(runtime, "host", true);
                Set(runtime, "started", true);
                state.control = true;
                Call(runtime, "BeginPreview", 0);
                var preview = (GameObject)Get(runtime, "placementPreview");
                Check(preview && preview.GetComponentsInChildren<LineRenderer>().Length == 12 && preview.GetComponentsInChildren<Collider>().Length == 0, "Actual Preview has twelve edges and no Collider");
                Set(runtime, "previewPosition", new Vector3(25, 0, 0));
                Set(runtime, "previewPointValid", true);
                Check((bool)Call(runtime, "ConfirmPlacement"), "Actual Preview confirmation succeeds");
                Call(runtime, "Undo");
                Call(runtime, "Redo");
                Check(transforms.Select(t => EditorJsonUtility.ToJson(t)).SequenceEqual(baseline), "Placement and Undo/Redo preserve all source transforms");
                CoopRenderPriorityTests.VerifyRuntime(runtime);
                Call(runtime, "BeginPreview", 0);
                Check((GameObject)Get(runtime, "placementPreview"), "Leave active Preview for Stop cleanup check");
            }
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
