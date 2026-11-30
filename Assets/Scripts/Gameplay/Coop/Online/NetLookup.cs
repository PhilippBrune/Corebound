using System.Collections.Generic;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // The network sends asset names, not references: each copy finds the asset by name among those it
    // has loaded. Misses are remembered, and the loaded set is scanned again at most every few seconds
    // (animated enemies change sprite every few frames).
    public static class NetLookup<T> where T : Object
    {
        private const float RescanSeconds = 5f;
        private static readonly Dictionary<string, T> s_found = new Dictionary<string, T>();
        private static float s_nextScan = float.MinValue;

        public static T Find(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            if ((!s_found.TryGetValue(name, out var found) || found == null) && Time.unscaledTime >= s_nextScan)
            {
                s_nextScan = Time.unscaledTime + RescanSeconds;

                foreach (var asset in UnityEngine.Resources.FindObjectsOfTypeAll<T>())
                {
                    if (asset != null)
                    {
                        s_found[asset.name] = asset;
                    }
                }

                s_found.TryGetValue(name, out found);
            }

            if (found == null)
            {
                s_found[name] = null;
            }

            return found;
        }
    }
}
