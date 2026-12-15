using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-142, the one-armed bandit: a 1940s slot machine that takes any small thing as its bet. Drop a small piece
    /// of loot in the tray on its front and it pulls its own lever. Lose, and the bet is gone. Win, and copies of it pour
    /// out of the payout cups into the tray, each worth what the bet was. Too big for the slot and it won't take it.
    /// A level extra like SCP-1162 (stands against a wall), not part of the loot table.
    /// </summary>
    internal class Scp142 : HeldLoot
    {
        internal static PrefabRef Prefab;
        /// <summary>Mod Test Kit's MISC tab: put one against the wall you face.</summary>
        internal static string SpawnForTest() => LevelExtras.PlaceForTest(Prefab, PlaceHalf, "SCP-142");
        internal static readonly string[] Parts = { "scp142_stand", "scp142_body", "scp142_reel0", "scp142_reel1", "scp142_reel2", "scp142_lever" };
        const float K = 1.35f;   // the model is a small countertop machine: this makes it a full-size cabinet, about 1.84 m
        internal static readonly Vector3 PlaceHalf = new Vector3(0.25f, 0.705f, 0.32f) * K;
        // Where things are in the model (tools/convert_142.py prints them), before it is centred.
        static readonly float[] ReelX = { -0.058f, -0.0005f, 0.058f };
        const float ReelY = 1.0701f, ReelZ = -0.0405f, StopDeg = 18f;   // the reel strip has 20 symbols round it
        static readonly Vector3 LeverAt = new Vector3(-0.2139f, 0.8854f, -0.0548f);
        static readonly Vector3 Tray = new Vector3(0f, 0.46f, 0.2977f);   // the bet tray's floor, on the front of the stand
        static readonly Vector3 Hopper = Tray + new Vector3(0f, 0.12f, 0f), HopperHalf = new Vector3(0.18f, 0.13f, 0.12f) * K;   // in the tray and just above it
        static readonly Vector3 Payout = new Vector3(0f, 0.67f, 0.29f);   // the cups: winnings drop into the tray

        static AudioClip pull, whirr, stop, win, lose;
        Transform model, lever; readonly Transform[] reels = new Transform[3];
        float inside, scan; bool spinning;
        readonly HashSet<PhysGrabObject> refused = new HashSet<PhysGrabObject>();
        readonly HashSet<PhysGrabObject> paid = new HashSet<PhysGrabObject>();   // winnings: not a bet until someone has picked them up

        protected override string Hint => "SCP-142";
        protected override bool Usable => false;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-142", Build.BigLoot, Parts, ValuableVolume.Type.Big,
                Plugin.SlotValueMin.Value, Plugin.SlotValueMax.Value, boxGrow: 1.0f, scale: K);
            // Grab boxes: the stand and cabinet, the sign on top,
            // and the tray's floor and rims. One box round everything would bury the tray inside it.
            var c = Build.Bounds(Parts).center;
            Vector3 S(Vector3 m) => new Vector3((m.x - c.x) * K, m.y * K, (m.z - c.z) * K);
            var box = Build.LastBox;
            CandyValuables.FitBox(box, new Bounds(S(new Vector3(0f, 0.5925f, 0f)), new Vector3(0.46f, 1.185f, 0.4f) * K), 1f);
            Scp914.Wall(box, S(new Vector3(0f, 1.26f, -0.06f)), new Vector3(0.36f, 0.15f, 0.12f) * K);
            Vector3 tray = S(Tray);
            Scp914.Wall(box, tray + Vector3.down * 0.012f * K, new Vector3(0.34f, 0.024f, 0.22f) * K);
            foreach (int side in new[] { -1, 1 }) Scp914.Wall(box, tray + new Vector3(side * 0.164f, 0.022f, 0f) * K, new Vector3(0.012f, 0.05f, 0.22f) * K);
            Scp914.Wall(box, tray + new Vector3(0f, 0.022f, 0.104f) * K, new Vector3(0.34f, 0.05f, 0.012f) * K);
            Build.Feel(go, "Heavy+", "Strong", "Metal Hollow Big");
            var com = go.transform.Find("Center of Mass") ?? new GameObject("Center of Mass").transform;
            com.SetParent(go.transform, false); com.localPosition = new Vector3(0f, 0.2f, 0f);   // heavy at the bottom: it doesn't topple
            go.AddComponent<Scp142>();
            Prefab = Build.RegisterLoot(go, false);
        }

        protected override void Awake()
        {
            base.Awake();
            model = transform.Find("SL Model");
            if (!model) return;
            for (int i = 0; i < 3; i++) reels[i] = Pivot(model.Find("scp142_reel" + i), new Vector3(ReelX[i], ReelY, ReelZ));
            lever = Pivot(model.Find("scp142_lever"), LeverAt);
        }

        Transform Pivot(Transform part, Vector3 at)
        {
            if (!part) return null;
            var pivot = new GameObject(part.name + " Pivot") { layer = part.gameObject.layer }.transform;
            pivot.SetParent(part.parent, false);
            pivot.localPosition = at;
            part.SetParent(pivot, true);
            return pivot;
        }

        Vector3 Local(Vector3 meshPoint) => model ? transform.InverseTransformPoint(model.TransformPoint(meshPoint)) : meshPoint;

        // ------------------------------------------------------------------ host: the bet

        protected override void Update()
        {
            base.Update();
            if (!IsHost || !SemiFunc.RunIsLevel() || spinning) return;
            if ((scan -= Time.deltaTime) > 0f) return;
            scan = 0.2f;
            paid.RemoveWhere(x => !x || x.playerGrabbing.Count > 0);
            var there = InTray();
            refused.RemoveWhere(x => !x || !there.Contains(x));
            PhysGrabObject bet = null;
            foreach (var l in there)
            {
                if (paid.Contains(l)) continue;
                var v = l.GetComponent<ValuableObject>();
                if (v && v.volumeType <= ValuableVolume.Type.Small && !l.GetComponentInChildren<SurplusValuable>() && FindPrefab(BetName(l)) != null) { bet = l; break; }
                if (!refused.Add(l)) continue;
                Plugin.Log.LogInfo($"SCP-142: won't take {l.name}.");
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RefuseRPC), RpcTarget.All); else RefuseRPC();
            }
            inside = bet ? inside + 0.2f : 0f;
            if (inside < 0.6f) return;
            inside = 0f;
            Play(bet);
        }

        static string BetName(PhysGrabObject l) => l.name.Replace("(Clone)", "").Trim();

        /// <summary>Host: anything lying in the tray that nobody's holding (SCP loot too).</summary>
        List<PhysGrabObject> InTray()
        {
            var found = new List<PhysGrabObject>();
            foreach (var c in Physics.OverlapBox(transform.TransformPoint(Local(Hopper)), HopperHalf, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                var pgo = c.GetComponentInParent<PhysGrabObject>();
                if (!pgo || pgo == physGrabObject || pgo.dead || pgo.playerGrabbing.Count > 0 || found.Contains(pgo)) continue;
                if (pgo.GetComponent<ValuableObject>() || pgo.GetComponent<ItemAttributes>()) found.Add(pgo);
            }
            return found;
        }

        /// <summary>Every game: too big, or not loot: a flat buzz.</summary>
        [PunRPC]
        public void RefuseRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (!lose) lose = Lose();
            SlAssets.Play(lose, transform.position, transform, 0.6f, 12f);
        }

        void Play(PhysGrabObject bet)
        {
            var v = bet.GetComponent<ValuableObject>();
            string prefabName = BetName(bet);
            float worth = v ? v.dollarValueCurrent : 0f;
            var prefab = FindPrefab(prefabName);
            var impact = bet.GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) impact.DestroyObject(false, true); else bet.DestroyPhysGrabObject();

            bool won = prefab != null && Random.value < Plugin.SlotWinChance.Value;
            int copies = 0;
            if (won)
            {
                int max = Mathf.Max(2, Plugin.SlotMaxCopies.Value);
                copies = Random.value < 0.04f ? max : Mathf.Min(max, 2 + Mathf.FloorToInt(Mathf.Pow(Random.value, 2.5f) * (max - 1)));   // mostly 2 or 3; now and then the jackpot
            }
            int symbol = won ? Random.Range(0, 6) : -1;
            int seed = Random.Range(0, 100000);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SpinRPC), RpcTarget.All, symbol, seed);
            else SpinRPC(symbol, seed);
            StartCoroutine(PayOut(prefab, copies, worth));
            Plugin.Log.LogInfo($"SCP-142: bet {prefabName} (${worth:0}): {(won ? copies + " copies" : prefab == null ? "lost (no prefab found to copy)" : "lost")}");
        }

        /// <summary>The game's prefab for this loot, from the levels' loot lists (mods' loot included).</summary>
        static PrefabRef FindPrefab(string name)
        {
            foreach (var r in Build.TestLoot) if (r != null && r.PrefabName == name) return r;   // this mod's own, in levels or not
            var run = RunManager.instance;
            if (!run || run.levels == null) return null;
            foreach (var level in run.levels)
            {
                if (!level || level.ValuablePresets == null) continue;
                foreach (var preset in level.ValuablePresets)
                {
                    if (!preset) continue;
                    foreach (var list in new[] { preset.tiny, preset.small })
                        if (list != null) foreach (var r in list) if (r != null && r.PrefabName == name) return r;
                }
            }
            return null;
        }

        IEnumerator PayOut(PrefabRef prefab, int copies, float worth)
        {
            spinning = true;
            yield return new WaitForSeconds(SpinSeconds + 0.4f);
            for (int i = 0; i < copies && prefab != null; i++)
            {
                Vector3 at = transform.TransformPoint(Local(Payout + new Vector3(Random.Range(-0.08f, 0.08f), 0.05f + i * 0.04f, 0.05f)));
                var made = Build.Spawn(prefab, at, Random.rotation);
                if (!made) continue;
                var pgo = made.GetComponent<PhysGrabObject>();
                if (pgo) paid.Add(pgo);
                StartCoroutine(Worth(made, worth));
                yield return new WaitForSeconds(0.12f);
            }
            spinning = false;
        }

        /// <summary>A copy is worth what the bet was (a new piece of loot picks its own value when it starts).</summary>
        static IEnumerator Worth(GameObject made, float worth)
        {
            yield return new WaitForSeconds(0.6f);
            var v = made ? made.GetComponent<ValuableObject>() : null;
            if (v) SetValue(v, worth);
        }

        // ------------------------------------------------------------------ every game: the show

        const float SpinSeconds = 2.6f;

        [PunRPC]
        public void SpinRPC(int symbol, int seed, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            StartCoroutine(Spin(symbol, seed));
        }

        IEnumerator Spin(int symbol, int seed)
        {
            if (!pull) { pull = Clunk(140f, 0.25f); whirr = Whirr(); stop = Clunk(320f, 0.12f); win = Win(); lose = Lose(); }
            var rng = new System.Random(seed);
            var stops = new int[3];
            for (int i = 0; i < 3; i++) stops[i] = symbol >= 0 ? symbol : rng.Next(6);
            if (symbol < 0 && stops[0] == stops[1] && stops[1] == stops[2]) stops[2] = (stops[2] + 1 + rng.Next(5)) % 6;   // a loss never lines up
            SlAssets.Play(pull, transform.position, transform, 0.9f, 14f);
            var spin = SlAssets.Loop(whirr, transform, 0.5f, 12f);
            float t = 0f;
            var angle = new float[3]; var start = new float[3];
            for (int i = 0; i < 3; i++) start[i] = reels[i] ? reels[i].localEulerAngles.x : 0f;
            int stopped = 0;
            while (t < SpinSeconds)
            {
                t += Time.deltaTime;
                if (lever) lever.localRotation = Quaternion.Euler(Mathf.Sin(Mathf.Clamp01(t / 0.5f) * Mathf.PI) * 55f, 0f, 0f);
                for (int i = 0; i < 3; i++)
                {
                    if (!reels[i]) continue;
                    float end = SpinSeconds * (0.55f + 0.18f * i);   // they stop one after another
                    if (t < end) angle[i] = start[i] + t * 900f;
                    else
                    {
                        angle[i] = -stops[i] * StopDeg;
                        if (stopped == i) { stopped++; SlAssets.Play(stop, transform.position, transform, 0.7f, 12f); }
                    }
                    reels[i].localRotation = Quaternion.Euler(angle[i], 0f, 0f);
                }
                yield return null;
            }
            if (spin) Destroy(spin.gameObject);
            if (lever) lever.localRotation = Quaternion.identity;
            for (int i = 0; i < 3; i++) if (reels[i]) reels[i].localRotation = Quaternion.Euler(-stops[i] * StopDeg, 0f, 0f);
            SlAssets.Play(symbol >= 0 ? win : lose, transform.position, transform, 0.9f, 18f);
        }

        // ------------------------------------------------------------------ sounds (made here)

        static AudioClip Make(string name, float seconds, System.Func<float, float> f)
        {
            int rate = 24000, n = (int)(rate * seconds);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)rate), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
        }

        static readonly System.Random noise = new System.Random(142);
        static float N() => (float)noise.NextDouble() * 2f - 1f;

        static AudioClip Clunk(float hz, float len) => Make("SCP-142 clunk", len, t =>
            (Mathf.Sin(2f * Mathf.PI * hz * t) * 0.7f + N() * 0.4f) * Mathf.Exp(-t * 30f));

        /// <summary>Reels spinning: a fast ratchet.</summary>
        static AudioClip Whirr() => Make("SCP-142 whirr", 0.5f, t =>
        {
            float a = t % (1f / 30f);
            return N() * Mathf.Exp(-a * 400f) * 0.6f + Mathf.Sin(2f * Mathf.PI * 90f * t) * 0.1f;
        });

        /// <summary>A win: a run of bell dings, then coins.</summary>
        static AudioClip Win() => Make("SCP-142 win", 1.8f, t =>
        {
            int k = Mathf.Min(5, (int)(t / 0.12f)); float a = t - k * 0.12f;
            float[] notes = { 1047f, 1319f, 1568f, 2093f, 1568f, 2093f };
            float bell = t < 0.72f ? Mathf.Sin(2f * Mathf.PI * notes[k] * a) * Mathf.Exp(-a * 12f) * 0.5f : 0f;
            float coins = t > 0.7f ? N() * 0.25f * Mathf.Exp(-((t - 0.7f) % 0.09f) * 60f) * Mathf.Exp(-(t - 0.7f) * 1.5f) : 0f;
            return bell + coins;
        });

        /// <summary>A loss: a flat buzz.</summary>
        static AudioClip Lose() => Make("SCP-142 lose", 0.6f, t =>
            (Mathf.Sin(2f * Mathf.PI * 110f * t) > 0f ? 0.3f : -0.3f) * Mathf.Exp(-t * 3f));
    }
}
