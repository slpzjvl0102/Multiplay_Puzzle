using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace PriorityVolumes
{
    public enum InteractionOutcome { None, KeyCollected, Completed, KeyRequired }

    public enum MoveCheck { Rejected, NoChange, OutOfBounds, Allowed }

    // Game rules as plain state transitions on CoopWorld. No MonoBehaviour,
    // no networking and no scene objects: callers (CoopPrototype) do the
    // side effects (rebuild, publish, notices, history).
    // Physics line-of-sight is passed in as `occludedFromEye` so the rules stay
    // testable without colliders.
    public static class CoopWorldRules
    {
        // Control ON locks every block whose bounds contain the explorer's eye
        // (within tolerance). If none, the last supporting block is locked.
        public static int[] LockedForControl(CoopWorld s, IReadOnlyList<Block> blocks, Vector3 eye, float tolerance)
        {
            var locked = new List<int>();
            foreach (var b in blocks)
                if (eye.x >= b.Bounds.min.x - tolerance && eye.x <= b.Bounds.max.x + tolerance && eye.y >= b.Bounds.min.y - tolerance && eye.y <= b.Bounds.max.y + tolerance && eye.z >= b.Bounds.min.z - tolerance && eye.z <= b.Bounds.max.z + tolerance)
                    locked.Add(b.id);
            if (locked.Count == 0 && s.lastSupport >= 0 && s.lastSupport < blocks.Count)
                locked.Add(s.lastSupport);
            return locked.ToArray();
        }

        public static void EnterControl(CoopWorld s, IReadOnlyList<Block> blocks, Vector3 eye, float tolerance)
        {
            s.control = true;
            s.session++;
            s.locked = LockedForControl(s, blocks, eye, tolerance);
            s.observer = eye;
        }

        // Caller must first refuse when the body penetrates a wall.
        public static void ExitControl(CoopWorld s, Vector3 eye)
        {
            s.control = false;
            s.locked = new int[0];
            s.observer = eye;
        }

        public static string AttachmentId(CoopWorld s, int owner, AttachedDefinition a) => s.blockIds[owner] + "/" + a.id;

        // An attachment exists only while playing, not yet collected, and while
        // its original block still owns the point (unless OverlapPolicy ignores it).
        public static bool AttachmentActive(CoopWorld s, List<Block> blocks, int owner, AttachedDefinition a)
        {
            if (s.stagePhase != "Playing" || s.collected.Contains(AttachmentId(s, owner, a)))
                return false;
            return a.ignoreOverlap || Geometry.Owner(s.positions[owner] + a.position, blocks, s.order.ToList()) == owner;
        }

        // Key / Exit attachments. Mutates s (and bumps revision) for
        // KeyCollected and Completed; KeyRequired leaves s unchanged.
        public static InteractionOutcome TryAttachedInteraction(CoopWorld s, List<Block> blocks, Func<Vector3, bool> occludedFromEye)
        {
            if (s.stagePhase != "Playing")
                return InteractionOutcome.None;
            for (int i = 0; i < s.definitions.Length; i++)
                foreach (var a in s.definitions[i].attachments)
                {
                    var pos = s.positions[i] + a.position;
                    if (a.objective == AttachedObjective.None || !AttachmentActive(s, blocks, i, a) || Vector3.Distance(s.body, pos) > a.radius || occludedFromEye(pos))
                        continue;
                    InteractionOutcome outcome;
                    if (a.objective == AttachedObjective.Key)
                    {
                        s.collected = s.collected.Concat(new[] { AttachmentId(s, i, a) }).ToArray();
                        s.signal = true;
                        outcome = InteractionOutcome.KeyCollected;
                    }
                    else if (!s.requireKey || s.signal)
                    {
                        s.won = true;
                        s.stagePhase = "Completed";
                        s.control = false;
                        outcome = InteractionOutcome.Completed;
                    }
                    else
                        return InteractionOutcome.KeyRequired;
                    s.revision++;
                    return outcome;
                }
            return InteractionOutcome.None;
        }

        // Legacy BlockGimmick Signal/Exit path (used by test fixtures). Does not
        // bump revision; the caller always does, as before.
        public static void LegacyGimmickInteraction(CoopWorld s, List<Block> blocks, Func<Vector3, bool> occludedFromEye, bool completesStage)
        {
            foreach (var kind in new[] { GimmickKind.Signal, GimmickKind.Exit })
                for (int i = 0; i < s.definitions.Length; i++)
                    foreach (var g in s.definitions[i].gimmicks)
                    {
                        var p = s.positions[i] + g.position;
                        if (g.kind != kind || Vector3.Distance(s.body, p) >= g.radius || (!g.ignoreOverlap && Geometry.Owner(p, blocks, s.order.ToList()) != i) || occludedFromEye(p))
                            continue;
                        if (kind == GimmickKind.Signal)
                            s.signal = true;
                        else if (s.signal)
                        {
                            s.won = true;
                            if (completesStage)
                            {
                                s.stagePhase = "Completed";
                                s.control = false;
                            }
                        }
                    }
        }

        // Grid-snapped group move, anchored on the active block.
        public static MoveCheck CheckMove(CoopWorld s, ICollection<int> selected, int active, Vector3 delta, out Vector3 actual)
        {
            actual = Vector3.zero;
            if (selected.Count == 0 || selected.Any(s.locked.Contains) || !CoopInventoryRules.Finite(delta))
                return MoveCheck.Rejected;
            var target = s.grid.Snap(s.positions[active] + delta);
            actual = target - s.positions[active];
            if (actual.sqrMagnitude < 1e-10f)
                return MoveCheck.NoChange;
            var step = actual;
            if (selected.Any(i => !s.grid.Contains(s.positions[i] + step)))
                return MoveCheck.OutOfBounds;
            return MoveCheck.Allowed;
        }

        public static void ApplyMove(CoopWorld s, IEnumerable<int> selected, Vector3 actual)
        {
            foreach (int i in selected)
                s.positions[i] += actual;
            s.revision++;
            s.placementRevision++;
        }

        public static void ApplyOrder(CoopWorld s, int[] order)
        {
            s.order = order;
            s.revision++;
            s.placementRevision++;
        }
    }

    // Placement Undo/Redo. Snapshots are whole CoopWorld copies; restoring goes
    // through CoopInventoryRules.TryRestore (supplied by the caller), which only
    // rolls back placement fields.
    public sealed class CoopEditHistory
    {
        public readonly Stack<CoopWorld> undo = new Stack<CoopWorld>(), redo = new Stack<CoopWorld>();

        public void Save(CoopWorld current)
        {
            undo.Push(current.Copy());
            redo.Clear();
        }

        public void Clear()
        {
            undo.Clear();
            redo.Clear();
        }

        public bool TryUndo(CoopWorld current, Func<CoopWorld, bool> restore) => Step(undo, redo, current, restore);

        public bool TryRedo(CoopWorld current, Func<CoopWorld, bool> restore) => Step(redo, undo, current, restore);

        static bool Step(Stack<CoopWorld> from, Stack<CoopWorld> to, CoopWorld current, Func<CoopWorld, bool> restore)
        {
            if (from.Count == 0)
                return false;
            var snapshot = current.Copy();
            if (!restore(from.Peek()))
                return false;
            from.Pop();
            to.Push(snapshot);
            return true;
        }
    }
}
