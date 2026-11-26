using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using PriorityVolumes;

public static class CoopBoundaryTests
{
    static int count;

    static void Check(bool ok, string name)
    {
        if (!ok)
            throw new Exception("FAIL " + name);
        count++;
        File.AppendAllText("Verification/boundary-verification.txt", "PASS " + name + "\n");
    }

    static Block Room(int id, Box bounds, int face, float thickness)
    {
        var wall = bounds;
        int axis = face / 2;
        if (face % 2 == 0)
            wall.max[axis] = wall.min[axis] + thickness;
        else
            wall.min[axis] = wall.max[axis] - thickness;
        return new Block(id, Vector3.zero, new BlockDefinition { bounds = bounds, solids = new[] { new SolidDefinition { box = wall, face = face } }, gimmicks = Array.Empty<GimmickDefinition>() });
    }

    [MenuItem("Coop/Tests/Boundary Thickness (isolated)")]
    public static void Run()
    {
        count = 0;
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/boundary-verification.txt", "");
        foreach (int face in new[] { 0, 1, 3, 4, 5 })
            foreach (float thickness in new[] { .18f, .6f })
                foreach (float overlap in new[] { 0f, .018f, .4f })
                {
                    int axis = face / 2;
                    bool high = face % 2 == 1;
                    var a = Room(0, new Box(Vector3.zero, Vector3.one * 9), face, thickness);
                    var bounds = a.Bounds;
                    if (high)
                    {
                        bounds.min[axis] = 9 - overlap;
                        bounds.max[axis] = 18 - overlap;
                    }
                    else
                    {
                        bounds.min[axis] = -9 + overlap;
                        bounds.max[axis] = overlap;
                    }
                    var b = Room(1, bounds, face ^ 1, thickness);
                    var rooms = new List<Block> { a, b };
                    foreach (var order in new[] { new List<int> { 0, 1 }, new List<int> { 1, 0 } })
                    {
                        var pieces = Geometry.Build(rooms, order);
                        Check(!pieces.Any(p => p.owner == 0 && p.face == face), "Full opening face=" + face + " thickness=" + thickness + " overlap=" + overlap + " priority=" + order[0]);
                    }
                }
        var left = Room(0, new Box(Vector3.zero, Vector3.one * 9), 1, .18f);
        var partial = Room(1, new Box(new Vector3(8.98f, 2, 3), new Vector3(18, 5, 6)), 0, .18f);
        var result = Geometry.Build(new List<Block> { left, partial }, new List<int> { 0, 1 });
        float volume = result.Where(p => p.owner == 0).Sum(p => p.box.Volume);
        Check(Mathf.Abs(volume - .18f * (81 - 9)) < .001f, "Partial opening removes exact footprint through full thickness; outside wall remains");
        var gap = Room(1, new Box(new Vector3(9.001f, 0, 0), new Vector3(18, 9, 9)), 0, .18f);
        Check(Mathf.Abs(Geometry.Build(new List<Block> { left, gap }, new List<int> { 0, 1 }).Where(p => p.owner == 0).Sum(p => p.box.Volume) - .18f * 81) < .001f, "Positive gap does not open walls");
        var same = Room(1, left.Bounds, 1, .18f);
        result = Geometry.Build(new List<Block> { left, same }, new List<int> { 0, 1 });
        Check(result.Count == 1 && result[0].owner == 0, "Coplanar exterior wall retained with priority ownership");
        var floor = Room(0, left.Bounds, 2, .18f);
        result = Geometry.Build(new List<Block> { floor, partial }, new List<int> { 0, 1 });
        Check(Mathf.Abs(result.Where(p => p.owner == 0).Sum(p => p.box.Volume) - .18f * 81) < .001f, "Floor is not removed as an internal opening");
        floor.definition.solids[0].face = -1;
        result = Geometry.Build(new List<Block> { floor, partial }, new List<int> { 0, 1 });
        Check(Mathf.Abs(result.Where(p => p.owner == 0).Sum(p => p.box.Volume) - .18f * 81) < .001f, "Interior solids keep volume priority clipping");
        var demo = Geometry.Build(new List<Block> { new Block(0, Vector3.zero), new Block(1, new Vector3(8.982f, 0, 0)) }, new List<int> { 0, 1 });
        Check(!demo.Any(p => p.owner == 0 && p.face == 1 && p.box.Contains(new Vector3(8.91f, 2, 1))), "Legacy geometry opens the shared interior");
        Check(demo.Any(p => p.box.Contains(new Vector3(8.91f, 2, .09f))), "Legacy exterior corner stays sealed beside the opening");
        const string snapshot = "work/clipping-investigation/reported-world.json";
        if (File.Exists(snapshot))
        {
            var w = JsonUtility.FromJson<CoopWorld>(File.ReadAllText(snapshot));
            // Restore the position observed during diagnosis; the user moved C again
            // before the later runtime snapshot was saved. This modifies only the copy.
            w.positions[2] = new Vector3(12.1638f, -1, -.3426f);
            var rooms = w.definitions.Select((d, i) => d.CreateBlock(i, w.positions[i])).ToList();
            result = Geometry.Build(rooms, w.order.ToList());
            var b = rooms[1].Bounds;
            var c = rooms[2].Bounds;
            var probe = new Vector3(c.min.x + .09f, 2, 1);
            Check(b.max.x > c.min.x && b.max.x < c.min.x + .18f, "Reported B/C overlap is thinner than the wall");
            Check(!result.Any(p => p.owner == 2 && p.face == 0 && p.box.Contains(probe)), "Reported 0.162m leftover C wall is removed");
            Check(Geometry.Owner(probe, rooms, w.order.ToList()) == 2, "Opening does not change volume ownership");
        }
        File.AppendAllText("Verification/boundary-verification.txt", "TOTAL: " + count + " passed\n");
        Debug.Log("Boundary tests passed: " + count);
    }
}
