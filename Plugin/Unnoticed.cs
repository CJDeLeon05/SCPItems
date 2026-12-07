using System.Collections.Generic;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Host-side list of players monsters must not notice (SCP-268 wearers).
    /// The game already has a "monsters can't see this player" list (EnemyDirector.debugNoVision) that covers
    /// vision and chase targeting; Patches covers the monsters that find players some other way.
    /// </summary>
    internal static class Unnoticed
    {
        static readonly Dictionary<PlayerAvatar, int> players = new Dictionary<PlayerAvatar, int>();   // how many things (cap, mask) are hiding each
        static readonly HashSet<PlayerAvatar> addedToNoVision = new HashSet<PlayerAvatar>();
        static EnemyDirector director;

        /// <summary>Called when a touch or grab gives a wearer away: the wearer's cap comes off.</summary>
        internal static System.Action<PlayerAvatar> OnGivenAway;

        internal static bool Any => players.Count > 0;

        internal static bool Is(PlayerAvatar p) => p && players.ContainsKey(p);

        internal static void Add(PlayerAvatar p)
        {
            if (!p) return;
            Sync();
            players.TryGetValue(p, out int n); players[p] = n + 1;
            var list = EnemyDirector.instance ? EnemyDirector.instance.debugNoVision : null;
            if (list != null && !list.Contains(p.steamID)) { list.Add(p.steamID); addedToNoVision.Add(p); }
            Forget(p);
        }

        internal static void Remove(PlayerAvatar p)
        {
            if (!p || !players.TryGetValue(p, out int n)) return;
            if (n > 1) { players[p] = n - 1; return; }   // something else still hides them
            players.Remove(p);
            if (addedToNoVision.Remove(p) && EnemyDirector.instance) EnemyDirector.instance.debugNoVision.Remove(p.steamID);
        }

        internal static void GiveAway(PlayerAvatar p)
        {
            if (!Is(p)) return;
            players[p] = 1; Remove(p);   // given away: hidden by nothing any more
            OnGivenAway?.Invoke(p);
        }

        /// <summary>Keep the wearer out of the game's "seen a moment ago" grace period every frame.</summary>
        internal static void Tick()
        {
            Sync();
            if (players.Count == 0) return;
            List<PlayerAvatar> gone = null;
            foreach (var p in players.Keys) if (!p) (gone ??= new List<PlayerAvatar>()).Add(p); else p.enemyVisionFreezeTimer = 0f;
            if (gone != null) foreach (var p in gone) players.Remove(p);
            LoseWearer.Tick();
        }

        /// <summary>Monsters that already saw the wearer drop that sighting.</summary>
        static void Forget(PlayerAvatar p)
        {
            var dir = EnemyDirector.instance;
            if (!dir || dir.enemiesSpawned == null || !p.photonView) return;
            int id = p.photonView.ViewID;
            foreach (var parent in dir.enemiesSpawned)
            {
                var e = parent ? parent.Enemy : null;
                if (!e) continue;
                if (e.HasVision && e.Vision && e.Vision.VisionTriggered != null && e.Vision.VisionTriggered.ContainsKey(id))
                    e.Vision.VisionTriggered[id] = false;
                if (e.TargetPlayerAvatar == p) e.DisableChase(1f);   // already chasing: lose the trail
            }
        }

        /// <summary>A new level gets a new director (and a fresh debugNoVision list): start clean.</summary>
        static void Sync()
        {
            if (director == EnemyDirector.instance) return;
            director = EnemyDirector.instance;
            players.Clear();
            addedToNoVision.Clear();
        }
    }
}
