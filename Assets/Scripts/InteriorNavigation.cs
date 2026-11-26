using System;
using System.Collections.Generic;
using UnityEngine;
namespace PriorityVolumes
{
    // Conservative sphere configuration-space navigation. Connectivity uses remaining
    // solid fragments and swept edges, never an AABB-overlap shortcut.
    public static class InteriorNavigation
    {
        public const float Radius = .18f, Spacing = .45f;

        public static bool Inside(Vector3 point, List<Block> blocks)
        {
            foreach (var b in blocks)
                if (b.Bounds.Contains(point))
                    return true;
            return false;
        }

        public static bool Clear(Vector3 point, List<Block> blocks, List<Piece> pieces)
        {
            if (!Inside(point, blocks))
                return false;
            float r2 = Radius * Radius;
            foreach (var p in pieces)
            {
                Vector3 closest = Vector3.Max(p.box.min, Vector3.Min(point, p.box.max));
                if ((closest - point).sqrMagnitude < r2)
                    return false;
            }
            return true;
        }

        public static bool Segment(Vector3 a, Vector3 b, List<Block> blocks, List<Piece> pieces)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / .08f));
            for (int i = 0; i <= n; i++)
                if (!Clear(Vector3.Lerp(a, b, (float)i / n), blocks, pieces))
                    return false;
            return true;
        }

        public static Vector3 Fly(Vector3 from, Vector3 delta, List<Block> blocks, List<Piece> pieces)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / .07f));
            Vector3 step = delta / n;
            for (int i = 0; i < n; i++)
            {
                Vector3 next = from + step;
                if (!Segment(from, next, blocks, pieces))
                    break;
                from = next;
            }
            return from;
        }

        public static bool Connected(Vector3 start, Vector3 goal, List<Block> blocks, List<Piece> pieces)
        {
            if (!Clear(start, blocks, pieces) || !Clear(goal, blocks, pieces))
                return false;
            if (Segment(start, goal, blocks, pieces))
                return true;
            var origin = start;
            var queue = new Queue<Vector3Int>();
            var seen = new HashSet<Vector3Int>();
            var zero = Vector3Int.zero;
            queue.Enqueue(zero);
            seen.Add(zero);
            var directions = new[] { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
            int visited = 0;
            while (queue.Count > 0 && visited++ < 24000)
            {
                var cell = queue.Dequeue();
                Vector3 p = origin + (Vector3)cell * Spacing;
                if (Vector3.Distance(p, goal) < Spacing * 1.8f && Segment(p, goal, blocks, pieces))
                    return true;
                foreach (var d in directions)
                {
                    var next = cell + d;
                    if (!seen.Add(next))
                        continue;
                    Vector3 q = origin + (Vector3)next * Spacing;
                    if (Segment(p, q, blocks, pieces))
                        queue.Enqueue(next);
                }
            }
            return false;
        }
    }
}
