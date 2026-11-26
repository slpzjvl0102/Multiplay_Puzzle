using UnityEngine;

namespace PriorityVolumes
{
    [DisallowMultipleComponent]
    public sealed class BlockGimmick : MonoBehaviour
    {
        public GimmickKind kind;
        [Min(.1f)] public float interactionRadius = 1.5f;
    }

    public enum GimmickKind
    {
        Signal,
        Exit
    }
}
