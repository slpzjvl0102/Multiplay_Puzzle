using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PriorityVolumes;

public static class CoopPrototype2Tests
{
    [MenuItem("Coop/Prototype 2/Build Isolated Verification Player")]
    public static void BuildPlayer()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play first");
        Directory.CreateDirectory("work/Prototype2VerificationPlayer");
        var report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { CoopPrototype2Assets.Fixture }, target = BuildTarget.StandaloneWindows64, locationPathName = "work/Prototype2VerificationPlayer/Coop.exe", options = BuildOptions.Development });
        File.WriteAllText("Verification/prototype2-build.txt", report.summary.result + " errors=" + report.summary.totalErrors);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new Exception("Verification build failed");
    }
    const string Report = "Verification/prototype2-editor.txt";
    static int count;

    static void Check(bool ok, string name)
    {
        File.AppendAllText(Report, (ok ? "PASS " : "FAIL ") + name + "\n");
        if (!ok)
            throw new Exception(name);
        count++;
    }

    static void Reject(Action action, string name)
    {
        bool rejected = false;
        try
        {
            action();
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }
        Check(rejected, name);
    }

    [MenuItem("Coop/Prototype 2/Run Editor Verification")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play first");
        CoopPrototype2Assets.Create();
        Directory.CreateDirectory("Verification");
        File.WriteAllText(Report, "");
        count = 0;
        var original = SceneManager.GetActiveScene();
        bool dirty = original.isDirty;
        var scene = EditorSceneManager.OpenScene(CoopPrototype2Assets.Fixture, OpenSceneMode.Additive);
        try
        {
            var map = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CoopMapAuthoring>()).Single();
            var w = map.Capture();
            Check(w.stageCount == 3 && w.stageIndex == 0 && w.requireKey, "Three fixture Stages captured with required Key");
            Check(map.stages.Select(s => s.definition.stageId).Distinct().Count() == 3, "Unique Stage IDs");
            var grid = w.grid;
            Check(grid.step == 20 && grid.enabled, "Legacy regression fixture explicitly uses Snap 20");
            Check(grid.Snap(new Vector3(10, -10, 30)) == new Vector3(20, -20, 40), "Positive and negative half-step round away from origin");
            grid.origin = new Vector3(3, 4, 5);
            Check(grid.Snap(new Vector3(13, -6, 15)) == new Vector3(23, -16, 25), "Custom grid origin applied per axis");
            grid.origin = Vector3.zero;
            var baseline = w.Copy();
            Check(CoopInventoryRules.TryPlace(w, w.catalog[0].id, new Vector3(-10, 0, 10), true, out var placed, out _), "Place by stable definition ID");
            Check(placed.positions.Last() == new Vector3(-20, 0, 20) && placed.inventory[0] == w.inventory[0] - 1 && placed.order.Last() == 2, "Host quantizes spawn, consumes one, appends lowest priority");
            Check(!CoopInventoryRules.TryPlace(w, "missing", Vector3.zero, true, out _, out _), "Unknown stable ID rejected");
            Check(!CoopInventoryRules.TryPlace(w, 0, new Vector3(2000, 0, 0), true, out _, out _), "Out-of-range spawn rejected atomically");
            Check(CoopInventoryRules.TryRestore(placed, w, out var undo) && undo.inventory.SequenceEqual(w.inventory), "Undo restores stock");
            Check(CoopInventoryRules.TryRestore(undo, placed, out var redo) && redo.blockIds.SequenceEqual(placed.blockIds), "Redo preserves instance IDs");
            var oldRun = placed.Copy();
            oldRun.stageRunId = "old-run";
            Check(!CoopInventoryRules.TryRestore(placed, oldRun, out _), "History from previous Stage run rejected");
            placed.definitions[2].attachments = new[] { new AttachedDefinition { id = "protected", prefabId = "key", objective = AttachedObjective.Key, protectOwner = true, radius = 2, scale = Vector3.one } };
            Check(!CoopInventoryRules.TryRestore(placed, w, out _), "Undo cannot remove protected objective owner");
            var catalog = map.stages[0].definition.catalog;
            var entries = catalog.entries.Select(e => new CatalogEntry { definitionId = e.definitionId, prefab = e.prefab, initialCount = e.initialCount, enabled = e.enabled }).ToArray();
            entries[0].enabled = false;
            Check(CoopBlockCatalog.CaptureEntries(entries).Length == entries.Length - 1, "Disabled entries excluded");
            entries[0].enabled = true;
            entries[1].definitionId = entries[0].definitionId;
            Reject(() => CoopBlockCatalog.CaptureEntries(entries), "Duplicate definition ID rejected");
            entries[0].prefab = null;
            Reject(() => CoopBlockCatalog.CaptureEntries(entries), "Missing Prefab rejected");
            var temporary = UnityEngine.Object.Instantiate(map.stages[0].definition);
            try
            {
                temporary.inventoryMode = StageInventoryMode.Empty;
                Check(CoopMapAuthoring.CaptureRoot(map.stages[0].blocksRoot, map.stages[0].playerStart, null, temporary).catalog.Length == 0, "Explicit empty Inventory does not use default fallback");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temporary);
            }
            Check(CoopMapAuthoring.CaptureRoot(map.stages[0].blocksRoot, map.stages[0].playerStart, null, null).catalog.Length > 0, "Null catalog retains legacy default fallback");
            var ice = AssetDatabase.LoadAssetAtPath<GameObject>(CoopCompactBlocks.Legacy + "/IceFloor.prefab").GetComponent<BlockAuthoring>().Capture();
            var spike = AssetDatabase.LoadAssetAtPath<GameObject>(CoopCompactBlocks.Legacy + "/SpikeFloor.prefab").GetComponent<BlockAuthoring>().Capture();
            var bridge = AssetDatabase.LoadAssetAtPath<GameObject>(CoopCompactBlocks.Legacy + "/BridgeFloor.prefab").GetComponent<BlockAuthoring>().Capture();
            Check(ice.bounds.Size == new Vector3(40, 6, 40) && ice.solids[0].surface.steering == .2f, "Grid-compatible volume and Ice profile captured");
            var blocks = new[] { spike.CreateBlock(0, Vector3.zero), bridge.CreateBlock(1, Vector3.zero) }.ToList();
            var pieces = Geometry.Build(blocks, new[] { 1, 0 }.ToList());
            Check(pieces.All(p => !p.hazard) && pieces.All(p => p.owner == 1), "Bridge removes both spike geometry and hazard");
            blocks[1].pos = new Vector3(20, 0, 0);
            pieces = Geometry.Build(blocks, new[] { 1, 0 }.ToList());
            Check(pieces.Any(p => p.hazard) && pieces.Where(p => p.hazard).All(p => p.box.max.x <= 0), "Partial overlap only retains exposed hazard pieces");
            spike.solids.First(s => s.hazard).ignoreOverlap = true;
            blocks[0] = spike.CreateBlock(0, Vector3.zero);
            blocks[1].pos = Vector3.zero;
            Check(Geometry.Build(blocks, new[] { 1, 0 }.ToList()).Any(p => p.hazard), "Overlap-exempt solid metadata reaches final geometry");
            var rooms = new[] { bridge.CreateBlock(0, Vector3.zero), bridge.CreateBlock(1, new Vector3(20, 0, 0)) }.ToList();
            var joined = Geometry.Build(rooms, new[] { 0, 1 }.ToList());
            Check(InteriorNavigation.Connected(new Vector3(-10, 1.5f, 0), new Vector3(30, 1.5f, 0), rooms, joined), "20-unit anchor forms connected playable interior");
            var surface = ice.solids[0].surface;
            Check(SurfaceMotor.Step(Vector3.zero, Vector3.forward, 3, surface, 1f / 60).z > 0, "Ice starts from rest");
            Vector3 reference = Vector3.zero;
            foreach (int fps in new[] { 30, 60, 120 })
            {
                Vector3 v = Vector3.forward * 3;
                for (int frame = 0; frame < fps; frame++)
                    v = SurfaceMotor.Step(v, Vector3.back, 3, surface, 1f / fps);
                Check(Mathf.Abs(v.magnitude - 3) < .0001f && v.z < 0, "Ice reverses heading without 80% speed penalty at " + fps + " FPS");
                if (fps == 30)
                    reference = v;
                else
                    Check(Vector3.Distance(reference, v) < .001f, "Steering is frame-rate independent at " + fps + " FPS");
                v = Vector3.forward * 3;
                for (int frame = 0; frame < fps; frame++)
                    v = SurfaceMotor.Step(v, Vector3.zero, 3, surface, 1f / fps);
                Check(Mathf.Abs(v.magnitude - 1.2f) < .001f, "Separate Ice braking at " + fps + " FPS");
            }
            Check(SurfaceMotor.Step(Vector3.forward * 3, Vector3.zero, 3, new SurfaceData(), 1).sqrMagnitude == 0, "Normal floor braking differs from Ice");
            var recapture = map.Capture();
            recapture.stageRunId = baseline.stageRunId;
            Check(JsonUtility.ToJson(recapture) == JsonUtility.ToJson(baseline), "Tests leave authored Stage data unchanged");
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
        Check(original.isDirty == dirty, "Original Scene dirty state preserved");
        File.AppendAllText(Report, "TOTAL: " + count + " passed\n");
    }
}
