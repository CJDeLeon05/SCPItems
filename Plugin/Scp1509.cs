using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-1509, the Blade of Rebirth (SCP: Secret Laboratory's model and stab sounds, CC BY-SA 3.0). A shop melee
    /// weapon built on the stun baton. Kill a monster with it and a dead teammate stands back up beside you.
    /// </summary>
    internal class Blade1509 : MonoBehaviour
    {
        // Host: which monster each blade last cut, and when.
        static readonly Dictionary<Enemy, (Blade1509 blade, float at)> cut = new Dictionary<Enemy, (Blade1509, float)>();
        const float KillWindow = 0.75f;   // a monster that dies this soon after a cut counts as the blade's kill

        PhotonView photonView;
        PhysGrabObject pgo;
        HurtCollider hurt;
        static AudioClip[] stabs;

        void Awake() { photonView = GetComponent<PhotonView>(); pgo = GetComponent<PhysGrabObject>(); }

        void Start()
        {
            hurt = GetComponentInChildren<HurtCollider>(true);
            if (hurt) hurt.onImpactEnemy.AddListener(HitEnemy);
        }

        void HitEnemy()
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !hurt || !hurt.onImpactEnemyEnemy) return;
            cut[hurt.onImpactEnemyEnemy] = (this, Time.time);
            Stab(-1);
        }

        PlayerAvatar Holder => pgo && pgo.playerGrabbing.Count > 0 && pgo.playerGrabbing[0] ? pgo.playerGrabbing[0].playerAvatar : null;

        /// <summary>Host: a monster died. If this blade cut it just now, bring someone back.</summary>
        internal static void EnemyDied(Enemy enemy)
        {
            if (!enemy || !cut.TryGetValue(enemy, out var c)) return;
            cut.Remove(enemy);
            if (!c.blade || Time.time - c.at > KillWindow) return;
            c.blade.Rebirth();
        }

        void Rebirth()
        {
            var dead = new List<PlayerAvatar>();
            foreach (var p in SemiFunc.PlayerGetList())
                if (p && p.isDisabled && p.playerDeathHead && p.playerDeathHead.physGrabObject) dead.Add(p);
            if (dead.Count == 0) return;   // nobody to bring back: just a kill
            var who = dead[Random.Range(0, dead.Count)];
            var holder = Holder;
            Vector3 from = holder ? holder.transform.position : transform.position;
            Vector3 fwd = holder ? holder.transform.forward : transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            // Beside the holder, where there's room: try ahead, then the sides, then where the holder stands.
            Vector3 at = from + Vector3.up * 0.6f;
            foreach (var dir in new[] { fwd, Quaternion.Euler(0, 90, 0) * fwd, Quaternion.Euler(0, -90, 0) * fwd, -fwd })
            {
                Vector3 c = from + Vector3.up * 0.6f + dir * 1.2f;
                if (!Physics.Linecast(from + Vector3.up * 0.6f, c, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) { at = c; break; }
            }
            StartCoroutine(Raise(who, at));
        }

        IEnumerator Raise(PlayerAvatar who, Vector3 at)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RebirthRPC), RpcTarget.All, at, who.photonView.ViewID);
            else RebirthRPC(at, who.photonView.ViewID);
            yield return new WaitForSeconds(0.6f);   // the smoke first
            if (!who || !who.isDisabled || !who.playerDeathHead || !who.playerDeathHead.physGrabObject) yield break;
            who.playerDeathHead.physGrabObject.Teleport(at, Quaternion.identity);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            if (who && who.isDisabled) who.Revive(false);
            Plugin.Log.LogInfo($"SCP-1509: a kill brought {who.playerName} back.");
        }

        [PunRPC]
        public void RebirthRPC(Vector3 at, int viewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            // SL's resurrect smoke, near enough: a dark red plume rising where they'll stand.
            var smoke = new SlFx.Spec
            {
                tex = "fx_smoketrail", lifeMin = 1.2f, lifeMax = 2f, speedMin = 0.3f, speedMax = 1.2f, sizeMin = 0.5f, sizeMax = 1f,
                colorA = new Color(0.35f, 0.05f, 0.05f, 0.8f), colorB = new Color(0.1f, 0.1f, 0.1f, 0.6f), burst = 40, world = true,
                radius = 0.4f, angle = 25f, gravity = -0.15f, grow = true,
            };
            var embers = new SlFx.Spec
            {
                tex = "fx_spark", lifeMin = 0.6f, lifeMax = 1.2f, speedMin = 1f, speedMax = 3f, sizeMin = 0.02f, sizeMax = 0.05f,
                colorA = new Color(1f, 0.25f, 0.15f), colorB = new Color(0.8f, 0.1f, 0.05f), burst = 30, world = true, radius = 0.3f, angle = 35f, gravity = -0.3f,
            };
            SlFx.Burst(at - Vector3.up * 0.5f, Quaternion.LookRotation(Vector3.up), 3f, ("SCP-1509 Smoke", smoke), ("SCP-1509 Embers", embers));
            Load();
            SlAssets.Play(stabs[2], at, null, 1f, 20f);
            var who = SemiFunc.PlayerAvatarGetFromPhotonID(viewID);
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            if (ItemInfoUI.instance && who && me && (me == Holder || me == who))
                ItemInfoUI.instance.ItemInfoText(null, me == who ? "SCP-1509 brings you back." : "SCP-1509 brings " + who.playerName + " back.");
        }

        static void Load()
        {
            if (stabs != null) return;
            stabs = new[] { SlAssets.LoadSound("scp1509_stab1"), SlAssets.LoadSound("scp1509_stab2"), SlAssets.LoadSound("scp1509_stab3") };
        }

        void Stab(int k)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(StabRPC), RpcTarget.All, k < 0 ? Random.Range(0, 2) : k);
            else StabRPC(k < 0 ? Random.Range(0, 2) : k);
        }

        [PunRPC]
        public void StabRPC(int k, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            Load();
            var at = hurt ? hurt.transform.position : transform.position;
            SlAssets.Play(stabs[Mathf.Clamp(k, 0, 2)], at, transform, 0.8f, 15f);
        }

        /// <summary>A monster's death (every game runs it; the host acts).</summary>
        [HarmonyPatch(typeof(EnemyHealth), nameof(EnemyHealth.DeathRPC))]
        internal static class DeathPatch
        {
            [HarmonyPostfix]
            static void After(Enemy ___enemy)
            {
                if (SemiFunc.IsMasterClientOrSingleplayer()) EnemyDied(___enemy);
            }
        }

        /// <summary>The game resets a melee weapon's player damage every swing: set the blade's after it.</summary>
        [HarmonyPatch(typeof(ItemMelee), "StateSwinging")]
        internal static class SwingPatch
        {
            [HarmonyPostfix]
            static void After(ItemMelee __instance)
            {
                if (__instance.hurtCollider && __instance.GetComponent<Blade1509>())
                    __instance.hurtCollider.playerDamage = Plugin.BladePlayerDamage.Value;
            }
        }
    }
}
