using UnityEngine;

namespace SCPItems
{
    /// <summary>Micro H.I.D.: SL's charge-up at the emitters, then the shock ball, lightning and arcs down the beam, sparks where it lands.</summary>
    internal class HidFx : MonoBehaviour
    {
        ItemGun gun;
        Transform muzzle;
        ParticleSystem inward, chargeBolts, chargeOrb, ball, bolts, arcs, hitSparks, hitBall;
        Transform hit;
        Light glow, hitGlow;
        Collider[] mine;

        void Start()
        {
            gun = GetComponent<ItemGun>();
            muzzle = gun && gun.gunMuzzle ? gun.gunMuzzle : transform;
            mine = GetComponentsInChildren<Collider>(true);
            var c = SlFx.HidBlue;
            inward = SlFx.Make(muzzle, "charge inward", SlFx.Inward(c, 0.35f));
            chargeBolts = SlFx.Make(muzzle, "charge lightning", SlFx.Lightning(c, 0.35f, 14f, 0.12f));
            chargeOrb = SlFx.Make(muzzle, "charge orb", SlFx.ShockBall(new Color(0.58f, 0.66f, 1f), 0.45f, 14f));
            ball = SlFx.Make(muzzle, "muzzle", SlFx.ShockBall(c, 0.8f, 20f));
            bolts = SlFx.Make(muzzle, "muzzle lightning", SlFx.Lightning(new Color(0.74f, 0.85f, 1f), 0.5f, 18f, 0.15f));
            arcs = SlFx.Make(muzzle, "arcs", SlFx.Arcs(c));
            hit = new GameObject("SL FX H.I.D. hit").transform;
            hit.SetParent(transform, false);
            var sp = SlFx.Sparks(c, 0, 6f); sp.rate = 40f; sp.loop = true;
            hitSparks = SlFx.Make(hit, "hit sparks", sp);
            hitBall = SlFx.Make(hit, "hit ball", SlFx.ShockBall(c, 0.6f, 12f));
            glow = SlFx.Glow(muzzle, c, 4f);
            hitGlow = SlFx.Glow(hit, c, 3f);
            foreach (var ps in new[] { inward, chargeBolts, chargeOrb, ball, bolts, arcs, hitSparks, hitBall }) SlFx.Set(ps, false);
            Plugin.Log.LogDebug($"[FX] H.I.D. effects ready at {muzzle.name} (active {muzzle.gameObject.activeInHierarchy}).");
        }

        string lastState;

        void LateUpdate()
        {
            if (!gun) return;
            string s = gun.stateCurrent.ToString();
            if (s != lastState) { if (s != "Idle") Plugin.Log.LogDebug("[FX] H.I.D. state " + s); lastState = s; }
            bool charging = s == "Buildup", firing = s == "Shooting";
            SlFx.Set(inward, charging); SlFx.Set(chargeBolts, charging); SlFx.Set(chargeOrb, charging);
            SlFx.Set(ball, firing); SlFx.Set(bolts, firing); SlFx.Set(arcs, firing);
            if (glow) glow.intensity = Mathf.MoveTowards(glow.intensity, firing ? 4f : charging ? 1.5f + Mathf.PerlinNoise(Time.time * 20f, 0f) : 0f, Time.deltaTime * 20f);

            bool landed = false;
            if (firing)
            {
                // Where the beam ends: the arcs live only that long, and the sparks fly there.
                float range = Mathf.Max(5f, gun.gunRange), dist = range;
                foreach (var h in Physics.RaycastAll(muzzle.position, muzzle.forward, range, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.distance >= dist || System.Array.IndexOf(mine, h.collider) >= 0) continue;
                    dist = h.distance; landed = true;
                }
                var main = arcs.main;
                main.startLifetime = Mathf.Max(0.05f, dist / 20f);
                hit.position = muzzle.position + muzzle.forward * dist;
                hit.rotation = Quaternion.LookRotation(-muzzle.forward);
            }
            SlFx.Set(hitSparks, landed); SlFx.Set(hitBall, landed);
            if (hitGlow) hitGlow.intensity = Mathf.MoveTowards(hitGlow.intensity, landed ? 3f : 0f, Time.deltaTime * 20f);
        }
    }

    /// <summary>3-X: SL's blue tracer from the muzzle to where it hit, and a burst there.</summary>
    internal class DisruptorFx : MonoBehaviour
    {
        static bool logged;
        void Start()
        {
            var b = GetComponent<ItemGunBullet>();
            if (!b) return;
            Vector3 from = transform.position, to = b.hitPosition;
            if (!logged) { logged = true; Plugin.Log.LogDebug($"[FX] 3-X tracer {from} to {to}, hit {b.bulletHit}."); }
            var c = SlFx.DisruptorBlue;
            // Its own muzzle flash (the handgun's is switched off).
            SlFx.Burst(from, Quaternion.LookRotation(to - from == Vector3.zero ? Vector3.forward : to - from), 1f,
                ("muzzle", SlFx.Flash(new Color(0.6f, 0.85f, 1f), 0.35f)));
            if ((to - from).sqrMagnitude < 0.01f) return;
            FxLine.Make(from, to, "fx_laser", new Color(0f, 0.84f, 1f, 0.9f), 0.16f, 0.35f, 2f);
            FxLine.Make(from, to, "fx_gradient", new Color(0.7f, 0.92f, 1f, 1f), 0.06f, 0.25f, 0f);
            if (!b.bulletHit) return;
            var rot = Quaternion.LookRotation(from - to);
            var ball = SlFx.ShockBall(c, 0.7f, 0f); ball.burst = 2;
            SlFx.Burst(to, rot, 2f,
                ("flash", SlFx.Flash(new Color(0.6f, 0.85f, 1f), 0.9f)),
                ("ball", ball),
                ("sparks", SlFx.Sparks(c, 24, 7f)),
                ("bolts", BoltBurst(c)));
            var l = new GameObject("SL FX 3-X light").AddComponent<Light>();
            l.transform.position = to; l.type = LightType.Point; l.color = c; l.range = 4f; l.intensity = 6f;
            l.gameObject.AddComponent<FxLight>();
        }

