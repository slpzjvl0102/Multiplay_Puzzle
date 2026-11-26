using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using PriorityVolumes;

// Creates only missing assets in dedicated folders; never overwrites authored maps.
public static class CoopPrototype2Assets
{
    public const string Root = "Assets", Tests = "Assets/Tests/Prototype2", Fixture = Tests + "/Prototype2Fixture.unity";

    static T Asset<T>(string path, Action<T> init) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a)
            return a;
        a = ScriptableObject.CreateInstance<T>();
        init(a);
        AssetDatabase.CreateAsset(a, path);
        return a;
    }

    static Material Material(string name, Color color)
    {
        string path = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m)
            return m;
        m = new Material(CoopRenderAssets.Solid);
        m.color = color;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static GameObject Prefab(string name, Func<GameObject> create)
    {
        string path = Root + "/Prefabs/" + name + ".prefab";
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (p)
            return p;
        var g = create();
        g.name = name;
        try
        {
            return PrefabUtility.SaveAsPrefabAsset(g, path);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(g);
        }
    }

    static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    static GameObject Objective(string name, AttachedObjective kind, Material mat)
    {
        return Prefab(name, () =>
        {
            var g = new GameObject(name);
            var a = g.AddComponent<BlockAttachment>();
            a.prefabId = name.ToLowerInvariant();
            a.objective = kind;
            a.interactionRadius = 2.5f;
            g.AddComponent<OverlapPolicy>().ignoreOverlapSuppression = true;
            var body = Cube(g.transform, "Visual", Vector3.zero, kind == AttachedObjective.Key ? new Vector3(.3f, .6f, .3f) : new Vector3(1, 2, .2f), mat);
            body.GetComponent<BoxCollider>().isTrigger = true;
            return g;
        });
    }

    static GameObject Block(string name, Material mat, int kind, SurfaceMotionProfile ice)
    {
        return Prefab(name, () =>
        {
            var g = new GameObject(name);
            var b = g.AddComponent<BlockAuthoring>();
            b.color = mat.color;
            var volume = g.GetComponent<BoxCollider>();
            volume.center = new Vector3(0, 3, 0);
            volume.size = new Vector3(40, 6, 40);
            volume.isTrigger = true;
            var floor = Cube(g.transform, "Floor", new Vector3(0, .09f, 0), new Vector3(40, .18f, 40), mat);
            floor.AddComponent<BlockSolid>().role = SolidRole.Floor;
            if (kind == 2)
                floor.AddComponent<SurfaceMotion>().profile = ice;
            if (kind == 3)
            {
                // Box clipping supports box spikes; hazard and visible mesh use the same final pieces.
                for (int x = -16; x <= 16; x += 8)
                    for (int z = -16; z <= 16; z += 8)
                    {
                        var spike = Cube(g.transform, "Spike", new Vector3(x, .5f, z), new Vector3(2, .64f, 2), mat);
                        spike.AddComponent<BlockSolid>();
                        spike.AddComponent<SpikeHazard>();
                    }
            }
            if (kind == 0 || kind == 4)
            {
                Cube(g.transform, "Left Wall", new Vector3(-19.91f, 3, 0), new Vector3(.18f, 6, 40), mat).AddComponent<BlockSolid>().role = SolidRole.Left;
                Cube(g.transform, "Right Wall", new Vector3(19.91f, 3, 0), new Vector3(.18f, 6, 40), mat).AddComponent<BlockSolid>().role = SolidRole.Right;
                Cube(g.transform, "Back Wall", new Vector3(0, 3, -19.91f), new Vector3(40, 6, .18f), mat).AddComponent<BlockSolid>().role = SolidRole.Back;
                if (kind == 0)
                    Cube(g.transform, "Front Wall", new Vector3(0, 3, 19.91f), new Vector3(40, 6, .18f), mat).AddComponent<BlockSolid>().role = SolidRole.Front;
                else
                {
                    Cube(g.transform, "Door Left", new Vector3(-10.5f, 3, 19.91f), new Vector3(19, 6, .18f), mat).AddComponent<BlockSolid>().role = SolidRole.Front;
                    Cube(g.transform, "Door Right", new Vector3(10.5f, 3, 19.91f), new Vector3(19, 6, .18f), mat).AddComponent<BlockSolid>().role = SolidRole.Front;
                    Cube(g.transform, "Door Header", new Vector3(0, 4.5f, 19.91f), new Vector3(2, 3, .18f), mat).AddComponent<BlockSolid>().role = SolidRole.Front;
                }
            }
            var anchors = new GameObject("Connection Anchors (20 unit overlap)").transform;
            anchors.SetParent(g.transform, false);
            foreach (var v in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var t = new GameObject("Anchor " + v).transform;
                t.SetParent(anchors, false);
                t.localPosition = v * 20;
            }
            CoopCompactBlocks.Resize(g);
            return g;
        });
    }

    [MenuItem("Coop/Prototype 2/Create Missing Authoring Assets")]
    public static void Create()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play first");
        foreach (var d in new[] { Root, Root + "/Prefabs", Root + "/Materials", Root + "/Config", Tests, "Assets/Resources" })
            Directory.CreateDirectory(d);
        AssetDatabase.Refresh();
        var ice = Asset<SurfaceMotionProfile>(Root + "/Config/Ice.asset", a => a.motion = new SurfaceData { steering = .2f, braking = .1f, acceleration = 1, maxSpeed = 1 });
        var normal = Material("Normal", new Color(.4f, .7f, .8f));
        var icy = Material("Ice", new Color(.6f, .9f, 1));
        var danger = Material("Spike", new Color(.9f, .2f, .1f));
        var key = Objective("Key", AttachedObjective.Key, Material("Key", Color.yellow));
        var exit = Objective("Exit", AttachedObjective.Exit, Material("Exit", Color.red));
        Asset<AttachedPrefabRegistry>("Assets/Resources/Prototype2AttachmentRegistry.asset", a => a.entries = new[] { new AttachedPrefabEntry { id = "key", prefab = key }, new AttachedPrefabEntry { id = "exit", prefab = exit } });
        var room = Block("BasicRoom", normal, 0, ice);
        var bridge = Block("BridgeFloor", normal, 1, ice);
        var iceFloor = Block("IceFloor", icy, 2, ice);
        var spike = Block("SpikeFloor", danger, 3, ice);
        var door = Block("DoorRoom", normal, 4, ice);
        var catalog = Asset<CoopBlockCatalog>(Root + "/Config/BasicCatalog.asset", a => a.entries = new[] { Entry("bridge", bridge, 3), Entry("room", room, 2), Entry("door", door, 2), Entry("ice", iceFloor, 2), Entry("spike", spike, 1) });
        for (int i = 1; i <= 3; i++)
        {
            int index = i;
            Asset<CoopStageDefinition>(Root + "/Config/Stage" + i + ".asset", a =>
            {
                a.stageId = "stage-" + index;
                a.displayName = "Stage " + index;
                a.catalog = catalog;
                a.inventoryMode = StageInventoryMode.DefaultCatalog;
            });
        }
        Prefab("StageRoot", () =>
        {
            var g = new GameObject("StageRoot");
            var s = g.AddComponent<CoopStageRoot>();
            s.definition = AssetDatabase.LoadAssetAtPath<CoopStageDefinition>(Root + "/Config/Stage1.asset");
            s.blocksRoot = new GameObject("Blocks (author your map here)").transform;
            s.blocksRoot.SetParent(g.transform, false);
            s.playerStart = new GameObject("Player Start").transform;
            s.playerStart.SetParent(g.transform, false);
            s.playerStart.localPosition = new Vector3(0, .2f, 0);
            return g;
        });
        CreateFixture();
    }

    static CatalogEntry Entry(string id, GameObject prefab, int count) => new CatalogEntry { definitionId = "prototype2/" + id, displayName = prefab.name, prefab = prefab.GetComponent<BlockAuthoring>(), initialCount = count, color = prefab.GetComponent<BlockAuthoring>().color };

    public static void CreateFixture()
    {
        if (File.Exists(Fixture))
            return;
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var map = new GameObject("TEST ONLY - not a completed Stage").AddComponent<CoopMapAuthoring>();
            SceneManager.MoveGameObjectToScene(map.gameObject, scene);
            map.stages = new CoopStageRoot[3];
            for (int i = 0; i < 3; i++)
            {
                var s = new GameObject("TEST Stage " + (i + 1)).AddComponent<CoopStageRoot>();
                s.transform.SetParent(map.transform, false);
                map.stages[i] = s;
                int index = i;
                s.definition = Asset<CoopStageDefinition>(Tests + "/TestStage" + (i + 1) + ".asset", a =>
                {
                    a.grid.step = 20;
                    a.stageId = "fixture-" + index;
                    a.displayName = "TEST " + (index + 1);
                    a.inventoryMode = StageInventoryMode.DefaultCatalog;
                    a.catalog = AssetDatabase.LoadAssetAtPath<CoopBlockCatalog>(CoopCompactBlocks.Legacy + "/BasicCatalog.asset");
                });
                s.blocksRoot = new GameObject("Sources").transform;
                s.blocksRoot.SetParent(s.transform, false);
                s.playerStart = new GameObject("Start").transform;
                s.playerStart.SetParent(s.transform, false);
                s.playerStart.position = new Vector3(-1, .2f, 0);
                var block = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CoopCompactBlocks.Legacy + "/IceFloor.prefab"), scene);
                block.transform.SetParent(s.blocksRoot, false);
                block.GetComponent<BlockAuthoring>().priority = 10;
                foreach (string name in new[] { "Key", "Exit" })
                {
                    var a = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/" + name + ".prefab"), scene);
                    a.transform.SetParent(block.transform, false);
                    a.transform.localPosition = name == "Key" ? new Vector3(0, 1, 1) : new Vector3(0, 1, 4);
                    a.GetComponent<BlockAttachment>().objectId = name.ToLowerInvariant();
                }
                var other = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CoopCompactBlocks.Legacy + "/BridgeFloor.prefab"), scene);
                other.transform.SetParent(s.blocksRoot, false);
                other.transform.position = new Vector3(20, 0, 0);
            }
            map.blocksRoot = map.stages[0].blocksRoot;
            map.playerStart = map.stages[0].playerStart;
            map.roleCamera = new GameObject("Camera").AddComponent<Camera>();
            map.roleCamera.transform.SetParent(map.transform, false);
            map.roleCamera.nearClipPlane = .06f;
            map.roleCamera.farClipPlane = 500;
            map.keyLight = new GameObject("Directional Light").AddComponent<Light>();
            map.keyLight.transform.SetParent(map.transform, false);
            map.keyLight.type = LightType.Directional;
            map.keyLight.transform.rotation = Quaternion.Euler(48, -35, 0);
            for (int i = 0; i < 3; i++)
                map.CaptureStage(i);
            EditorSceneManager.SaveScene(scene, Fixture);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
    }
}
