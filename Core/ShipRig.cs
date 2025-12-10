using System;
using UnityEngine;

namespace CyclopsNearFieldSonar.Core
{
    internal static class ShipRig
    {
        public static void DisableOriginalMiniModels(Transform sonarRoot)
        {
            if (!sonarRoot) return;

            string[] names = { "CyclopsMini", "CyclopsMini_Mid", "CyclopsMini_Low", "CyclopsMini_High" };
            for (int i = 0; i < names.Length; i++)
            {
                var tf = sonarRoot.Find(names[i]);
                if (tf)
                {
                    var mr = tf.GetComponent<MeshRenderer>();
                    if (mr) mr.enabled = false;
                    tf.gameObject.SetActive(false);
                }
            }
        }

        public static void EnableOriginalMiniModels(Transform sonarRoot)
        {
            if (!sonarRoot) return;

            string[] names = { "CyclopsMini", "CyclopsMini_Mid", "CyclopsMini_Low", "CyclopsMini_High" };
            for (int i = 0; i < names.Length; i++)
            {
                var tf = sonarRoot.Find(names[i]);
                if (tf)
                {
                    var mr = tf.GetComponent<MeshRenderer>();
                    if (mr) mr.enabled = true;
                    tf.gameObject.SetActive(true);
                }
            }
        }

        /// <summary>
        /// Najde zdrojový mini-model přednostně v SonarMap_Small (správný hologram bez interiéru),
        /// fallback je model z můstku. Výsledek přeparentuje pod daný 'parent' (např. rotátor).
        /// </summary>
        public static GameObject SetupShip(Transform cyclopsRoot, Transform sonarRoot, Transform parentForShip)
        {
            if (!cyclopsRoot || !sonarRoot || !parentForShip) return null;

            // 1) Primární zdroj: SONAR mini-model (bez interiéru)
            Transform src = sonarRoot.Find("CyclopsMini");
            if (!src)
            {
                var all = sonarRoot.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length && src == null; i++)
                {
                    var t = all[i];
                    if (t && t.name.StartsWith("CyclopsMini", StringComparison.OrdinalIgnoreCase))
                        src = t;
                }
            }

            // 2) Fallback: model z můstku
            if (!src)
            {
                var hd = cyclopsRoot.Find("HolographicDisplay");
                if (hd)
                {
                    var all = hd.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < all.Length && src == null; i++)
                    {
                        var t = all[i];
                        if (t && t.name.StartsWith("CyclopsMini_", StringComparison.OrdinalIgnoreCase))
                            src = t;
                    }
                }
            }
            if (!src) return null;

            // 3) Klon + parentování JAKO PRVNÍ (adoptuj lokální prostor rotátoru)
            var clone = UnityEngine.Object.Instantiate(src.gameObject);
            clone.name = "NF_Ship";
            clone.SetActive(true);
            clone.transform.SetParent(parentForShip, false);

            // 4) Základní lokální natočení z původního sonarového mini-modelu (pokud existuje), jinak ze "src"
            var oldMiniTf = sonarRoot.Find("CyclopsMini");
            Vector3 baseEuler = oldMiniTf ? oldMiniTf.localEulerAngles : src.localEulerAngles;

            // 5) Materiál/layer z původního mini (pokud je)
            var oldMr = oldMiniTf ? oldMiniTf.GetComponent<MeshRenderer>() : null;
            var renderers = clone.GetComponentsInChildren<MeshRenderer>(true);
            if (oldMr)
            {
                var mat = oldMr.sharedMaterial ?? oldMr.material;
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (!r) continue;
                    r.enabled = true;
                    if (mat) r.sharedMaterial = mat;
                    r.gameObject.layer = oldMr.gameObject.layer;
                }
            }
            else
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r) r.enabled = true;
                }
            }

            // 6) Lokální transform klonu (už po parentu)
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.Euler(baseEuler); // žádný FIX yaw
            clone.transform.localScale = Vector3.one * 0.2f;             // přepíše si Options slider

            // 7) Vypni původní mini-modely v SonarMapu, ať nepřekážejí (zapínáme/vypínáme přes toggle)
            DisableOriginalMiniModels(sonarRoot);

            return clone;
        }
    }
}
