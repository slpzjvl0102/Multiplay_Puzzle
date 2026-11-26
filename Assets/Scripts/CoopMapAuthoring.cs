using System;
using System.Linq;
using UnityEngine;

namespace PriorityVolumes
{
    [DisallowMultipleComponent]
    public sealed class CoopMapAuthoring : MonoBehaviour
    {
        [Tooltip("Container of editable block prefab instances. Runtime fragments are created elsewhere.")]
        public Transform blocksRoot;
        [Tooltip("Explorer feet position and initial yaw/pitch.")]
        public Transform playerStart;
        public Camera roleCamera;
        public Light keyLight;
        [Tooltip("Block types and initial stock. Null uses Resources/DefaultBlockCatalog when present.")]
        public CoopBlockCatalog catalog;
        public CoopStageRoot[] stages = Array.Empty<CoopStageRoot>();
        public StageGrid grid = new StageGrid();
        public bool emptyInventory;
        [Tooltip("Scene-based Stages: require a Key before using Exit. Requires exactly one Key attachment and at least one Exit. When Stages is populated, its Stage Definition controls this instead.")]
        public bool requireKey;
        public CoopUILayoutSettings uiLayout = new CoopUILayoutSettings();

        public CoopWorld Capture()
        {
            if (!roleCamera || !keyLight)
                throw new InvalidOperationException("Assign role Camera and Light");
            if (stages.Length > 0)
                return CaptureStage(0);
            var world = CaptureRoot(blocksRoot, playerStart, catalog, null, requireKey);
            world.grid = JsonUtility.FromJson<StageGrid>(JsonUtility.ToJson(grid));
            if (emptyInventory)
            {
                world.catalog = Array.Empty<InventoryDefinition>();
                world.inventory = Array.Empty<int>();
            }
            return world;
        }

        public CoopWorld CaptureStage(int index)
        {
            if (stages.Select(r => r && r.definition ? r.definition.stageId : "").Distinct().Count() != stages.Length)
                throw new InvalidOperationException("Stage IDs must be unique");
            if (index < 0 || index >= stages.Length || !stages[index])
                throw new InvalidOperationException("Invalid Stage root");
            var world = stages[index].Capture();
            world.stageIndex = index;
            world.stageCount = stages.Length;
            return world;
        }

        public static CoopWorld CaptureRoot(Transform root, Transform spawn, CoopBlockCatalog catalog, CoopStageDefinition config, bool requireKey = false)
        {
            if (!root || !spawn)
                throw new InvalidOperationException("Assign Blocks Root and Player Start");
            var sources = root.GetComponentsInChildren<BlockAuthoring>(true).Where(b => b.enabled && EnabledBelow(b.transform, root)).ToArray();
            if (sources.Length == 0)
                throw new InvalidOperationException("Stage requires at least one block");
            if (sources.Any(b => b.transform.parent && b.transform.parent.GetComponentInParent<BlockAuthoring>(true)))
                throw new InvalidOperationException("Nested blocks are not supported");
            var definitions = sources.Select(b => b.Capture()).ToArray();
            CatalogEntry[] entries;
            if (config && config.inventoryMode != StageInventoryMode.DefaultCatalog)
                entries = config.inventoryMode == StageInventoryMode.Empty ? Array.Empty<CatalogEntry>() : config.inventory;
            else
            {
                var c = catalog ? catalog : Resources.Load<CoopBlockCatalog>("DefaultBlockCatalog");
                entries = c ? c.entries : Array.Empty<CatalogEntry>();
            }
            var inventory = CoopBlockCatalog.CaptureEntries(entries);
            var id = config ? config.stageId : "legacy";
            var world = new CoopWorld
            {
                stageId = id,
                stageName = config ? config.displayName : "Coop",
                stageRunId = Guid.NewGuid().ToString("N"),
                revision = 1,
                grid = config ? JsonUtility.FromJson<StageGrid>(JsonUtility.ToJson(config.grid)) : new StageGrid(),
                requireKey = config ? config.requireKey : requireKey,
                pingLifetime = config ? config.pingLifetime : 5,
                definitions = definitions,
                positions = sources.Select(b => b.transform.position).ToArray(),
                blockIds = sources.Select((b, i) => id + "/block/" + i).ToArray(),
                catalog = inventory,
                inventory = entries.Where(e => e != null && e.enabled).Select(e => e.initialCount).ToArray(),
                typeIndices = Enumerable.Repeat(-1, sources.Length).ToArray(),
                order = CoopInventoryRules.InitialOrder(definitions),
                locked = Array.Empty<int>(),
                body = spawn.position,
                observer = spawn.position + Vector3.up * 1.5f,
                yaw = spawn.eulerAngles.y,
                pitch = Mathf.DeltaAngle(0, spawn.eulerAngles.x),
                lastSupport = -1
            };
            if (world.requireKey && definitions.Sum(d => d.attachments.Count(a => a.objective == AttachedObjective.Key)) != 1)
                throw new InvalidOperationException("Stage requires exactly one authored Key");
            if (world.requireKey && !definitions.Any(d => d.attachments.Any(a => a.objective == AttachedObjective.Exit)))
                throw new InvalidOperationException("Stage requires an Exit");
            if (!CoopInventoryRules.Valid(world) || !CoopInventoryRules.FitsWire(world))
                throw new InvalidOperationException("Invalid Stage snapshot or transport budget exceeded");
            return world;
        }

        static bool EnabledBelow(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent)
                if (!t.gameObject.activeSelf)
                    return false;
            return true;
        }

        void Start()
        {
            if (GameSessionManager.Instance)
                return; // Bootstrap owns initialization and Scene transitions.
            try
            {
                var snapshot = Capture();
                // Keep normal scene ownership so Unity destroys the complete hierarchy
                // on Play Stop. DontSave flags can leave objects outside the restored scene.
                // This root is created only during Play; authoring sources stay separate.
                var runtime = new GameObject("Coop Runtime (generated)");
                var prototype = runtime.AddComponent<CoopPrototype>();
                prototype.Initialize(this, snapshot);
            }
            catch (Exception e)
            {
                Debug.LogError("Map authoring validation: " + e.Message, this);
            }
        }

        void OnDrawGizmos()
        {
            if (playerStart)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(playerStart.position, .25f);
                Gizmos.DrawRay(playerStart.position, playerStart.forward);
            }
        }
    }
}
