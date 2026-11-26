using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using PriorityVolumes;

// These checks use an isolated copy and actual TCP, then an actual Play/Stop cycle.
[InitializeOnLoad]
public static class CoopAuthoringVerification
{
    const string Pending = "Coop.AuthoringVerification";
    const string Report = "Verification/authoring-verification.txt";
    static double deadline;

    static CoopAuthoringVerification()
    {
        EditorApplication.playModeStateChanged += PlayChanged;
    }

    static CoopMapAuthoring Map() => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CoopMapAuthoring>(true)).Single();

    static void Check(bool ok, string name)
    {
        if (!ok)
            throw new Exception("FAIL " + name);
        File.AppendAllText(Report, "PASS " + name + "\n");
    }

    static List<Piece> Pieces(CoopWorld w) => Geometry.Build(w.definitions.Select((d, i) => d.CreateBlock(i, w.positions[i])).ToList(), w.order.ToList());

    static string Signature(CoopWorld w) => string.Join(";", Pieces(w).Select(p => $"{p.owner}:{p.face}:{p.box.min:R}:{p.box.max:R}"));

    [MenuItem("Coop/Tests/Verify Authoring and Play Roundtrip")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode first.");
        Directory.CreateDirectory("Verification");
        File.WriteAllText(Report, "");
        var original = Map();
        var originalState = JsonUtility.ToJson(original.Capture());
        var clone = UnityEngine.Object.Instantiate(original.gameObject);
        clone.name = "Temporary verification copy";
        try
        {
            var map = clone.GetComponent<CoopMapAuthoring>();
            var before = map.Capture();
            var bs = map.blocksRoot.GetComponentsInChildren<BlockAuthoring>();
            Check(bs.All(b => b.GetComponentsInChildren<BlockSolid>().Length > 0), "Prefab children provide all runtime solids");
            bs[0].transform.position += new Vector3(2, 1, 3);
            bs[0].transform.localScale = new Vector3(1.2f, 1.1f, .9f);
            bs[0].priority = 100;
            bs[1].priority = 200;
            map.playerStart.position = new Vector3(4, 2, 4);
            map.playerStart.rotation = Quaternion.Euler(12, 72, 0);
            var solid = bs[0].GetComponentsInChildren<BlockSolid>().First(s => s.role == SolidRole.Interior);
            solid.transform.localPosition += Vector3.right * .1f;
            var gimmick = bs[0].GetComponentInChildren<BlockGimmick>();
            gimmick.transform.localPosition += Vector3.forward * .2f;
            var changed = map.Capture();
            Check(changed.positions[0] == bs[0].transform.position, "Scene position captured");
            Check(Vector3.Distance(changed.definitions[0].bounds.Size, new Vector3(10.8f, 6.6f, 8.1f)) < .001f, "Scene nonuniform scale captured");
            Check(changed.order[0] == 1 && changed.order[1] == 0, "Inspector priorities determine overlap order");
            Check(changed.body == map.playerStart.position && Mathf.Abs(changed.yaw - 72) < .001f, "Start marker position and orientation captured");
            Check(Signature(before) != Signature(changed), "Scene edits change final clipped geometry");
            Check(Vector3.Distance(changed.definitions[0].gimmicks[0].position, gimmick.transform.position - bs[0].transform.position) < .001f, "Child gimmick transform captured");
            var captured = JsonUtility.ToJson(changed);
            var runtime = changed.Copy();
            runtime.positions[1] = runtime.positions[0];
            runtime.order = runtime.order.Reverse().ToArray();
            Pieces(runtime);
            Check(JsonUtility.ToJson(map.Capture()) == captured, "Clipping and runtime movement do not mutate authoring source");
            var wire = JsonUtility.FromJson<CoopWire>(JsonUtility.ToJson(new CoopWire { type = "world", world = changed }));
            Check(Signature(wire.world) == Signature(changed), "Full authored geometry survives network serialization");
            Check(wire.world.definitions[0].gimmicks[0].position == changed.definitions[0].gimmicks[0].position, "Gimmicks survive network serialization");
            TcpRoundtrip(changed);
            solid.transform.localRotation = Quaternion.Euler(0, 30, 0);
            bool rejected = false;
            try
            {
                map.Capture();
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }
            Check(rejected, "Unsupported rotation is rejected instead of silently changing collision");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clone);
        }
        Check(JsonUtility.ToJson(original.Capture()) == originalState, "Verification leaves authored Scene data unchanged");
        SessionState.SetString(Pending + ".snapshot", originalState);
        SessionState.SetString(Pending + ".files", FileSignature());
        SessionState.SetBool(Pending, true);
        EditorApplication.isPlaying = true;
    }

    static void TcpRoundtrip(CoopWorld expected)
    {
        var reserve = new TcpListener(IPAddress.Loopback, 0);
        reserve.Start();
        int port = ((IPEndPoint)reserve.LocalEndpoint).Port;
        reserve.Stop();
        using (var server = new CoopLink())
        using (var client = new CoopLink())
        {
            server.Host(port);
            client.Join("127.0.0.1", port);
            var until = DateTime.UtcNow.AddSeconds(5);
            while (!server.Connected && DateTime.UtcNow < until)
            {
                server.PollAccept();
                Thread.Sleep(10);
            }
            Check(server.Connected, "Actual TCP peers connect");
            server.Send(new CoopWire { type = "world", world = expected });
            CoopWorld received = null;
            while (received == null && DateTime.UtcNow < until)
            {
                while (client.received.TryDequeue(out var text))
                {
                    var m = JsonUtility.FromJson<CoopWire>(text);
                    if (m.type == "world")
                        received = m.world;
                }
                Thread.Sleep(10);
            }
            Check(received != null && Signature(received) == Signature(expected), "Actual TCP transmits edited dimensions, solids and priority");
        }
    }

    static string FileSignature() => string.Join("|", Directory.GetFiles("Assets/Prefabs/Blocks", "*.prefab").OrderBy(p => p).Concat(new[] { "Assets/Stage01.unity" }).Select(p => p + ":" + Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(p)))));

    [MenuItem("Coop/Tests/Build Verification Player")]
    public static void BuildVerificationPlayer()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode first.");
        Directory.CreateDirectory("work/AuthoringVerificationPlayer");
        var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Stage01.unity" }, locationPathName = "work/AuthoringVerificationPlayer/Coop.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development });
        File.WriteAllText("Verification/authoring-build.txt", result.summary.result + " errors=" + result.summary.totalErrors);
        if (result.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Verification player build failed.");
    }

    static void PlayChanged(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(Pending, false))
            return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            deadline = EditorApplication.timeSinceStartup + 2;
            EditorApplication.update += VerifyPlay;
        }
        if (change == PlayModeStateChange.EnteredEditMode)
        {
            try
            {
                Check(JsonUtility.ToJson(Map().Capture()) == SessionState.GetString(Pending + ".snapshot", ""), "Play Stop restores original authoring hierarchy and all transforms");
                Check(FileSignature() == SessionState.GetString(Pending + ".files", ""), "Scene and Prefab asset bytes unchanged by Play and clipping");
                Check(!Resources.FindObjectsOfTypeAll<CoopPrototype>().Any(c => !EditorUtility.IsPersistent(c)), "Runtime controller removed after Stop, including objects outside valid scenes");
                Check(!Resources.FindObjectsOfTypeAll<CoopPieceOwner>().Any(c => !EditorUtility.IsPersistent(c)), "Runtime fragments removed after Stop, including orphan objects");
                Debug.Log("Authoring verification passed. " + Report);
            }
            catch (Exception e)
            {
                File.AppendAllText(Report, e + "\n");
                Debug.LogException(e);
            }
            finally
            {
                SessionState.SetBool(Pending, false);
            }
        }
    }

    static void VerifyPlay()
    {
        if (EditorApplication.timeSinceStartup < deadline)
            return;
        EditorApplication.update -= VerifyPlay;
        try
        {
            var map = Map();
            var runtime = SceneManager.GetActiveScene().GetRootGameObjects().Select(g => g.GetComponent<CoopPrototype>()).SingleOrDefault(c => c);
            Check(runtime != null, "Scene creates one runtime controller");
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(CoopPrototype);
            var state = (CoopWorld)type.GetField("state", flags).GetValue(runtime);
            var expected = JsonUtility.FromJson<CoopWorld>(SessionState.GetString(Pending + ".snapshot", ""));
            Check(Signature(state) == Signature(expected) && state.body == expected.body, "Actual Play uses authored Scene geometry and spawn");
            Check(!map.blocksRoot.gameObject.activeSelf, "Original source is hidden during Play");
            var root = (GameObject)type.GetField("root", flags).GetValue(runtime);
            Check(root.transform.IsChildOf(runtime.transform) && !root.transform.IsChildOf(map.blocksRoot), "Clipped output has separate runtime ownership");
            Check(root.GetComponentsInChildren<BoxCollider>().Length == Pieces(state).Count, "Runtime colliders match clipped authored geometry");
            var sources = map.blocksRoot.GetComponentsInChildren<BlockAuthoring>(true);
            var positions = sources.Select(b => b.transform.position).ToArray();
            state.positions[0] += new Vector3(1, 0, 2);
            type.GetMethod("Rebuild", flags).Invoke(runtime, new object[] { false });
            Check(sources.Select(b => b.transform.position).SequenceEqual(positions), "Actual runtime rebuild preserves source transforms");
            type.GetMethod("ResetWorld", flags).Invoke(runtime, new object[] { false });
            state = (CoopWorld)type.GetField("state", flags).GetValue(runtime);
            Check(Signature(state) == Signature(expected) && state.body == expected.body, "Reset restores authored snapshot, not hardcoded map");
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

// Reject invalid authored content in builds as well as Play Mode.
public sealed class CoopMapBuildValidation : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null)
            return;
        var maps = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CoopMapAuthoring>()).ToArray();
        if (scene.path == "Assets/Stage01.unity" && maps.Length != 1)
            throw new BuildFailedException("Stage01 scene requires one authored map.");
        foreach (var map in maps)
            try
            {
                map.Capture();
            }
            catch (Exception e)
            {
                throw new BuildFailedException(e.Message);
            }
    }
}
