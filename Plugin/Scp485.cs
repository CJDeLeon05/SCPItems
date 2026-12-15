using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-485, the Death Pen. A plain click pen; each click ([E]) kills one living thing in the facility, picked at
    /// random: any monster, or any player, the one clicking included. Small loot.
    /// </summary>
    internal class Scp485 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp485" };
        static AudioClip click;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-485", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.PenValueMin.Value, Plugin.PenValueMax.Value, scale: 2.4f);
            Build.Feel(go, "Light", "Default", "Plastic Medium");
            go.AddComponent<Scp485>();
            Build.RegisterLoot(go, Plugin.PenInLevels.Value);
        }

        protected override string Hint => Build.UseTag("SCP-485");

        protected override void HostWork(PlayerAvatar p)
        {
            if (!SemiFunc.RunIsLevel()) return;
            var enemies = new List<Enemy>();
            var dir = EnemyDirector.instance;
            if (dir)
                foreach (var ep in dir.enemiesSpawned)
                    if (ep && ep.Spawned && ep.Enemy && ep.Enemy.HasHealth && ep.Enemy.Health && !ep.Enemy.Health.dead) enemies.Add(ep.Enemy);
            var players = new List<PlayerAvatar>();
            foreach (var pl in SemiFunc.PlayerGetAll()) if (pl && !pl.isDisabled && !pl.deadSet) players.Add(pl);
            int n = enemies.Count + players.Count;
            string who;
            if (n == 0) who = null;
            else
            {
                int k = Random.Range(0, n);
                if (k < enemies.Count)
                {
                    var en = enemies[k];
                    en.Health.Hurt(99999, Vector3.up);
                    who = "a monster somewhere in the facility";
                }
                else
                {
                    var pl = players[k - enemies.Count];
                    if (pl.playerHealth) pl.playerHealth.HurtOther(9999, pl.transform.position, false);
                    who = pl == p ? "you" : pl.playerName;
                }
            }
            Plugin.Log.LogInfo($"SCP-485 clicked by {p.playerName}: {who ?? "nobody left to kill"}.");
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(ClickRPC), RpcTarget.All);
            else ClickRPC();
        }

        [PunRPC]
        public void ClickRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (!click) click = Click();
            SlAssets.Play(click, transform.position, transform, 0.8f, 6f);
        }

        static AudioClip Click()
        {
            int rate = 24000, n = rate / 5; var d = new float[n]; var rng = new System.Random(485);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, a = t < 0.08f ? t : t - 0.08f;
                d[i] = (((float)rng.NextDouble() * 2f - 1f) * 0.6f + Mathf.Sin(2f * Mathf.PI * 3200f * a) * 0.4f) * Mathf.Exp(-a * 400f);
            }
            var c = AudioClip.Create("SCP-485 click", n, 1, rate, false); c.SetData(d, 0); return c;
        }
    }
}
