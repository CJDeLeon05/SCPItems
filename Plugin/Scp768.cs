using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-768, the long-range alarm clock. Set it ([E]) and a few seconds later it goes off, and so does every alarm in
    /// the facility: bells, sirens and phones ring out all over the level at once, and the monsters go running to
    /// check on them. A decoy for the whole map. Shop item; a charge sets it a few times.
    /// </summary>
    internal class Scp768 : UseItem
    {
        internal const string PrefabName = "Item SCP 768";
        internal static readonly string[] Parts = { "scp768" };
        const float Scale = 1.82f;
        static AudioClip tick, bell;
        static readonly AudioClip[] alarms = new AudioClip[3];
        float ringsAt = -1f;      // every game: when it goes off (while set)

        protected override string Label => "SCP-768";
        protected override float Cooldown => 1f;

        internal static void BuildAndRegister()
        {
            var go = Build.ShopItem(PrefabName, "SCP-768", "A travel alarm clock. When it goes off, so does every other alarm for miles.",
                SemiFunc.itemType.tool, Tune.ClockPriceMin, Tune.ClockPriceMax, Parts, scale: Scale);
            BatteryGraft.Add(go, Build.Bounds(Parts).size.y * Scale, "SCP-768", bars: Mathf.Clamp(Tune.ClockUses, 1, 10), chargeable: true);
            go.AddComponent<Scp768>();
            Build.Register(go, "SCP-768");
        }

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = 0;
            if (!SemiFunc.RunIsLevel()) return false;
            if (ringsAt > Time.time) return false;
            StartCoroutine(Ring());
            return true;
        }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            ringsAt = Time.time + Tune.ClockDelay;
            if (!tick) tick = SlAssets.LoadSound("scp768_tick");   // a real clock (CC0, se2001 on Freesound)
            var src = SlAssets.Loop(tick, transform, 0.45f, 6f);
            Destroy(src.gameObject, Tune.ClockDelay);
        }

        protected override void Update()
        {
            base.Update();
        }

        /// <summary>Host: when it's time, pick alarms all over the level and set them all off.</summary>
        IEnumerator Ring()
        {
            yield return new WaitForSeconds(Tune.ClockDelay);
            if (!this || !SemiFunc.RunIsLevel()) yield break;
            var spots = Spots(Tune.ClockAlarms);
            var flat = new float[spots.Count * 3];
            for (int i = 0; i < spots.Count; i++) { flat[i * 3] = spots[i].x; flat[i * 3 + 1] = spots[i].y; flat[i * 3 + 2] = spots[i].z; }
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RingRPC), RpcTarget.All, flat);
            else RingRPC(flat);
            if (EnemyDirector.instance) EnemyDirector.instance.StartCoroutine(Forget());   // the level's: runs out even if the clock breaks
            // Every alarm keeps calling the monsters for as long as it rings, the clock itself loudest.
            float until = Time.time + Tune.ClockRingSeconds;
            var dir = EnemyDirector.instance;
            while (Time.time < until && dir)
            {
                if (this) dir.SetInvestigate(transform.position, 30f);
                foreach (var s in spots) dir.SetInvestigate(s, 25f);
                yield return new WaitForSeconds(2f);
            }
        }

        /// <summary>Host: when it goes off, every monster loses whoever it was after. For a moment none can see anyone,
        /// the way SCP-268 hides its wearer, so even those with their own chase let go; then they're free to look again,
        /// but they're on their way to the alarms.</summary>
        static IEnumerator Forget()
        {
            var hidden = new List<PlayerAvatar>();
            foreach (var p in SemiFunc.PlayerGetList()) if (p && !p.isDisabled && !p.deadSet) { Unnoticed.Add(p); hidden.Add(p); }
            float until = Time.time + Tune.ClockForgetSeconds;
            while (Time.time < until) { Unnoticed.Tick(); yield return null; }
            foreach (var p in hidden) Unnoticed.Remove(p);
        }

        /// <summary>Host: up to n places spread across the level, away from the truck.</summary>
        static List<Vector3> Spots(int n)
        {
            var all = new List<Vector3>();
            var lg = LevelGenerator.Instance;
            if (lg && lg.LevelPathPoints != null)
                foreach (var p in lg.LevelPathPoints) if (p && !p.inStartRoom) all.Add(p.transform.position + Vector3.up * 1.5f);
            var picked = new List<Vector3>();
            // Spread them out: each new one as far as it can be from those already picked (from a few random tries).
            for (int k = 0; k < n && all.Count > 0; k++)
            {
                Vector3 best = all[Random.Range(0, all.Count)]; float bestD = -1f;
                for (int t = 0; t < 12; t++)
                {
                    var c = all[Random.Range(0, all.Count)];
                    float d = float.MaxValue;
                    foreach (var q in picked) d = Mathf.Min(d, (q - c).sqrMagnitude);
                    if (d > bestD) { bestD = d; best = c; }
                }
                picked.Add(best);
            }
            return picked;
        }

        [PunRPC]
        public void RingRPC(float[] flat, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            ringsAt = -1f;
            float secs = Tune.ClockRingSeconds;
            if (!bell) bell = SlAssets.LoadSound("scp768_ring");   // a real twin-bell alarm clock (CC0, cryptidcat on Freesound)
            var own = SlAssets.Loop(bell, transform, 0.9f, 25f);
            Destroy(own.gameObject, secs);
            for (int i = 0; i + 2 < flat.Length; i += 3)
            {
                var at = new Vector3(flat[i], flat[i + 1], flat[i + 2]);
                int kind = i / 3 % alarms.Length;
                if (!alarms[kind]) alarms[kind] = kind == 0 ? bell : Alarm(kind);
                var go = new GameObject("SCP-768 Alarm"); go.transform.position = at;
                var src = SlAssets.Loop(alarms[kind], go.transform, 0.8f, 30f);
                src.time = Random.Range(0f, alarms[kind].length * 0.9f);   // not all in step
                if (kind == 0) src.pitch = Random.Range(0.7f, 0.85f);      // bigger, deeper bells than the clock's
                Destroy(go, secs + Random.Range(-1.5f, 1.5f));
            }
        }

        // ------------------------------------------------------------------ sounds (made here)

        static AudioClip Make(string name, float seconds, System.Func<float, float> f)
        {
            int rate = 24000, n = (int)(rate * seconds);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)rate), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
        }

        static AudioClip Tick() => Make("SCP-768 tick", 1f, t =>
        {
            float a = t % 0.5f;
            return Mathf.Sin(2f * Mathf.PI * 2400f * a) * Mathf.Exp(-a * 300f) * 0.5f;
        });

        /// <summary>The clock's own twin bells, hammered fast.</summary>
        static AudioClip Bell() => Make("SCP-768 bell", 1f, t =>
        {
            float a = t % (1f / 24f);
            float ring = Mathf.Sin(2f * Mathf.PI * 2100f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 3300f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 5200f * t);
            return ring * (0.25f + 0.5f * Mathf.Exp(-a * 90f)) * 0.4f;
        });

        /// <summary>Alarms around the facility: a fire bell, a wailing siren, a beeping phone.</summary>
        static AudioClip Alarm(int kind)
        {
            switch (kind)
            {
                case 0: return Make("SCP-768 fire bell", 2f, t =>
                {
                    float a = t % (1f / 18f);
                    return (Mathf.Sin(2f * Mathf.PI * 900f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 2260f * t)) * (0.3f + 0.6f * Mathf.Exp(-a * 60f)) * 0.45f;
                });
                case 1: return Make("SCP-768 siren", 4f, t =>
                {
                    // rises and falls over the 4 s loop: 200 to 1000 Hz
                    float ph = 2f * Mathf.PI * (600f * t - 400f / (2f * Mathf.PI * 0.25f) * Mathf.Cos(2f * Mathf.PI * 0.25f * t - Mathf.PI / 2f));
                    return (Mathf.Sin(ph) > 0f ? 0.35f : -0.35f) * 0.6f + Mathf.Sin(ph) * 0.3f;
                });
                default: return Make("SCP-768 phone", 2f, t =>
                {
                    bool on = t % 0.5f < 0.25f && t < 1.5f;
                    return on ? (Mathf.Sin(2f * Mathf.PI * 1400f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1750f * t) * 0.3f) : 0f;
                });
            }
        }
    }
}
