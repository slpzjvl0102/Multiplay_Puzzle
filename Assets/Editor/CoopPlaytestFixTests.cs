using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using PriorityVolumes;
public static class CoopPlaytestFixTests
{
    static string Report = "Verification/PlaytestFixes/geometry.txt";

    static void Check(bool ok, string name)
    {
        if (!ok)
            throw new Exception(name);
        File.AppendAllText(Report, "PASS " + name + "\n");
    }

    static Block Room(int id, Vector3 position, float thickness)
    {
        var bounds = new Box(Vector3.zero, Vector3.one * 9);
        var solids = new List<SolidDefinition>();
        for (int face = 0; face < 6; face++)
        {
            var box = bounds;
            int a = face / 2;
            if (face % 2 == 0)
                box.max[a] = thickness;
            else
                box.min[a] = 9 - thickness;
            solids.Add(new SolidDefinition { box = box, face = face });
        }
        return new Block(id, position, new BlockDefinition { bounds = bounds, solids = solids.ToArray(), gimmicks = Array.Empty<GimmickDefinition>() });
    }

    [MenuItem("Coop/Tests/Playtest Exterior Seams")]
    public static void Run()
    {
        Directory.CreateDirectory("Verification/PlaytestFixes");
        File.WriteAllText(Report, "");
        var offsets = new[] { Vector3.zero, new Vector3(9, 0, 0), new Vector3(8.98f, 0, 0), new Vector3(8, 0, 0), new Vector3(5, 0, 0), new Vector3(5, 2, 0), new Vector3(5, -2, 3), new Vector3(5, 0, 5), new Vector3(0, 8.98f, 0) };
        foreach (var offset in offsets)
            foreach (float thickness in new[] { .18f, 1f })
                foreach (bool reverse in new[] { false, true })
                {
                    var blocks = new List<Block> { Room(0, Vector3.zero, thickness), Room(1, offset, thickness) };
                    var order = reverse ? new List<int> { 1, 0 } : new List<int> { 0, 1 };
                    var pieces = Geometry.Build(blocks, order);
                    foreach (var b in blocks)
                        for (int face = 0; face < 6; face++)
                            for (int u = 0; u < 19; u++)
                                for (int v = 0; v < 19; v++)
                                {
                                    int axis = face / 2;
                                    int a = (axis + 1) % 3, c = (axis + 2) % 3;
                                    var p = b.Bounds.min;
                                    p[a] += .05f + u * 8.9f / 18;
                                    p[c] += .05f + v * 8.9f / 18;
                                    p[axis] = face % 2 == 0 ? b.Bounds.min[axis] + .01f : b.Bounds.max[axis] - .01f;
                                    var outside = p;
                                    outside[axis] = face % 2 == 0 ? b.Bounds.min[axis] - .001f : b.Bounds.max[axis] + .001f;
                                    if (blocks.Any(other => other.Bounds.Contains(outside)))
                                        continue;
                                    if (!pieces.Any(piece => piece.box.Contains(p)))
                                        throw new Exception("Exterior hole offset=" + offset + " thickness=" + thickness + " order=" + order[0] + " face=" + face + " point=" + p);
                                }
                    if (offset.x > 0 && offset.y == 0 && offset.z == 0)
                    {
                        var probes = new[] { new Vector3(9 - thickness * .5f, 4.5f, 4.5f), new Vector3(offset.x + thickness * .5f, 4.5f, 4.5f) };
                        foreach (var p in probes)
                            Check(!pieces.Any(piece => piece.box.Contains(p)), "Shared interior stays open " + offset + " thickness=" + thickness + " priority=" + order[0]);
                    }
                    Check(true, "Exterior coverage " + offset + " thickness=" + thickness + " priority=" + order[0]);
                    if (offset == Vector3.zero)
                        Check(pieces.All(p => p.owner == order[0]), "Coincident room retains only priority winner");
                }
    }
}

