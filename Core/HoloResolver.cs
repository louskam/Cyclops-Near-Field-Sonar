using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UWE;

namespace CyclopsNearFieldSonar.Core
{
    /// <summary>
    /// Najde Seaglide interface prefab několika strategiemi.
    /// </summary>
    internal static class HoloResolver
    {
        public static GameObject ResolveInterfacePrefabOnce()
        {
            // 1) už načtené controllery
            var mapCtrlType = HoloUtils.FindTypeByName("VehicleInterface_MapController");
            if (mapCtrlType != null)
            {
                try
                {
                    var all = Resources.FindObjectsOfTypeAll(mapCtrlType);
                    var f = mapCtrlType.GetField("interfacePrefab", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    foreach (var mc in all)
                    {
                        var val = f?.GetValue(mc) as GameObject;
                        if (val) return val;
                    }
                }
                catch { /* ignore */ }
            }

            // 2) PrefabDatabase.TryGetPrefab(TechType.Seaglide)
            var prefab = TryPrefabDatabaseGetPrefab("Seaglide");
            if (!prefab)
            {
                // 3) CraftData.GetPrefabForTechType
                prefab = TryCraftDataGetPrefabSync("Seaglide");
            }
            if (prefab)
            {
                if (!prefab.scene.IsValid()) prefab = UnityEngine.Object.Instantiate(prefab);
                bool viaGeneric;
                var val = ExtractInterfacePrefabFromAny(prefab, out viaGeneric);
                UnityEngine.Object.Destroy(prefab);
                return val;
            }
            return null;
        }

        private static GameObject TryPrefabDatabaseGetPrefab(string techTypeName)
        {
            try
            {
                var tt = HoloUtils.FindTypeByName("TechType");
                var db = HoloUtils.FindTypeByName("PrefabDatabase");
                if (tt == null || db == null) return null;

                var ttVal = Enum.Parse(tt, techTypeName);
                var method = db.GetMethod("TryGetPrefab",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                    null, new[] { tt, typeof(GameObject).MakeByRefType() }, null);
                if (method == null) return null;

                object[] args = { ttVal, null };
                bool ok = (bool)method.Invoke(null, args);
                return ok ? (GameObject)args[1] : null;
            }
            catch { return null; }
        }

        private static GameObject TryCraftDataGetPrefabSync(string techTypeName)
        {
            try
            {
                var tt = HoloUtils.FindTypeByName("TechType");
                var cd = HoloUtils.FindTypeByName("CraftData");
                if (tt == null || cd == null) return null;

                var ttVal = Enum.Parse(tt, techTypeName);
                var method = cd.GetMethod("GetPrefabForTechType",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                    null, new[] { tt }, null);
                return method?.Invoke(null, new[] { ttVal }) as GameObject;
            }
            catch { return null; }
        }

        private static GameObject ExtractInterfacePrefabFromAny(GameObject root, out bool viaGeneric)
        {
            viaGeneric = false;

            var mapCtrlType = HoloUtils.FindTypeByName("VehicleInterface_MapController");
            if (mapCtrlType != null)
            {
                var mc = root.GetComponent(mapCtrlType) ?? root.GetComponentInChildren(mapCtrlType, true);
                var f = mapCtrlType.GetField("interfacePrefab", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var v = f?.GetValue(mc) as GameObject;
                if (v) return v;
            }

            // fallback: libovolná komponenta s polem interfacePrefab:GameObject
            var any = root.GetComponentsInChildren<Component>(true).FirstOrDefault(c =>
            {
                if (!c) return false;
                var f = c.GetType().GetField("interfacePrefab", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return f != null && f.FieldType == typeof(GameObject);
            });
            if (any)
            {
                var f = any.GetType().GetField("interfacePrefab", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var v = f?.GetValue(any) as GameObject;
                if (v) { viaGeneric = true; return v; }
            }

            return null;
        }
    }
}
