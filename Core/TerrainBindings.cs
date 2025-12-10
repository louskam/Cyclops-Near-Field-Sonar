using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CyclopsNearFieldSonar.Core
{
    internal readonly struct HoloBindings
    {
        public readonly Component Terrain;
        public readonly Transform Holder;
        public readonly Material Material;
        public bool IsValid => Terrain != null && Holder != null;
        public HoloBindings(Component t, Transform h, Material m) { Terrain = t; Holder = h; Material = m; }
    }

    internal static class TerrainBindings
    {
        public static HoloBindings Resolve(GameObject hologram)
        {
            foreach (var c in hologram.GetComponentsInChildren<Component>(true))
            {
                if (!c) continue;
                var t = c.GetType();
                var fHolder = t.GetField("hologramHolder", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (fHolder != null && typeof(Transform).IsAssignableFrom(fHolder.FieldType))
                {
                    var holder = fHolder.GetValue(c) as Transform;
                    if (!holder)
                        holder = HoloUtils.FindTransformByNames(hologram.transform, "hologramHolder", "HologramHolder", "Holder", "MapRoot");
                    var mat = HoloUtils.GetField<Material>(c, "materialInstance");
                    if (holder) return new HoloBindings(c, holder, mat);
                }
            }

            var guess = HoloUtils.FindTransformByNames(hologram.transform, "hologramHolder", "HologramHolder", "Holder", "MapRoot");
            if (guess)
            {
                var mr = hologram.GetComponentInChildren<MeshRenderer>(true);
                var mat = mr ? mr.sharedMaterial : null;
                return new HoloBindings(hologram.transform, guess, mat);
            }

            return new HoloBindings(null, null, null);
        }

        /// <summary>Best-effort zvýšení kvality na základě polí, která tvůj build opravdu má.</summary>
        public static void TuneQuality(Component terrainLike, Material _)
        {
           
        }
    }
}
