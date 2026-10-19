using System;
using System.Linq;
using UnityEngine;

namespace PriorityVolumes {
[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
public sealed class BlockAuthoring : MonoBehaviour {
    [Tooltip("Higher values win overlaps. Ties use Scene hierarchy order.")]
    public int priority;
    public Color color = Color.cyan;

    public BlockDefinition Capture() {
        CheckTransform(transform);
        var volume = GetComponent<BoxCollider>();
        var origin = transform.position;
        var bounds = CaptureBox(volume).Move(-origin);
        var solids = GetComponentsInChildren<BlockSolid>().Where(s => s.enabled && s.gameObject.activeInHierarchy && s.GetComponentInParent<BlockAuthoring>() == this).ToArray();
        if (solids.Length == 0) throw new InvalidOperationException(name + ": add BlockSolid children before playing.");
        var definition = new BlockDefinition { name = name, priority = priority, color = color, bounds = bounds,
            solids = solids.Select(s => {
                CheckTransform(s.transform);
                var box = CaptureBox(s.GetComponent<BoxCollider>()).Move(-origin);
                if ((Vector3.Max(box.min,bounds.min)-box.min).sqrMagnitude > .000001f || (Vector3.Min(box.max,bounds.max)-box.max).sqrMagnitude > .000001f)
                    throw new InvalidOperationException(s.name + ": solid extends outside its block volume.");
                var renderer = s.GetComponent<Renderer>();
                return new SolidDefinition { box = box, face = (int)s.role, color = renderer && renderer.sharedMaterial ? renderer.sharedMaterial.color : color };
            }).ToArray(),
            gimmicks = GetComponentsInChildren<BlockGimmick>().Where(g => g.enabled && g.gameObject.activeInHierarchy && g.GetComponentInParent<BlockAuthoring>() == this).Select(g => {
                var p = g.transform.position-origin;
                if (!bounds.Contains(p)) throw new InvalidOperationException(g.name + ": gimmick must be inside its block volume.");
                return new GimmickDefinition { name = g.name, kind = g.kind, position = p, scale = g.transform.lossyScale, radius = g.interactionRadius };
            }).ToArray()
        };
        return definition;
    }
    public static Box CaptureBox(BoxCollider c) {
        CheckTransform(c.transform);
        var center = c.transform.TransformPoint(c.center);
        var size = Vector3.Scale(c.size,c.transform.lossyScale);
        if (size.x <= 0 || size.y <= 0 || size.z <= 0) throw new InvalidOperationException(c.name + ": box size must be positive.");
        return new Box(center-size*.5f,center+size*.5f);
    }
    static void CheckTransform(Transform t) {
        var s = t.lossyScale;
        if (Quaternion.Angle(t.rotation,Quaternion.identity) > .01f || s.x <= 0 || s.y <= 0 || s.z <= 0)
            throw new InvalidOperationException(t.name + ": clipping supports axis-aligned boxes with positive scale. Keep Rotation at zero.");
        for (var p=t;p;p=p.parent) if (Quaternion.Angle(p.localRotation,Quaternion.identity) > .01f)
            throw new InvalidOperationException(t.name + ": rotated parents are not supported by box clipping.");
    }
    void OnDrawGizmos() {
        var c = GetComponent<BoxCollider>();
        Gizmos.color = color; Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(c.center,c.size);
    }
}
[Serializable] public class BlockDefinition {
    public string name; public int priority; public Color color; public Box bounds;
    public SolidDefinition[] solids; public GimmickDefinition[] gimmicks;
    public Block CreateBlock(int id,Vector3 position) => new Block(id,position,this);
}
[Serializable] public class SolidDefinition { public Box box; public int face; public Color color; }
[Serializable] public class GimmickDefinition { public string name; public GimmickKind kind; public Vector3 position,scale; public float radius; }
}
