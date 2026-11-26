using System;
using UnityEngine;
namespace PriorityVolumes
{
    [Serializable]
    public sealed class StageGrid
    {
        public bool enabled = true;
        public float step = 1;
        public Vector3 origin;
        public Vector3 minimum = Vector3.one * -1000, maximum = Vector3.one * 1000;

        public bool Valid => CoopInventoryRules.Finite(step) && step > 0 && CoopInventoryRules.Finite(origin) && CoopInventoryRules.Finite(minimum) && CoopInventoryRules.Finite(maximum) && minimum.x < maximum.x && minimum.y < maximum.y && minimum.z < maximum.z;

        public Vector3 Snap(Vector3 p)
        {
            if (!enabled)
                return p;
            for (int a = 0; a < 3; a++)
                p[a] = origin[a] + (float)Math.Round(((double)p[a] - origin[a]) / step, MidpointRounding.AwayFromZero) * step;
            return p;
        }

        public bool Contains(Vector3 p) => CoopInventoryRules.Finite(p) && p.x >= minimum.x && p.y >= minimum.y && p.z >= minimum.z && p.x <= maximum.x && p.y <= maximum.y && p.z <= maximum.z;
    }

    public enum StageInventoryMode
    {
        DefaultCatalog,
        OverrideEntries,
        Empty
    }

    [CreateAssetMenu(menuName = "Coop/Stage Definition")]
    public sealed class CoopStageDefinition : ScriptableObject
    {
        public string stageId = "stage-1", displayName = "Stage 1";
        public StageGrid grid = new StageGrid();
        public StageInventoryMode inventoryMode = StageInventoryMode.OverrideEntries;
        public CoopBlockCatalog catalog;
        public CatalogEntry[] inventory = Array.Empty<CatalogEntry>();
        [Min(.1f)] public float pingLifetime = 5;
        public bool requireKey = true;

        void OnValidate()
        {
            foreach (var e in inventory ?? Array.Empty<CatalogEntry>())
                if (e != null && string.IsNullOrWhiteSpace(e.definitionId))
                    e.definitionId = Guid.NewGuid().ToString("N");
        }
    }
}
