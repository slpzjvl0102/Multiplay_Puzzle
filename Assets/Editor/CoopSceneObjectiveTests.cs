using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PriorityVolumes;
public static class CoopSceneObjectiveTests
{
    static void Check(bool ok, string name)
    {
        if (!ok)
            throw new Exception(name);
        File.AppendAllText("Verification/scene-objectives-editor.txt", "PASS " + name + "\n");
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

    public static CoopMapAuthoring CreateMap()
    {
        var root = new GameObject("Objective test map");
        var map = root.AddComponent<CoopMapAuthoring>();
        map.blocksRoot = new GameObject("Blocks").transform;
        map.blocksRoot.SetParent(root.transform);
        map.playerStart = new GameObject("Spawn").transform;
        map.playerStart.SetParent(root.transform);
        map.playerStart.position = new Vector3(0, 2, 0);
        map.roleCamera = new GameObject("Camera").AddComponent<Camera>();
        map.roleCamera.transform.SetParent(root.transform);
        map.keyLight = new GameObject("Light").AddComponent<Light>();
        map.keyLight.transform.SetParent(root.transform);
        for (int i = 0; i < 2; i++)
        {
            var block = new GameObject("Room " + i).AddComponent<BlockAuthoring>();
            block.transform.SetParent(map.blocksRoot);
            block.transform.position = new Vector3(i * 40, 0, 0);
            block.GetComponent<BoxCollider>().size = new Vector3(20, 10, 20);
            block.GetComponent<BoxCollider>().center = Vector3.up * 5;
            block.GetComponent<BoxCollider>().isTrigger = true;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(block.transform, false);
            floor.transform.localPosition = Vector3.up * .25f;
            floor.transform.localScale = new Vector3(20, .5f, 20);
            floor.AddComponent<BlockSolid>().role = SolidRole.Interior;
            var objective = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + (i == 0 ? "Key" : "Exit") + ".prefab"));
            objective.transform.SetParent(block.transform, false);
            objective.transform.localPosition = new Vector3(2, 2, 0);
        }
        map.catalog = ScriptableObject.CreateInstance<CoopBlockCatalog>();
        map.requireKey = true;
        return map;
    }

    [MenuItem("Coop/Verification/Scene Key and Exit Settings")]
    public static void Run()
    {
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/scene-objectives-editor.txt", "");
        var scene = EditorSceneManager.NewPreviewScene();
        CoopMapAuthoring map = null;
        CoopStageDefinition config = null;
        try
        {
            map = CreateMap();
            SceneManager.MoveGameObjectToScene(map.gameObject, scene);
            var before = map.Capture();
            Check(before.requireKey, "Scene Require Key reaches snapshot");
            Check(before.Copy().requireKey, "Require Key survives serialization");
            map.requireKey = false;
            Check(!map.Capture().requireKey, "Scene Require Key can be disabled");
            map.requireKey = true;
            var key = map.blocksRoot.GetChild(0).GetComponentInChildren<BlockAttachment>();
            key.gameObject.SetActive(false);
            Reject(() => map.Capture(), "Required Key missing rejected");
            key.gameObject.SetActive(true);
            var exit = map.blocksRoot.GetChild(1).GetComponentInChildren<BlockAttachment>();
            exit.gameObject.SetActive(false);
            Reject(() => map.Capture(), "Required Exit missing rejected");
            exit.gameObject.SetActive(true);
            var duplicate = UnityEngine.Object.Instantiate(key.gameObject, key.transform.parent);
            Reject(() => map.Capture(), "Duplicate required Key rejected");
            UnityEngine.Object.DestroyImmediate(duplicate);
            config = ScriptableObject.CreateInstance<CoopStageDefinition>();
            config.requireKey = false;
            Check(!CoopMapAuthoring.CaptureRoot(map.blocksRoot, map.playerStart, map.catalog, config, true).requireKey, "Legacy Stage Definition overrides Scene setting");
            foreach (var b in map.blocksRoot.GetComponentsInChildren<BlockAuthoring>())
                b.transform.position += new Vector3(10, 0, 5);
            var after = map.Capture();
            for (int i = 0; i < 2; i++)
                Check(after.definitions[i].attachments[0].position == before.definitions[i].attachments[0].position && after.positions[i] - before.positions[i] == new Vector3(10, 0, 5), "Authoring move retains objective local offset " + i);
            Check(CoopRenderAssets.Solid && AssetDatabase.GetAssetPath(CoopRenderAssets.Solid) == "Assets/Materials/Solid.mat", "Solid material resolves from Materials through asset reference");
        }
        finally
        {
            if (map)
            {
                if (map.catalog)
                    UnityEngine.Object.DestroyImmediate(map.catalog);
                UnityEngine.Object.DestroyImmediate(map.gameObject);
            }
            if (config)
                UnityEngine.Object.DestroyImmediate(config);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}

