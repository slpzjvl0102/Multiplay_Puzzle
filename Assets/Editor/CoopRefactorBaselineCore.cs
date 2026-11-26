using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PriorityVolumes;

// Step 4 equivalence: CoopWorldRules against reference copies of the logic
// that lived inside CoopPrototype before extraction (commit 3bf615a).
// Line of sight is treated as clear here; occlusion stays a Physics query.
public static partial class CoopRefactorBaselineExtras
{
    static void RegisterCoreChecks()
    {
        StageChecks.Add(new KeyValuePair<string, Func<CoopWorld, bool>>("Control lock set equals previous ToggleControl logic", LocksMatch));
        StageChecks.Add(new KeyValuePair<string, Func<CoopWorld, bool>>("Attachment activity equals previous logic", AttachmentsMatch));
        StageChecks.Add(new KeyValuePair<string, Func<CoopWorld, bool>>("Group move checks equal previous MoveSelection logic", MovesMatch));
        StageChecks.Add(new KeyValuePair<string, Func<CoopWorld, bool>>("Key/Exit interaction equals previous logic", InteractionsMatch));
        Checks.Add(new KeyValuePair<string, Func<bool>>("Edit history Undo/Redo order equals previous stacks", HistoryMatches));
    }

    // ---- reference copies of the previous inline code ----

    static int[] OldLocks(CoopWorld state, List<Block> blocks, Vector3 eye, float tol)
    {
        var locked = new List<int>();
        foreach (var b in blocks)
            if (eye.x >= b.Bounds.min.x - tol && eye.x <= b.Bounds.max.x + tol && eye.y >= b.Bounds.min.y - tol && eye.y <= b.Bounds.max.y + tol && eye.z >= b.Bounds.min.z - tol && eye.z <= b.Bounds.max.z + tol)
                locked.Add(b.id);
        if (locked.Count == 0 && state.lastSupport >= 0 && state.lastSupport < blocks.Count)
            locked.Add(state.lastSupport);
        return locked.ToArray();
    }

    static bool OldAttachmentActive(CoopWorld state, List<Block> blocks, int owner, AttachedDefinition a)
    {
        if (state.stagePhase != "Playing" || state.collected.Contains(state.blockIds[owner] + "/" + a.id))
            return false;
        return a.ignoreOverlap || Geometry.Owner(state.positions[owner] + a.position, blocks, state.order.ToList()) == owner;
    }

    // returns: -1 rejected, 0 no change, 1 out of bounds, 2 moved (state mutated)
    static int OldMove(CoopWorld state, HashSet<int> selected, int active, Vector3 delta)
    {
        if (selected.Count == 0 || selected.Any(i => state.locked.Contains(i)) || !CoopInventoryRules.Finite(delta))
            return -1;
        var target = state.grid.Snap(state.positions[active] + delta);
        var actual = target - state.positions[active];
        if (actual.sqrMagnitude < 1e-10f)
            return 0;
        if (selected.Any(i => !state.grid.Contains(state.positions[i] + actual)))
            return 1;
        foreach (int i in selected)
            state.positions[i] += actual;
        state.revision++;
        state.placementRevision++;
        return 2;
    }

    // returns: 0 none, 1 key, 2 completed, 3 key required (state mutated like before, minus CancelPreview/notice)
    static int OldInteraction(CoopWorld state, List<Block> blocks)
    {
        if (state.stagePhase != "Playing")
            return 0;
        for (int i = 0; i < state.definitions.Length; i++)
            foreach (var a in state.definitions[i].attachments)
            {
                var pos = state.positions[i] + a.position;
                if (a.objective == AttachedObjective.None || !OldAttachmentActive(state, blocks, i, a) || Vector3.Distance(state.body, pos) > a.radius)
                    continue;
                int result;
                if (a.objective == AttachedObjective.Key)
                {
                    state.collected = state.collected.Concat(new[] { state.blockIds[i] + "/" + a.id }).ToArray();
                    state.signal = true;
                    result = 1;
                }
                else if (!state.requireKey || state.signal)
                {
                    state.won = true;
                    state.stagePhase = "Completed";
                    state.control = false;
                    result = 2;
                }
                else
                    return 3;
                state.revision++;
                return result;
            }
        return 0;
    }

    // ---- comparisons ----

    static string Dump(CoopWorld w) => JsonUtility.ToJson(w);

    static IEnumerable<Vector3> Probes(CoopWorld w, List<Block> blocks)
    {
        yield return w.body + Vector3.up * 1.5f;
        foreach (var b in blocks)
        {
            yield return b.Bounds.Center;
            yield return b.Bounds.min;
            yield return b.Bounds.max + Vector3.one * .0005f;
            yield return b.Bounds.max + Vector3.one * .01f;
        }
    }

    static bool LocksMatch(CoopWorld world)
    {
        var blocks = CoopRegressionSignature.Blocks(world);
        foreach (int support in new[] { -1, 0, blocks.Count - 1 })
            foreach (var eye in Probes(world, blocks))
            {
                var a = world.Copy();
                a.lastSupport = support;
                var b = a.Copy();
                var expected = OldLocks(a, blocks, eye, .001f);
                CoopWorldRules.EnterControl(b, blocks, eye, .001f);
                if (!b.locked.SequenceEqual(expected) || !b.control || b.session != a.session + 1 || b.observer != eye)
                    return false;
                CoopWorldRules.ExitControl(b, eye);
                if (b.control || b.locked.Length != 0 || b.observer != eye)
                    return false;
            }
        return true;
    }

