using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
namespace PriorityVolumes
{
    // Refactor safety net. Turns the deterministic results of a captured Stage
    // (clipping, outlines, the runtime objects Rebuild creates, and pure edit
    // transactions) into stable text so two code versions can be compared.
    // Random IDs (stageRunId, new block GUIDs) are intentionally excluded.
    [Serializable]
    public sealed class CoopStageSignature
    {
        public string stageId;
        public int blocks, pieces, edges;
        public string pieceHash, edgeHash, hostViewHash, explorerViewHash, scenarioHash;
    }

    public static class CoopRegressionSignature
    {
        static string F(float v) => v.ToString("F4", CultureInfo.InvariantCulture);

        static string F(Vector3 v) => F(v.x) + "," + F(v.y) + "," + F(v.z);

        static string F(Color c) => F(c.r) + "," + F(c.g) + "," + F(c.b) + "," + F(c.a);

        static string F(SurfaceData s) => s == null ? "-" : F(s.steering) + "," + F(s.braking) + "," + F(s.acceleration) + "," + F(s.maxSpeed);

        public static string Hash(string text)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }

        public static List<Block> Blocks(CoopWorld w) => w.positions.Select((p, i) => w.definitions[i].CreateBlock(i, p)).ToList();

        public static string Pieces(List<Piece> pieces) => string.Join("\n", pieces.Select(p =>
            $"{p.owner}|{(p.shell ? 1 : 0)}|{p.face}|{F(p.box.min)}|{F(p.box.max)}|{(p.authored ? 1 : 0)}|{F(p.color)}|{p.solidId}|{(p.hazard ? 1 : 0)}|{F(p.surface)}"));

        public static string Edges(List<Block> blocks, int[] order) => string.Join("\n", CoopRenderPriority.Edges(blocks, order).Select(e => $"{e.owner}|{F(e.start)}|{F(e.end)}"));

        // What one generated piece object must look like. Rebuild (and any later
        // renderer) has to produce exactly this per piece, in piece order.
        public static string ViewLine(int owner, bool shell, string solidId, bool hazard, SurfaceData surface, Vector3 position, Vector3 scale, int layer, bool rendererEnabled, bool hasColorOverride, Color colorOverride, bool boxCollider) =>
            $"{owner}|{(shell ? 1 : 0)}|{solidId}|{(hazard ? 1 : 0)}|{F(surface)}|{F(position)}|{F(scale)}|{layer}|{(rendererEnabled ? 1 : 0)}|{(hasColorOverride ? F(colorOverride) : "-")}|{(boxCollider ? 1 : 0)}";

        // Expected view, derived from the pieces with the rules Rebuild used
        // before the render path was extracted (layer 8, renderer hidden on the
        // placer for interior pieces, authored colour as _BaseColor override).
        public static string ExpectedView(List<Piece> pieces, bool host) => string.Join("\n", pieces.Select(p =>
            ViewLine(p.owner, p.shell, p.solidId, p.hazard, p.surface, p.box.Center, p.box.Size, 8, !host || p.shell, p.authored, p.color, true)));

        // Deterministic pure-rule scenario: place one of every catalog entry,
        // move order, then undo. Records accepted/rejected results.
        public static string Scenario(CoopWorld initial)
        {
            var log = new StringBuilder();
            log.Append("initialOrder=").Append(string.Join(",", CoopInventoryRules.InitialOrder(initial.definitions))).Append('\n');
            log.Append("valid=").Append(CoopInventoryRules.Valid(initial)).Append(" fits=").Append(CoopInventoryRules.FitsWire(initial)).Append('\n');
            var w = initial.Copy();
            w.control = true;
            var anchor = w.positions.Length > 0 ? w.positions[0] : Vector3.zero;
            for (int type = 0; type < w.catalog.Length; type++)
            {
                var target = anchor + new Vector3(w.grid.step * (type + 1) * 3, 0, w.grid.step * 2);
                bool ok = CoopInventoryRules.TryPlace(w, type, target, true, out var next, out var reason);
                log.Append("place ").Append(type).Append(' ').Append(ok).Append(' ').Append(reason);
                if (ok)
                {
                    log.Append(" order=").Append(string.Join(",", next.order)).Append(" pos=").Append(F(next.positions.Last())).Append(" stock=").Append(string.Join(",", next.inventory)).Append(" rev=").Append(next.revision).Append('/').Append(next.placementRevision);
                    w = next;
                }
                log.Append('\n');
            }
            bool locked = CoopInventoryRules.TryPlace(w, 0, anchor, false, out _, out var lockedReason);
            log.Append("placeWithoutEdit ").Append(locked).Append(' ').Append(lockedReason).Append('\n');
            bool restored = CoopInventoryRules.TryRestore(w, initial, out var undone);
            log.Append("restore ").Append(restored);
            if (restored)
                log.Append(" n=").Append(undone.definitions.Length).Append(" order=").Append(string.Join(",", undone.order)).Append(" stock=").Append(string.Join(",", undone.inventory)).Append(" control=").Append(undone.control);
            log.Append('\n');
            var blocks = Blocks(w);
            log.Append("pieces=").Append(Hash(Pieces(Geometry.Build(blocks, w.order.ToList())))).Append('\n');
            foreach (var p in w.positions)
                log.Append("snap ").Append(F(w.grid.Snap(p + new Vector3(.37f, .61f, -.49f)))).Append(' ').Append(w.grid.Contains(p)).Append('\n');
            return log.ToString();
        }

        public static CoopStageSignature Compute(CoopWorld world)
        {
            var blocks = Blocks(world);
            var pieces = Geometry.Build(blocks, world.order.ToList());
            return new CoopStageSignature
            {
                stageId = world.stageId,
                blocks = blocks.Count,
                pieces = pieces.Count,
                edges = CoopRenderPriority.Edges(blocks, world.order).Count,
                pieceHash = Hash(Pieces(pieces)),
                edgeHash = Hash(Edges(blocks, world.order)),
                hostViewHash = Hash(ExpectedView(pieces, true)),
                explorerViewHash = Hash(ExpectedView(pieces, false)),
                scenarioHash = Hash(Scenario(world)),
            };
        }
    }
}
