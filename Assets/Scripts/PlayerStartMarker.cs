using UnityEngine;
namespace PriorityVolumes
{
    [DisallowMultipleComponent]
    public sealed class PlayerStartMarker : MonoBehaviour
    {
        [Tooltip("Editor-only flag visuals. The root position is the player's feet; forward is the initial facing direction.")]
        public GameObject editorVisuals;

        void Awake()
        {
            if (editorVisuals)
                editorVisuals.SetActive(false);
        }

        void OnDrawGizmos()
        {
            var oldMatrix = Gizmos.matrix;
            var oldColor = Gizmos.color;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.color = new Color(.2f, 1f, .4f);
            Gizmos.DrawWireSphere(Vector3.zero, .12f);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * .9f);
            Gizmos.DrawLine(Vector3.forward * .9f, new Vector3(-.15f, 0, .65f));
            Gizmos.DrawLine(Vector3.forward * .9f, new Vector3(.15f, 0, .65f));
            Gizmos.matrix = oldMatrix;
            Gizmos.color = oldColor;
        }
    }
}
