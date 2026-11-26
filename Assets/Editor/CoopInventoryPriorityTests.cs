using System;
using System.IO;
using System.Linq;
using PriorityVolumes;
using UnityEditor;
using UnityEngine;

public static class CoopInventoryPriorityTests
{
    static int checks;
    const string Report = "Verification/inventory-priority.txt";

    static void Check(bool ok, string name)
    {
        if (!ok)
            throw new Exception(name);
        checks++;
        File.AppendAllText(Report, "PASS " + name + "\n");
    }

    static BlockDefinition Definition(int priority)
    {
        return new BlockDefinition { name = "Test", priority = priority, bounds = new Box(Vector3.zero, Vector3.one * 4), solids = new[] { new SolidDefinition { box = new Box(Vector3.zero, Vector3.one * 4), face = -1, surface = new SurfaceData() } }, gimmicks = Array.Empty<GimmickDefinition>() };
    }

    static CoopWorld World(int priority)
    {
        return new CoopWorld { definitions = new[] { Definition(3), Definition(1), Definition(0) }, positions = new Vector3[3], order = new[] { 0, 1, 2 }, locked = Array.Empty<int>(), typeIndices = new[] { -1, -1, -1 }, catalog = new[] { new InventoryDefinition { id = "new", block = Definition(priority) } }, inventory = new[] { 3 } };
    }

    static CoopWorld Place(CoopWorld world)
    {
        Check(CoopInventoryRules.TryPlace(world, 0, Vector3.zero, true, out var next, out var reason), "Placement accepted " + reason);
        return next;
    }

    [MenuItem("Coop/Verification/Inventory Prefab Priority")]
    public static void Run()
    {
        checks = 0;
        Directory.CreateDirectory("Verification");
        File.WriteAllText(Report, "");
        Check(CoopInventoryRules.InitialOrder(new[] { Definition(0), Definition(2), Definition(2), Definition(-1) }).SequenceEqual(new[] { 1, 2, 0, 3 }), "Initial priority descending, equal-priority hierarchy order stable");
        foreach (var test in new[] { (priority: 4, order: new[] { 3, 0, 1, 2 }), (priority: 2, order: new[] { 0, 3, 1, 2 }), (priority: 1, order: new[] { 0, 1, 3, 2 }), (priority: 0, order: new[] { 0, 1, 2, 3 }), (priority: -1, order: new[] { 0, 1, 2, 3 }), (priority: int.MaxValue, order: new[] { 3, 0, 1, 2 }), (priority: int.MinValue, order: new[] { 0, 1, 2, 3 }) })
        {
            var world = World(test.priority);
            var before = JsonUtility.ToJson(world);
            var next = Place(world);
            Check(next.order.SequenceEqual(test.order), "Authored priority insertion " + test.priority);
            Check(next.inventory[0] == 2 && next.definitions.Length == 4 && JsonUtility.ToJson(world) == before, "Stock and source transaction preserved");
        }
        var baseline = World(1);
        var first = Place(baseline);
        var second = Place(first);
        Check(second.order.SequenceEqual(new[] { 0, 1, 3, 4, 2 }), "Equal priority keeps existing instances ahead");
        var reordered = World(2);
        reordered.order = new[] { 2, 0, 1 };
        var placed = Place(reordered);
        Check(placed.order.Where(i => i != 3).SequenceEqual(reordered.order), "Manual existing relative order preserved");
        var tiedManual = World(1);
        tiedManual.order = new[] { 2, 1, 0 };
        var tiedPlaced = Place(tiedManual);
        Check(tiedPlaced.order.SequenceEqual(new[] { 2, 1, 0, 3 }), "New equal-priority instance follows existing tie even after manual edits");
        var manual = World(1);
        var authored = manual.definitions.Select(d => d.priority).ToArray();
        manual.order = new[] { 2, 1, 0 };
        var manualBlocks = manual.definitions.Select((d, i) => d.CreateBlock(i, manual.positions[i])).ToList();
        var manualPieces = Geometry.Build(manualBlocks, manual.order.ToList());
        Check(manualPieces.Count > 0 && manualPieces.All(p => p.owner == 2), "Manual order lets authored Priority 0 beat Priority 3");
        Geometry.Build(manualBlocks, manual.order.ToList());
        Check(manual.order.SequenceEqual(new[] { 2, 1, 0 }) && manual.definitions.Select(d => d.priority).SequenceEqual(authored), "Rebuild never re-sorts or overwrites authored Priority");
        var manualWire = JsonUtility.FromJson<CoopWire>(JsonUtility.ToJson(new CoopWire { type = "world", world = manual }));
        Check(manualWire.world.order.SequenceEqual(manual.order), "Manual order survives network snapshot without numeric re-sort");
        Check(CoopInventoryRules.TryRestore(manual, World(1), out var manualUndo) && manualUndo.order.SequenceEqual(new[] { 0, 1, 2 }) && CoopInventoryRules.TryRestore(manualUndo, manual, out var manualRedo) && manualRedo.order.SequenceEqual(manual.order), "Manual order Undo/Redo uses saved order");
        Check(CoopInventoryRules.TryRestore(second, first, out var undone) && undone.order.SequenceEqual(first.order) && undone.inventory[0] == first.inventory[0], "Undo restores priority and inventory");
        Check(CoopInventoryRules.TryRestore(undone, second, out var redone) && redone.order.SequenceEqual(second.order), "Redo restores priority");
        var wire = JsonUtility.FromJson<CoopWire>(JsonUtility.ToJson(new CoopWire { type = "world", world = second }));
        Check(CoopInventoryRules.Valid(wire.world) && wire.world.order.SequenceEqual(second.order), "Network snapshot retains priority order");
        Check(!CoopInventoryRules.TryPlace(baseline, 0, Vector3.zero, false, out _, out _), "Control OFF still rejects placement");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BridgeBlock.prefab").GetComponent<BlockAuthoring>();
        var captured = prefab.Capture();
        Check(captured.priority == prefab.priority, "Actual BridgeBlock Priority captured: " + prefab.priority);
        var existing = JsonUtility.FromJson<BlockDefinition>(JsonUtility.ToJson(captured));
        existing.priority = 0;
        captured.priority = 1;
        var bridgeWorld = new CoopWorld { definitions = new[] { existing }, positions = new[] { Vector3.zero }, order = new[] { 0 }, locked = Array.Empty<int>(), typeIndices = new[] { -1 }, catalog = new[] { new InventoryDefinition { id = "bridge", block = captured } }, inventory = new[] { 1 } };
        var result = Place(bridgeWorld);
        Check(result.order.SequenceEqual(new[] { 1, 0 }), "Priority 1 Bridge beats Priority 0 Scene block");
        var blocks = result.definitions.Select((d, i) => d.CreateBlock(i, result.positions[i])).ToList();
        var pieces = Geometry.Build(blocks, result.order.ToList());
        Check(pieces.Count > 0 && pieces.All(p => p.owner == 1), "Coincident actual Bridge geometry belongs to new higher priority block");
        var materials = new[] { new Material(CoopRenderAssets.Solid), new Material(CoopRenderAssets.Solid) };
        try
        {
            CoopRenderPriority.Apply(materials, result.order);
            Check(materials[1].renderQueue > materials[0].renderQueue, "Render priority follows placement priority");
        }
        finally
        {
            foreach (var material in materials)
                UnityEngine.Object.DestroyImmediate(material);
        }
        File.AppendAllText(Report, "TOTAL " + checks + " passed\n");
    }
}
