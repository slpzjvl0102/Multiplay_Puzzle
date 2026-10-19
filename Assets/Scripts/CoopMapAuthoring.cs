using System;
using System.Linq;
using UnityEngine;

namespace PriorityVolumes {
[DisallowMultipleComponent]
public sealed class CoopMapAuthoring : MonoBehaviour {
    [Tooltip("Container of editable block prefab instances. Runtime fragments are created elsewhere.")]
    public Transform blocksRoot;
    [Tooltip("Explorer feet position and initial yaw/pitch.")]
    public Transform playerStart;
    public Camera roleCamera;
    public Light keyLight;

    public CoopWorld Capture() {
        if (!blocksRoot || !playerStart || !roleCamera || !keyLight) throw new InvalidOperationException("Map requires Blocks Root, Player Start, Role Camera and Key Light.");
        if (blocksRoot == transform || transform.IsChildOf(blocksRoot)) throw new InvalidOperationException("Blocks Root must not contain the map controller.");
        var sources = blocksRoot.GetComponentsInChildren<BlockAuthoring>().Where(b => b.enabled && b.gameObject.activeInHierarchy).ToArray();
        if (sources.Length == 0) throw new InvalidOperationException("Map requires at least one enabled block.");
        if (sources.Any(b => b.transform.parent.GetComponentInParent<BlockAuthoring>())) throw new InvalidOperationException("Do not nest blocks inside other blocks.");
        var definitions = sources.Select(b => b.Capture()).ToArray();
        return new CoopWorld { revision=1, definitions=definitions, positions=sources.Select(b=>b.transform.position).ToArray(),
            order=Enumerable.Range(0,sources.Length).OrderByDescending(i=>definitions[i].priority).ThenBy(i=>i).ToArray(),
            locked=Array.Empty<int>(), body=playerStart.position, observer=playerStart.position+Vector3.up*1.5f,
            yaw=playerStart.eulerAngles.y, pitch=Mathf.DeltaAngle(0,playerStart.eulerAngles.x), lastSupport=-1 };
    }
    void Start() {
        try {
            var snapshot=Capture();
            var runtime=new GameObject("Coop Runtime (generated)"){hideFlags=HideFlags.DontSave};
            var prototype=runtime.AddComponent<CoopPrototype>();
            prototype.Initialize(this,snapshot);
        } catch (Exception e) { Debug.LogError("Map authoring validation: "+e.Message,this); }
    }
    void OnDrawGizmos() { if(playerStart) { Gizmos.color=Color.green; Gizmos.DrawWireSphere(playerStart.position,.25f); Gizmos.DrawRay(playerStart.position,playerStart.forward); } }
}
}
