using System;
using System.Linq;
using UnityEngine;
namespace PriorityVolumes
{
    [Serializable]
    public sealed class AttachedPrefabEntry
    {
        public string id;
        public GameObject prefab;
    }

    [CreateAssetMenu(menuName = "Coop/Attached Prefab Registry")]
    public sealed class AttachedPrefabRegistry : ScriptableObject
    {
        public AttachedPrefabEntry[] entries = Array.Empty<AttachedPrefabEntry>();

        public GameObject Resolve(string id)
        {
            var matches = entries.Where(e => e != null && e.id == id).ToArray();
            if (matches.Length != 1 || !matches[0].prefab)
                throw new InvalidOperationException("Unknown/duplicate attached Prefab ID: " + id);
            return matches[0].prefab;
        }

        public static AttachedPrefabRegistry Default => Resources.Load<AttachedPrefabRegistry>("Prototype2AttachmentRegistry");
    }
}
