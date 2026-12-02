using System.Collections.Generic;
using UnityEngine;
using VirtualLife.Core;

namespace VirtualLife.Persistence
{
    /// <summary>Live set of persistent objects in loaded scenes. Rejects duplicate ids.</summary>
    public static class PersistentRegistry
    {
        private static readonly Dictionary<string, IPersistentObject> Map = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Map.Clear();

        public static bool Register(IPersistentObject o)
        {
            if (o == null || string.IsNullOrEmpty(o.PersistentId))
            {
                Debug.LogError("[Persistence] Object has no PersistentId; it will not be saved. Use 'Regenerate Persistent ID'.", o as Object);
                return false;
            }
            if (Map.TryGetValue(o.PersistentId, out IPersistentObject existing) && !ReferenceEquals(existing, o) && IsAlive(existing))
            {
                Debug.LogError($"[Persistence] Duplicate PersistentId {o.PersistentId} on '{Name(o)}' (already used by '{Name(existing)}'). The duplicate is ignored; regenerate its id.", o as Object);
                return false;
            }
            Map[o.PersistentId] = o;
            return true;
        }

        public static void Unregister(IPersistentObject o)
        {
            if (o == null || string.IsNullOrEmpty(o.PersistentId)) return;
            if (Map.TryGetValue(o.PersistentId, out IPersistentObject e) && ReferenceEquals(e, o)) Map.Remove(o.PersistentId);
            CoreServices.Saves?.ForgetObject(o);
        }

        public static void Snapshot(List<IPersistentObject> buffer)
        {
            buffer.Clear();
            foreach (IPersistentObject o in Map.Values) if (IsAlive(o)) buffer.Add(o);
        }

        private static bool IsAlive(IPersistentObject o) => o is not Object u || u != null;
        private static string Name(IPersistentObject o) => o is Object u && u != null ? u.name : "?";
    }
}
