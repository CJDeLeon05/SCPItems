using System.Collections.Generic;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Particle effects rebuilt from SCP: Secret Laboratory's own (their textures, colours and timings):
    /// the Micro H.I.D.'s charge, arcs and sparks, the 3-X's tracer and burst, and the Jailbird's charge.
    /// The textures are SL's (CC BY-SA 3.0), drawn additively like SL's.
    /// </summary>
    internal static class SlFx
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly HashSet<string> probed = new HashSet<string>();
        static Shader shader;
        static bool warned;

        internal static readonly Color HidBlue = new Color(0.5f, 0.62f, 1f);
        internal static readonly Color DisruptorBlue = new Color(0f, 0.52f, 1f);

        static Shader Shader
        {
            get
            {
                if (shader) return shader;
                shader = Shader.Find("Particles/Standard Unlit");
                if (!shader)
                    foreach (var s in Resources.FindObjectsOfTypeAll<Shader>())
                        if (s && s.name == "Particles/Standard Unlit") { shader = s; break; }
                if (!shader) shader = Shader.Find("Sprites/Default");
                if (!warned) { warned = true; Plugin.Log.LogDebug("SL effects use shader " + (shader ? shader.name : "none")); }
                return shader;
            }
        }

        static Material template;
        static bool templateTried;

        /// <summary>
        /// A material REPO itself draws particles with (the handgun's muzzle flash), so ours render the same way.
        /// </summary>
        static Material Template
        {
            get
            {
                if (templateTried) return template;
                templateTried = true;
                // Every particle material on REPO's weapons. Best: unlit and additive (it glows in the colour it's given).
                // A lit one ("Particles/Standard Surface") goes dark in dark rooms and shows its own glow colour instead.
                var found = new List<(Material m, string from)>();
                foreach (var path in new[] { "Items/Item Gun Laser", "Items/Item Gun Handgun", "Items/Item Gun Shotgun", "Items/Item Melee Stun Baton" })
                {
                    var g = Resources.Load<GameObject>(path);
                    if (!g) continue;
                    var gun = g.GetComponent<ItemGun>();
                    var roots = new List<GameObject> { g };
                    if (gun && gun.muzzleFlashPrefab) roots.Add(gun.muzzleFlashPrefab);
                    if (gun && gun.bulletPrefab) roots.Add(gun.bulletPrefab);
                    foreach (var root in roots)
                        foreach (var r in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
                        {
                            var m = r.sharedMaterial;
                            if (m && m.shader && m.shader.isSupported && HasTex(m) && !found.Exists(x => x.m == m)) found.Add((m, path));
                        }
                }
                int Score(Material m)
                {
                    int sc = 0;
                    if (m.shader.name.Contains("Unlit")) sc += 4;
                    if (m.HasProperty("_DstBlend") && Mathf.Approximately(m.GetFloat("_DstBlend"), 1f)) sc += 2;   // additive
                    if (m.shader.name.Contains("Surface")) sc -= 4;
                    return sc;
                }
                if (found.Count > 0)
                {
                    found.Sort((a, b) => Score(b.m).CompareTo(Score(a.m)));
                    template = found[0].m;
                    Plugin.Log.LogDebug($"SL effects draw with REPO's \"{template.name}\" (shader {template.shader.name}, from {found[0].from}; {found.Count} candidates).");
                    return template;
                }
                Plugin.Log.LogWarning("SL effects: no REPO particle material found, building one.");
                return null;
            }
        }

        static readonly string[] TexProps = { "_MainTex", "_BaseMap", "_BaseTexture", "_AlbedoTexture" };
        static bool HasTex(Material m) { foreach (var p in TexProps) if (m.HasProperty(p)) return true; return false; }

        /// <summary>A glowing particle material showing one of SL's effect textures.</summary>
        internal static Material Mat(string tex)
        {
            if (mats.TryGetValue(tex, out var m) && m) return m;
            if (tex == RepoFire)
            {
                // The game's own flame (its flamethrower's), as it is.
                var thrower = Resources.Load<GameObject>("Valuables/04 Big/Valuable Arctic Flamethrower");
                if (thrower)
                    foreach (var pr in thrower.GetComponentsInChildren<ParticleSystemRenderer>(true))
                        if (pr.sharedMaterial && pr.sharedMaterial.name.Contains("Fire")) { mats[tex] = pr.sharedMaterial; return pr.sharedMaterial; }
                Plugin.Log.LogWarning("Fire effects: the game's flame wasn't found, using a plain glow.");
                m = Mat("fx_glow"); mats[tex] = m; return m;
            }
            var t = SlAssets.LoadTexture(tex);
            t.wrapMode = TextureWrapMode.Clamp;
            if (Template)
            {
                m = new Material(Template) { name = "SL FX " + tex };
                foreach (var p in TexProps)
                    if (m.HasProperty(p)) { m.SetTexture(p, t); m.SetTextureScale(p, Vector2.one); m.SetTextureOffset(p, Vector2.zero); }
                foreach (var p in new[] { "_Color", "_TintColor", "_BaseColor" })
                    if (m.HasProperty(p)) m.SetColor(p, p == "_TintColor" ? new Color(0.5f, 0.5f, 0.5f, 0.5f) : Color.white);
                if (m.HasProperty("_TilingX")) { m.SetFloat("_TilingX", 1f); m.SetFloat("_TilingY", 1f); }
                if (m.HasProperty("_OffsetX")) { m.SetFloat("_OffsetX", 0f); m.SetFloat("_OffsetY", 0f); }
                // No glow colour of its own: the colour comes from the particles (blue for the SL weapons).
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", null);
                m.DisableKeyword("_EMISSION");
                mats[tex] = m;
                return m;
            }
            m = new Material(Shader) { name = "SL FX " + tex };
            m.mainTexture = t;
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Mode"))
            {
                m.SetFloat("_Mode", 4f);   // additive
                m.SetFloat("_BlendOp", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_ALPHABLEND_ON");
                m.SetOverrideTag("RenderType", "Transparent");
            }
            m.renderQueue = 3100;
            mats[tex] = m;
            return m;
        }

        /// <summary>As a Spec's tex: the flame REPO's flamethrower shoots.</summary>
        internal const string RepoFire = "repo:fire";

        internal struct Spec
        {
            public string tex;
            public float lifeMin, lifeMax, speedMin, speedMax, sizeMin, sizeMax, rate, gravity, radius, angle;
            public Color colorA, colorB;
            public int burst, tiles;
            public bool loop, world, stretch, sphere, shrink, grow, noise;
            public float stretchVel, stretchLen;
            public string trailTex;
        }

        /// <summary>A particle system built from a spec, as a child of parent. Not playing yet unless loop.</summary>
        internal static ParticleSystem Make(Transform parent, string name, Spec s)
        {
            var go = new GameObject("SL FX " + name) { layer = parent ? parent.gameObject.layer : 0 };
            if (parent) go.transform.SetParent(parent, false);
            go.SetActive(false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = s.loop;
            main.loop = s.loop;
            main.duration = s.loop ? 1f : 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.lifeMin, Mathf.Max(s.lifeMin, s.lifeMax));
            main.startSpeed = new ParticleSystem.MinMaxCurve(s.speedMin, s.speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(s.sizeMin, Mathf.Max(s.sizeMin, s.sizeMax));
            main.startColor = new ParticleSystem.MinMaxGradient(s.colorA, s.colorB.a > 0f ? s.colorB : s.colorA);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = s.gravity;
            main.maxParticles = 300;
            main.simulationSpace = s.world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var em = ps.emission;
            em.rateOverTime = s.rate;
            if (s.burst > 0) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)s.burst) });

            var shape = ps.shape;
            shape.enabled = true;
            if (s.sphere) { shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = Mathf.Max(0.0001f, s.radius); }
            else { shape.shapeType = ParticleSystemShapeType.Cone; shape.radius = Mathf.Max(0.0001f, s.radius); shape.angle = s.angle; }

            // SL fades its glows in fast and out slowly.
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (s.shrink || s.grow)
            {
                var sz = ps.sizeOverLifetime;
                sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, s.shrink ? AnimationCurve.Linear(0f, 1f, 1f, 0.1f) : AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1f));
            }
            if (s.tiles > 1)
            {
                var sheet = ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = s.tiles; sheet.numTilesY = s.tiles;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, s.tiles * s.tiles - 1);
                sheet.cycleCount = 1;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);   // a random lightning frame each, held
            }
            if (s.tex == RepoFire)
            {
                var spin = ps.rotationOverLifetime;   // tongues of flame lick round instead of sliding along
                spin.enabled = true; spin.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
            }
            if (s.noise)
            {
                var n = ps.noise;
                n.enabled = true; n.strength = 0.6f; n.frequency = 2.5f; n.scrollSpeed = 2f; n.quality = ParticleSystemNoiseQuality.Medium;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat(s.tex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (s.stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = s.stretchVel; r.lengthScale = s.stretchLen;
            }
            if (!string.IsNullOrEmpty(s.trailTex))
            {
                var tr = ps.trails;
                tr.enabled = true;
                tr.lifetime = 0.25f;
                tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
                tr.dieWithParticles = false;
                tr.inheritParticleColor = true;
                r.trailMaterial = Mat(s.trailTex);
            }
            go.SetActive(true);
            if (!s.loop) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (probed.Add(name)) go.AddComponent<FxProbe>();
            return ps;
        }

        internal static void Set(ParticleSystem ps, bool on)
        {
            if (!ps) return;
            if (on && !ps.isEmitting) ps.Play(true);
            else if (!on && ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>A one-shot effect in the world that cleans itself up.</summary>
        internal static void Burst(Vector3 at, Quaternion rot, float seconds, params (string name, Spec spec)[] parts)
        {
            var root = new GameObject("SL FX Burst");
            root.transform.SetPositionAndRotation(at, rot);
            foreach (var (name, spec) in parts)
            {
                var ps = Make(root.transform, name, spec);
                ps.Play(true);
            }
            Object.Destroy(root, seconds);
        }

        internal static Light Glow(Transform parent, Color c, float range)
        {
            var l = new GameObject("SL FX Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = 0f; l.shadows = LightShadows.None;
            return l;
        }

        // ------------------------------------------------------------------ SL's presets

        /// <summary>SL "Muzzle" / "shock ball": a flickering blue electric ball.</summary>
        internal static Spec ShockBall(Color c, float size, float rate) => new Spec
        { tex = "fx_shockball", lifeMin = 0.3f, lifeMax = 0.5f, sizeMin = size * 0.75f, sizeMax = size, colorA = c, rate = rate, loop = rate > 0f, shrink = true, sphere = true, radius = 0.0001f };

        /// <summary>SL "lightning sheet": random bolts from a 5x5 sheet.</summary>
        internal static Spec Lightning(Color c, float size, float rate, float radius) => new Spec
        { tex = "fx_lightning", tiles = 5, lifeMin = 0.12f, lifeMax = 0.25f, sizeMin = size * 0.7f, sizeMax = size, colorA = c, rate = rate, loop = rate > 0f, sphere = true, radius = radius };

        /// <summary>SL "glow particles inward": stars drawn in towards the emitter while it charges.</summary>
        internal static Spec Inward(Color c, float radius) => new Spec
        { tex = "fx_star", lifeMin = 0.6f, lifeMax = 0.8f, speedMin = -radius * 1.6f, speedMax = -radius * 1.1f, sizeMin = 0.03f, sizeMax = 0.06f, colorA = c, colorB = Color.white, rate = 30f, loop = true, sphere = true, radius = radius, shrink = true };

        /// <summary>SL "burst sparks": stretched shards thrown out.</summary>
        internal static Spec Sparks(Color c, int count, float speed) => new Spec
        { tex = "fx_spark", lifeMin = 0.3f, lifeMax = 0.6f, speedMin = speed * 0.3f, speedMax = speed, sizeMin = 0.02f, sizeMax = 0.05f, colorA = c, colorB = Color.white, burst = count, gravity = 0.4f, world = true, stretch = true, stretchVel = 0.05f, stretchLen = 1f, radius = 0.05f, angle = 50f, shrink = true };

        /// <summary>SL "star" flash.</summary>
        internal static Spec Flash(Color c, float size) => new Spec
        { tex = "fx_quadstar", lifeMin = 0.15f, lifeMax = 0.25f, sizeMin = size, sizeMax = size * 1.2f, colorA = c, burst = 1, sphere = true, radius = 0.0001f, shrink = true };

        /// <summary>SL "Arc Main Beam": fast glowing bolts with jagged trails, down the beam.</summary>
        internal static Spec Arcs(Color c) => new Spec
        { tex = "fx_glow", trailTex = "fx_trail", lifeMin = 0.5f, lifeMax = 0.7f, speedMin = 18f, speedMax = 22f, sizeMin = 0.06f, sizeMax = 0.1f, colorA = c, colorB = new Color(0.37f, 0.35f, 1f), rate = 26f, loop = true, world = true, radius = 0.05f, angle = 0.6f, noise = true };
    }

    /// <summary>Logs once, the first time an effect has been playing a moment, whether it is actually being drawn.</summary>
    internal class FxProbe : MonoBehaviour
    {
        ParticleSystem ps; ParticleSystemRenderer r; float playing;
        void Awake() { ps = GetComponent<ParticleSystem>(); r = GetComponent<ParticleSystemRenderer>(); }
        void Update()
        {
            if (!ps || !r) { Destroy(this); return; }
            if (!ps.isPlaying || ps.particleCount == 0) return;
            if ((playing += Time.deltaTime) < 0.3f) return;
            var m = r.sharedMaterial;
            var cam = Camera.main;
            Plugin.Log.LogDebug($"[FX] {name}: {ps.particleCount} particles, drawn {r.isVisible}, layer {LayerMask.LayerToName(gameObject.layer)}" +
                $" (camera sees it: {(cam ? ((cam.cullingMask >> gameObject.layer) & 1) == 1 : false)}), size {ps.main.startSize.constantMax:0.00}," +
                $" scale {transform.lossyScale.x:0.00}, material {(m ? m.name : "none")} / {(m && m.shader ? m.shader.name + (m.shader.isSupported ? "" : " UNSUPPORTED") : "-")}, at {transform.position}");
            Destroy(this);
        }
    }
}
