using System;
using System.Collections.Generic;
using UnityEngine;

namespace PriorityVolumes
{
    [Serializable]
    public struct Box
    {
        public Vector3 min, max;

        public Box(Vector3 a, Vector3 b)
        {
            min = a;
            max = b;
        }

        public Vector3 Center => (min + max) * .5f;

        public Vector3 Size => max - min;

        public float Volume => Size.x * Size.y * Size.z;

        public bool Contains(Vector3 p) => p.x >= min.x && p.y >= min.y && p.z >= min.z && p.x < max.x && p.y < max.y && p.z < max.z;

        public Box Move(Vector3 p) => new Box(min + p, max + p);

        public static List<Box> Subtract(Box a, Box b)
        {
            Vector3 lo = Vector3.Max(a.min, b.min), hi = Vector3.Min(a.max, b.max);
            if (hi.x <= lo.x || hi.y <= lo.y || hi.z <= lo.z)
                return new List<Box> { a };
            var r = new List<Box>();
            Add(r, a.min, new Vector3(lo.x, a.max.y, a.max.z));
            Add(r, new Vector3(hi.x, a.min.y, a.min.z), a.max);
            Add(r, new Vector3(lo.x, a.min.y, a.min.z), new Vector3(hi.x, lo.y, a.max.z));
            Add(r, new Vector3(lo.x, hi.y, a.min.z), new Vector3(hi.x, a.max.y, a.max.z));
            Add(r, new Vector3(lo.x, lo.y, a.min.z), new Vector3(hi.x, hi.y, lo.z));
            Add(r, new Vector3(lo.x, lo.y, hi.z), new Vector3(hi.x, hi.y, a.max.z));
            return r;
        }

        static void Add(List<Box> r, Vector3 a, Vector3 b)
        {
            if (b.x - a.x > .00001f && b.y - a.y > .00001f && b.z - a.z > .00001f)
                r.Add(new Box(a, b));
        }

        public static List<Box> Cut(List<Box> list, Box cutter)
        {
            var r = new List<Box>();
            foreach (var b in list)
                r.AddRange(Subtract(b, cutter));
            return r;
        }
    }

    [Serializable]
    public class Block
    {
        public int id;
        public Vector3 pos;
        public List<Box> structures = new List<Box>();
        public BlockDefinition definition;

        public Box Bounds => definition != null ? definition.bounds.Move(pos) : new Box(pos, pos + new Vector3(9, 6, 9));

        public Block(int i, Vector3 p, BlockDefinition source)
        {
            id = i;
            pos = p;
            definition = source;
        }

        public Block(int i, Vector3 p)
        {
            id = i;
            pos = p;
            // Each stair rises 0.22 m; the CharacterController can walk every tread.
            if (i == 0)
            {
                for (int k = 0; k < 10; k++)
                    structures.Add(new Box(new Vector3(1 + k * .48f, .18f, 3.1f), new Vector3(1 + (k + 1) * .48f, .4f + k * .22f, 5.1f)));
                structures.Add(new Box(new Vector3(5.8f, 2.38f, 3.1f), new Vector3(8, 2.62f, 5.1f)));
                structures.Add(new Box(new Vector3(6.6f, .18f, 6.4f), new Vector3(7.3f, 4.8f, 7.1f)));
            }
            if (i == 1)
            {
                structures.Add(new Box(new Vector3(3.5f, .18f, 2), new Vector3(4, 4.3f, 6.3f)));
                structures.Add(new Box(new Vector3(5.5f, .18f, 3), new Vector3(6.3f, 4.7f, 3.8f)));
                for (int k = 0; k < 8; k++)
                    structures.Add(new Box(new Vector3(1.1f, .18f, 1 + k * .5f), new Vector3(3, .4f + k * .22f, 1 + (k + 1) * .5f)));
                structures.Add(new Box(new Vector3(1.1f, 1.94f, 5), new Vector3(7.8f, 2.18f, 6.4f)));
            }
            if (i == 2)
            {
                structures.Add(new Box(new Vector3(2, .18f, 2), new Vector3(2.8f, 4.6f, 2.8f)));
                structures.Add(new Box(new Vector3(6, .18f, 2), new Vector3(6.8f, 4.6f, 2.8f)));
                structures.Add(new Box(new Vector3(2, 3.2f, 2), new Vector3(6.8f, 3.55f, 3.6f)));
                structures.Add(new Box(new Vector3(5.8f, .18f, 5), new Vector3(6.2f, 3.3f, 8)));
                for (int k = 0; k < 12; k++)
                    structures.Add(new Box(new Vector3(1 + k * .45f, .18f, 5.7f), new Vector3(1 + (k + 1) * .45f, .4f + k * .22f, 7.1f)));
            }
        }
    }

