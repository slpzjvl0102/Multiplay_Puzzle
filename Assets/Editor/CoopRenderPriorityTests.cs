using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using PriorityVolumes;

public static class CoopRenderPriorityTests
{
    static int count;

    static void Check(bool ok, string label)
    {
        if (!ok)
            throw new Exception("FAIL " + label);
        count++;
        File.AppendAllText("Verification/render-priority-verification.txt", "PASS " + label + "\n");
    }

    [MenuItem("Coop/Tests/Render Priority (isolated)")]
    public static void Run()
    {
        count = 0;
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/render-priority-verification.txt", "");
        var defs = Enumerable.Range(0, 3).Select(i => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tests/LegacyScale/Block" + (char)('A' + i) + ".prefab").GetComponent<BlockAuthoring>().Capture()).ToArray();
        var rooms = defs.Select((d, i) => d.CreateBlock(i, Vector3.zero)).ToList();
        var materials = defs.Select(d => new Material(CoopRenderAssets.Solid)).ToArray();
        try
        {
            foreach (var order in new[] { new[] { 0, 1, 2 }, new[] { 2, 1, 0 }, new[] { 1, 0, 2 } })
            {
                var pieces = Geometry.Build(rooms, order.ToList());
                Check(pieces.Count > 0 && pieces.All(p => p.owner == order[0]), "Coincident solids belong only to winner " + order[0]);
                var edges = CoopRenderPriority.Edges(rooms, order);
                Check(edges.Count == 12 && edges.All(e => e.owner == order[0]), "Exactly twelve outlines from winner " + order[0]);
                CoopRenderPriority.Apply(materials, order);
                Check(materials[order[0]].renderQueue > materials[order[1]].renderQueue && materials[order[1]].renderQueue > materials[order[2]].renderQueue, "Opaque draw order follows current priority " + order[0]);
                Check(materials.All(m => m.renderQueue >= 2000 && m.renderQueue <= 2127 && m.GetFloat("_ZWrite") == 1), "Opaque depth writing retained");
            }
            rooms[1].pos = Vector3.right * 6;
            rooms[2].pos = Vector3.right * 30;
            var partial = CoopRenderPriority.Edges(rooms, new[] { 0, 1, 2 });
            Check(partial.Any(e => e.owner == 1) && partial.Count(e => e.owner == 2) == 12, "Partial and disjoint lower blocks remain visible");
            Check(partial.Where(e => e.owner == 1).All(e =>
            {
                var p = (e.start + e.end) * .5f;
                var b = rooms[0].Bounds;
                return p.x < b.min.x || p.x > b.max.x || p.y < b.min.y || p.y > b.max.y || p.z < b.min.z || p.z > b.max.z;
            }), "Lower edge interiors do not occupy higher closed bounds");
            Check(defs[0].bounds.Size == new Vector3(9, 6, 9), "Rendering does not offset or scale collision volumes");
        }
        finally
        {
            foreach (var m in materials)
                UnityEngine.Object.DestroyImmediate(m);
        }
        File.AppendAllText("Verification/render-priority-verification.txt", "TOTAL: " + count + " passed\n");
    }

    public static void VerifyRuntime(CoopPrototype runtime)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(CoopPrototype);
        var field = type.GetField("state", flags);
        var original = (CoopWorld)field.GetValue(runtime);
        var rebuild = type.GetMethod("Rebuild", flags);
        try
        {
            foreach (int winner in new[] { 0, 1, 2 })
            {
                var w = original.Copy();
                w.positions = w.positions.Select(p => Vector3.zero).ToArray();
                w.order = new[] { winner }.Concat(Enumerable.Range(0, w.positions.Length).Where(i => i != winner)).ToArray();
                w.locked = Array.Empty<int>();
                field.SetValue(runtime, w);
                rebuild.Invoke(runtime, new object[] { false });
                var root = (GameObject)type.GetField("root", flags).GetValue(runtime);
                var edges = (GameObject)type.GetField("edges", flags).GetValue(runtime);
                Check(root.GetComponentsInChildren<CoopPieceOwner>().All(p => p.id == winner), "Actual runtime Collider/Renderer ownership winner " + winner);
                Check(edges.GetComponentsInChildren<LineRenderer>().Length == 12, "Actual runtime duplicate outlines removed winner " + winner);
                var mats = (Material[])type.GetField("mats", flags).GetValue(runtime);
                Check(mats[winner].renderQueue == 2000 + w.order.Length - 1, "Actual runtime material priority refreshed winner " + winner);
            }
        }
        finally
        {
            field.SetValue(runtime, original);
            rebuild.Invoke(runtime, new object[] { false });
        }
        File.AppendAllText("Verification/render-priority-verification.txt", "Runtime priority switches: 9 passed\n");
    }
}
