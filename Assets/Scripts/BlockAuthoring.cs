using System;
using System.Linq;
using UnityEngine;

namespace PriorityVolumes
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class BlockAuthoring : MonoBehaviour
    {
        [Tooltip("Higher values win overlaps. Ties use Scene hierarchy order.")]
        public int priority;
        public Color color = Color.cyan;

        public BlockDefinition Capture()
        {
            var blockMatrix = CoopOrthogonalTransform.Capture(transform);
            if (GetComponent<OverlapPolicy>())
                throw new InvalidOperationException(name + ": put OverlapPolicy on a child, not block root");
            foreach (var policy in GetComponentsInChildren<OverlapPolicy>(true))
                if (!policy.GetComponentInParent<BlockAttachment>(true) && !policy.GetComponentInChildren<BlockAttachment>(true) && !policy.GetComponentInChildren<BlockSolid>(true) && !policy.GetComponentInChildren<BlockGimmick>(true))
                    throw new InvalidOperationException(policy.name + ": OverlapPolicy needs BlockSolid, BlockGimmick, or a registered BlockAttachment subtree");
            var volume = GetComponent<BoxCollider>();
            var origin = transform.position;
            var bounds = CaptureBox(volume).Move(-origin);
            var solids = GetComponentsInChildren<BlockSolid>(true).Where(s => s.enabled && Included(s.transform) && s.GetComponentInParent<BlockAuthoring>(true) == this).ToArray();
            if (solids.Length == 0)
                throw new InvalidOperationException(name + ": add BlockSolid children before playing.");
            var definition = new BlockDefinition
            {
                name = name,
                priority = priority,
                color = color,
                bounds = bounds,
                solids = solids.Select(s =>
                {
                    var box = CaptureBox(s.GetComponent<BoxCollider>()).Move(-origin);
                    if ((Vector3.Max(box.min, bounds.min) - box.min).sqrMagnitude > .000001f || (Vector3.Min(box.max, bounds.max) - box.max).sqrMagnitude > .000001f)
                        throw new InvalidOperationException(s.name + ": solid extends outside its block volume.");
                    var renderer = s.GetComponent<Renderer>();
                    var surface = s.GetComponent<SurfaceMotion>();
                    var hazard = s.GetComponent<SpikeHazard>();
                    return new SolidDefinition { id = LocalId(s.transform), ignoreOverlap = OverlapPolicy.Ignored(s.transform, transform), surface = surface && surface.profile ? JsonUtility.FromJson<SurfaceData>(JsonUtility.ToJson(surface.profile.motion)) : new SurfaceData(), hazard = hazard && hazard.enabled && hazard.lethal, box = box, face = CoopOrthogonalTransform.Face(blockMatrix, s.role), color = renderer && renderer.sharedMaterial ? renderer.sharedMaterial.color : color };
                }).ToArray(),
                attachments = GetComponentsInChildren<BlockAttachment>(true).Where(a => a.enabled && Included(a.transform)).Select(CaptureAttachment).ToArray(),
                gimmicks = GetComponentsInChildren<BlockGimmick>(true).Where(g => g.enabled && Included(g.transform) && g.GetComponentInParent<BlockAuthoring>(true) == this).Select(g =>
                {
                    var matrix = CoopOrthogonalTransform.Capture(g.transform);
                    var p = matrix.MultiplyPoint3x4(Vector3.zero) - origin;
                    if (!bounds.Contains(p))
                        throw new InvalidOperationException(g.name + ": gimmick must be inside its block volume.");
                    return new GimmickDefinition { ignoreOverlap = OverlapPolicy.Ignored(g.transform, transform), name = g.name, kind = g.kind, position = p, scale = CoopOrthogonalTransform.Size(matrix, Vector3.one), radius = g.interactionRadius };
                }).ToArray()
            };
            return definition;
        }

        string LocalId(Transform t)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (; t && t != transform; t = t.parent)
                parts.Add(t.GetSiblingIndex() + ":" + t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        AttachedDefinition CaptureAttachment(BlockAttachment a)
        {
            CoopOrthogonalTransform.CheckAttachment(a.transform);
            if (a.GetComponentInParent<BlockAuthoring>(true) != this)
                throw new InvalidOperationException("Attachment must belong to its original block");
            if (a.transform.parent && a.transform.parent.GetComponentInParent<BlockAttachment>(true))
                throw new InvalidOperationException("Nested attached Prefabs are not supported");
            var registry = AttachedPrefabRegistry.Default;
            if (!registry)
                throw new InvalidOperationException("Missing Prototype2AttachmentRegistry");
            registry.Resolve(a.prefabId);
            return new AttachedDefinition { id = string.IsNullOrWhiteSpace(a.objectId) ? LocalId(a.transform) : a.objectId, prefabId = a.prefabId, objective = a.objective, position = a.transform.position - transform.position, rotation = a.transform.rotation, scale = a.transform.lossyScale, radius = a.interactionRadius, protectOwner = a.protectOwner, ignoreOverlap = OverlapPolicy.Ignored(a.transform, transform) };
        }

        // Ignore the root/ancestor active state (Prefab assets and disabled templates),
        // while preserving intentionally disabled children inside the block.
        bool Included(Transform child)
        {
            for (var t = child; t && t != transform; t = t.parent)
                if (!t.gameObject.activeSelf)
                    return false;
            return true;
        }

        public static Box CaptureBox(BoxCollider c)
        {
            var matrix = CoopOrthogonalTransform.Capture(c.transform);
            var center = matrix.MultiplyPoint3x4(c.center);
            var size = CoopOrthogonalTransform.Size(matrix, c.size);
            if (!CoopOrthogonalTransform.Finite(center))
                throw new InvalidOperationException(c.name + ": box center must be finite.");
            return new Box(center - size * .5f, center + size * .5f);
        }

        void OnDrawGizmos()
        {
            var c = GetComponent<BoxCollider>();
            Gizmos.color = color;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(c.center, c.size);
        }
    }

    [Serializable]
    public class BlockDefinition
    {
        public string name;
        public int priority;
        public Color color;
        public Box bounds;
        public AttachedDefinition[] attachments = Array.Empty<AttachedDefinition>();
        public SolidDefinition[] solids;
        public GimmickDefinition[] gimmicks;

        public Block CreateBlock(int id, Vector3 position) => new Block(id, position, this);
    }

    [Serializable]
    public class SolidDefinition
    {
        public string id;
        public bool ignoreOverlap, hazard;
        public SurfaceData surface = new SurfaceData();
        public Box box;
        public int face;
        public Color color;
    }

    [Serializable]
    public class GimmickDefinition
    {
        public bool ignoreOverlap;
        public string name;
        public GimmickKind kind;
        public Vector3 position, scale;
        public float radius;
    }
}
