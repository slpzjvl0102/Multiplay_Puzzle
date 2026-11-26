using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PriorityVolumes;

public static class CoopAuthoringEditor
{
    [MenuItem("Coop/Create Editable Map From Prototype")]
    public static void Migrate()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode first.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.GetRootGameObjects().Any(g => g.GetComponentInChildren<CoopMapAuthoring>(true)))
        {
            Debug.Log("Editable map already exists; kept all authored objects.");
            return;
        }
        if (scene.GetRootGameObjects().Length != 0)
            throw new InvalidOperationException("Migration requires the original empty scene; existing content was preserved.");
        const string folder = "Assets/Prefabs/Blocks";
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory("Assets/Materials/Blocks");
        AssetDatabase.Refresh();
        if (Directory.GetFiles(folder, "*.prefab").Length > 0)
            throw new InvalidOperationException("Block prefabs already exist. Place those instances instead of overwriting them.");
        var map = new GameObject("Coop Map").AddComponent<CoopMapAuthoring>();
        map.blocksRoot = new GameObject("Authoring - Original Blocks").transform;
        map.blocksRoot.SetParent(map.transform);
        var palette = new[] { new Color(.16f, .78f, .98f), new Color(1, .55f, .23f), new Color(.72f, .45f, 1) };
        for (int i = 0; i < 3; i++)
        {
            var material = new Material(CoopRenderAssets.Solid) { color = palette[i] };
            AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath($"Assets/Materials/Blocks/Block{(char)('A' + i)}.mat"));
            var go = new GameObject($"Block {(char)('A' + i)}");
            go.transform.SetParent(map.blocksRoot);
            var b = go.AddComponent<BlockAuthoring>();
            b.priority = 3 - i;
            b.color = palette[i];
            var volume = go.GetComponent<BoxCollider>();
            volume.center = new Vector3(4.5f, 3, 4.5f);
            volume.size = new Vector3(9, 6, 9);
            volume.isTrigger = true;
            var shell = new GameObject("Shell").transform;
            shell.SetParent(go.transform, false);
            var interior = new GameObject("Interior").transform;
            interior.SetParent(go.transform, false);
            var legacy = new Block(i, Vector3.zero);
            int index = 0;
            foreach (var box in legacy.structures)
                CreateSolid("Structure " + (++index), interior, box, SolidRole.Interior, material);
            for (int face = 0; face < 6; face++)
            {
                var slab = legacy.Bounds;
                int axis = face / 2;
                if (face % 2 == 1)
                    slab.min[axis] = slab.max[axis] - .18f;
                else
                    slab.max[axis] = slab.min[axis] + .18f;
                CreateSolid(((SolidRole)face).ToString(), shell, slab, (SolidRole)face, material);
            }
            var gimmicks = new GameObject("Gimmicks").transform;
            gimmicks.SetParent(go.transform, false);
            if (i != 1)
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                marker.name = i == 0 ? "Signal" : "Exit";
                marker.transform.SetParent(gimmicks, false);
                marker.transform.localPosition = i == 0 ? new Vector3(7, .5f, 1.3f) : new Vector3(7, .5f, 7.5f);
                marker.transform.localScale = Vector3.one * .55f;
                UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
                marker.GetComponent<Renderer>().sharedMaterial = material;
                marker.AddComponent<BlockGimmick>().kind = i == 0 ? GimmickKind.Signal : GimmickKind.Exit;
            }
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, $"{folder}/Block{(char)('A' + i)}.prefab", InteractionMode.AutomatedAction);
            go.transform.position = new Vector3(i * 6, 0, 0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        }
        map.playerStart = new GameObject("Player Start (feet)").transform;
        map.playerStart.SetParent(map.transform);
        map.playerStart.position = new Vector3(.7f, .21f, .7f);
        map.playerStart.rotation = Quaternion.Euler(0, 45, 0);
        map.roleCamera = new GameObject("Role Camera").AddComponent<Camera>();
        map.roleCamera.transform.SetParent(map.transform);
        map.roleCamera.nearClipPlane = .06f;
        map.roleCamera.farClipPlane = 250;
        map.roleCamera.clearFlags = CameraClearFlags.SolidColor;
        map.roleCamera.backgroundColor = new Color(.055f, .075f, .11f);
        map.roleCamera.transform.SetPositionAndRotation(map.playerStart.position + Vector3.up * 1.5f, map.playerStart.rotation);
        map.keyLight = new GameObject("Directional Light").AddComponent<Light>();
        map.keyLight.transform.SetParent(map.transform);
        map.keyLight.type = LightType.Directional;
        map.keyLight.intensity = 1;
        map.keyLight.transform.rotation = Quaternion.Euler(48, -35, 0);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.57f, .62f, .72f);
        map.Capture();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = map.blocksRoot.GetChild(0).gameObject;
        Debug.Log("Editable map migration complete: 3 prefab instances, source hierarchy and scene configuration saved.");
    }

    static void CreateSolid(string name, Transform parent, Box box, SolidRole role, Material mat)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name = name;
        o.transform.SetParent(parent, false);
        o.transform.localPosition = box.Center;
        o.transform.localScale = box.Size;
        o.GetComponent<Renderer>().sharedMaterial = mat;
        o.AddComponent<BlockSolid>().role = role;
    }

    [MenuItem("Coop/Validate Authored Map")]
    public static void Validate()
    {
        var maps = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CoopMapAuthoring>()).ToArray();
        if (maps.Length != 1)
            throw new InvalidOperationException("Scene must contain exactly one CoopMapAuthoring.");
        var world = maps[0].Capture();
        Debug.Log($"Map valid: {world.definitions.Length} blocks, {world.definitions.Sum(d => d.solids.Length)} solids, {world.definitions.Sum(d => d.gimmicks.Length)} gimmicks.");
    }

    [MenuItem("GameObject/Coop/Interior Solid", false, 10)]
    static void AddSolid(MenuCommand command)
    {
        var parent = Selection.activeTransform;
        if (!parent || !parent.GetComponentInParent<BlockAuthoring>())
            throw new InvalidOperationException("Select a block or its child first.");
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Interior Solid";
        Undo.RegisterCreatedObjectUndo(go, "Add interior solid");
        go.transform.SetParent(parent, false);
        go.transform.position = parent.GetComponentInParent<BlockAuthoring>().transform.TransformPoint(new Vector3(4.5f, 1, 4.5f));
        go.AddComponent<BlockSolid>();
        go.GetComponent<Renderer>().sharedMaterial = CoopRenderAssets.Solid;
        Selection.activeGameObject = go;
    }
}

[CustomEditor(typeof(BlockAuthoring))]
public class BlockAuthoringInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Edit Position, positive Scale and 90-degree axis rotations in Scene (including parents). SolidRole uses the owning block's local axes and is remapped after rotation. Child BlockSolid boxes define actual clipped geometry. Higher Priority wins. Changes outside Play Mode are used on the next Play.", MessageType.Info);
        if (GUILayout.Button("Validate Block"))
        {
            try
            {
                var d = ((BlockAuthoring)target).Capture();
                Debug.Log($"Valid block: {d.solids.Length} solids, {d.gimmicks.Length} gimmicks", target);
            }
            catch (Exception e)
            {
                Debug.LogError(e.Message, target);
            }
        }
    }
}
[CustomEditor(typeof(CoopMapAuthoring))]
public class CoopMapInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Original Blocks are authoring sources. Play creates separate runtime fragments and hides the originals. Reset uses the captured Scene layout. Host sends the authored geometry to Join.", MessageType.Info);
        if (GUILayout.Button("Validate Map"))
            CoopAuthoringEditor.Validate();
    }
}