    static bool AttachmentsMatch(CoopWorld world)
    {
        foreach (var variant in Variants(world))
        {
            var blocks = CoopRegressionSignature.Blocks(variant);
            for (int i = 0; i < variant.definitions.Length; i++)
                foreach (var a in variant.definitions[i].attachments)
                    if (CoopWorldRules.AttachmentActive(variant, blocks, i, a) != OldAttachmentActive(variant, blocks, i, a) || CoopWorldRules.AttachmentId(variant, i, a) != variant.blockIds[i] + "/" + a.id)
                        return false;
        }
        return true;
    }

    // Original order plus reversed priority, so overlaps change ownership.
    static IEnumerable<CoopWorld> Variants(CoopWorld world)
    {
        yield return world.Copy();
        var reversed = world.Copy();
        reversed.order = reversed.order.Reverse().ToArray();
        yield return reversed;
        var collected = world.Copy();
        collected.collected = collected.definitions.SelectMany((d, i) => d.attachments.Select(a => collected.blockIds[i] + "/" + a.id)).Take(1).ToArray();
        yield return collected;
    }

    static bool MovesMatch(CoopWorld world)
    {
        var deltas = new[] { Vector3.zero, Vector3.right * .2f, Vector3.right * .6f, new Vector3(3, 1, -2), Vector3.up * 5000, new Vector3(float.NaN, 0, 0) };
        var selections = new List<int[]> { new int[0], new[] { 0 }, Enumerable.Range(0, world.positions.Length).ToArray() };
        foreach (var locked in new[] { new int[0], new[] { 0 } })
            foreach (var sel in selections)
                foreach (var delta in deltas)
                {
                    var a = world.Copy();
                    a.locked = locked;
                    var b = a.Copy();
                    var set = new HashSet<int>(sel);
                    int active = sel.Length > 0 ? sel.Min() : 0;
                    int old = OldMove(a, set, active, delta);
                    var check = CoopWorldRules.CheckMove(b, set, active, delta, out var actual);
                    int now = check == MoveCheck.Rejected ? -1 : check == MoveCheck.NoChange ? 0 : check == MoveCheck.OutOfBounds ? 1 : 2;
                    if (now == 2)
                        CoopWorldRules.ApplyMove(b, set, actual);
                    if (old != now || Dump(a) != Dump(b))
                        return false;
                }
        return true;
    }

    static bool InteractionsMatch(CoopWorld world)
    {
        foreach (var variant in Variants(world))
            foreach (bool signal in new[] { false, true })
                foreach (bool requireKey in new[] { false, true })
                    for (int i = 0; i < variant.definitions.Length; i++)
                        foreach (var target in variant.definitions[i].attachments)
                        {
                            var a = variant.Copy();
                            a.signal = signal;
                            a.requireKey = requireKey;
                            a.body = a.positions[i] + target.position;
                            var b = a.Copy();
                            var blocks = CoopRegressionSignature.Blocks(a);
                            int old = OldInteraction(a, blocks);
                            var outcome = CoopWorldRules.TryAttachedInteraction(b, blocks, _ => false);
                            int now = outcome == InteractionOutcome.None ? 0 : outcome == InteractionOutcome.KeyCollected ? 1 : outcome == InteractionOutcome.Completed ? 2 : 3;
                            if (old != now || Dump(a) != Dump(b))
                                return false;
                        }
        return true;
    }

    static bool HistoryMatches()
    {
        var w = new CoopWorld { revision = 1 };
        var oldUndo = new Stack<CoopWorld>();
        var oldRedo = new Stack<CoopWorld>();
        var history = new CoopEditHistory();
        CoopWorld oldState = w.Copy(), newState = w.Copy();
        Func<CoopWorld, CoopWorld, bool> same = (x, y) => JsonUtility.ToJson(x) == JsonUtility.ToJson(y);
        // Script: save/edit x3, undo x2, redo x1, failed restore, save clears redo.
        for (int step = 0; step < 3; step++)
        {
            oldUndo.Push(oldState.Copy());
            oldRedo.Clear();
            history.Save(newState);
            oldState.revision += 10;
            newState.revision += 10;
        }
        bool OldStep(Stack<CoopWorld> from, Stack<CoopWorld> to, bool accept)
        {
            if (from.Count == 0)
                return false;
            var current = oldState.Copy();
            if (!accept)
                return false;
            oldState = from.Peek().Copy();
            from.Pop();
            to.Push(current);
            return true;
        }
        Func<CoopWorld, bool> Restore(bool accept) => saved =>
        {
            if (!accept)
                return false;
            newState = saved.Copy();
            return true;
        };
        var script = new (bool undo, bool accept)[] { (true, true), (true, true), (false, true), (true, false), (false, true), (false, true) };
        foreach (var (isUndo, accept) in script)
        {
            bool o = isUndo ? OldStep(oldUndo, oldRedo, accept) : OldStep(oldRedo, oldUndo, accept);
            bool n = isUndo ? history.TryUndo(newState, Restore(accept)) : history.TryRedo(newState, Restore(accept));
            if (o != n || !same(oldState, newState) || oldUndo.Count != history.undo.Count || oldRedo.Count != history.redo.Count)
                return false;
        }
        oldUndo.Push(oldState.Copy());
        oldRedo.Clear();
        history.Save(newState);
        return oldUndo.Count == history.undo.Count && history.redo.Count == 0;
    }
}
