using System;
using System.Linq;
using System.Text;
using UnityEngine;

namespace PriorityVolumes
{
    // Pure state transactions: validation succeeds before live state or stock changes.
    public static class CoopInventoryRules
    {
        public const int MaxBlocks = 128;
        public const int SnapshotBudget = CoopLink.MaxMessageBytes - 65536;

        // Authored Priority seeds the session only. Runtime edits use CoopWorld.order.
        public static int[] InitialOrder(BlockDefinition[] definitions) => Enumerable.Range(0, definitions.Length)
            .OrderByDescending(i => definitions[i].priority).ThenBy(i => i).ToArray();

        public static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        public static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);

        static bool ValidBox(Box b) => Finite(b.min) && Finite(b.max) && b.Size.x > 0 && b.Size.y > 0 && b.Size.z > 0;

        static bool ValidBlock(BlockDefinition d) => d != null && ValidBox(d.bounds) && d.solids != null && d.gimmicks != null &&
            d.solids.All(s => s != null && ValidBox(s.box) && s.face >= -1 && s.face <= 5 && s.surface != null && s.surface.Valid) && d.attachments != null && d.attachments.All(a => a != null && !string.IsNullOrWhiteSpace(a.id) && !string.IsNullOrWhiteSpace(a.prefabId) && Finite(a.position) && Finite(a.scale) && a.radius > 0) && d.attachments.Select(a => a.id).Distinct().Count() == d.attachments.Length &&
            d.gimmicks.All(g => g != null && Finite(g.position) && Finite(g.scale) && Finite(g.radius) && g.radius > 0 && (g.kind == GimmickKind.Signal || g.kind == GimmickKind.Exit));

        public static bool Valid(CoopWorld w)
        {
            if (w == null || w.definitions == null)
                return false;
            int n = w.definitions.Length;
            return !string.IsNullOrWhiteSpace(w.stageId) && w.stageCount > 0 && w.stageIndex >= 0 && w.stageIndex < w.stageCount &&
                (w.stagePhase == "Playing" || w.stagePhase == "Completed" || w.stagePhase == "SessionComplete") && Finite(w.horizontalVelocity) && Finite(w.verticalVelocity) && Finite(w.pingLifetime) && w.pingLifetime > 0 &&
                w.grid != null && w.grid.Valid && w.collected != null && w.collected.Distinct().Count() == w.collected.Length && w.blockIds != null && (w.blockIds.Length == 0 || w.blockIds.Length == n && w.blockIds.All(id => !string.IsNullOrWhiteSpace(id)) && w.blockIds.Distinct().Count() == n) && n > 0 && n <= MaxBlocks && w.positions != null && w.positions.Length == n && w.positions.All(Finite) &&
                w.order != null && w.order.Length == n && w.order.Distinct().Count() == n && w.order.All(i => i >= 0 && i < n) &&
                w.locked != null && w.locked.All(i => i >= 0 && i < n) && w.locked.Distinct().Count() == w.locked.Length &&
                w.lastSupport >= -1 && w.lastSupport < n && Finite(w.body) && Finite(w.observer) && Finite(w.yaw) && Finite(w.pitch) &&
                w.definitions.All(ValidBlock) && w.catalog != null && w.catalog.Length <= 128 && w.catalog.All(c => c != null && !string.IsNullOrWhiteSpace(c.id) && ValidBlock(c.block)) && w.catalog.Select(c => c.id).Distinct().Count() == w.catalog.Length &&
                w.inventory != null && w.inventory.Length == w.catalog.Length && w.inventory.All(c => c >= 0) &&
                w.typeIndices != null && w.typeIndices.Length == n && w.typeIndices.All(i => i >= -1 && i < w.catalog.Length);
        }

        public static bool FitsWire(CoopWorld w) => Encoding.UTF8.GetByteCount(JsonUtility.ToJson(new CoopWire { type = "world", world = w })) <= SnapshotBudget;

        public static bool TryPlace(CoopWorld current, string definitionId, Vector3 position, bool canEdit, out CoopWorld next, out string reason)
        {
            int type = current?.catalog == null ? -1 : Array.FindIndex(current.catalog, c => c.id == definitionId);
            return TryPlace(current, type, position, canEdit, out next, out reason);
        }

