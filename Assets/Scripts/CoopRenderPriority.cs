using System.Collections.Generic;
using UnityEngine;

namespace PriorityVolumes
{
    public struct BlockEdge
    {
        public int owner;
        public Vector3 start, end;

        public BlockEdge(int id, Vector3 a, Vector3 b)
        {
            owner = id;
            start = a;
            end = b;
        }
    }

    // Rendering consumes the same high-to-low order as Geometry.Build.
    public static class CoopRenderPriority
    {
        public static void Apply(Material[] materials, int[] order)
        {
            // Stay in the opaque queue. Depth testing/writing remain enabled; only
            // equal-depth surfaces use priority as a deterministic tie-breaker.
            for (int rank = 0; rank < order.Length; rank++)
                materials[order[rank]].renderQueue = 2000 + order.Length - 1 - rank;
        }

        public static List<BlockEdge> Edges(List<Block> blocks, int[] order)
        {
            var output = new List<BlockEdge>();
            var lookup = new Dictionary<int, Block>();
            foreach (var b in blocks)
                lookup.Add(b.id, b);
            for (int rank = 0; rank < order.Length; rank++)
            {
                var block = lookup[order[rank]];
                var box = block.Bounds;
                for (int axis = 0; axis < 3; axis++)
                    for (int j = 0; j < 2; j++)
                        for (int k = 0; k < 2; k++)
                        {
                            Vector3 a = box.min;
                            a[(axis + 1) % 3] = j == 0 ? box.min[(axis + 1) % 3] : box.max[(axis + 1) % 3];
                            a[(axis + 2) % 3] = k == 0 ? box.min[(axis + 2) % 3] : box.max[(axis + 2) % 3];
                            Vector3 b = a;
                            b[axis] = box.max[axis];
                            var segments = new List<BlockEdge> { new BlockEdge(block.id, a, b) };
                            for (int higher = 0; higher < rank && segments.Count > 0; higher++)
                                segments = Subtract(segments, lookup[order[higher]].Bounds, axis);
                            output.AddRange(segments);
                        }
            }
            return output;
        }

        static List<BlockEdge> Subtract(List<BlockEdge> segments, Box bounds, int axis)
        {
            var output = new List<BlockEdge>();
            foreach (var edge in segments)
            {
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                // Closed bounds are intentional for visible boundary lines: coincident
                // max faces must not retain the lower-priority outline.
                if (edge.start[u] < bounds.min[u] || edge.start[u] > bounds.max[u] || edge.start[v] < bounds.min[v] || edge.start[v] > bounds.max[v])
                {
                    output.Add(edge);
                    continue;
                }
                float lo = Mathf.Max(edge.start[axis], bounds.min[axis]), hi = Mathf.Min(edge.end[axis], bounds.max[axis]);
                if (hi <= lo)
                {
                    output.Add(edge);
                    continue;
                }
                if (lo - edge.start[axis] > .00001f)
                {
                    var end = edge.start;
                    end[axis] = lo;
                    output.Add(new BlockEdge(edge.owner, edge.start, end));
                }
                if (edge.end[axis] - hi > .00001f)
                {
                    var start = edge.end;
                    start[axis] = hi;
                    output.Add(new BlockEdge(edge.owner, start, edge.end));
                }
            }
            return output;
        }
    }
}