    public struct Piece
    {
        public string solidId;
        public bool hazard;
        public SurfaceData surface;
        public Box box;
        public int owner;
        public bool shell;
        public int face;
        public Color color;
        public bool authored;

        public Piece(Box b, int o, bool s, int f)
        {
            box = b;
            owner = o;
            shell = s;
            face = f;
            color = Color.white;
            authored = false;
            solidId = null;
            hazard = false;
            surface = null;
        }
    }

    public static class Geometry
    {
        public static List<Piece> Build(List<Block> blocks, List<int> order)
        {
            var result = new List<Piece>();
            var interiors = new Dictionary<int, Box>();
            foreach (var block in blocks)
                interiors[block.id] = InteriorBounds(block);
            for (int rank = 0; rank < order.Count; rank++)
            {
                Block b = blocks.Find(x => x.id == order[rank]);
                var openings = BoundaryOpenings(b, blocks, interiors);
                if (b.definition != null)
                {
                    foreach (var solid in b.definition.solids)
                    {
                        var parts = new List<Box> { solid.box.Move(b.pos) };
                        int face = solid.face;
                        if (!solid.ignoreOverlap && face >= 0 && face != 2)
                            foreach (var opening in openings)
                                parts = Box.Cut(parts, opening);
                        int start = result.Count;
                        Emit(result, parts, b, blocks, order, solid.ignoreOverlap ? 0 : rank, face >= 0, face);
                        for (int n = start; n < result.Count; n++)
                        {
                            var piece = result[n];
                            piece.authored = true;
                            piece.color = solid.color;
                            piece.solidId = solid.id;
                            piece.hazard = solid.hazard;
                            piece.surface = solid.surface;
                            result[n] = piece;
                        }
                    }
                    continue;
                }
                foreach (var s in b.structures)
                    Emit(result, new List<Box> { s.Move(b.pos) }, b, blocks, order, rank, false, -1);
                for (int face = 0; face < 6; face++)
                {
                    Box slab = b.Bounds;
                    int axis = face / 2;
                    bool high = face % 2 == 1;
                    if (high)
                        slab.min[axis] = slab.max[axis] - .18f;
                    else
                        slab.max[axis] = slab.min[axis] + .18f;
                    var parts = new List<Box> { slab };
                    if (face != 2)
                        foreach (var opening in openings)
                            parts = Box.Cut(parts, opening);
                    Emit(result, parts, b, blocks, order, rank, true, face);
                }
            }
            return result;
        }

        // An opening is a boundary-surface operation, not a volume intersection.
        // Project its footprint through the authored slab's entire thickness, even
        // when rooms overlap by less than that thickness (or touch exactly).
        static List<Box> BoundaryOpenings(Block block, List<Block> blocks, Dictionary<int, Box> interiors)
        {
            var openings = new List<Box>();
            if (block.definition != null)
            {
                foreach (var solid in block.definition.solids)
                    if (!solid.ignoreOverlap && solid.face >= 0 && solid.face != 2)
                        AddOpenings(openings, solid.box.Move(block.pos), block, blocks, solid.face, interiors);
            }
            else
                for (int face = 0; face < 6; face++)
                {
                    if (face == 2)
                        continue;
                    var slab = block.Bounds;
                    int axis = face / 2;
                    if (face % 2 == 1)
                        slab.min[axis] = slab.max[axis] - .18f;
                    else
                        slab.max[axis] = slab.min[axis] + .18f;
                    AddOpenings(openings, slab, block, blocks, face, interiors);
                }
            return openings;
        }

