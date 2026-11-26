using UnityEngine;

namespace PriorityVolumes
{
    // Only marked box solids participate in clipping and collision.
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class BlockSolid : MonoBehaviour
    {
        [Tooltip("Face in the owning BlockAuthoring's local axes. Quarter-turn block rotations remap it to world axes. Interior = hidden from placer; world Floor remains walkable.")]
        public SolidRole role = SolidRole.Interior;
    }

    public enum SolidRole
    {
        Interior = -1,
        Left = 0,
        Right = 1,
        Floor = 2,
        Ceiling = 3,
        Back = 4,
        Front = 5
    }
}
