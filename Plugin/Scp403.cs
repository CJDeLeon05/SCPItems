using System.Collections;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-403, the escalating lighter. Each flick throws a jet of flame where you're looking, for a second or two, and
    /// each one is longer, hotter and longer-lasting than the last. Leave it
    /// be and it settles back down. Flick it once too often while it's at its biggest and it goes off in your hand.
    /// Shop item with a big rechargeable battery (one bar a flick).
    /// </summary>
    internal class Scp403 : UseItem
    {
        internal const string PrefabName = "Item SCP 403";
        internal static readonly string[] Parts = { "scp403" };
        const int MaxLevel = 5;
        static readonly float[] Reach = { 0f, 3f, 4.5f, 6f, 7.5f, 9.5f };                  // metres, by level
        static readonly float[] BurnSeconds = { 0f, 0.8f, 1f, 1.25f, 1.5f, 1.9f };
        static readonly int[] EnemyDps = { 0, 45, 75, 110, 150, 220 };                      // damage per second in the flame
        static AudioClip flick, whoosh;
        static readonly AudioClip[] roar = new AudioClip[MaxLevel + 1];

        float heat, heatAt;   // host: how worked up it is (a level a flick, cooling by CoolSeconds a level)
        float burningUntil;   // host: a flick can't start while the last flame is still going

        protected override string Label => "SCP-403";
        protected override float Cooldown => 0.5f;

        internal static void BuildAndRegister()
        {
            var go = Build.ShopItem(PrefabName, "SCP-403", "A worn petrol lighter. Every flick, the flame grows.",
                SemiFunc.itemType.tool, Plugin.LighterPriceMin.Value, Plugin.LighterPriceMax.Value, Parts, scale: 1.6f);
            BatteryGraft.Add(go, Build.Bounds(Parts).size.y * 1.6f, "SCP-403", bars: Mathf.Clamp(Plugin.LighterFlicks.Value, 1, 10), chargeable: true);
            // The game's own grenade explosion, for when it goes off in your hand.
            var grenade = Resources.Load<GameObject>("Items/Item Grenade Explosive");
            var boom = grenade ? grenade.GetComponent<ParticleScriptExplosion>() : null;
            if (boom) go.AddComponent<ParticleScriptExplosion>().explosionPreset = boom.explosionPreset;
            else Plugin.Log.LogWarning("SCP-403: no grenade explosion found; it will only fizzle when it overheats.");
            go.AddComponent<Scp403>();
            Build.Register(go, "SCP-403");
        }

        static Vector3 Look(PlayerAvatar p) =>
            p.isLocal && p.localCamera ? p.localCamera.transform.forward : p.clientCameraRotation * Vector3.forward;

        Vector3 Nozzle => transform.TransformPoint(new Vector3(0f, 0.065f * 1.6f, 0f));

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = 0;
            if (!SemiFunc.RunIsLevel() && !SemiFunc.RunIsShop()) return false;
            if (Time.time < burningUntil) return false;
            heat = Mathf.Max(0f, heat - (Time.time - heatAt) / Mathf.Max(1f, Plugin.LighterCool.Value));
            heatAt = Time.time;
            int level = Mathf.RoundToInt(heat) + 1;   // rounded: a flick within half a cooling spell of the last goes one size up
            heat = level;
            if (level > MaxLevel)
            {
                data = MaxLevel + 1;   // overheated: it goes off
                heat = 0f;
                StartCoroutine(Gone(player));
                return true;
            }
            data = level;
            if (level >= MaxLevel - 1) Tell(player, level == MaxLevel ? "SCP-403 is white-hot. Let it cool." : "SCP-403 is getting hot.");
            burningUntil = Time.time + BurnSeconds[level];
            StartCoroutine(HostBurn(player, level));
            return true;
        }

        /// <summary>Host: while the flame lasts, everything in its cone takes the heat, a few times a second.</summary>
        IEnumerator HostBurn(PlayerAvatar holder, int level)
        {
            const float tick = 0.15f;
            for (float t = 0f; t < BurnSeconds[level] && holder && !spent; t += tick)
            {
                Burn(holder, level, tick);
                yield return new WaitForSeconds(tick);
            }
        }

        void Burn(PlayerAvatar holder, int level, float tick)
        {
            Vector3 from = Nozzle, dir = Look(holder).normalized;
            float reach = Reach[level], cone = 18f + level * 5f;
            bool Hit(Vector3 at)
            {
                Vector3 to = at - from;
                if (to.magnitude > reach + 0.4f || Vector3.Angle(dir, to) > cone) return false;
                return !Physics.Linecast(from, at, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);
            }
            float mult = Plugin.LighterDamage.Value;
            if (EnemyDirector.instance)
                foreach (var e in EnemyDirector.instance.enemiesSpawned)
                {
                    if (!e || !e.Spawned || !e.Enemy || !e.Enemy.CenterTransform) continue;
                    var en = e.Enemy;
                    if (!Hit(en.CenterTransform.position)) continue;
                    if (en.HasHealth && en.Health) en.Health.Hurt(Mathf.Max(1, Mathf.RoundToInt(EnemyDps[level] * tick * mult)), dir);
                    if (level >= 3 && en.HasStateStunned && en.StateStunned) en.StateStunned.Set(0.3f + 0.1f * level);
                }
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p == holder || p.isDisabled || !p.playerHealth) continue;
                if (Hit(p.transform.position + Vector3.up * 1f)) p.playerHealth.HurtOther(Mathf.Max(1, Mathf.RoundToInt(EnemyDps[level] * tick * 0.35f * mult)), p.transform.position, false);
            }
        }

        IEnumerator Gone(PlayerAvatar holder)
        {
            spent = true;
            yield return new WaitForSeconds(0.35f);
            if (StatsManager.instance && itemAttributes) StatsManager.instance.ItemRemove(itemAttributes.instanceName);
            if (physGrabObject) physGrabObject.DestroyPhysGrabObject();
        }

        protected override void OnUsed(PlayerAvatar player, int level, bool gone)
        {
            if (!flick) { flick = SlAssets.LoadSound("scp403_flick"); whoosh = SlAssets.LoadSound("scp403_whoosh"); }   // a real Zippo and a real fire whoosh (CC0, magnuscarlssen and hnhnh on Freesound)
            SlAssets.Play(flick, transform.position, transform, 0.7f, 10f);
            if (level > MaxLevel)
            {
                spent = true;
                if (player.isLocal) Release(player);
                var boom = GetComponent<ParticleScriptExplosion>();
                if (boom && boom.explosionPreset)
                {
                    boom.playerCausingHurtOverride = player;
                    boom.Spawn(transform.position, 0.6f, Plugin.LighterBlastDamage.Value, 150, 2f);
                }
                return;
            }
            // The whoosh, deeper and louder the bigger the flame, cut off as the flame dies.
            var src = SlAssets.Loop(whoosh, transform, 0.5f + 0.1f * level, 10f + 3f * level);
            src.loop = false; src.pitch = 1.2f - 0.1f * level;
            StartCoroutine(FadeOut(src, BurnSeconds[level]));
            StartCoroutine(Flame(player, level));
        }

        static IEnumerator FadeOut(AudioSource src, float after)
        {
            yield return new WaitForSeconds(after);
            for (float v = src ? src.volume : 0f; src && v > 0f; v -= Time.deltaTime * 2.5f) { src.volume = v; yield return null; }
            if (src) Destroy(src.gameObject);
        }

        /// <summary>Every game: the jet of flame, following where the holder looks, for as long as it burns.</summary>
        IEnumerator Flame(PlayerAvatar player, int level)
        {
            float reach = Reach[level], life = 0.4f + 0.04f * level;
            var fire = new SlFx.Spec
            {
                tex = "fx_glow", lifeMin = life * 0.75f, lifeMax = life, speedMin = reach / life * 0.8f, speedMax = reach / life * 1.05f,
                sizeMin = 0.18f + 0.07f * level, sizeMax = 0.35f + 0.14f * level, colorA = new Color(1f, 0.42f, 0.06f), colorB = new Color(1f, 0.68f, 0.18f),
                rate = 90f + 30f * level, loop = true, world = true, radius = 0.02f, angle = 5f + 2f * level, grow = true, noise = level >= 3, gravity = -0.2f,
            };
            var core = fire;
            core.colorA = new Color(1f, 0.85f, 0.45f); core.colorB = new Color(1f, 0.6f, 0.15f);
            core.sizeMin *= 0.45f; core.sizeMax *= 0.45f; core.speedMax *= 0.55f; core.speedMin *= 0.4f; core.angle *= 0.5f; core.rate *= 0.6f; core.noise = false;
            var smoke = fire;
            smoke.colorA = new Color(0.25f, 0.12f, 0.05f); smoke.colorB = new Color(0.15f, 0.08f, 0.04f);
            smoke.lifeMin = life; smoke.lifeMax = life * 1.6f; smoke.sizeMax *= 1.4f; smoke.rate *= 0.3f; smoke.gravity = -0.35f;
            var root = new GameObject("SCP-403 Flame").transform;
            var a = SlFx.Make(root, "SCP-403 Flame", fire);
            var b = SlFx.Make(root, "SCP-403 Core", core);
            var c = SlFx.Make(root, "SCP-403 Smoke", smoke);
            var lightAt = new GameObject("SCP-403 Glow").transform; lightAt.SetParent(root, false);
            var l = SlFx.Glow(lightAt, new Color(1f, 0.55f, 0.2f), 3f + reach * 1.2f);
            float burn = BurnSeconds[level];
            for (float t = 0f; t < burn + life * 1.6f; t += Time.deltaTime)
            {
                if (!this || !player) break;
                Vector3 dir = Look(player);
                root.SetPositionAndRotation(Nozzle, Quaternion.LookRotation(dir));
                lightAt.localPosition = new Vector3(0f, 0f, reach * 0.35f);
                bool on = t < burn;
                SlFx.Set(a, on); SlFx.Set(b, on); SlFx.Set(c, on);
                l.intensity = on ? (2f + 0.7f * level) * (0.85f + 0.15f * Mathf.PerlinNoise(t * 12f, 0f)) : Mathf.MoveTowards(l.intensity, 0f, Time.deltaTime * 20f);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        // ------------------------------------------------------------------ sounds (made here)

        /// <summary>The wheel: a scrape and a click.</summary>
        static AudioClip Flick()
        {
            int rate = 24000, n = rate / 6;
            var d = new float[n]; var rng = new System.Random(403);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, s = 0f;
                if (t < 0.06f) s += ((float)rng.NextDouble() * 2f - 1f) * 0.35f * Mathf.Sin(t / 0.06f * Mathf.PI);   // the wheel scraping the flint
                float c = t - 0.07f;
                if (c > 0f) s += Mathf.Sin(2f * Mathf.PI * 3100f * c) * Mathf.Exp(-c * 90f) * 0.6f;                      // the click
                d[i] = Mathf.Clamp(s, -1f, 1f);
            }
            var clip = AudioClip.Create("SCP-403 flick", n, 1, rate, false); clip.SetData(d, 0); return clip;
        }

        /// <summary>The flame: low, filtered noise, longer and deeper the bigger it is.</summary>
        static AudioClip Roar(int level)
        {
            int rate = 24000; float len = BurnSeconds[level] + 0.35f; int n = (int)(rate * len);
            var d = new float[n]; var rng = new System.Random(4030 + level);
            float lp = 0f, lp2 = 0f, k = Mathf.Lerp(0.25f, 0.06f, (level - 1) / 4f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, w = (float)rng.NextDouble() * 2f - 1f;
                lp += (w - lp) * k; lp2 += (lp - lp2) * k;
                float env = Mathf.Min(1f, t / 0.03f) * Mathf.Exp(-Mathf.Max(0f, t - len * 0.3f) * (5f / len));
                float flutter = 1f + 0.3f * Mathf.Sin(2f * Mathf.PI * (9f + level) * t);
                d[i] = Mathf.Clamp(lp2 * 6f * env * flutter, -1f, 1f);
            }
            var clip = AudioClip.Create("SCP-403 flame " + level, n, 1, rate, false); clip.SetData(d, 0); return clip;
        }
    }
}
