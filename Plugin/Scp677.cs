using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-677, the unpredictable pogo stick. Loot. Hold it and press [E] to hop on. It bounces on its own; you steer
    /// by leaning it with WASD, and you go the way it leans. Lean too far and you're thrown off. How high each bounce
    /// goes is up to the stick: mostly hops, sometimes much more. Hold jump as it lands for a bigger one.
    /// [E] again to hop off. The rider's own game does the bouncing and sends the lean, so the host can tilt the stick.
    /// </summary>
    internal class Scp677 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp677" };
        static AudioClip boing, thud;
        PlayerAvatar rider;           // every game
        static Scp677 riding;          // the stick the local player is on
        float getOffCooldown;
        // The rider's game: the lean (a horizontal vector: tan of the angle, toward where it leans), and the landing.
        Vector3 lean, leanVel; float squash = -1f, squashTime = 0.14f, landVy, leanSent; bool thrown;
        float strength = -1f;   // this stick's own springiness (host rolls it; riders are told it), 0.5 to 2
        // Every game: the lean as last sent (the host tilts the stick by it) and how far the spring is pressed.
        Vector3 shownLean; float shownSquash;
        const float Peg = 0.3f, SquashTime = 0.14f, MaxLean = 0.84f;   // footpegs 0.3 m up the stick; thrown off past ~38 degrees
        Collider[] cols;

        protected override string Hint => Build.UseTag("SCP-677");

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-677", Build.MediumLoot, Parts, ValuableVolume.Type.Tall,
                Plugin.PogoValueMin.Value, Plugin.PogoValueMax.Value);
            go.AddComponent<Scp677>();
            Build.RegisterLoot(go, Plugin.PogoInLevels.Value);
        }

        protected override void Awake()
        {
            base.Awake();
            cols = GetComponentsInChildren<Collider>(true);
        }

        // ------------------------------------------------------------------ getting on and off

        protected override void HostWork(PlayerAvatar p)
        {
            if (rider || !physGrabObject) return;
            if (strength < 0f)
            {
                // Every stick is different: mostly ordinary, some soft, some terrifyingly stiff.
                float r = Random.value;
                strength = r < 0.2f ? Random.Range(0.5f, 0.8f) : r < 0.75f ? Random.Range(0.8f, 1.3f) : r < 0.95f ? Random.Range(1.3f, 1.7f) : Random.Range(1.7f, 2.2f);
            }
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RideRPC), RpcTarget.All, p.photonView.ViewID, strength);
            else RideRPC(p.photonView.ViewID, strength);
        }

        [PunRPC]
        public void RideRPC(int viewID, float spring, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (spring > 0f) strength = spring;
            rider = viewID == 0 ? null : SemiFunc.PlayerAvatarGetFromPhotonID(viewID);
            Ghost(rider);
            if (rider && rider.isLocal)
            {
                riding = this; getOffCooldown = 0.6f; lean = leanVel = Vector3.zero; squash = -1f; thrown = false;
                if (rider.physGrabber) rider.physGrabber.ReleaseObject(photonView.ViewID, 0.5f);
            }
            else if (riding == this) riding = null;
        }

        [PunRPC]
        public void GetOffRPC(bool wasThrown, Vector3 vel, PhotonMessageInfo info = default)
        {
            if (!IsHost || !rider) return;
            if (SemiFunc.IsMultiplayer() && rider.photonView.Owner != info.Sender) return;   // only the rider can get off
            HostGetOff(wasThrown, vel);
        }

        void HostGetOff(bool wasThrown = false, Vector3 vel = default)
        {
            Vector3 at = rider ? rider.transform.position + rider.transform.forward * 0.5f + Vector3.up * 0.1f : transform.position;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RideRPC), RpcTarget.All, 0, 0f);
            else RideRPC(0, 0f);
            if (!physGrabObject) return;
            if (wasThrown) StartCoroutine(Flop(vel));   // it goes flying where it was, the way a dropped pogo stick does
            else physGrabObject.Teleport(at, Quaternion.identity);
        }

        /// <summary>Host: once it's a loose object again, it keeps the rider's speed and cartwheels away.</summary>
        System.Collections.IEnumerator Flop(Vector3 vel)
        {
            var rb = physGrabObject.rb;
            for (float t = 0f; t < 0.5f && rb && rb.isKinematic; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
            if (!rb || rb.isKinematic) yield break;
            rb.linearVelocity = vel + Random.insideUnitSphere * 2f + Vector3.up * 2f;
            rb.angularVelocity = Random.onUnitSphere * Random.Range(6f, 12f);
        }

        /// <summary>While ridden it doesn't bump into anything (it would shove the rider about), but can still be seen.</summary>
        void Ghost(bool on)
        {
            foreach (var c in cols) if (c && !c.isTrigger) c.excludeLayers = on ? ~0 : 0;
        }

        // ------------------------------------------------------------------ every frame

        protected override void Update()
        {
            base.Update();
            if (riding != this) return;
            if (getOffCooldown > 0f) getOffCooldown -= Time.deltaTime;
            if (ItemInfoUI.instance && UseItem.ShowingNow == null)
                ItemInfoUI.instance.ItemInfoText(null, Build.UseTag("SCP-677"));
            // Send the lean so everyone sees the stick tilt.
            if ((leanSent -= Time.deltaTime) <= 0f)
            {
                leanSent = 0.07f;
                float sq = squash >= 0f ? Mathf.Sin(Mathf.Clamp01(squash / squashTime) * Mathf.PI) : 0f;
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(LeanRPC), RpcTarget.Others, lean, sq);
                shownLean = lean; shownSquash = sq;
            }
            var pc = PlayerController.instance;
            bool fell = !rider || rider.isDisabled || (rider.tumble && rider.isTumbling);
            if (fell || (getOffCooldown <= 0f && pc && SemiFunc.InputDown(InputKey.Interact)))
            {
                getOffCooldown = 1f;
                Vector3 vel = pc && pc.rb ? pc.rb.linearVelocity : Vector3.zero;
                bool wasThrown = thrown || fell;
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(GetOffRPC), RpcTarget.MasterClient, wasThrown, vel);
                else GetOffRPC(wasThrown, vel);
                riding = null;
            }
        }

        void FixedUpdate()
        {
            if (!IsHost || !physGrabObject || !physGrabObject.rb) return;
            if (rider && (rider.isDisabled || !rider.gameObject.activeInHierarchy)) { HostGetOff(); return; }
            if (!rider) return;
            // Under the rider's feet, upright, turned the way they face.
            physGrabObject.OverrideKinematic(0.2f);
            physGrabObject.OverrideIndestructible(0.5f);
            // Tilted by the rider's lean, the pegs at their feet, the spring pressed in as it lands.
            Vector3 look = rider.transform.forward; look.y = 0f;
            var yaw = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward);
            Vector3 axis = (Vector3.up + shownLean).normalized;
            var rot = Quaternion.FromToRotation(Vector3.up, axis) * yaw;
            Vector3 feet = rider.transform.position + yaw * new Vector3(0f, 0f, 0.1f);
            physGrabObject.rb.MovePosition(feet - axis * (Peg - 0.1f * shownSquash));
            physGrabObject.rb.MoveRotation(rot);
        }

        void OnDisable() { if (riding == this) riding = null; }

        [PunRPC]
        public void LeanRPC(Vector3 l, float sq, PhotonMessageInfo info = default)
        {
            if (SemiFunc.IsMultiplayer() && (!rider || rider.photonView.Owner != info.Sender)) return;
            shownLean = Vector3.ClampMagnitude(new Vector3(l.x, 0f, l.z), 1f); shownSquash = Mathf.Clamp01(sq);
        }

        // ------------------------------------------------------------------ bouncing (the rider's game)

        /// <summary>How fast a bounce leaves the ground: mostly ordinary hops, sometimes big, now and then enormous.</summary>
        static float BounceSpeed(bool jump)
        {
            float r = Random.value, mult = Plugin.PogoBounce.Value * (jump ? 1.6f : 1f);
            float h = r < 0.45f ? Random.Range(0.4f, 1.2f) : r < 0.75f ? Random.Range(1.2f, 3f) : r < 0.92f ? Random.Range(3f, 7f)
                    : r < 0.985f ? Random.Range(7f, 14f) : Random.Range(14f, 25f);
            return Mathf.Sqrt(2f * 20f * h * mult);   // the game's gravity is 20
        }

        /// <summary>The rider can't walk while on the stick: the stick does the moving.</summary>
        [HarmonyPatch(typeof(PlayerController), "FixedUpdate")]
        internal static class NoWalkPatch
        {
            [HarmonyPrefix]
            static void Before(PlayerController __instance)
            {
                if (riding && __instance == PlayerController.instance) __instance.InputDisable(0.1f);
            }
        }

        [HarmonyPatch(typeof(PlayerController), "FixedUpdate")]
        internal static class BouncePatch
        {
            [HarmonyPostfix]
            static void After(PlayerController __instance)
            {
                var s = riding;
                if (!s || __instance != PlayerController.instance || !__instance.rb || __instance.rb.isKinematic) return;
                var cc = __instance.CollisionController;
                if (!cc) return;
                s.Step(__instance, cc, Time.fixedDeltaTime);
            }
        }

        /// <summary>The rider's game, every physics step: lean, fall, land, spring.</summary>
        void Step(PlayerController pc, PlayerCollisionController cc, float dt)
        {
            var rb = pc.rb;
            cc.fallDistance = 0f;   // no hard landings while on the stick
            // Lean with WASD, relative to where you look. Past MaxLean you're off.
            var cam = Camera.main ? Camera.main.transform : pc.transform;
            Vector3 fwd = cam.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 input = fwd * SemiFunc.InputMovementY() + right * SemiFunc.InputMovementX();
            // WASD sets the lean you're aiming for and the stick follows it quickly. It never stands itself up: let go and it
            // falls the way it's leaning, so balancing is the rider's job. Hard landings knock it about.
            Vector3 want = Vector3.ClampMagnitude(input, 1f) * 0.45f;
            float tip = squash >= 0f ? 0.9f : 0.3f;
            if (input.sqrMagnitude > 0.01f) leanVel += (want - lean) * 16f * dt;
            else
            {
                // Hands off, it tips: from dead upright it picks a side, and the further over it is the faster it goes.
                tip = squash >= 0f ? 9f : 5f;
                if (lean.sqrMagnitude < 0.0004f) leanVel += new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 3f * dt;
            }
            leanVel += lean * tip * dt;
            leanVel -= leanVel * 6f * dt;
            lean += leanVel * dt;
            if (lean.magnitude > MaxLean) { ThrowOff(); return; }
            Vector3 axis = (Vector3.up + lean).normalized;

            Vector3 v = rb.linearVelocity;
            if (cc.Grounded) v.y -= 20f * dt;
            if (squash < 0f) v += Vector3.ClampMagnitude(input, 1f) * 2.5f * dt;   // a little steering in the air too   // the game only pulls you down while you're off the ground
            if (squash < 0f)
            {
                // In the air: does the tip reach the floor?
                if (v.y < 0f && Physics.Raycast(pc.transform.position + axis * 0.3f, -axis, out var hit, 0.3f + Peg + 0.05f,
                        SemiFunc.LayerMaskGetVisionObstruct(), QueryTriggerInteraction.Ignore) && hit.distance - 0.3f <= Peg)
                {
                    squash = 0f; landVy = v.y;
                    squashTime = Mathf.Clamp(0.1f + 0.012f * -landVy, 0.1f, 0.32f);   // harder landings press the spring longer
                    // Every landing knocks it, and you, about: harder ones far more.
                    // Soft landings barely nudge it; only big drops can throw you off.
                    float jolt = Mathf.Max(0f, 0.035f * (-landVy - 8f)) * Mathf.Sqrt(Mathf.Max(0.5f, strength));
                    leanVel += new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * jolt * 3f;
                    v += new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * jolt;
                    if (GameDirector.instance) GameDirector.instance.CameraImpact.ShakeDistance(Mathf.Clamp(-landVy * 0.25f, 0.5f, 4f), 1f, 6f, pc.transform.position, 0.1f);
                    if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(BoingRPC), RpcTarget.All, 0f);
                    else BoingRPC(0f);
                }
            }
            if (squash >= 0f)
            {
                // Pressing the spring: you sink and slow, then it throws you off along the stick.
                squash += dt;
                float k = squash / squashTime;
                v = new Vector3(v.x * 0.7f, Mathf.Lerp(landVy, 0f, k) + 20f * dt, v.z * 0.7f);   // cancel the game's pull while pressed
                if (k >= 1f)
                {
                    squash = -1f;
                    float up = BounceSpeed(SemiFunc.InputHold(InputKey.Jump)) * Mathf.Sqrt(Mathf.Max(0.3f, strength));
                    v = axis * up;
                    cc.GroundedDisableTimer = 0.15f;
                    if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(BoingRPC), RpcTarget.All, up);
                    else BoingRPC(up);
                }
            }
            rb.linearVelocity = v;
        }

        void ThrowOff()
        {
            var me = rider;
            squash = -1f; thrown = true;
            if (me && me.tumble)
            {
                me.tumble.TumbleRequest(true, false);
                me.tumble.TumbleOverrideTime(1.5f);
                me.tumble.TumbleForce(lean.normalized * (6f + leanVel.magnitude * 4f) + Vector3.up * 3f);
            }
            lean = leanVel = Vector3.zero;
        }

        [PunRPC]
        public void BoingRPC(float speed, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info) && SemiFunc.IsMultiplayer() && (!rider || rider.photonView.Owner != info.Sender)) return;
            if (!boing) { boing = Boing(); thud = Thud(); }
            if (speed <= 0f) SlAssets.Play(thud, transform.position, null, 0.6f, 12f);   // the tip hitting the floor
            else SlAssets.Play(boing, transform.position, null, Mathf.Clamp(0.4f + speed * 0.04f, 0.4f, 0.9f), 14f);
        }

        /// <summary>The rubber tip hitting the floor and the spring creaking in.</summary>
        static AudioClip Thud()
        {
            int rate = 24000, n = (int)(rate * 0.18f);
            var d = new float[n]; var rng = new System.Random(677);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.8f + ((float)rng.NextDouble() * 2f - 1f) * 0.25f) * Mathf.Exp(-t * 28f)
                     + Mathf.Sin(2f * Mathf.PI * 900f * t) * 0.08f * Mathf.Exp(-t * 15f);
            }
            var c = AudioClip.Create("SCP-677 thud", n, 1, rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>A spring: a quick falling twang.</summary>
        static AudioClip Boing()
        {
            int rate = 24000, n = (int)(rate * 0.35f);
            var d = new float[n]; float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = 520f * Mathf.Exp(-t * 4f) + 140f;
                ph += 2f * Mathf.PI * f / rate;
                float wob = 1f + 0.25f * Mathf.Sin(2f * Mathf.PI * 30f * t);
                d[i] = Mathf.Sin(ph) * Mathf.Sin(ph * 0.5f + 0.3f) * Mathf.Exp(-t * 9f) * wob * 0.7f;
            }
            var c = AudioClip.Create("SCP-677 boing", n, 1, rate, false); c.SetData(d, 0); return c;
        }
    }
}
