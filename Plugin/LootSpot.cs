using HarmonyLib;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// A level's loot spot is the back edge of its space, not the middle: vanilla loot is modelled in front of its own
    /// origin. Ours is centred on its origin, so its back half went into the wall. This is how far forward it has to go.
    /// </summary>
    internal class LootSpot : MonoBehaviour
    {
        public float forward;

        void Awake()
        {
            // The game finds the spot a piece of loot belongs to by where it spawned.
            var v = GetComponent<ValuableObject>();
            if (v) v.spawnPosition = transform.position - transform.forward * forward;
        }

        /// <summary>Measure finished loot by its boxes (call before registering it for levels).</summary>
        internal static void AddTo(GameObject loot)
        {
            float back = 0f;
            foreach (var b in loot.GetComponentsInChildren<BoxCollider>(true))
            {
                if (!b.enabled || b.isTrigger) continue;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.size * 0.5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    back = Mathf.Min(back, Vector3.Dot(b.transform.TransformPoint(corner) - loot.transform.position, loot.transform.forward));
                }
            }
            if (back < -0.01f) loot.AddComponent<LootSpot>().forward = 0.03f - back;
        }
    }

    [HarmonyPatch(typeof(ValuableDirector), "SpawnValuable")]
    internal static class LootSpotPatch
    {
        static void Prefix(PrefabRef _valuable, ValuableVolume _volume, out Vector3? __state)
        {
            __state = null;
            var prefab = _valuable?.Prefab;
            var spot = prefab ? prefab.GetComponent<LootSpot>() : null;
            if (!spot || !_volume) return;
            __state = _volume.transform.position;
            _volume.transform.position += _volume.transform.forward * spot.forward;
        }

        static void Finalizer(ValuableVolume _volume, Vector3? __state)
        {
            if (__state.HasValue && _volume) _volume.transform.position = __state.Value;
        }
    }
}