        static SlFx.Spec BoltBurst(Color c) { var s = SlFx.Lightning(c, 0.5f, 0f, 0.2f); s.burst = 4; s.lifeMin = 0.15f; s.lifeMax = 0.3f; return s; }
    }

    /// <summary>A straight textured beam that thins and fades out, then removes itself.</summary>
    internal class FxLine : MonoBehaviour
    {
        Material ownMat;   // the tiled copy made above: destroyed with the line
        void OnDestroy() { if (ownMat) Destroy(ownMat); }

        LineRenderer lr; float life, left, width; Color color;

        internal static void Make(Vector3 from, Vector3 to, string tex, Color c, float width, float seconds, float tilePerMetre)
        {
            var go = new GameObject("SL FX line");
            var f = go.AddComponent<FxLine>();
            var lr = f.lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.positionCount = 2;
            lr.SetPosition(0, from); lr.SetPosition(1, to);
            lr.sharedMaterial = SlFx.Mat(tex);
            lr.textureMode = tilePerMetre > 0f ? LineTextureMode.Tile : LineTextureMode.Stretch;
            if (tilePerMetre > 0f) { lr.material.mainTextureScale = new Vector2(tilePerMetre, 1f); f.ownMat = lr.material; }
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 2;
            f.width = width; f.life = f.left = seconds; f.color = c;
            f.Apply(1f);
        }

        void Apply(float k)
        {
            lr.widthMultiplier = width * Mathf.Lerp(0.3f, 1f, k);
            var c = new Color(color.r, color.g, color.b, color.a * k);
            lr.startColor = c; lr.endColor = c;
        }

        void Update()
        {
            left -= Time.deltaTime;
            if (left <= 0f) { Destroy(gameObject); return; }
            Apply(left / life);
        }
    }

    /// <summary>A light that flashes and dies away.</summary>
    internal class FxLight : MonoBehaviour
    {
        Light l;
        void Awake() => l = GetComponent<Light>();
        void Update()
        {
            if (!l) { Destroy(gameObject); return; }
            l.intensity = Mathf.MoveTowards(l.intensity, 0f, Time.deltaTime * 25f);
            if (l.intensity <= 0f) Destroy(gameObject);
        }
    }
}

namespace SCPItems
{
    /// <summary>SCP-018: SL's smoky trail behind the ball while it flies, so you can follow it.</summary>
    internal class BallTrail : UnityEngine.MonoBehaviour
    {
        public float width = 0.1f;
        UnityEngine.TrailRenderer trail;
        PhysGrabObject pgo;
        UnityEngine.Vector3 last;

        void Start()
        {
            pgo = GetComponent<PhysGrabObject>();
            var go = new UnityEngine.GameObject("SL FX 018 trail") { layer = gameObject.layer };
            go.transform.SetParent(transform, false);
            trail = go.AddComponent<UnityEngine.TrailRenderer>();
            trail.time = 0.35f;
            trail.minVertexDistance = 0.04f;
            trail.widthMultiplier = width;
            trail.widthCurve = UnityEngine.AnimationCurve.Linear(0f, 1f, 1f, 0f);
            var g = new UnityEngine.Gradient();
            g.SetKeys(new[] { new UnityEngine.GradientColorKey(UnityEngine.Color.white, 0f), new UnityEngine.GradientColorKey(new UnityEngine.Color(0.8f, 0.8f, 0.8f), 1f) },
                      new[] { new UnityEngine.GradientAlphaKey(1f, 0f), new UnityEngine.GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.textureMode = UnityEngine.LineTextureMode.Stretch;
            trail.sharedMaterial = SmokeMat();
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            last = transform.position;
        }

        void LateUpdate()
        {
            if (!trail) return;
            float dt = UnityEngine.Mathf.Max(UnityEngine.Time.deltaTime, 0.0001f);
            float moved = (transform.position - last).magnitude, speed = moved / dt;
            last = transform.position;
            if (moved > 3f) { trail.Clear(); return; }   // teleported, not flown: no streak across the map
            bool held = pgo && pgo.playerGrabbing.Count > 0;
            // Only in flight (fast and loose), like SL's, which draws as it travels.
            trail.emitting = !held && speed > 2.5f;
            if (trail.emitting && !logged)
            {
                logged = true;
                var m = trail.sharedMaterial;
                Plugin.Log.LogDebug($"SCP-018 trail drawing: material {(m ? m.name : "none")}, shader {(m && m.shader ? m.shader.name : "none")}, " +
                    $"renderer on {trail.enabled && trail.gameObject.activeInHierarchy}, hidden {trail.forceRenderingOff}, width {trail.widthMultiplier:0.000}.");
            }
        }
        static bool logged;
        static UnityEngine.Material smoke;

        /// <summary>Smoke is see-through grey, not glow: the additive glow material the SL weapon effects use makes it all
        /// but vanish, so the trail gets its own plain alpha-blended one.</summary>
        static UnityEngine.Material SmokeMat()
        {
            if (smoke) return smoke;
            var sh = UnityEngine.Shader.Find("Sprites/Default");
            if (!sh) return smoke = SlFx.Mat("fx_smoketrail");
            var t = SlAssets.LoadTexture("fx_smoketrail"); t.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            smoke = new UnityEngine.Material(sh) { name = "SL FX 018 smoke", mainTexture = t, renderQueue = 3000 };
            return smoke;
        }
    }
}
