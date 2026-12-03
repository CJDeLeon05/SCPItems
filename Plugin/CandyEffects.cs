using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    internal enum Candy { Red, Green, Yellow, Blue, Rainbow, Pink }

    /// <summary>Candy effects, the per-level count of candies taken, and players who lost their hands.</summary>
    internal class CandyEffects : MonoBehaviour
    {
        static CandyEffects instance;
        static readonly Dictionary<PlayerAvatar, int> taken = new Dictionary<PlayerAvatar, int>();      // host
        static readonly HashSet<PlayerAvatar> handless = new HashSet<PlayerAvatar>();                    // everyone
        static LevelGenerator level;
        static readonly Dictionary<PlayerAvatar, List<Renderer>> arms = new Dictionary<PlayerAvatar, List<Renderer>>();   // everyone

        static readonly string[] ArmRoots = { "Player Spring Impulse - Arm Left", "Player Spring Impulse - Arm Right" };

        // Local player's timed effects.
        float speedLeft, invincibleLeft;

        static CandyEffects Get()
        {
            if (!instance)
            {
                var go = new GameObject("SCPItems SCP-330 Effects");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<CandyEffects>();
            }
            return instance;
        }

        static void NewLevelCheck()
        {
            if (level == LevelGenerator.Instance) return;
            level = LevelGenerator.Instance;
            taken.Clear();
            foreach (var p in handless) if (p && p.flashlightController) p.flashlightController.hideFlashlight = false;
            foreach (var kv in arms) foreach (var r in kv.Value) if (r) r.enabled = true;   // a new level, new arms
            arms.Clear();
            handless.Clear();
            dead.Clear();
            if (instance) { instance.speedLeft = 0f; instance.invincibleLeft = 0f; }
        }

        internal static int HostTake(PlayerAvatar p)
        {
            Get(); NewLevelCheck();
            taken.TryGetValue(p, out int n);
            taken[p] = ++n;
            return n;
        }

        internal static bool IsHandless(PlayerAvatar p) { NewLevelCheck(); return p && handless.Contains(p); }

        internal static bool LocalHandless
        {
            get
            {
                if (handless.Count == 0) return false;
                var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
                return IsHandless(me);
            }
        }

        static readonly HashSet<PlayerAvatar> dead = new HashSet<PlayerAvatar>();   // everyone: died without arms, not yet revived

        /// <summary>Every game: a handless player died. Their count starts again; the arms wait for the revive.</summary>
        static void Died(PlayerAvatar p)
        {
            handless.Remove(p);
            taken.Remove(p);
            dead.Add(p);
            if (p.flashlightController) p.flashlightController.hideFlashlight = false;
            Plugin.Log.LogInfo($"SCP-330: {p.playerName} died; their arms come back when they're revived.");
        }

        static void Revived(PlayerAvatar p)
        {
            dead.Remove(p);
            if (arms.TryGetValue(p, out var hidden)) foreach (var r in hidden) if (r) r.enabled = true;
            arms.Remove(p);
        }

        internal static void Sever(PlayerAvatar p)
        {
            Get(); NewLevelCheck();
            handless.Add(p);
            if (p.isLocal && p.physGrabber && p.physGrabber.grabbedPhysGrabObject)
                p.physGrabber.ReleaseObject(p.physGrabber.grabbedPhysGrabObject.photonView.ViewID, 1f);
            PopArms(p);
        }

        /// <summary>The visible arm mesh on a player's model (side 0 = left, 1 = right), or null.</summary>
        internal static MeshRenderer ArmRenderer(PlayerAvatar p, int side)
        {
            if (!p || !p.playerAvatarVisuals) return null;
            foreach (var t in p.playerAvatarVisuals.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != ArmRoots[side]) continue;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.StartsWith("mesh_arm")) return r;
            }
            return null;
        }

        /// <summary>
        /// The arms come off: each arm (with any cosmetics on it) is hidden on the player's model on every game,
        /// and the host spawns two grabbable arms flung away from them.
        /// </summary>
        static void PopArms(PlayerAvatar p)
        {
            if (!p || !p.playerAvatarVisuals || arms.ContainsKey(p)) return;
            var hidden = new List<Renderer>();
            foreach (var t in p.playerAvatarVisuals.GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(ArmRoots, t.name) >= 0) hidden.AddRange(t.GetComponentsInChildren<Renderer>(true));

            if (SemiFunc.IsMasterClientOrSingleplayer() && CandyValuables.ArmPrefab != null)
            {
                for (int side = 0; side < 2; side++)
                {
                    var src = ArmRenderer(p, side);
                    Vector3 at = src ? src.bounds.center : p.transform.position + Vector3.up;
                    Quaternion rot = src ? src.transform.rotation : p.transform.rotation;
                    var go = REPOLib.Modules.NetworkPrefabs.SpawnNetworkPrefab(CandyValuables.ArmPrefab, at, rot, 0,
                        new object[] { p.photonView.ViewID, side });
                    if (!go) continue;
                    var arm = go.GetComponent<SeveredArm>();
                    if (arm) arm.Dress(p.photonView.ViewID, side);   // singleplayer has no instantiation data
                    var rb = go.GetComponent<Rigidbody>();
                    if (rb)
                    {
                        rb.linearVelocity = p.transform.right * (side == 0 ? -1f : 1f) * Random.Range(2.5f, 4f) + Vector3.up * Random.Range(2.5f, 4f);
                        rb.angularVelocity = Random.insideUnitSphere * 12f;
                    }
                }
            }
            arms[p] = hidden;
            foreach (var r in hidden) if (r) r.enabled = false;
        }

        /// <summary>Host side: healing (REPO heals through the host).</summary>
        internal static void HostApply(PlayerAvatar p, Candy c)
        {
            if (!p || !p.playerHealth) return;
            if (c == Candy.Red || c == Candy.Rainbow) p.playerHealth.HealOther(Plugin.BowlRedHeal.Value, true);
            if (c == Candy.Green || c == Candy.Rainbow) Get().StartCoroutine(Regen(p));
        }

        static IEnumerator Regen(PlayerAvatar p)
        {
            for (int i = 0; i < 8; i++)   // 8 small heals over 20 seconds
            {
                yield return new WaitForSeconds(2.5f);
                if (!p || p.isDisabled || !p.playerHealth) yield break;
                p.playerHealth.HealOther(Mathf.Max(1, Mathf.RoundToInt(Plugin.BowlGreenHeal.Value / 8f)), true);
            }
        }

        /// <summary>The pink candy: a moment of dread, then the eater goes off like a grenade (runs on every game).</summary>
        internal static void PinkBoom(PlayerAvatar p) => Get().StartCoroutine(Get().Pink(p));

        ParticleScriptExplosion boom;

        IEnumerator Pink(PlayerAvatar player)
        {
            if (player.isLocal && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "...that candy was pink.");
            yield return new WaitForSeconds(1.2f);
            if (!player) yield break;
            if (!boom)
            {
                var duck = Resources.Load<GameObject>("Items/Item Rubber Duck");
                var duckBoom = duck ? duck.GetComponentInChildren<ParticleScriptExplosion>(true) : null;
                if (duckBoom) { boom = gameObject.AddComponent<ParticleScriptExplosion>(); FieldCopy.Values(duckBoom, boom); }
            }
            Vector3 at = player.PlayerVisionTarget ? player.PlayerVisionTarget.VisionTransform.position : player.transform.position;
            if (boom)
            {
                boom.playerCausingHurtOverride = player;
                var e = boom.Spawn(at, 0.8f, Plugin.BowlPinkDamage.Value, Plugin.BowlPinkDamage.Value * 3, 1.5f);
                if (e && e.HurtCollider) e.HurtCollider.playerKill = true;
            }
            if (SemiFunc.IsMasterClientOrSingleplayer() && player.playerHealth && !player.isDisabled)
                player.playerHealth.HurtOther(9999, at, false);
        }

        /// <summary>Eater's side: speed, stamina and invincibility are local in REPO.</summary>
        internal static void LocalApply(Candy c)
        {
            var fx = Get();
            if (c == Candy.Yellow || c == Candy.Rainbow) fx.speedLeft = 12f;
            if (c == Candy.Blue || c == Candy.Rainbow)
            {
                fx.invincibleLeft = 6f;
                var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
                if (me && me.playerHealth) me.playerHealth.InvincibleSet(6f);
            }
            if (ItemInfoUI.instance)
            {
                string what = c == Candy.Red ? "red: patched up" : c == Candy.Green ? "green: healing slowly"
                            : c == Candy.Yellow ? "yellow: sugar rush" : c == Candy.Blue ? "blue: untouchable for a moment"
                            : "rainbow: a bit of everything";
                ItemInfoUI.instance.ItemInfoText(null, "SCP-330 " + what);
            }
        }

        void Update()
        {
            NewLevelCheck();
            var pc = PlayerController.instance;
            var me = pc ? pc.playerAvatarScript : null;

            if (pc && speedLeft > 0f)
            {
                speedLeft -= Time.deltaTime;
                pc.OverrideSpeed(1.4f, 0.2f);
                pc.EnergyCurrent = pc.EnergyStart;
            }
            if (invincibleLeft > 0f) invincibleLeft -= Time.deltaTime;

            // Revived: the arms come back.
            if (dead.Count > 0)
            {
                dead.RemoveWhere(p => !p);
                List<PlayerAvatar> back = null;
                foreach (var p in dead) if (!p.deadSet && !p.isDisabled) (back ??= new List<PlayerAvatar>()).Add(p);
                if (back != null) foreach (var p in back) Revived(p);
            }
            if (handless.Count == 0) return;
            handless.RemoveWhere(p => !p);
            // Dying ends it: a fresh count of candies, and the arms back once they're revived.
            List<PlayerAvatar> died = null;
            foreach (var p in handless) if (p.deadSet || p.isDisabled) (died ??= new List<PlayerAvatar>()).Add(p);
            if (died != null) foreach (var p in died) Died(p);
            foreach (var p in handless)
            {
                if (arms.TryGetValue(p, out var hidden)) foreach (var r in hidden) if (r && r.enabled) r.enabled = false;   // keep them gone
                if (p.flashlightController) p.flashlightController.hideFlashlight = true;
                if (p == me && p.physGrabber) p.physGrabber.OverrideGrabDisable(0.5f);
            }
        }
    }
}
