using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-871, the self-replicating cake. A small cake on a plate. Every few minutes in a level, more of it appears,
    /// piled on top of it. The copies are worth $1 each. Only the first cake makes more, a few at a time, and there is a
    /// limit to how many there can be at once. Small loot.
    /// </summary>
    internal class Scp871 : HeldLoot
    {
        internal static PrefabRef Prefab;
        internal static readonly string[] Parts = { "scp871" };
        static readonly List<Scp871> live = new List<Scp871>();
        static AudioClip pop;
        float next = -1f;

        protected override bool Usable => false;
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
            if (Copy) return;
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
                float top = transform.position.y;
                foreach (var c in live)
                    if (c && c != this && Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), new Vector2(transform.position.x, transform.position.z)) < 0.35f)
                        top = Mathf.Max(top, c.transform.position.y);
                Vector3 at = new Vector3(transform.position.x, top + 0.16f, transform.position.z) + Random.insideUnitSphere * 0.02f;
                var made = Build.Spawn(Prefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                if (made) StartCoroutine(OneDollar(made));
                yield return new WaitForSeconds(0.35f);
            }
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
