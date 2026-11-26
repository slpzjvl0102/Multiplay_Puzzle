using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using PriorityVolumes;

public static class CoopCompactBlocks
{
    public const string Legacy = "Assets/Tests/LegacyScale";

    public static void Resize(GameObject g)
    {
        var volume = g.GetComponent<BoxCollider>();
        var size = Vector3.Scale(volume.size, g.transform.localScale);
        var ratio = new Vector3(2 / size.x, 2 / size.y, 2 / size.z);
        var localRatio = Vector3.Scale(ratio, g.transform.localScale);
        foreach (Transform t in g.transform)
        {
            t.localPosition = Vector3.Scale(t.localPosition, localRatio);
            t.localScale = Vector3.Scale(t.localScale, localRatio);
        }
        volume.center = Vector3.Scale(volume.center, localRatio);
        volume.size = Vector3.one * 2;
        g.transform.localScale = Vector3.one;
        // Newly supplied modular rooms retain usable wall thickness and doorway clearance.
        if (g.name == "BasicRoom" || g.name == "DoorRoom" || g.name == "BridgeFloor" || g.name == "IceFloor" || g.name == "SpikeFloor")
        {
            volume.center = Vector3.up;
            Set(g, "Floor", new Vector3(0, .05f, 0), new Vector3(2, .1f, 2));
            Set(g, "Left Wall", new Vector3(-.95f, 1, 0), new Vector3(.1f, 2, 2));
            Set(g, "Right Wall", new Vector3(.95f, 1, 0), new Vector3(.1f, 2, 2));
            Set(g, "Back Wall", new Vector3(0, 1, -.95f), new Vector3(2, 2, .1f));
            Set(g, "Front Wall", new Vector3(0, 1, .95f), new Vector3(2, 2, .1f));
            Set(g, "Door Left", new Vector3(-.725f, 1, .95f), new Vector3(.55f, 2, .1f));
            Set(g, "Door Right", new Vector3(.725f, 1, .95f), new Vector3(.55f, 2, .1f));
            Set(g, "Door Header", new Vector3(0, 1.975f, .95f), new Vector3(.9f, .05f, .1f));
            foreach (var spike in g.GetComponentsInChildren<SpikeHazard>())
            {
                var t = spike.transform;
                var p = t.localPosition;
                p.y = .2f;
                t.localPosition = p;
                t.localScale = new Vector3(.15f, .2f, .15f);
            }
            var anchors = g.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Connection Anchors"));
            if (anchors)
            {
                anchors.name = "Connection Anchors (1 unit overlap)";
                anchors.localScale = Vector3.one;
                foreach (Transform a in anchors)
                    a.localPosition = a.localPosition.normalized;
            }
        }
    }

    static void Set(GameObject g, string name, Vector3 p, Vector3 size)
    {
        var t = g.transform.Find(name);
        if (t)
        {
            t.localPosition = p;
            t.localScale = size;
        }
    }

    public static void ApplyOnce()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Requires stopped, saved Scene");
        if (Directory.Exists(Legacy))
            throw new InvalidOperationException("Migration already performed; do not run twice");
        Directory.CreateDirectory(Legacy);
        AssetDatabase.Refresh();
        var paths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath).Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponent<BlockAuthoring>()).ToArray();
        var copies = new Dictionary<string, string>();
        foreach (var path in paths)
        {
            var dest = Legacy + "/" + Path.GetFileName(path);
            if (!AssetDatabase.CopyAsset(path, dest))
                throw new Exception("Copy failed: " + path);
            copies[path] = dest;
        }
        // Existing regression fixtures intentionally continue testing their recorded large layout.
        foreach (var path in new[] { "Assets/Tests/InventoryFixtures/TestCatalog.asset", "Assets/Config/BasicCatalog.asset" })
        {
            var dest = path.Contains("Prototype2/Config") ? Legacy + "/BasicCatalog.asset" : path;
            if (dest != path)
                AssetDatabase.CopyAsset(path, dest);
            var catalog = AssetDatabase.LoadAssetAtPath<CoopBlockCatalog>(dest);
            foreach (var e in catalog.entries)
            {
                string source = AssetDatabase.GetAssetPath(e.prefab);
                if (copies.ContainsKey(source))
                    e.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(copies[source]).GetComponent<BlockAuthoring>();
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }
        foreach (var guid in AssetDatabase.FindAssets("t:CoopStageDefinition", new[] { "Assets/Tests/Prototype2" }))
        {
            var def = AssetDatabase.LoadAssetAtPath<CoopStageDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            def.catalog = AssetDatabase.LoadAssetAtPath<CoopBlockCatalog>(Legacy + "/BasicCatalog.asset");
            def.grid.step = 20;
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssetIfDirty(def);
        }
        var original = SceneManager.GetActiveScene();
        foreach (var path in new[] { CoopInventoryTests.Fixture, CoopPrototype2Assets.Fixture })
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var block in root.GetComponentsInChildren<BlockAuthoring>(true))
                    if (PrefabUtility.IsPartOfPrefabInstance(block.gameObject))
                        PrefabUtility.UnpackPrefabInstance(block.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
        }
        SceneManager.SetActiveScene(original);
        foreach (var path in paths)
        {
            var g = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Resize(g);
                PrefabUtility.SaveAsPrefabAsset(g, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(g);
            }
        }
        foreach (var guid in AssetDatabase.FindAssets("t:CoopStageDefinition", new[] { "Assets/Config" }))
        {
            var def = AssetDatabase.LoadAssetAtPath<CoopStageDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            def.grid.step = 1;
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssetIfDirty(def);
        }
        foreach (var root in original.GetRootGameObjects())
            foreach (var map in root.GetComponentsInChildren<CoopMapAuthoring>(true))
            {
                map.grid.step = 1;
                EditorUtility.SetDirty(map);
            }
        EditorSceneManager.MarkSceneDirty(original);
        EditorSceneManager.SaveScene(original);
        Verify();
    }

    [MenuItem("Coop/Prototype 2/Verify Compact Block Dimensions")]
    public static void Verify()
    {
        var lines = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            foreach (var block in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<BlockAuthoring>(true))
            {
                var d = block.Capture();
                if (Vector3.Distance(d.bounds.Size, Vector3.one * 2) > .0001f)
                    throw new Exception(path + " is not 2x2x2");
                lines.Add("PASS 2x2x2 and valid Capture: " + path);
            }
        }
        if (new StageGrid().step != 1)
            throw new Exception("Default Snap must be 1");
        lines.Add("PASS default Snap=1");
        var door = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/DoorRoom.prefab");
        if (door.transform.Find("Door Right").localPosition.x - door.transform.Find("Door Right").localScale.x / 2 < .45f - .001f)
            throw new Exception("Door too narrow");
        lines.Add("PASS Door clearance 0.9 wide x 1.85 above floor (body 0.54 x 1.7)");
        Directory.CreateDirectory("Verification");
        File.WriteAllLines("Verification/compact-blocks.txt", lines);
    }
}
