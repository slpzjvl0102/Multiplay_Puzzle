using System;
using UnityEngine;
namespace PriorityVolumes
{
    [Serializable]
    public sealed class SurfaceData
    {
        public float steering = 1, braking = 1, acceleration = 1, maxSpeed = 1;

        public bool Valid => CoopInventoryRules.Finite(steering) && CoopInventoryRules.Finite(braking) && CoopInventoryRules.Finite(acceleration) && CoopInventoryRules.Finite(maxSpeed) && steering >= 0 && braking >= 0 && acceleration >= 0 && maxSpeed > 0;
    }

    [CreateAssetMenu(menuName = "Coop/Surface Motion Profile")]
    public sealed class SurfaceMotionProfile : ScriptableObject
    {
        public SurfaceData motion = new SurfaceData();
    }
}
