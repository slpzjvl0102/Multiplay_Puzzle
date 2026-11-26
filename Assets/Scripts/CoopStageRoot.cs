using System;
using UnityEngine;
namespace PriorityVolumes
{
    [DisallowMultipleComponent]
    public sealed class CoopStageRoot : MonoBehaviour
    {
        public CoopStageDefinition definition;
        public Transform blocksRoot, playerStart;

        public CoopWorld Capture()
        {
            if (!definition)
                throw new InvalidOperationException(name + ": assign Stage Definition");
            return CoopMapAuthoring.CaptureRoot(blocksRoot, playerStart, definition.catalog, definition);
        }
    }
}
