using System;
using System.Linq;
using UnityEngine;

namespace PriorityVolumes
{
    [CreateAssetMenu(menuName = "Coop/Block Catalog")]
    public sealed class CoopBlockCatalog : ScriptableObject
    {
        public CatalogEntry[] entries = Array.Empty<CatalogEntry>();

        public InventoryDefinition[] Capture() => CaptureEntries(entries);

        public static InventoryDefinition[] CaptureEntries(CatalogEntry[] source)
        {
            if (source == null || source.Length > 128 || source.Any(e => e == null))
                throw new InvalidOperationException("Invalid Catalog entries");
            var result = source.Where(e => e.enabled).Select((e, i) =>
            {
                if (!e.prefab || e.initialCount < 0)
                    throw new InvalidOperationException("Catalog: assign Prefab and nonnegative stock");
                var name = string.IsNullOrWhiteSpace(e.displayName) ? e.prefab.name : e.displayName;
                return new InventoryDefinition { id = string.IsNullOrWhiteSpace(e.definitionId) ? name : e.definitionId, name = name, color = e.color, block = e.prefab.Capture() };
            }).ToArray();
            if (result.Select(e => e.id).Distinct().Count() != result.Length)
                throw new InvalidOperationException("Duplicate Catalog definition ID");
            return result;
        }

        void OnValidate()
        {
            foreach (var e in entries ?? Array.Empty<CatalogEntry>())
                if (e != null && string.IsNullOrWhiteSpace(e.definitionId))
                    e.definitionId = Guid.NewGuid().ToString("N");
        }

    }

    public sealed class BlockPrefabAttribute : PropertyAttribute
    {
    }

    [Serializable]
    public sealed class CatalogEntry
    {
        public string displayName, definitionId;
        public bool enabled = true;
        [Tooltip("Use a BlockAuthoring Prefab asset. Its solid and gimmick definitions are captured on Play.")]
        [BlockPrefab] public BlockAuthoring prefab;
        public Color color = Color.cyan;
        [Min(0)] public int initialCount = 3;
    }

    [Serializable]
    public sealed class InventoryDefinition
    {
        public string id, name;
        public Color color;
        public BlockDefinition block;
    }
}
