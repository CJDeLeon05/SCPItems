using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-1068, the harmless nuke: a model rocket marked ATOM BUSTER. Loot, worth money as it is. Light the fuse
    /// ([E] while holding it) and a few seconds later it takes off, then goes off like an atom bomb: a blinding flash,
    /// a huge bang and a pulse that puts the lights out. It hurts no one, but monsters close by are dazzled and lose
    /// whoever they were after, and the whole level hears it. The rocket is gone afterwards.
    /// </summary>
    internal class Scp1068 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp1068" };
        static AudioClip hiss, launch, bang, motor;
        bool lit, flying, done;
        float flightTime, burnLeft = -1f;   // flightTime: host; burnLeft: every game, motor time left
        ParticleSystem sparks, fire, core, smoke;
        Light glow;
        AudioSource roar;
        const float Burn = 1.6f, Thrust = 38f;

        protected override string Hint => lit ? "SCP-1068: the fuse is lit!" : Build.UseTag("SCP-1068");
        protected override bool Usable => !lit;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-1068", Build.MediumLoot, Parts, ValuableVolume.Type.Tall,
                Plugin.NukeValueMin.Value, Plugin.NukeValueMax.Value);
            var grenade = Resources.Load<GameObject>("Items/Item Grenade Explosive");
            var boom = grenade ? grenade.GetComponent<ParticleScriptExplosion>() : null;
            if (boom) go.AddComponent<ParticleScriptExplosion>().explosionPreset = boom.explosionPreset;
            go.AddComponent<Scp1068>();
            Build.RegisterLoot(go, Plugin.NukeInLevels.Value);
        }

        protected override void HostWork(PlayerAvatar p)
        {
            if (lit || !SemiFunc.RunIsLevel()) return;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(LightRPC), RpcTarget.All);
            else LightRPC();
            StartCoroutine(Countdown());
        }

        [PunRPC]
        public void LightRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info) || lit) return;
            lit = true;
            if (!hiss) hiss = Hiss();
            SlAssets.Play(hiss, transform.position, transform, 0.6f, 12f);
            sparks = SlFx.Make(transform, "SCP-1068 Fuse", new SlFx.Spec
            {
                tex = "fx_spark", lifeMin = 0.15f, lifeMax = 0.3f, speedMin = 0.5f, speedMax = 1.5f, sizeMin = 0.01f, sizeMax = 0.025f,
                colorA = new Color(1f, 0.7f, 0.3f), colorB = Color.white, rate = 60f, loop = true, world = true, stretch = true, stretchVel = 0.05f,
                stretchLen = 1f, radius = 0.01f, angle = 60f, shrink = true, gravity = 0.5f,
            });
            sparks.transform.localPosition = new Vector3(0.05f, 0.04f, 0f);
            sparks.transform.localRotation = Quaternion.Euler(0f, 0f, -65f);
            sparks.Play(true);
        }

        /// <summary>Host: the fuse burns down, then off it goes.</summary>
        IEnumerator Countdown()
        {
            yield return new WaitForSeconds(Plugin.NukeFuse.Value);
            if (!physGrabObject || done) yield break;
            foreach (var g in physGrabObject.playerGrabbing.ToArray())
                if (g && g.playerAvatar) g.playerAvatar.physGrabber.OverrideGrabRelease(photonView.ViewID, 1f);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(LaunchRPC), RpcTarget.All);
            else LaunchRPC();
            flying = true; flightTime = 0f;
            physGrabObject.OverrideIndestructible(4f);
        }

        void FixedUpdate()
        {
            if (!flying || !IsHost || !physGrabObject || done) return;
            var rb = physGrabObject.rb;
            physGrabObject.OverrideIndestructible(0.5f);
            flightTime += Time.fixedDeltaTime;
            Vector3 v = rb.linearVelocity;
            if (flightTime < Burn)
            {
                // The motor pushes along the rocket, whichever way it's pointing: laid on its side, it goes sideways.
                rb.AddForce(transform.up * Thrust, ForceMode.Acceleration);
                rb.AddTorque(Random.insideUnitSphere * 0.6f, ForceMode.Acceleration);   // a model rocket's wobble
            }
            // The fins turn its nose into the wind once it's moving.
            if (v.magnitude > 3f) rb.AddTorque(Vector3.Cross(transform.up, v.normalized) * 14f - rb.angularVelocity * 2f, ForceMode.Acceleration);
            rb.linearVelocity = Vector3.ClampMagnitude(rb.linearVelocity, 28f);
            // Goes off once it stops climbing after the motor burns out, when it hits something, or after 3.5 s whatever happens.
            bool hit = flightTime > 0.25f && v.sqrMagnitude > 1f && Physics.Raycast(rb.position, v.normalized, 0.5f + v.magnitude * Time.fixedDeltaTime,
                LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);
            bool apex = flightTime > Burn && v.y < 0.5f;
            if (hit || apex || flightTime > 3.5f) Detonate();
        }

        void Detonate()
        {
            done = true; flying = false;
            Vector3 at = physGrabObject ? physGrabObject.centerPoint : transform.position;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(BoomRPC), RpcTarget.All, at);
            else BoomRPC(at);
            Dazzle(at);
            StartCoroutine(Gone());
        }

        IEnumerator Gone()
        {
            yield return new WaitForSeconds(0.2f);
            if (physGrabObject) physGrabObject.DestroyPhysGrabObject();
        }

        /// <summary>Host: monsters that can see the flash lose whoever they were after and are stunned a moment.</summary>
        static void Dazzle(Vector3 at)
        {
            GhostBulb.HostConfuse(at, Plugin.NukeRadius.Value);
            var dir = EnemyDirector.instance;
            if (!dir || dir.enemiesSpawned == null) return;
            foreach (var parent in dir.enemiesSpawned)
            {
                var e = parent ? parent.Enemy : null;
                if (!e || !e.CenterTransform) continue;
                Vector3 c = e.CenterTransform.position;
                if (Vector3.Distance(c, at) > Plugin.NukeRadius.Value) continue;
                if (Physics.Linecast(at, c, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue;
                if (e.HasStateStunned && e.StateStunned) e.StateStunned.Set(Plugin.NukeStun.Value);
            }
        }

        [PunRPC]
        public void LaunchRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (!launch) { launch = SlAssets.LoadSound("scp1068_launch"); motor = Motor(); }   // a real bottle rocket (CC0, Duesenbert on Freesound)
            SlAssets.Play(launch, transform.position, transform, 0.9f, 25f);
            roar = SlAssets.Loop(motor, transform, 0.45f, 25f);
            if (sparks) SlFx.Set(sparks, false);
            burnLeft = Burn;
            // The exhaust, out of the tail (the rocket's -y).
            var tail = new GameObject("SCP-1068 Exhaust").transform;
            tail.SetParent(transform, false);
            tail.localPosition = new Vector3(0f, 0.02f, 0f); tail.localRotation = Quaternion.Euler(90f, 0f, 0f);
            fire = SlFx.Make(tail, "SCP-1068 Exhaust", new SlFx.Spec
            {
                tex = "fx_glow", lifeMin = 0.12f, lifeMax = 0.25f, speedMin = 4f, speedMax = 7f, sizeMin = 0.14f, sizeMax = 0.28f,
                colorA = new Color(1f, 0.45f, 0.08f), colorB = new Color(1f, 0.75f, 0.3f), rate = 180f, loop = true, world = true, radius = 0.02f, angle = 8f, grow = true,
            });
            core = SlFx.Make(tail, "SCP-1068 Exhaust Core", new SlFx.Spec
            {
                tex = "fx_glow", lifeMin = 0.06f, lifeMax = 0.12f, speedMin = 2f, speedMax = 4f, sizeMin = 0.08f, sizeMax = 0.14f,
                colorA = new Color(1f, 0.95f, 0.75f), rate = 120f, loop = true, world = true, radius = 0.01f, angle = 4f, shrink = true,
            });
            smoke = SlFx.Make(tail, "SCP-1068 Smoke", new SlFx.Spec
            {
                tex = "fx_glow", lifeMin = 0.9f, lifeMax = 1.6f, speedMin = 0.5f, speedMax = 1.5f, sizeMin = 0.25f, sizeMax = 0.5f,
                colorA = new Color(0.35f, 0.33f, 0.3f, 0.6f), colorB = new Color(0.25f, 0.24f, 0.22f, 0.5f), rate = 70f, loop = true, world = true, radius = 0.03f, angle = 15f, grow = true, gravity = -0.03f,
            });
            glow = SlFx.Glow(tail, new Color(1f, 0.55f, 0.2f), 6f);
            glow.intensity = 3f;
        }

        protected override void Update()
        {
            base.Update();
            if (burnLeft < 0f) return;
            burnLeft -= Time.deltaTime;
            if (glow) glow.intensity = burnLeft > 0f ? 2.5f + Random.value : 0f;
            if (burnLeft > 0f) return;
            burnLeft = -1f;
            SlFx.Set(fire, false); SlFx.Set(core, false);   // the smoke trails off a moment longer
            StartCoroutine(StopSmoke());
            if (roar) Destroy(roar.gameObject, 0.1f);
        }

        IEnumerator StopSmoke() { yield return new WaitForSeconds(0.3f); SlFx.Set(smoke, false); }

        [PunRPC]
        public void BoomRPC(Vector3 at, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (!bang) bang = Bang();
            SlAssets.Play(bang, at, null, 1f, 80f);
            var boom = GetComponent<ParticleScriptExplosion>();
            if (boom && boom.explosionPreset) boom.Spawn(at, 1.5f, 0, 0, 0f, onlyParticleEffect: true, disableSound: false, shakeMultiplier: 2f,
                investigateRadius: Plugin.NukeHeard.Value);   // no damage, but everything for miles hears it
            SlFx.Burst(at, Quaternion.identity, 1.5f, ("SCP-1068 Flash", SlFx.Flash(Color.white, 9f)), ("SCP-1068 Sparks", SlFx.Sparks(new Color(1f, 0.9f, 0.6f), 80, 14f)));
            var root = new GameObject("SCP-1068 Light"); root.transform.position = at;
            root.AddComponent<FlashFade>();
            Blackouts.Begin(at, Plugin.NukeRadius.Value * 1.5f, Plugin.NukeDark.Value);
        }

        /// <summary>A blinding white light that fades over a second and a half.</summary>
        class FlashFade : MonoBehaviour
        {
            Light l; float t;
            void Start() { l = SlFx.Glow(transform, Color.white, 40f); l.intensity = 30f; }
            void Update()
            {
                t += Time.deltaTime;
                if (l) l.intensity = 30f * Mathf.Exp(-t * 3f);
                if (t > 1.5f) Destroy(gameObject);
            }
        }

        // ------------------------------------------------------------------ sounds (made here)

        static AudioClip Noise(string name, float seconds, System.Func<float, float, float> shape, float cutoff, int seed)
        {
            int rate = 24000, n = (int)(rate * seconds);
            var d = new float[n]; var rng = new System.Random(seed); float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, w = (float)rng.NextDouble() * 2f - 1f;
                lp += (w - lp) * cutoff; lp2 += (lp - lp2) * cutoff;
                d[i] = Mathf.Clamp(shape(t, lp2), -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>A sputtering fuse.</summary>
        static AudioClip Hiss() => Noise("SCP-1068 fuse", 3f, (t, x) => x * 2.5f * (0.7f + 0.3f * Mathf.PerlinNoise(t * 30f, 0f)), 0.6f, 1068);

        /// <summary>The motor catching and roaring away.</summary>
        static AudioClip Launch() => Noise("SCP-1068 launch", 1.6f, (t, x) => x * 7f * Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-t * 1.2f), 0.18f, 1069);

        /// <summary>The motor burning (loops).</summary>
        static AudioClip Motor() => Noise("SCP-1068 motor", 1f, (t, x) => x * 6f * (0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 23f * t)), 0.25f, 1071);

        /// <summary>The atom bomb: a crack, then a long, deep rumble.</summary>
        static AudioClip Bang() => Noise("SCP-1068 bang", 5f, (t, x) => x * 14f * (t < 0.08f ? 2f : 1f) * Mathf.Exp(-t * 0.8f)
            + Mathf.Sin(2f * Mathf.PI * 38f * t) * 0.5f * Mathf.Exp(-t * 0.9f), 0.05f, 1070);
    }
}
