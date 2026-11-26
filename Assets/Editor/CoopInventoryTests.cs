using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PriorityVolumes;

public static class CoopInventoryTests
{
    public const string Fixture = "Assets/Tests/InventoryFixtures/InventoryFixture.unity";
    const string Folder = "Assets/Tests/InventoryFixtures";
    const string Report = "Verification/inventory-editor-verification.txt";
    static int checks;

    static void Check(bool value, string name)
    {
        if (!value)
            throw new Exception("FAIL " + name);
        checks++;
        File.AppendAllText(Report, "PASS " + name + "\n");
    }

    public static CoopMapAuthoring CreateFixture(Scene scene)
    {
        var map = new GameObject("Inventory Test Map").AddComponent<CoopMapAuthoring>();
        SceneManager.MoveGameObjectToScene(map.gameObject, scene);
        map.grid.enabled = false; // Regression fixture intentionally retains the original free placement rules.
        map.blocksRoot = new GameObject("Original Blocks").transform;
        map.blocksRoot.SetParent(map.transform, false);
        for (int i = 0; i < 3; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tests/LegacyScale/Block" + (char)('A' + i) + ".prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetParent(map.blocksRoot, false);
            go.transform.position = new Vector3(i * 6, 0, 0);
        }
        map.playerStart = new GameObject("Test Start").transform;
        map.playerStart.SetParent(map.transform, false);
        map.playerStart.position = new Vector3(.7f, .21f, .7f);
        map.playerStart.rotation = Quaternion.Euler(0, 45, 0);
        map.roleCamera = new GameObject("Test Camera").AddComponent<Camera>();
        map.roleCamera.transform.SetParent(map.transform, false);
        map.roleCamera.nearClipPlane = .06f;
        map.roleCamera.farClipPlane = 250;
        map.roleCamera.clearFlags = CameraClearFlags.SolidColor;
        map.roleCamera.backgroundColor = new Color(.055f, .075f, .11f);
        map.keyLight = new GameObject("Test Light").AddComponent<Light>();
        map.keyLight.transform.SetParent(map.transform, false);
        map.keyLight.type = LightType.Directional;
        map.keyLight.intensity = 1;
        map.keyLight.transform.rotation = Quaternion.Euler(48, -35, 0);
        map.catalog = AssetDatabase.LoadAssetAtPath<CoopBlockCatalog>(Folder + "/TestCatalog.asset");
        return map;
    }

