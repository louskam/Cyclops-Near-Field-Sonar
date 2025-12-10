using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CyclopsNearFieldSonar.Core
{
    internal static class HoloUtils
    {
        public static Type FindTypeByName(string simpleName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { var t = asm.GetTypes().FirstOrDefault(x => x.Name == simpleName); if (t != null) return t; }
                catch { }
            }
            return null;
        }

        public static T GetField<T>(object obj, string name)
        {
            var f = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f != null ? (T)f.GetValue(obj) : default;
        }

        public static bool TrySetField(object obj, string name, object value)
        {
            var f = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null) return false;
            f.SetValue(obj, value);
            return true;
        }

        public static object CallMethod(object obj, string name, params object[] args)
        {
            var m = obj.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return m?.Invoke(obj, args);
        }

        public static Transform FindTransformByNames(Transform root, params string[] names)
        {
            foreach (var n in names)
            {
                var t = root.GetComponentsInChildren<Transform>(true)
                            .FirstOrDefault(x => x.name.Equals(n, StringComparison.OrdinalIgnoreCase));
                if (t) return t;
            }
            return null;
        }

        public static void SetActiveChild(Transform root, string childName, bool active)
        {
            var tf = root?.Find(childName);
            if (tf) tf.gameObject.SetActive(active);
        }

        public static bool TrySetAnyFloat(Material m, string[] names, float value)
        {
            foreach (var n in names)
            {
                if (m.HasProperty(n))
                {
                    m.SetFloat(n, value);
                    return true;
                }
            }
            return false;
        }
    }
}
