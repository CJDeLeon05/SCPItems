using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-018. Throw it hard (like the Rubber Duck) and it wakes up: for a while,
    /// every bounce is faster than the last, and whatever it slams into gets hurt in proportion to its speed:
    /// monsters, crewmates and the thrower alike. Valuables break the usual way, from the impacts.
    /// The host runs the physics and damage; everyone hears the bounces.
    /// </summary>
    internal class BallItem : MonoBehaviour
    {
        const float Gain = 1.25f;            // speed multiplier per bounce
        const float MinBounceSpeed = 2f;     // slower touches don't count as bounces
        const float HitCooldown = 0.3f;      // per target, so one contact isn't many hits
        const float PlayerHurtSpeed = 8f;    // below this it just bumps players

        PhotonView photonView;
        ItemToggle itemToggle;
        PhysGrabObject physGrabObject;
        ItemEquippable equippable;
        Collider[] colliders;
        PhysicsMaterial bouncy;
        PhysicsMaterial[] originalMaterials;

        // Host.
        bool active, wasGrabbed;
        float releaseWindow;
        float activeLeft, pendingSpeed;
        Vector3 pendingNormal;
        bool pendingBoost;
        float soundBudget;
        readonly Dictionary<Object, float> lastHit = new Dictionary<Object, float>();

        bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        void Awake()
        {
            photonView = GetComponent<PhotonView>();
            itemToggle = GetComponent<ItemToggle>();
            if (itemToggle) itemToggle.disabled = true;   // nothing to use: no [E] on its name
            physGrabObject = GetComponent<PhysGrabObject>();
            equippable = GetComponent<ItemEquippable>();
            colliders = GetComponentsInChildren<Collider>(true);
            originalMaterials = new PhysicsMaterial[colliders.Length];
            for (int i = 0; i < colliders.Length; i++) originalMaterials[i] = colliders[i].sharedMaterial;
            bouncy = new PhysicsMaterial("SCP-018")
            {
                bounciness = 0.95f,
                bounceCombine = PhysicsMaterialCombine.Maximum,
                dynamicFriction = 0.1f,
                staticFriction = 0.1f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
        }

        void Start()
        {
            var notValuable = GetComponent<NotValuableObject>();
            if (notValuable) notValuable.hasHealth = false;
        }

        void Update()
        {
            if (!IsHost) return;
            soundBudget = Mathf.Min(soundBudget + Time.deltaTime * 8f, 3f);   // at most ~8 bounce sounds a second over the network

            if (itemToggle && itemToggle.toggleState) itemToggle.ToggleItem(false);   // the use key does nothing

            // Thrown hard: wakes up. Only right after a player lets go, so a fall or a bump doesn't count.
            bool grabbed = physGrabObject.grabbed;
            if (wasGrabbed && !grabbed) releaseWindow = 0.5f;
            wasGrabbed = grabbed;
            if (releaseWindow > 0f)
            {
                releaseWindow -= Time.deltaTime;
                bool shop = SemiFunc.RunIsShop() || RunManager.instance.levelIsShop;
                if (!active && !grabbed && !shop && !(equippable && equippable.isEquipped)
                    && physGrabObject.rb.linearVelocity.magnitude >= Plugin.BallWakeSpeed.Value)
                {
                    releaseWindow = 0f;
                    GoLive();
                }
            }

            if (active)
            {
                activeLeft -= Time.deltaTime;
                if (activeLeft <= 0f || (equippable && equippable.isEquipped)) Calm();
            }
        }

        void FixedUpdate()
        {
            if (!IsHost || !active) return;
            var rb = physGrabObject.rb;
            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            foreach (var c in colliders) if (c && c.sharedMaterial != bouncy) c.sharedMaterial = bouncy;
            if (pendingBoost && !physGrabObject.grabbed)
            {
                pendingBoost = false;
                Vector3 v = rb.linearVelocity;
                float speed = Mathf.Min(Mathf.Max(v.magnitude, pendingSpeed * 0.9f) * Gain, Plugin.BallMaxSpeed.Value);
                if (v.sqrMagnitude > 0.01f)
                {
                    // Monsters and players are rolled separately, so it goes for monsters far more often than for people.
                    Vector3 aim = Vector3.zero;
                    bool aimed = (Random.value < Plugin.BallTargetChance.Value && PickTarget(rb.position, pendingNormal, speed, false, out aim))
                              || (Random.value < Plugin.BallPlayerChance.Value && PickTarget(rb.position, pendingNormal, speed, true, out aim));
                    Vector3 dir = aimed ? aim : Scatter(v.normalized, pendingNormal);
                    rb.linearVelocity = dir * speed;
                }
            }
        }

        // ------------------------------------------------------------------ host

        /// <summary>
        /// A clean reflection settles into straight lines between walls (floor-ceiling, wall-wall), so knock each
        /// bounce off at a random angle, always still heading away from the surface it hit.
        /// </summary>
        static Vector3 Scatter(Vector3 dir, Vector3 normal)
        {
            Vector3 d = (dir + Random.onUnitSphere * Plugin.BallScatter.Value).normalized;
            if (normal.sqrMagnitude < 0.01f) return d;
            float away = Vector3.Dot(d, normal);
            if (away < 0.25f) d = (d + normal * (0.25f - away)).normalized;   // never back into (or skimming along) the surface
            return d;
        }

        /// <summary>
        /// Sometimes it picks a victim: a random player or monster it can see from here, that it can reach without
        /// going back into the surface it just hit. Aims a little high to allow for the drop.
        /// </summary>
        static bool PickTarget(Vector3 from, Vector3 normal, float speed, bool players, out Vector3 dir)
        {
            dir = Vector3.zero;
            var options = new List<Vector3>();
            if (players)
            {
                foreach (var p in SemiFunc.PlayerGetList())
                    if (p && !p.isDisabled && !p.deadSet) options.Add(p.transform.position + Vector3.up * 1f);
            }
            else if (EnemyDirector.instance)
                foreach (var e in EnemyDirector.instance.enemiesSpawned)
                    if (e && e.Enemy && e.Spawned && e.Enemy.CenterTransform) options.Add(e.Enemy.CenterTransform.position);
            int mask = LayerMask.GetMask("Default");
            while (options.Count > 0)
            {
                int i = Random.Range(0, options.Count);
                Vector3 to = options[i] - from; options.RemoveAt(i);
                float dist = to.magnitude;
                if (dist < 1f || dist > 25f) continue;
                float t = dist / Mathf.Max(speed, 1f);
                Vector3 d = (to + Vector3.up * (0.5f * -Physics.gravity.y * t * t)).normalized;
                if (normal.sqrMagnitude > 0.01f && Vector3.Dot(d, normal) < 0.1f) continue;
                if (Physics.Linecast(from, from + to * 0.95f, mask, QueryTriggerInteraction.Ignore)) continue;
                dir = d;
                return true;
            }
            return false;
        }

        void GoLive()
        {
            active = true;
            activeLeft = Plugin.BallSeconds.Value;
            lastHit.Clear();
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(WakeRPC), RpcTarget.All);
            else WakeRPC();
        }

        void Calm()
        {
            active = false;
            pendingBoost = false;
            var rb = physGrabObject.rb;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            for (int i = 0; i < colliders.Length; i++) if (colliders[i]) colliders[i].sharedMaterial = originalMaterials[i];
            rb.linearVelocity *= 0.3f;     // the energy drains out of it
        }

        void OnCollisionEnter(Collision c)
        {
            if (!IsHost || !active || physGrabObject.grabbed) return;
            float speed = c.relativeVelocity.magnitude;
            if (speed < MinBounceSpeed) return;
            pendingBoost = true;
            pendingSpeed = speed;
            pendingNormal = c.contactCount > 0 ? c.GetContact(0).normal : Vector3.zero;

            Vector3 point = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            Vector3 dir = c.relativeVelocity.sqrMagnitude > 0.01f ? -c.relativeVelocity.normalized : Vector3.zero;
            HitWhatever(c.collider, speed, point, dir);

            if (soundBudget >= 1f)
            {
                soundBudget -= 1f;
                int level = speed < 8f ? 0 : speed < 18f ? 1 : 2;
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(BounceRPC), RpcTarget.All, level, point);
                else BounceRPC(level, point);
            }
        }

        void HitWhatever(Collider other, float speed, Vector3 point, Vector3 dir)
        {
            if (!other) return;
            var enemyBody = other.GetComponentInParent<EnemyRigidbody>();
            if (enemyBody && enemyBody.enemy)
            {
                var e = enemyBody.enemy;
                if (!Ready(e)) return;
                if (e.HasHealth && e.Health) e.Health.Hurt(Mathf.RoundToInt(speed * Plugin.BallEnemyDamage.Value), dir);
                if (speed > 15f && e.HasStateStunned && e.StateStunned) e.StateStunned.Set(1.5f);
                return;
            }
            if (!Plugin.BallHurtsPlayers.Value || speed < PlayerHurtSpeed) return;
            PlayerAvatar player = null;
            if (other.CompareTag("Player"))
            {
                var controller = other.GetComponentInParent<PlayerController>();
                player = controller ? controller.playerAvatarScript : other.GetComponentInParent<PlayerAvatar>();
            }
            else
            {
                var tumble = other.GetComponentInParent<PlayerTumble>();
                if (tumble) player = tumble.playerAvatar;
            }
            if (player && !player.isDisabled && player.playerHealth && Ready(player))
                player.playerHealth.HurtOther(Mathf.RoundToInt(speed * Plugin.BallPlayerDamage.Value), point, false);
        }

        bool Ready(Object target)
        {
            if (lastHit.TryGetValue(target, out float t) && Time.time - t < HitCooldown) return false;
            lastHit[target] = Time.time;
            return true;
        }

        // ------------------------------------------------------------------ everyone

        [PunRPC]
        void WakeRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            Play(BallBuilder.Bounces[2], transform.position, 0.8f);
        }

        [PunRPC]
        void BounceRPC(int level, Vector3 point, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            Play(BallBuilder.Bounces[Mathf.Clamp(level, 0, 2)], point, 0.6f + 0.2f * level);
        }

        static void Play(AudioClip[] set, Vector3 at, float volume)
        {
            if (set == null || set.Length == 0) return;
            SlAssets.Play(set[Random.Range(0, set.Length)], at, null, volume, 25f);
        }
    }
}
