using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-871, the self-replicating cake. A small cake on a plate. Every few minutes in a level, more of it appears,
    /// in a heap around it. The copies are worth $1 each. Only the first cake makes more, a few at a time, and there is a
    /// limit to how many there can be at once. Any of them can be eaten ([E]) to heal; eat the first and no more come. Small loot.
    /// </summary>
    internal class Scp871 : HeldLoot
    {
        internal static PrefabRef Prefab;
        internal static readonly string[] Parts = { "scp871" };
        static readonly List<Scp871> live = new List<Scp871>();
        static AudioClip pop;
        float next = -1f;

        protected override string Hint => Build.UseTag("SCP-871");
        bool eaten;
        /// <summary>A copy is the one worth next to nothing (copies don't multiply).</summary>
        bool Copy => valuable && valuable.dollarValueSet && valuable.dollarValueCurrent < 50f;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-871", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.CakeValueMin.Value, Plugin.CakeValueMax.Value, scale: 1.3f);
            Build.Feel(go, "Light", "Weak+", "Glass Small");   // a china plate
            go.AddComponent<Scp871>();
            Prefab = Build.RegisterLoot(go, Plugin.CakeInLevels.Value);
        }

        void OnEnable() => live.Add(this);
        void OnDisable() => live.Remove(this);

        protected override void Update()
        {
            base.Update();
            if (!IsHost || !SemiFunc.RunIsLevel() || Prefab == null || !photonView) return;
            if (Copy || eaten) return;
            if (next < 0f) { next = Time.time + Plugin.CakeMinutes.Value * 60f; return; }
            if (Time.time < next) return;
            next = Time.time + Plugin.CakeMinutes.Value * 60f;
            int room = Plugin.CakeMax.Value - (live.Count - 1);
            int n = Mathf.Min(room, Random.Range(1, Mathf.Max(1, Plugin.CakeBatch.Value) + 1));
            if (n > 0) StartCoroutine(Multiply(n));
        }

        /// <summary>Host: n copies, one after another, each landing on top of the pile.</summary>
        IEnumerator Multiply(int n)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(PopRPC), RpcTarget.All);
            else PopRPC();
            for (int i = 0; i < n && this; i++)
            {
                // Tumbling down round it, tipped over, so they heap up instead of stacking into a tower.
                Vector2 off = Random.insideUnitCircle.normalized * Random.Range(0.12f, 0.42f);
                Vector3 drop = new Vector3(transform.position.x + off.x, transform.position.y, transform.position.z + off.y);
                if (Physics.Linecast(transform.position + Vector3.up * 0.1f, drop + Vector3.up * 0.1f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                    drop = new Vector3(transform.position.x, transform.position.y, transform.position.z);   // a wall there
                float top = transform.position.y;
                foreach (var c in live)
                    if (c && c != this && Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), new Vector2(drop.x, drop.z)) < 0.28f)
                        top = Mathf.Max(top, c.transform.position.y);
                Vector3 at = new Vector3(drop.x, top + 0.2f, drop.z);
                var made = Build.Spawn(Prefab, at, Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(0f, 360f), Random.Range(-35f, 35f)));
                if (made) { StartCoroutine(OneDollar(made)); StartCoroutine(Tumble(made, new Vector3(off.x, 0f, off.y).normalized)); }
                yield return new WaitForSeconds(0.35f);
            }
        }

        /// <summary>Host: a nudge outwards and a spin once it's loose, and it can't break while it lands.</summary>
        static IEnumerator Tumble(GameObject made, Vector3 outwards)
        {
            var pgo = made.GetComponent<PhysGrabObject>();
            bool pushed = false;
            for (float t = 0f; t < 2.5f && pgo; t += Time.fixedDeltaTime)
            {
                pgo.OverrideIndestructible(0.5f);
                if (!pushed && pgo.rb && !pgo.rb.isKinematic)
                {
                    pushed = true;
                    pgo.rb.linearVelocity = outwards * Random.Range(0.3f, 1f);
                    pgo.rb.angularVelocity = Random.insideUnitSphere * 4f;
                }
                yield return new WaitForFixedUpdate();
            }
        }

        /// <summary>Host: eat it. Like a health pack, it won't go down at full health.</summary>
        protected override void HostWork(PlayerAvatar p)
        {
            if (eaten || !p.playerHealth || !SemiFunc.RunIsLevel()) return;
            bool full = p.playerHealth.health >= p.playerHealth.maxHealth;
            if (!full) { eaten = true; p.playerHealth.HealOther(Plugin.CakeHeal.Value, true); }
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(EatRPC), RpcTarget.All, p.photonView.ViewID, full);
            else EatRPC(p.photonView.ViewID, full);
            if (!full) StartCoroutine(Gone());
        }

        IEnumerator Gone()
        {
            yield return new WaitForSeconds(0.2f);
            if (physGrabObject) physGrabObject.DestroyPhysGrabObject();
        }

        [PunRPC]
        public void EatRPC(int viewID, bool full, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            Build.HealFx(physGrabObject ? physGrabObject.centerPoint : transform.position, !full);
            if (full) return;
            eaten = true;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(viewID);
            if (p && p.isLocal && p.physGrabber)
            {
                if (SemiFunc.IsMultiplayer()) p.physGrabber.OverrideGrabRelease(photonView.ViewID, 1f);
                else p.physGrabber.ReleaseObject(photonView.ViewID, 1f);
            }
            var model = transform.Find("SL Model");
            if (model) model.gameObject.SetActive(false);
        }

        /// <summary>A copy is worth $1 (set once it has picked its own value, as new loot does when it starts).</summary>
        static IEnumerator OneDollar(GameObject made)
        {
            yield return new WaitForSeconds(0.6f);
            var v = made ? made.GetComponent<ValuableObject>() : null;
            if (!v) yield break;
            v.dollarValueOriginal = 1f; v.dollarValueCurrent = 1f; v.dollarValueSet = true;
            if (SemiFunc.IsMultiplayer()) v.photonView.RPC("DollarValueSetRPC", RpcTarget.Others, 1f);
        }

        [PunRPC]
        public void PopRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (!pop)
            {
                int rate = 24000, len = rate / 3; var d = new float[len];
                for (int i = 0; i < len; i++) { float t = i / (float)rate; d[i] = Mathf.Sin(2f * Mathf.PI * (300f + 900f * t) * t) * Mathf.Exp(-t * 14f) * 0.5f; }
                pop = AudioClip.Create("SCP-871 pop", len, 1, rate, false); pop.SetData(d, 0);
            }
            SlAssets.Play(pop, transform.position, transform, 0.7f, 10f);
        }
    }
}