        public static bool TryPlace(CoopWorld current, int type, Vector3 position, bool canEdit, out CoopWorld next, out string reason)
        {
            next = null;
            reason = "";
            if (!canEdit || current == null || current.stagePhase != "Playing")
            {
                reason = "연결된 Host의 Control ON에서만 배치할 수 있습니다";
                return false;
            }
            if (!Valid(current) || type < 0 || type >= current.catalog.Length || !Finite(position))
            {
                reason = "유효하지 않은 배치 데이터입니다";
                return false;
            }
            if (current.inventory[type] <= 0)
            {
                reason = "보유 수량이 없습니다";
                return false;
            }
            if (current.catalog[type].block.attachments.Any(a => a.objective == AttachedObjective.Key) && current.definitions.Any(d => d.attachments.Any(a => a.objective == AttachedObjective.Key)))
            {
                reason = "Stage에는 Key owner를 한 개만 배치할 수 있습니다";
                return false;
            }
            if (current.definitions.Length >= MaxBlocks)
            {
                reason = "최대 128개 블럭까지 배치할 수 있습니다";
                return false;
            }
            position = current.grid.Snap(position);
            if (!current.grid.Contains(position))
            {
                reason = "Stage 배치 범위를 벗어났습니다";
                return false;
            }
            var candidate = current.Copy();
            int id = candidate.definitions.Length;
            candidate.definitions = candidate.definitions.Concat(new[] { candidate.catalog[type].block }).ToArray();
            candidate.positions = candidate.positions.Concat(new[] { position }).ToArray();
            candidate.typeIndices = candidate.typeIndices.Concat(new[] { type }).ToArray();
            // Seed only the new instance. Existing runtime order is authoritative.
            // Even after manual reordering, a new tied instance stays after all ties.
            var order = candidate.order.ToList();
            int priority = candidate.definitions[id].priority;
            int afterTies = order.FindLastIndex(existing => candidate.definitions[existing].priority == priority) + 1;
            int insertion = order.FindIndex(afterTies, existing => candidate.definitions[existing].priority < priority);
            order.Insert(insertion < 0 ? order.Count : insertion, id);
            candidate.order = order.ToArray();
            candidate.blockIds = (candidate.blockIds.Length == id ? candidate.blockIds : Enumerable.Range(0, id).Select(i => "legacy/" + i).ToArray()).Concat(new[] { Guid.NewGuid().ToString("N") }).ToArray();
            candidate.inventory[type]--;
            candidate.revision++;
            candidate.placementRevision++;
            if (!Valid(candidate) || !FitsWire(candidate))
            {
                reason = "배치 데이터가 TCP 전송 한도를 초과합니다";
                return false;
            }
            next = candidate;
            return true;
        }

        public static bool TryRestore(CoopWorld current, CoopWorld saved, out CoopWorld next)
        {
            next = current.Copy();
            if (current.stageRunId != saved.stageRunId)
            {
                next = null;
                return false;
            }
            for (int i = 0; i < current.definitions.Length; i++)
                if (current.definitions[i].attachments.Any(a => a.protectOwner || a.objective != AttachedObjective.None) &&
                (i >= saved.definitions.Length || current.blockIds.Length > i && (saved.blockIds.Length <= i || current.blockIds[i] != saved.blockIds[i])))
                {
                    next = null;
                    return false;
                }
            var edit = saved.Copy();
            next.blockIds = edit.blockIds;
            next.placementRevision++;
            next.definitions = edit.definitions;
            next.positions = edit.positions;
            next.order = edit.order;
            next.inventory = edit.inventory;
            next.typeIndices = edit.typeIndices;
            next.revision++;
            // History is session-scoped. Never roll back body, control, locks or objectives.
            if (next.lastSupport >= next.definitions.Length)
                next.lastSupport = -1;
            if (!Valid(next) || !FitsWire(next))
            {
                next = null;
                return false;
            }
            return true;
        }
    }
}
