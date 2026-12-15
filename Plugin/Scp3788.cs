using System.Collections;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-3788, the Titanic Super Soaker. Its tank goes somewhere else: pump it and it fires a long, high-pressure
    /// jet of liquid ammonia. Burns monsters and shoves them (and anything loose) back; other players get knocked
    /// about and stung. Shop item; each press is one blast, one bar of a rechargeable battery.
    /// </summary>
    internal class Scp3788 : UseItem
    {
        internal const string PrefabName = "Item SCP 3788";
        internal static readonly string[] Parts = { "scp3788" };
        const float Scale = 1.2f;
        static AudioClip pump, spray;
        ParticleSystem jet, mist, drops, splash;
        LineRenderer stream;
        const float JetSpeed = 20f, JetGravity = 0.35f;
        PlayerAvatar shooter; float sprayLeft;

        protected override string Label => "SCP-3788";
        protected override float Cooldown => Plugin.SoakerSeconds.Value + 0.4f;

        internal static void BuildAndRegister()
        {
            var go = Build.ShopItem(PrefabName, "SCP-3788", "A huge plastic water gun. It never needs filling, and it isn't water.",
                SemiFunc.itemType.gun, Plugin.SoakerPriceMin.Value, Plugin.SoakerPriceMax.Value, Parts, scale: Scale);
            Build.ShopSlot(go, SemiFunc.itemVolume.medium);
            BatteryGraft.Add(go, Build.Bounds(Parts).size.y * Scale, "SCP-3788", bars: Mathf.Clamp(Plugin.SoakerShots.Value, 1, 10), chargeable: true);
            go.AddComponent<Scp3788>();
            Build.Register(go, "SCP-3788");
        }

        Vector3 Nozzle => transform.TransformPoint(new Vector3(0f, 0.15f, 0.33f) * Scale);

        static Vector3 Look(PlayerAvatar p) =>
            p.isLocal && p.localCamera ? p.localCamera.transform.forward : p.clientCameraRotation * Vector3.forward;

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = 0;
            if (!SemiFunc.RunIsLevel() && !SemiFunc.RunIsShop() && !SemiFunc.RunIsArena()) return false;
            StartCoroutine(HostSpray(player));
            return true;
        }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            if (!pump) { pump = Pump(); spray = SlAssets.LoadSound("scp3788_spray"); }   // a real water gun (CC0, G.M_Isaac on Freesound)
            SlAssets.Play(pump, transform.position, transform, 0.7f, 10f);
            var src = SlAssets.Loop(spray, transform, 0.4f, 14f);
            src.pitch = 1.12f;   // a little lighter and higher than the recording
            Destroy(src.gameObject, Plugin.SoakerSeconds.Value + 0.1f);
            shooter = player; sprayLeft = Plugin.SoakerSeconds.Value;
            if (!jet)
            {
                jet = SlFx.Make(transform, "SCP-3788 Jet", new SlFx.Spec
                {
                    tex = "fx_glow", lifeMin = 0.45f, lifeMax = 0.55f, speedMin = JetSpeed * 0.95f, speedMax = JetSpeed * 1.05f, sizeMin = 0.1f, sizeMax = 0.16f,
                    colorA = new Color(0.7f, 0.85f, 1f, 1f), colorB = new Color(0.85f, 0.95f, 1f, 1f), rate = 320f, loop = true, world = true,
                    stretch = true, stretchVel = 0.02f, stretchLen = 1f, radius = 0.015f, angle = 1.2f, gravity = JetGravity,
                });
                drops = SlFx.Make(transform, "SCP-3788 Drops", new SlFx.Spec
                {
                    tex = "fx_glow", lifeMin = 0.4f, lifeMax = 0.9f, speedMin = 6f, speedMax = 15f, sizeMin = 0.04f, sizeMax = 0.08f,
                    colorA = new Color(0.75f, 0.9f, 1f, 1f), rate = 140f, loop = true, world = true, radius = 0.02f, angle = 6f, gravity = 1f,
                });
                mist = SlFx.Make(transform, "SCP-3788 Mist", new SlFx.Spec
                {
                    tex = "fx_glow", lifeMin = 0.4f, lifeMax = 0.8f, speedMin = 2f, speedMax = 5f, sizeMin = 0.15f, sizeMax = 0.35f,
                    colorA = new Color(0.85f, 0.95f, 1f, 0.5f), rate = 60f, loop = true, world = true, radius = 0.02f, angle = 14f, grow = true, gravity = 0.05f,
                });
                splash = SlFx.Make(null, "SCP-3788 Splash", new SlFx.Spec
                {
                    tex = "fx_glow", lifeMin = 0.35f, lifeMax = 0.7f, speedMin = 1.5f, speedMax = 4.5f, sizeMin = 0.06f, sizeMax = 0.14f,
                    colorA = new Color(0.75f, 0.9f, 1f, 1f), colorB = new Color(0.9f, 1f, 1f, 0.8f), rate = 160f, loop = true, world = true, radius = 0.1f, angle = 55f, gravity = 1.2f,
                });
                splash.transform.SetParent(transform, true);
                var g = new GameObject("SCP-3788 Stream");
                g.transform.SetParent(transform, false);
                stream = g.AddComponent<LineRenderer>();
                stream.useWorldSpace = true; stream.positionCount = 0;
                stream.numCapVertices = 4; stream.numCornerVertices = 2;
                stream.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                stream.material = new Material(Shader.Find("Sprites/Default"));
                stream.startColor = new Color(0.75f, 0.88f, 1f, 0.75f); stream.endColor = new Color(0.85f, 0.95f, 1f, 0.35f);
            }
        }

        protected override void Update()
        {
            base.Update();
            // Held, it points where you look, the way the game's guns do.
            if (physGrabObject)
                foreach (var g in physGrabObject.playerGrabbing)
                    if (g) { g.cameraRelativeGrabbedForward = Vector3.forward; g.cameraRelativeGrabbedUp = Vector3.up; }
            if (!jet) return;
            bool on = sprayLeft > 0f && shooter;
            bool hit = false;
            if (on)
            {
                sprayLeft -= Time.deltaTime;
                Vector3 dir = Look(shooter).normalized;
                var rot = Quaternion.LookRotation(dir);
                jet.transform.SetPositionAndRotation(Nozzle, rot);
                drops.transform.SetPositionAndRotation(Nozzle, rot);
                mist.transform.SetPositionAndRotation(Nozzle, rot);
                hit = Arc(Nozzle, dir, out var at, out var normal);
                if (hit) splash.transform.SetPositionAndRotation(at + normal * 0.03f, Quaternion.LookRotation(normal));
            }
            else if (stream) stream.positionCount = 0;
            SlFx.Set(jet, on); SlFx.Set(drops, on); SlFx.Set(mist, on); SlFx.Set(splash, on && hit);
        }

        static readonly Vector3[] arcPoints = new Vector3[24];

        /// <summary>Every game: the solid stream, a falling arc from the nozzle to whatever it hits first. False if it
        /// reaches its full range without hitting anything.</summary>
        bool Arc(Vector3 from, Vector3 dir, out Vector3 at, out Vector3 normal)
        {
            at = from; normal = -dir;
            int mask = LayerMask.GetMask("Default", "PhysGrabObject", "PhysGrabObjectCart", "Enemy", "Player");
            float reach = Plugin.SoakerRange.Value, step = reach / JetSpeed / (arcPoints.Length - 1);
            Vector3 v = dir * JetSpeed, g = Physics.gravity * JetGravity, p = from;
            int n = 1; arcPoints[0] = from; bool hit = false;
            for (; n < arcPoints.Length; n++)
            {
                Vector3 next = p + v * step + 0.5f * g * step * step;
                v += g * step;
                if (Physics.Linecast(p, next, out var h, mask, QueryTriggerInteraction.Ignore) && !h.collider.GetComponentInParent<Scp3788>())
                { arcPoints[n++] = h.point; at = h.point; normal = h.normal; hit = true; break; }
                arcPoints[n] = next; p = next;
            }
            float wob = 1f + 0.15f * Mathf.Sin(Time.time * 37f);
            stream.startWidth = 0.05f * wob; stream.endWidth = 0.12f * wob;
            stream.positionCount = n;
            for (int i = 0; i < n; i++) stream.SetPosition(i, arcPoints[i]);
            if (!hit) at = arcPoints[n - 1];
            return hit;
        }

        void OnDestroy() { if (stream && stream.sharedMaterial) Destroy(stream.sharedMaterial); if (splash) Destroy(splash.gameObject); }

        /// <summary>Host: whatever the jet is on takes the hit, ten times a second.</summary>
        IEnumerator HostSpray(PlayerAvatar holder)
        {
            float left = Plugin.SoakerSeconds.Value, reach = Plugin.SoakerRange.Value;
            int mask = LayerMask.GetMask("Default", "PhysGrabObject", "PhysGrabObjectCart", "PhysGrabObjectHinge", "Enemy", "Player");
            while (left > 0f && holder && physGrabObject)
            {
                Vector3 from = Nozzle, dir = Look(holder).normalized;
                foreach (var h in Physics.SphereCastAll(from, 0.25f, dir, reach, mask, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<Scp3788>() == this) continue;
                    Enemy en = h.collider.GetComponentInParent<Enemy>();   // (no ?? on Unity objects: a destroyed one isn't null)
                    if (!en) { var er = h.collider.GetComponentInParent<EnemyRigidbody>(); if (er) en = er.enemy; }
                    if (en)
                    {
                        if (en.HasHealth && en.Health) en.Health.Hurt(Mathf.Max(1, Mathf.RoundToInt(Plugin.SoakerDamage.Value * 0.1f)), dir);
                        if (en.Rigidbody && en.Rigidbody.rb) en.Rigidbody.rb.AddForce(dir * 6f, ForceMode.VelocityChange);
                        continue;
                    }
                    var pl = h.collider.GetComponentInParent<PlayerAvatar>();
                    if (pl && pl != holder && !pl.isDisabled)
                    {
                        if (pl.tumble) { pl.tumble.TumbleRequest(true, false); pl.tumble.TumbleOverrideTime(1.5f); pl.tumble.TumbleForce(dir * 8f); }
                        if (Random.value < 0.25f && pl.playerHealth) pl.playerHealth.HurtOther(1, pl.transform.position, false);
                        continue;
                    }
                    var pgo = h.collider.GetComponentInParent<PhysGrabObject>();
                    if (pgo && pgo.rb && !pgo.rb.isKinematic && pgo.playerGrabbing.Count == 0) pgo.rb.AddForce(dir * 3f, ForceMode.VelocityChange);
                    if (h.collider.gameObject.layer == LayerMask.NameToLayer("Default")) break;   // walls stop the jet
                }
                left -= 0.1f;
                yield return new WaitForSeconds(0.1f);
            }
        }

        // ------------------------------------------------------------------ sounds (made here)

        static AudioClip Noise(string name, float seconds, float cutoff, System.Func<float, float, float> shape, int seed)
        {
            int rate = 24000, n = (int)(rate * seconds);
            var d = new float[n]; var rng = new System.Random(seed); float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, w = (float)rng.NextDouble() * 2f - 1f;
                lp += (w - lp) * cutoff;
                d[i] = Mathf.Clamp(shape(t, lp), -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>Two quick plastic pumps.</summary>
        static AudioClip Pump() => Noise("SCP-3788 pump", 0.5f, 0.3f, (t, x) =>
        {
            float a = t % 0.25f;
            return x * 3f * Mathf.Exp(-a * 25f) + Mathf.Sin(2f * Mathf.PI * 180f * a) * Mathf.Exp(-a * 40f) * 0.4f;
        }, 3788);

        /// <summary>A hard, hissing jet (loops).</summary>
        static AudioClip Spray() => Noise("SCP-3788 spray", 1f, 0.7f, (t, x) => x * 1.4f * (0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 13f * t)), 3789);
    }
}
