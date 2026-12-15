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
        static AudioClip hiss, launch, bang, motor, whistle;
        bool lit, flying, done;
        float flightTime, burnLeft = -1f;   // flightTime: host; burnLeft: every game, motor time left
        Transform tail;
        ParticleSystem sparks, fuseSmoke, fire, core, smoke;
        Light glow;
        AudioSource fuseLoop;
        AudioSource roar;
        const float Burn = 1.6f, Thrust = 38f;

        protected override string Hint => lit ? "SCP-1068" : Build.UseTag("SCP-1068");
        protected override bool Usable => !lit;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-1068", Build.MediumLoot, Parts, ValuableVolume.Type.Tall,
                Plugin.NukeValueMin.Value, Plugin.NukeValueMax.Value);
            Build.Feel(go, null, null, "Plastic Medium");   // a model rocket: a plastic and card tube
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
            if (!hiss) hiss = SlAssets.LoadSound("scp1068_fuse");   // a real firework fuse (CC0, Joblez on Freesound)
            fuseLoop = SlAssets.Loop(hiss, transform, 0.5f, 12f);
            sparks = SlFx.Make(transform, "SCP-1068 Fuse", new SlFx.Spec
            {
                tex = "fx_spark", lifeMin = 0.2f, lifeMax = 0.5f, speedMin = 0.8f, speedMax = 2.8f, sizeMin = 0.02f, sizeMax = 0.05f,
                colorA = new Color(1f, 0.7f, 0.3f), colorB = Color.white, rate = 140f, loop = true, world = true, stretch = true, stretchVel = 0.05f,
                stretchLen = 1f, radius = 0.01f, angle = 60f, shrink = true, gravity = 0.5f,
            });
            // Everything comes out of the nozzle: the tail's forward is the rocket's own down.
            tail = new GameObject("SCP-1068 Tail").transform;
            tail.SetParent(transform, false);
            tail.localPosition = new Vector3(0f, 0.01f, 0f); tail.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sparks.transform.SetParent(tail, false);
            sparks.transform.localPosition = Vector3.zero; sparks.transform.localRotation = Quaternion.identity;
            sparks.Play(true);
            fuseSmoke = SlFx.Make(tail, "SCP-1068 Fuse Smoke", new SlFx.Spec
            {
                tex = "fx_smoketrail", lifeMin = 0.7f, lifeMax = 1.3f, speedMin = 0.2f, speedMax = 0.7f, sizeMin = 0.1f, sizeMax = 0.25f,
                colorA = new Color(0.4f, 0.38f, 0.35f, 0.5f), rate = 22f, loop = true, world = true, radius = 0.03f, angle = 40f, grow = true, gravity = -0.05f,
            });
            glow = SlFx.Glow(tail, new Color(1f, 0.6f, 0.25f), 4f);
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
            if (!launch) { launch = SlAssets.LoadSound("scp1068_launch"); motor = SlAssets.LoadSound("scp1068_motor"); whistle = SlAssets.LoadSound("scp1068_whistle"); }   // a real bottle rocket and fuse (CC0, Freesound)
            if (fuseLoop) Destroy(fuseLoop.gameObject);
            SlAssets.Play(launch, transform.position, transform, 0.9f, 25f);
            SlAssets.Play(whistle, transform.position, transform, 0.6f, 35f);
            roar = SlAssets.Loop(motor, transform, 0.6f, 25f);
            if (roar) roar.pitch = 0.7f;   // the fuse's sizzle, lower and louder: the motor
            SlFx.Set(sparks, false); SlFx.Set(fuseSmoke, false);
            Ignite();
            burnLeft = Burn;
            // The flame moves with the rocket (left in the world, it fell behind as the rocket shot off and never looked
            // attached); the smoke stays where it was made, as a trail.
            if (!tail) return;
            fire = SlFx.Make(tail, "SCP-1068 Exhaust", new SlFx.Spec
            {
                tex = SlFx.RepoFire, lifeMin = 0.12f, lifeMax = 0.24f, speedMin = 3.5f, speedMax = 6f, sizeMin = 0.2f, sizeMax = 0.36f,
                colorA = new Color(1f, 0.42f, 0.08f), colorB = new Color(1f, 0.7f, 0.25f), rate = 150f, loop = true, radius = 0.02f, angle = 5f, shrink = true,
            });
            core = SlFx.Make(tail, "SCP-1068 Exhaust Core", new SlFx.Spec
            {
                tex = "fx_glow", lifeMin = 0.06f, lifeMax = 0.12f, speedMin = 2f, speedMax = 4f, sizeMin = 0.08f, sizeMax = 0.14f,
                colorA = new Color(1f, 0.95f, 0.75f), rate = 120f, loop = true, radius = 0.01f, angle = 3f, shrink = true,
            });
            smoke = SlFx.Make(tail, "SCP-1068 Smoke", new SlFx.Spec
            {
                tex = "fx_glow", lifeMin = 0.9f, lifeMax = 1.6f, speedMin = 0.5f, speedMax = 1.5f, sizeMin = 0.25f, sizeMax = 0.5f,
                colorA = new Color(0.35f, 0.33f, 0.3f, 0.6f), colorB = new Color(0.25f, 0.24f, 0.22f, 0.5f), rate = 110f, loop = true, world = true, radius = 0.03f, angle = 15f, grow = true, gravity = -0.03f,
            });
            if (glow) { glow.range = 7f; glow.intensity = 3f; }
        }

        /// <summary>The motor catching: a flash, a kick of flame and sparks, and smoke rolling out across the floor.</summary>
        void Ignite()
        {
            Vector3 at = transform.TransformPoint(new Vector3(0f, 0.02f, 0f));
            var fireball = new SlFx.Spec
            {
                tex = SlFx.RepoFire, lifeMin = 0.25f, lifeMax = 0.5f, speedMin = 1.5f, speedMax = 4.5f, sizeMin = 0.3f, sizeMax = 0.7f,
                colorA = new Color(1f, 0.4f, 0.08f), colorB = new Color(1f, 0.7f, 0.25f), burst = 26, world = true, radius = 0.05f, angle = 50f, grow = true,
            };
            var cloud = new SlFx.Spec
            {
                tex = "fx_smoketrail", lifeMin = 1.2f, lifeMax = 2.4f, speedMin = 0.8f, speedMax = 2.6f, sizeMin = 0.5f, sizeMax = 1.1f,
                colorA = new Color(0.4f, 0.38f, 0.35f, 0.6f), colorB = new Color(0.28f, 0.27f, 0.25f, 0.5f), burst = 34, world = true, radius = 0.1f, angle = 80f, grow = true, gravity = -0.02f,
            };
            SlFx.Burst(at, Quaternion.LookRotation(-transform.up), 3f, ("SCP-1068 Ignition", fireball), ("SCP-1068 Ignition Smoke", cloud),
                ("SCP-1068 Ignition Flash", SlFx.Flash(new Color(1f, 0.8f, 0.5f), 1.6f)), ("SCP-1068 Ignition Sparks", SlFx.Sparks(new Color(1f, 0.75f, 0.35f), 45, 7f)));
            if (GameDirector.instance) GameDirector.instance.CameraImpact.ShakeDistance(3f, 1f, 8f, at, 0.2f);
        }

        protected override void Update()
        {
            base.Update();
            if (lit && burnLeft < 0f && fuseLoop && glow) glow.intensity = 1.2f + Random.value;   // the fuse's flicker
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
            if (!bang) bang = SlAssets.LoadSound("scp1068_bang");   // a real big firecracker (CC0, Kinoton on Freesound)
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
    }
}