    static void EnsureTestAssets()
    {
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tests/LegacyScale/BlockA.prefab");
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/RegisteredD.prefab"))
        {
            var copy = UnityEngine.Object.Instantiate(source);
            copy.name = "Registered D";
            copy.transform.localScale = new Vector3(1.1f, .9f, .8f);
            copy.GetComponentInChildren<BlockSolid>().transform.localPosition += Vector3.right * .05f;
            copy.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(copy, Folder + "/RegisteredD.prefab");
            UnityEngine.Object.DestroyImmediate(copy);
        }
        if (!AssetDatabase.LoadAssetAtPath<CoopBlockCatalog>(Folder + "/TestCatalog.asset"))
        {
            var c = ScriptableObject.CreateInstance<CoopBlockCatalog>();
            c.entries = new CatalogEntry[10];
            for (int i = 0; i < c.entries.Length; i++)
            {
                string path = i == 3 ? Folder + "/RegisteredD.prefab" : "Assets/Tests/LegacyScale/Block" + (char)('A' + i % 3) + ".prefab";
                var b = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<BlockAuthoring>();
                c.entries[i] = new CatalogEntry { displayName = i == 3 ? "Registered D" : "Type " + i, prefab = b, color = b.color, initialCount = i == 4 ? 0 : 3 };
            }
            AssetDatabase.CreateAsset(c, Folder + "/TestCatalog.asset");
        }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Coop/Tests/Inventory State and Layout (isolated)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play first.");
        Directory.CreateDirectory("Verification");
        File.WriteAllText(Report, "");
        checks = 0;
        EnsureTestAssets();
        var original = SceneManager.GetActiveScene();
        bool wasDirty = original.isDirty;
        var roots = original.GetRootGameObjects();
        var positions = roots.Select(g => g.transform.position).ToArray();
        var scales = roots.Select(g => g.transform.localScale).ToArray();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var map = CreateFixture(scene);
            var w = map.Capture();
            Check(CoopInventoryRules.Valid(w), "Fixture snapshot is valid");
            Check(w.positions.Length == 3 && w.inventory[0] == 3, "Initial Scene placements do not consume stock");
            Check(w.catalog[3].block.solids.Length > 0 && w.catalog[3].block.bounds.Size.x > 9, "Inactive Prefab asset captures solids and scale");
            var prefab = map.catalog.entries[3].prefab;
            var inactive = UnityEngine.Object.Instantiate(prefab);
            inactive.gameObject.SetActive(false);
            try
            {
                Check(inactive.Capture().solids.Length == prefab.Capture().solids.Length, "Disabled source instance captures definition without enabling colliders");
                var child = inactive.GetComponentsInChildren<BlockSolid>(true)[0];
                child.gameObject.SetActive(false);
                Check(inactive.Capture().solids.Length == prefab.Capture().solids.Length - 1, "Intentionally disabled child remains excluded");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inactive.gameObject);
            }
            var originalJson = JsonUtility.ToJson(w);
            Check(!CoopInventoryRules.TryPlace(w, 0, Vector3.zero, false, out _, out _), "Control OFF / disconnected placement rejected");
            Check(!CoopInventoryRules.TryPlace(w, 4, Vector3.zero, true, out _, out _), "Zero stock rejected");
            Check(JsonUtility.ToJson(w) == originalJson, "Rejected placement is atomic");
            Check(CoopInventoryRules.TryPlace(w, 0, new Vector3(24, 0, 0), true, out var first, out _), "First placement accepted");
            Check(first.positions.Length == 4 && first.order.SequenceEqual(new[] { 0, 3, 1, 2 }) && first.inventory[0] == 2, "Append ID at authored priority after existing ties; consume one item");
            Check(CoopInventoryRules.TryPlace(first, 0, new Vector3(34, 0, 0), true, out var second, out _), "Same type placed twice");
            second.positions[4] += Vector3.right;
            Check(second.positions[3] == new Vector3(24, 0, 0) && second.positions[4] == new Vector3(35, 0, 0), "Instance positions are independent");
            second.control = true;
            second.session = 8;
            second.locked = new[] { 0 };
            second.body = new Vector3(1, 2, 3);
            second.signal = true;
            second.observer = Vector3.one;
            Check(CoopInventoryRules.TryRestore(second, first, out var undone), "Creation Undo supported");
            Check(undone.positions.Length == 4 && undone.inventory[0] == 2 && undone.locked.SequenceEqual(new[] { 0 }) && undone.control && undone.session == 8 && undone.body == second.body && undone.signal, "Undo restores edits only, preserving live gameplay state");
            Check(CoopInventoryRules.TryRestore(undone, second, out var redone) && redone.positions.Length == 5 && redone.inventory[0] == 1, "Creation Redo restores stock and appended IDs");
            Check(CoopInventoryRules.TryPlace(undone, 1, new Vector3(40, 0, 0), true, out var branch, out _) && branch.typeIndices.Last() == 1 && branch.inventory[0] == 2 && branch.inventory[1] == 2, "Branch edit reuses tail ID without item duplication");
            var capped = w.Copy();
            capped.definitions = Enumerable.Repeat(w.definitions[0], 128).ToArray();
            capped.positions = new Vector3[128];
            capped.typeIndices = Enumerable.Repeat(-1, 128).ToArray();
            capped.order = Enumerable.Range(0, 128).ToArray();
            Check(!CoopInventoryRules.TryPlace(capped, 0, Vector3.zero, true, out _, out _), "128-instance limit rejects append");
            var oversized = w.Copy();
            oversized.catalog[0].block.name = new string('X', CoopLink.MaxMessageBytes);
            Check(!CoopInventoryRules.TryPlace(oversized, 0, Vector3.zero, true, out _, out _) && oversized.inventory[0] == 3, "4 MB transport budget rejects before stock change");
            var corrupt = w.Copy();
            corrupt.order[1] = corrupt.order[0];
            Check(!CoopInventoryRules.Valid(corrupt), "Duplicate order rejected");
            corrupt = w.Copy();
            corrupt.positions[0] = new Vector3(float.NaN, 0, 0);
            Check(!CoopInventoryRules.Valid(corrupt), "Non-finite positions rejected");
            var wire = JsonUtility.FromJson<CoopWire>(JsonUtility.ToJson(new CoopWire { type = "world", world = second }));
            Check(CoopInventoryRules.Valid(wire.world) && wire.world.inventory.SequenceEqual(second.inventory) && wire.world.positions.SequenceEqual(second.positions), "Full catalog and spawned state serializes without Unity Object references");
            var blocks = first.definitions.Select((d, i) => d.CreateBlock(i, first.positions[i])).ToList();
            var pieces = Geometry.Build(blocks, first.order.ToList());
            Check(pieces.Any(p => p.owner == 3), "Appended authored geometry participates in clipping");
            var recaptured = map.Capture();
            recaptured.stageRunId = w.stageRunId;
            Check(JsonUtility.ToJson(recaptured) == originalJson, "State transactions leave authoring sources untouched");
            LayoutTests();
            EditorSceneManager.SaveScene(scene, Fixture);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
        Check(original.isDirty == wasDirty && roots.Select(g => g.transform.position).SequenceEqual(positions) && roots.Select(g => g.transform.localScale).SequenceEqual(scales), "User Scene dirty state and root transforms preserved");
        File.AppendAllText(Report, "TOTAL: " + checks + " passed\n");
        Debug.Log("Inventory state/layout checks passed: " + checks);
    }

    static void LayoutTests()
    {
        var settings = new CoopUILayoutSettings();
        var layout = new CoopUILayout(settings, true, true, CoopPopover.None);
        foreach (var size in new[] { new Vector2(1280, 720), new Vector2(1024, 768), new Vector2(2560, 1080) })
        {
            foreach (var r in new[] { layout.toolbar, layout.status, layout.inventory, layout.photo, layout.footer })
            {
                var pixel = new Vector2(r.center.x * size.x / 1920, size.y - r.center.y * size.y / 1080);
                Check(layout.Blocks(CoopUILayout.FromScreen(pixel, size.x, size.y)), "UI hit regions agree at " + size + " / " + r);
            }
            var gutter = new Vector2(layout.inventory.xMax - 2, layout.inventory.yMax - 2);
            Check(layout.Blocks(gutter), "Inventory padding and scrollbar region blocks World " + size);
        }
        Check(!layout.Blocks(new Vector2(100, 600)) && !layout.Blocks(new Vector2(1800, 600)), "Old side panels leave no invisible input barriers");
        Check(!layout.Occludes(new Rect(80, 580, 154, 28)), "Body marker permitted in former left panel area");
        var expanded = new CoopUILayout(settings, true, true, CoopPopover.Position);
        Check(expanded.Blocks(expanded.popover.center), "Open popover blocks World");
        var explorer = new CoopUILayout(settings, false, true, CoopPopover.None);
        Check(!explorer.Blocks(layout.inventory.center), "Explorer has no hidden inventory input barrier");
        settings.inventorySize = new Vector2(800, 240);
        settings.inventoryOffset = new Vector2(-200, 90);
        settings.padding = 24;
        var moved = new CoopUILayout(settings, true, true, CoopPopover.Blocks);
        Check(moved.Blocks(moved.inventory.center) && !moved.inventory.Overlaps(moved.popover), "Inspector layout customization uses same non-overlapping hit regions");
        for (int b = 0; b < 3; b++)
        {
            var gate = new CoopPointerCapture();
            gate.Observe(b, true, true, false, true);
            gate.Observe(b, false, true, false, false);
            Check(gate.Blocked(b), "UI-origin held button cannot enter World: " + b);
            gate.Observe(b, false, false, true, false);
            Check(gate.Blocked(b), "UI-origin release stays captured: " + b);
            gate.Observe(b, false, false, false, false);
            Check(!gate.Blocked(b), "Capture clears after release: " + b);
        }
        var fast = new CoopPointerCapture();
        fast.BeginFrame(true);
        fast.Observe(0, true, true, false, false);
        Check(fast.Blocked(0), "Fast UI-to-World press uses preceding pointer location");
    }

    [MenuItem("Coop/Tests/Build Isolated Inventory Player")]
    public static void BuildPlayer()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play first.");
        if (!File.Exists(Fixture))
            throw new InvalidOperationException("Run isolated state/layout checks first.");
        Directory.CreateDirectory("work/InventoryVerificationPlayer");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Fixture }, target = BuildTarget.StandaloneWindows64, locationPathName = "work/InventoryVerificationPlayer/Coop.exe", options = BuildOptions.Development });
        File.WriteAllText("Verification/inventory-build.txt", report == null ? "No build report" : report.summary.result + " errors=" + report.summary.totalErrors);
        if (report == null || report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Inventory verification build failed");
    }
}
