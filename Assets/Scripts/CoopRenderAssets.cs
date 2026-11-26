using System;
using UnityEngine;
namespace PriorityVolumes
{
    [CreateAssetMenu(menuName = "Coop/Render Assets")]
    public sealed class CoopRenderAssets : ScriptableObject
    {
        public Material solid;

        public static Material Solid
        {
            get
            {
                var assets = Resources.Load<CoopRenderAssets>("CoopRenderAssets");
                if (!assets || !assets.solid)
                    throw new InvalidOperationException("Assign Solid in Resources/CoopRenderAssets.");
                return assets.solid;
            }
        }
    }
}
