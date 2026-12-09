using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-2176, the ghost light bulb. Level loot, and fragile: when it breaks, the lights around it go out for a
    /// while and monsters nearby lose track of whoever they were after.
    /// </summary>
    internal class GhostBulb : HeldLoot
    {
        internal static readonly string[] Parts = { "scp2176_base", "scp2176_glass" };
        static AudioClip drop, lights;
        bool broken;
        protected override bool Usable => false;

        internal static void BuildAndRegister()
        {
            drop = SlAssets.LoadSound("scp2176_drop"); lights = SlAssets.LoadSound("scp2176_lights");
            var go = Build.Loot("Valuable SCP-2176", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.BulbValueMin.Value, Plugin.BulbValueMax.Value, scale: 1.4f);
            Build.Feel(go, "Light", "Weak+", "Glass Small");          // a light bulb
            go.AddComponent<GhostBulb>();
            Build.RegisterLoot(go, Plugin.BulbInLevels.Value);
        }

        void Start()
        {
            var impact = GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) impact.onDestroy.AddListener(Broke);
        }

        /// <summary>Every game: it broke (the game's own breaking, run on everyone). Sold at extraction, it doesn't.</summary>
        void Broke()
        {
            if (broken || !SemiFunc.RunIsLevel()) return;
            broken = true;
            Vector3 at = physGrabObject ? physGrabObject.centerPoint : transform.position;
            SlAssets.Play(drop, at, null, 1f, 20f);
            SlAssets.Play(lights, at, null, 1f, 30f);
            GameDirector.instance.CameraImpact.ShakeDistance(4f, 2f, 10f, at, 0.2f);
            Blackouts.Begin(at, Plugin.BulbRadius.Value, Plugin.BulbSeconds.Value);
            if (IsHost) HostConfuse(at, Plugin.BulbRadius.Value);
        }

        /// <summary>Monsters near the bulb drop whoever they had seen, and stop to get their bearings.</summary>
        internal static void HostConfuse(Vector3 at, float radius)
        {
            var dir = EnemyDirector.instance;
            if (!dir || dir.enemiesSpawned == null) return;
            float r2 = radius * radius;
            foreach (var parent in dir.enemiesSpawned)
            {
                var e = parent ? parent.Enemy : null;
                if (!e || (e.transform.position - at).sqrMagnitude > r2) continue;
                if (e.HasVision && e.Vision)
                {
                    if (e.Vision.VisionTriggered != null)
                        foreach (var k in new List<int>(e.Vision.VisionTriggered.Keys)) e.Vision.VisionTriggered[k] = false;
                    e.Vision.DisableVision(3f);   // blinded by the dark for a moment
                }
                e.DisableChase(3f);                // and whoever it was after is lost
                if (e.HasNavMeshAgent && e.NavMeshAgent) e.NavMeshAgent.Stop(2.5f);
            }
            foreach (var p in SemiFunc.PlayerGetList()) if (p) p.enemyVisionFreezeTimer = 0f;
        }
    }

    /// <summary>
    /// Lights out around a point, on this game. Built on the lights-out from the Sedimented mod. Overlapping
    /// blackouts share one record of each light's real brightness, so they always come back as they were.
    /// </summary>
    internal class Blackouts : MonoBehaviour
    {
        static Blackouts instance;
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        class Prop { public float original; public bool wasOff; public int count; }
        class Emit { public Color original; public bool wasOff; public int count; }
        class Plain { public float intensity; public bool enabled; public int count; }
        readonly Dictionary<PropLight, Prop> props = new Dictionary<PropLight, Prop>();
        readonly Dictionary<PropLightEmission, Emit> emissions = new Dictionary<PropLightEmission, Emit>();
        readonly Dictionary<Light, Plain> plain = new Dictionary<Light, Plain>();
        LevelGenerator level;

        internal static void Begin(Vector3 at, float radius, float seconds)
        {
            if (!instance)
            {
                var go = new GameObject("SCPItems Blackouts");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Blackouts>();
            }
            instance.StartCoroutine(instance.Run(at, radius, seconds));
        }

        IEnumerator Run(Vector3 at, float radius, float seconds)
        {
            if (level != LevelGenerator.Instance) { level = LevelGenerator.Instance; props.Clear(); emissions.Clear(); plain.Clear(); }
            var mine = new List<object>();
            var lm = LightManager.instance;
            if (lm)
            {
                foreach (var pl in lm.propLights)
                {
                    if (!pl || !pl.lightComponent || Vector3.Distance(pl.transform.position, at) > radius) continue;
                    if (!props.TryGetValue(pl, out var rec)) props[pl] = rec = new Prop { original = pl.originalIntensity, wasOff = pl.turnedOff };
                    rec.count++; mine.Add(pl);
                }
                foreach (var pe in lm.propEmissions)
                {
                    if (!pe || !pe.material || Vector3.Distance(pe.transform.position, at) > radius) continue;
                    if (!emissions.TryGetValue(pe, out var rec)) emissions[pe] = rec = new Emit { original = pe.originalEmission, wasOff = pe.turnedOff };
                    rec.count++; mine.Add(pe);
                }
            }
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!l || l.type == LightType.Directional || l.GetComponent<PropLight>()) continue;
                if (Vector3.Distance(l.transform.position, at) > radius) continue;
                if (l.GetComponentInParent<PlayerAvatar>() || l.GetComponentInParent<FlashlightController>()) continue;
                if (!plain.TryGetValue(l, out var rec)) { if (!l.enabled) continue; plain[l] = rec = new Plain { intensity = l.intensity, enabled = l.enabled }; }
                rec.count++; mine.Add(l);
            }

            // A short flicker, then dark.
            for (float t = 0f; t < 0.6f; t += 0.08f)
            {
                Set(mine, Random.value < 0.5f);
                yield return new WaitForSeconds(Random.Range(0.05f, 0.12f));
            }
            for (float t = 0f; t < seconds; t += 0.25f)
            {
                Set(mine, false);   // REPO keeps rewriting prop lights: keep them off
                yield return new WaitForSeconds(0.25f);
            }
            // Back on, with a stutter.
            for (int i = 0; i < 4; i++) { Set(mine, i % 2 == 1); yield return new WaitForSeconds(0.1f); }
            Release(mine);
        }

        /// <summary>Once every extraction is done the game puts the level's own lights out for good: a blackout ending after
        /// that must leave them out, not bring back what they were when it began.</summary>
        void GameLightsOut()
        {
            if (!RoundDirector.instance || !RoundDirector.instance.allExtractionPointsCompleted) return;
            foreach (var kv in props) if (kv.Key && kv.Key.levelLight) { kv.Value.original = 0f; kv.Value.wasOff = true; }
            foreach (var kv in emissions) if (kv.Key && kv.Key.levelLight) { kv.Value.original = Color.black; kv.Value.wasOff = true; }
        }

        void Set(List<object> mine, bool on)
        {
            GameLightsOut();
            foreach (var o in mine)
            {
                if (o is PropLight pl && pl && props.TryGetValue(pl, out var p))
                {
                    float v = on ? p.original : 0f;
                    pl.originalIntensity = v; pl.turnedOff = !on || p.wasOff;
                    if (pl.lightComponent) pl.lightComponent.intensity = v;
                    if (pl.hasHalo && pl.halo) pl.halo.enabled = on && !p.wasOff;
                }
                else if (o is PropLightEmission pe && pe && emissions.TryGetValue(pe, out var e))
                {
                    var c = on ? e.original : Color.black;
                    pe.originalEmission = c; pe.turnedOff = !on || e.wasOff;
                    if (pe.material) pe.material.SetColor(EmissionColorId, c);
                }
                else if (o is Light l && l && plain.TryGetValue(l, out var q)) l.enabled = on && q.enabled;
            }
        }

        void Release(List<object> mine)
        {
            GameLightsOut();
            foreach (var o in mine)
            {
                if (o is PropLight pl && pl && props.TryGetValue(pl, out var p) && --p.count <= 0)
                {
                    pl.originalIntensity = p.original; pl.turnedOff = p.wasOff;
                    if (pl.lightComponent && pl.gameObject.activeInHierarchy) pl.lightComponent.intensity = p.original;
                    if (pl.hasHalo && pl.halo) pl.halo.enabled = !p.wasOff;
                    props.Remove(pl);
                }
                else if (o is PropLightEmission pe && pe && emissions.TryGetValue(pe, out var e) && --e.count <= 0)
                {
                    pe.originalEmission = e.original; pe.turnedOff = e.wasOff;
                    if (pe.material) pe.material.SetColor(EmissionColorId, e.original);
                    emissions.Remove(pe);
                }
                else if (o is Light l && l && plain.TryGetValue(l, out var q) && --q.count <= 0)
                {
                    l.enabled = q.enabled; l.intensity = q.intensity;
                    plain.Remove(l);
                }
                else if (o is PropLight pl2 && pl2 && props.ContainsKey(pl2)) Set(new List<object> { pl2 }, false);   // still dark for another bulb
            }
        }
    }
}
