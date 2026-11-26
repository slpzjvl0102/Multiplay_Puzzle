using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PriorityVolumes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CoopQuarterTurnTests
{
    public static void RunBatch()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Batch-only entry point");
        EditorSceneManager.OpenScene(CoopBootstrapSetup.Bootstrap);
        Run();
    }
    const string Report = "Verification/quarter-turns.txt";
    static int count;

    static void Check(bool ok, string text)
    {
        if (!ok)
            throw new Exception("FAIL " + text);
        count++;
        File.AppendAllText(Report, "PASS " + text + "\n");
    }

    static void Reject(Action action, string text)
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
        Check(rejected, text);
    }

    static bool Near(Vector3 a, Vector3 b) => (a - b).magnitude < .001f;

    static bool Near(Box a, Box b) => Near(a.min, b.min) && Near(a.max, b.max);

    static Vector3 Round(Vector3 v) => new Vector3((float)Math.Round(v.x, 4), (float)Math.Round(v.y, 4), (float)Math.Round(v.z, 4));

    // Independent oracle: transform all eight actual Collider corners.
    static Box Corners(BoxCollider c, Vector3 origin)
    {
        var min = Vector3.positiveInfinity;
        var max = Vector3.negativeInfinity;
        for (int i = 0; i < 8; i++)
        {
            var v = c.center + Vector3.Scale(c.size * .5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            v = c.transform.TransformPoint(v) - origin;
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }
        return new Box(Round(min), Round(max));
    }

    static int ExpectedFace(Transform owner, SolidRole role)
    {
        int face = (int)role;
        if (face < 0)
            return -1;
        var direction = Vector3.zero;
        direction[face / 2] = face % 2 == 0 ? -1 : 1;
        direction = owner.rotation * direction;
        int axis = Enumerable.Range(0, 3).OrderByDescending(i => Mathf.Abs(direction[i])).First();
        return axis * 2 + (direction[axis] > 0 ? 1 : 0);
    }

    static BlockAuthoring Room(Transform parent)
    {
        var root = new GameObject("Quarter turn room");
        root.transform.SetParent(parent, false);
        var block = root.AddComponent<BlockAuthoring>();
        var bounds = root.GetComponent<BoxCollider>();
        bounds.size = new Vector3(8, 6, 10);
        for (int face = 0; face < 6; face++)
        {
            var child = GameObject.CreatePrimitive(PrimitiveType.Cube);
            child.name = "Face " + face;
            child.transform.SetParent(root.transform, false);
            var size = bounds.size;
            int axis = face / 2;
            size[axis] = .5f;
            var center = Vector3.zero;
            center[axis] = (bounds.size[axis] - .5f) * .5f * (face % 2 == 0 ? -1 : 1);
            child.transform.localPosition = center;
            child.transform.localScale = size;
            child.AddComponent<BlockSolid>().role = (SolidRole)face;
        }
        return block;
    }

    static BlockDefinition Oracle(BlockAuthoring block)
    {
        var result = block.Capture();
        result.bounds = Corners(block.GetComponent<BoxCollider>(), block.transform.position);
        var solids = block.GetComponentsInChildren<BlockSolid>();
        for (int i = 0; i < solids.Length; i++)
        {
            result.solids[i].box = Corners(solids[i].GetComponent<BoxCollider>(), block.transform.position);
            result.solids[i].face = ExpectedFace(block.transform, solids[i].role);
        }
        return result;
    }

    static void CompareGeometry(BlockDefinition captured, BlockDefinition baked, string label)
    {
        foreach (var offset in new[] { Vector3.zero, new Vector3(captured.bounds.Size.x, 0, 0), new Vector3(captured.bounds.Size.x - .02f, 0, 0), new Vector3(2, 1, 3) })
            foreach (var order in new[] { new List<int> { 0, 1 }, new List<int> { 1, 0 } })
            {
                var actual = Geometry.Build(new List<Block> { captured.CreateBlock(0, Vector3.zero), baked.CreateBlock(1, offset) }, order);
                var expected = Geometry.Build(new List<Block> { baked.CreateBlock(0, Vector3.zero), baked.CreateBlock(1, offset) }, order);
                Check(actual.Count == expected.Count && actual.Zip(expected, (a, b) => a.owner == b.owner && a.face == b.face && Near(a.box, b.box)).All(v => v), label + " clipping/touch/priority " + offset + " winner=" + order[0]);
                Check(actual.All(p => p.box.Size.x > 0 && p.box.Size.y > 0 && p.box.Size.z > 0), "No degenerate fragments");
            }
    }

    [MenuItem("Coop/Verification/Quarter Turn Blocks")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play first");
        count = 0;
        Directory.CreateDirectory("Verification");
        File.WriteAllText(Report, "");
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var parent = new GameObject("Test parent").transform;
            var block = Room(parent);
            for (int x = 0; x < 4; x++)
                for (int y = 0; y < 4; y++)
                    for (int z = 0; z < 4; z++)
                    {
                        block.transform.localRotation = Quaternion.Euler(x * 90, y * 90, z * 90);
                        var captured = block.Capture();
                        var oracle = Oracle(block);
                        Check(Near(captured.bounds, oracle.bounds) && captured.solids.Zip(oracle.solids, (a, b) => Near(a.box, b.box) && a.face == b.face).All(v => v), "XYZ quarter turns " + x + "," + y + "," + z);
                        CompareGeometry(captured, oracle, "Rotation " + x + "," + y + "," + z);
                        var wire = JsonUtility.FromJson<BlockDefinition>(JsonUtility.ToJson(captured));
                        Check(Near(wire.bounds, captured.bounds) && wire.solids.Zip(captured.solids, (a, b) => Near(a.box, b.box) && a.face == b.face).All(v => v), "Serialized capture retains rotated boxes and roles");
                    }
            parent.localScale = new Vector3(2, 3, 4);
            parent.rotation = Quaternion.Euler(0, 90, 0);
            block.transform.localScale = new Vector3(3, 2, 1);
            block.transform.localRotation = Quaternion.Euler(90, 0, 270);
            var collider = block.GetComponent<BoxCollider>();
            var center = collider.center;
            collider.center = new Vector3(.2f, .3f, .4f);
            Check(Near(BlockAuthoring.CaptureBox(collider), Corners(collider, Vector3.zero)), "Offset Collider center under rotated nonuniform parents");
            collider.center = center;
            var nested = block.Capture();
            CompareGeometry(nested, Oracle(block), "Nonuniform rotated parent");
            Physics.SyncTransforms();
            foreach (var solid in block.GetComponentsInChildren<BlockSolid>())
                Check(Near(solid.GetComponent<BoxCollider>().bounds, BlockAuthoring.CaptureBox(solid.GetComponent<BoxCollider>())), "Physics Collider bounds agree " + solid.name);

            parent.rotation = Quaternion.identity;
            parent.localScale = Vector3.one;
            block.transform.localScale = Vector3.one;
            block.transform.localRotation = Quaternion.Euler(0, 90, 0);
            var floor = block.GetComponentsInChildren<BlockSolid>().First(s => s.role == SolidRole.Floor);
            floor.gameObject.AddComponent<SpikeHazard>().lethal = true;
            var surface = floor.gameObject.AddComponent<SurfaceMotion>();
            surface.profile = ScriptableObject.CreateInstance<SurfaceMotionProfile>();
            var capturedFloor = block.Capture().solids.First(s => s.face == 2);
            Check(capturedFloor.hazard && capturedFloor.surface != null, "Rotated floor keeps hazard and surface data");
            UnityEngine.Object.DestroyImmediate(surface.profile);
            UnityEngine.Object.DestroyImmediate(surface);
            foreach (var name in new[] { "Key", "Exit" })
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + name + ".prefab"), scene);
                go.transform.SetParent(block.transform, false);
                go.transform.localPosition = new Vector3(1, 1, 2);
                var a = block.Capture().attachments.Single(v => v.prefabId == go.GetComponent<BlockAttachment>().prefabId);
                Check(Near(a.position, go.transform.position - block.transform.position) && Quaternion.Angle(a.rotation, go.transform.rotation) < .01f && Near(a.scale, go.transform.lossyScale), "Rotated " + name + " pose preserved");
                var previous = block.transform.position;
                block.transform.position += new Vector3(10, 3, -4);
                var moved = block.Capture().attachments.Single(v => v.id == a.id);
                Check(Near(a.position, moved.position), name + " follows block move with stable offset");
                block.transform.position = previous;
                UnityEngine.Object.DestroyImmediate(go);
            }
            var gimmick = new GameObject("Gimmick");
            gimmick.transform.SetParent(block.transform, false);
            gimmick.transform.localScale = new Vector3(1, 2, 3);
            gimmick.AddComponent<BlockGimmick>();
            Check(Near(block.Capture().gimmicks[0].scale, new Vector3(3, 2, 1)), "Gimmick scale axes rotate");
            UnityEngine.Object.DestroyImmediate(gimmick);
            var interior = GameObject.CreatePrimitive(PrimitiveType.Cube);
            interior.name = "Rotated interior";
            interior.transform.SetParent(block.transform, false);
            interior.transform.localScale = new Vector3(3, 1, 2);
            interior.transform.localRotation = Quaternion.Euler(0, 90, 0);
            interior.AddComponent<BlockSolid>().role = SolidRole.Interior;
            Physics.SyncTransforms();
            Check(Near(block.Capture().solids.Last().box.Move(block.transform.position), Corners(interior.GetComponent<BoxCollider>(), Vector3.zero)) && block.Capture().solids.Last().face == -1, "Quarter-turn child solid keeps Interior role and correct bounds");
            interior.transform.localScale = new Vector3(100, 1, 2);
            Reject(() => block.Capture(), "Rotated solid outside block volume rejected");
            interior.transform.localScale = new Vector3(-1, 1, 1);
            Reject(() => block.Capture(), "Negative child solid scale rejected");
            UnityEngine.Object.DestroyImmediate(interior);
            block.transform.localRotation = Quaternion.Euler(0, 45, 0);
            Reject(() => block.Capture(), "45 degree block rejected");
            parent.rotation = Quaternion.Euler(0, -45, 0);
            Reject(() => block.Capture(), "Cancelling 45 degree parent/child rotations rejected");
            parent.rotation = Quaternion.identity;
            block.transform.localRotation = Quaternion.identity;
            floor.transform.localRotation = Quaternion.Euler(0, 10, 0);
            Reject(() => block.Capture(), "Non-quarter solid rotation rejected");
            floor.transform.localRotation = Quaternion.identity;
            block.transform.localScale = new Vector3(-1, 1, 1);
            Reject(() => block.Capture(), "Negative root scale rejected");
            parent.localScale = new Vector3(-1, 1, 1);
            Reject(() => block.Capture(), "Double negative parent/child scale rejected");
            parent.localScale = Vector3.one;
            block.transform.localScale = new Vector3(0, 1, 1);
            Reject(() => block.Capture(), "Zero scale rejected");
            block.transform.localScale = Vector3.one;
            Reject(() => CoopOrthogonalTransform.Size(Matrix4x4.identity, new Vector3(float.NaN, 1, 1)), "NaN size rejected");
            Reject(() => CoopOrthogonalTransform.Size(Matrix4x4.identity, new Vector3(float.PositiveInfinity, 1, 1)), "Infinite size rejected");
            var attachment = new GameObject("Sheared attachment").transform;
            attachment.SetParent(parent, false);
            parent.localScale = new Vector3(2, 1, 1);
            attachment.localRotation = Quaternion.Euler(0, 45, 0);
            Reject(() => CoopOrthogonalTransform.CheckAttachment(attachment), "Sheared attached Prefab rejected");
            attachment.localRotation = Quaternion.Euler(0, 90, 0);
            CoopOrthogonalTransform.CheckAttachment(attachment);
            Check(true, "Quarter-turn attachment under nonuniform parent accepted");
            parent.localScale = Vector3.one;
            attachment.localRotation = Quaternion.Euler(12, 23, 34);
            CoopOrthogonalTransform.CheckAttachment(attachment);
            Check(true, "Unsheared arbitrary attached Prefab rotation remains supported");
            CoopBoundaryTests.Run();
            CoopPlaytestFixTests.Run();
            CoopRenderPriorityTests.Run();
            CoopSceneObjectiveTests.Run();
            Check(true, "Existing boundary, exterior seam, priority and objective regressions pass");
            File.AppendAllText(Report, "TOTAL " + count + " passed\n");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    static bool Near(Bounds a, Box b) => Near(a.center, b.Center) && Near(a.size, b.Size);
}
