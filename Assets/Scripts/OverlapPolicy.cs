using UnityEngine;
namespace PriorityVolumes
{
    [DisallowMultipleComponent]
    public sealed class OverlapPolicy : MonoBehaviour
    {
        public bool ignoreOverlapSuppression = true;

        public static bool Ignored(Transform target, Transform root)
        {
            for (var t = target; t && t != root; t = t.parent)
            {
                var p = t.GetComponent<OverlapPolicy>();
                if (p && p.enabled)
                    return p.ignoreOverlapSuppression;
            }
            return false;
        }
    }
}