        // Shell slabs overlap at corners. Apply each opening to every non-floor
        // shell slab so an adjacent wall/ceiling cannot refill the removed volume.
        // Floor and Interior solids retain their independent priority ownership.
        static Box InteriorBounds(Block block)
        {
            var outer = block.Bounds;
            var inner = outer;
            if (block.definition == null)
                return new Box(outer.min + Vector3.one * .18f, outer.max - Vector3.one * .18f);
            foreach (var solid in block.definition.solids)
            {
                if (solid.face < 0 || solid.ignoreOverlap)
                    continue;
                int axis = solid.face / 2;
                var box = solid.box.Move(block.pos);
                if (solid.face % 2 == 0 && Mathf.Abs(box.min[axis] - outer.min[axis]) < .0001f)
                    inner.min[axis] = Mathf.Max(inner.min[axis], box.max[axis]);
                if (solid.face % 2 == 1 && Mathf.Abs(box.max[axis] - outer.max[axis]) < .0001f)
                    inner.max[axis] = Mathf.Min(inner.max[axis], box.min[axis]);
            }
            return inner;
        }

        static void AddOpenings(List<Box> openings, Box slab, Block block, List<Block> blocks, int face, Dictionary<int, Box> interiors)
        {
            int axis = face / 2;
            bool high = face % 2 == 1;
            float plane = high ? block.Bounds.max[axis] : block.Bounds.min[axis];
            foreach (var other in blocks)
            {
                if (other.id == block.id)
                    continue;
                var cutter = other.Bounds;
                bool crosses = high ? cutter.min[axis] <= plane && cutter.max[axis] > plane + .00001f :
                    cutter.max[axis] >= plane && cutter.min[axis] < plane - .00001f;
                if (!crosses)
                    continue; // Keep coplanar exterior faces and separated rooms.
                cutter.min = Vector3.Max(cutter.min, slab.min);
                cutter.max = Vector3.Min(cutter.max, slab.max);
                // Open only the shared interior footprint. Using the other outer bounds
                // cuts the corner strips out of both exterior walls, leaving a thickness-wide hole.
                var ownInterior = interiors[block.id];
                var otherInterior = interiors[other.id];
                for (int transverse = 0; transverse < 3; transverse++)
                    if (transverse != axis)
                    {
                        cutter.min[transverse] = Mathf.Max(cutter.min[transverse], Mathf.Max(ownInterior.min[transverse], otherInterior.min[transverse]));
                        cutter.max[transverse] = Mathf.Min(cutter.max[transverse], Mathf.Min(ownInterior.max[transverse], otherInterior.max[transverse]));
                    }
                cutter.min[axis] = slab.min[axis];
                cutter.max[axis] = slab.max[axis];
                if (cutter.Size.x > 0 && cutter.Size.y > 0 && cutter.Size.z > 0)
                    openings.Add(cutter);
            }
        }

        static void Emit(List<Piece> output, List<Box> parts, Block b, List<Block> blocks, List<int> order, int rank, bool shell, int face)
        {
            for (int j = 0; j < rank; j++)
                parts = Box.Cut(parts, blocks.Find(x => x.id == order[j]).Bounds);
            foreach (var p in parts)
                output.Add(new Piece(p, b.id, shell, face));
        }

        public static int Owner(Vector3 p, List<Block> blocks, List<int> order)
        {
            foreach (var id in order)
                if (blocks.Find(b => b.id == id).Bounds.Contains(p))
                    return id;
            return -1;
        }

        public static List<int> Group(List<int> order, HashSet<int> selected, bool front)
        {
            var chosen = order.FindAll(selected.Contains);
            var rest = order.FindAll(i => !selected.Contains(i));
            if (front)
            {
                chosen.AddRange(rest);
                return chosen;
            }
            rest.AddRange(chosen);
            return rest;
        }
    }
}
