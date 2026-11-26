using System;
using UnityEngine;
namespace PriorityVolumes
{
    public enum AttachedObjective
    {
        None,
        Key,
        Exit
    }

    [DisallowMultipleComponent]
    public sealed class BlockAttachment : MonoBehaviour
    {
        public string objectId, prefabId;
        public AttachedObjective objective;
        [Min(.1f)] public float interactionRadius = 2;
        public bool protectOwner = true;
    }

    [Serializable]
    public sealed class AttachedDefinition
    {
        public string id, prefabId;
        public AttachedObjective objective;
        public Vector3 position, scale;
        public Quaternion rotation = Quaternion.identity;
        public bool ignoreOverlap, protectOwner;
        public float radius;
    }
}
