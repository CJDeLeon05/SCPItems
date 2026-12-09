using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-677, the unpredictable pogo stick. Loot. Hold it and press [E] to hop on: every bounce goes to a random
    /// height, from barely off the floor to way up high. [E] again to hop off (it's in your hands again).
    /// The host carries the stick under the rider's feet; the rider's own game does the bouncing.
    /// </summary>
    internal class Scp677 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp677" };
        static AudioClip boing;
        PlayerAvatar rider;           // every game
        static Scp677 riding;          // the stick the local player is on
        float bounceCooldown, getOffCooldown;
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
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RideRPC), RpcTarget.All, p.photonView.ViewID);
            else RideRPC(p.photonView.ViewID);
        }

        [PunRPC]
        public void RideRPC(int viewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            rider = viewID == 0 ? null : SemiFunc.PlayerAvatarGetFromPhotonID(viewID);
            Ghost(rider);
            if (rider && rider.isLocal)
            {
                riding = this; bounceCooldown = 0.3f; getOffCooldown = 0.6f;
                if (rider.physGrabber) rider.physGrabber.ReleaseObject(photonView.ViewID, 0.5f);
            }
            else if (riding == this) riding = null;
        }

        [PunRPC]
        public void GetOffRPC(PhotonMessageInfo info = default)
        {
            if (!IsHost || !rider) return;
            if (SemiFunc.IsMultiplayer() && rider.photonView.Owner != info.Sender) return;   // only the rider can get off
            HostGetOff();
        }

        void HostGetOff()
        {
            Vector3 at = rider ? rider.transform.position + rider.transform.forward * 0.5f + Vector3.up * 0.1f : transform.position;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RideRPC), RpcTarget.All, 0);
            else RideRPC(0);
            if (physGrabObject) physGrabObject.Teleport(at, Quaternion.identity);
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
            if (ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "SCP-677 <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color> to hop off");
            var pc = PlayerController.instance;
            bool fell = !rider || rider.isDisabled || (rider.tumble && rider.isTumbling);
            if (fell || (getOffCooldown <= 0f && pc && SemiFunc.InputDown(InputKey.Interact)))
            {
                getOffCooldown = 1f;
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(GetOffRPC), RpcTarget.MasterClient);
                else GetOffRPC();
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
            Vector3 look = rider.transform.forward; look.y = 0f;
            var rot = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward);
            physGrabObject.rb.MovePosition(rider.transform.position + Vector3.down * 0.05f + rot * new Vector3(0f, 0f, 0.12f));
            physGrabObject.rb.MoveRotation(rot);
        }

        void OnDisable() { if (riding == this) riding = null; }

        // ------------------------------------------------------------------ bouncing (the rider's game)

        /// <summary>A random bounce: mostly hops, sometimes big, now and then enormous.</summary>
        static float BounceSpeed()
        {
            float r = Random.value, mult = Plugin.PogoBounce.Value;
            float h = r < 0.55f ? Random.Range(0.05f, 0.8f) : r < 0.85f ? Random.Range(0.8f, 2.5f) : r < 0.97f ? Random.Range(2.5f, 6f) : Random.Range(6f, 14f);
            return Mathf.Sqrt(2f * 9.81f * h * mult) * 1.15f;   // the game's own gravity pulls a bit harder than Earth's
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
                cc.fallDistance = 0f;   // no hard landings while on the stick
                if (s.bounceCooldown > 0f) { s.bounceCooldown -= Time.fixedDeltaTime; return; }
                if (!cc.Grounded) return;
                var rb = __instance.rb;
                float up = BounceSpeed();
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, up, rb.linearVelocity.z);
                cc.GroundedDisableTimer = 0.15f;
                cc.fallDistance = 0f;
                s.bounceCooldown = 0.2f;
                if (SemiFunc.IsMultiplayer()) s.photonView.RPC(nameof(BoingRPC), RpcTarget.All, up);
                else s.BoingRPC(up);
            }
        }

        [PunRPC]
        public void BoingRPC(float speed, PhotonMessageInfo info = default)
        {
            if (!boing) boing = Boing();
            SlAssets.Play(boing, transform.position, null, Mathf.Clamp(0.35f + speed * 0.04f, 0.35f, 0.9f), 14f);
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
