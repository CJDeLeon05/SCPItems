using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// What SCP-3788 sometimes spits out from the other end of its tank (Saturn's moon Titan): fish that hit whatever is in
    /// the way and flop about for a while, and, very rarely, a submarine. Loot once it has landed.
    /// </summary>
    internal class Titan : HeldLoot
    {
        internal static readonly string[] FishParts = { "titan_fish1", "titan_fish2", "titan_fish3" };
        internal const string SubPart = "titan_sub";
        internal static readonly List<PrefabRef> Fish = new List<PrefabRef>();
        internal static PrefabRef Sub;
        /// <summary>The submarine's size: what has to be free in front of the nozzle.</summary>
        internal static Vector3 SubSize;
        const float TowerZ = 0.09f;
        const float SubSpeed = 34f, FishSpeed = 20f, AliveFor = 15f;

        public bool sub;
        float flying = -1f, alive, nextFlop;
        Vector3 launchVel; PlayerAvatar shooter;
        readonly HashSet<Object> struck = new HashSet<Object>();
        Mesh body; Vector3[] rest, bent; float half;

        protected override string Hint => sub ? "Titanian Submarine" : "Titanian Fish";
        protected override bool Usable => false;

        internal static void BuildFish()
        {
            for (int i = 0; i < FishParts.Length; i++)
            {
                var go = Build.Loot("Valuable Titan Fish " + (i + 1), Build.SmallLoot, new[] { FishParts[i] }, ValuableVolume.Type.Small, 300, 700, boxGrow: 0.8f);
                Build.Feel(go, "Light", "Default", "Gross Small|Gross|Flesh Small");
                go.AddComponent<Titan>();
                Fish.Add(Build.RegisterLoot(go, false));
            }
        }

        /// <summary>As heavy and as dear as the game's own wide valuables of that weight (the snow bike, the worm, the goblin arm).</summary>
        internal static void BuildSub()
        {
            var go = Build.Loot("Valuable Titan Submarine", Build.BigLoot, new[] { SubPart }, ValuableVolume.Type.Wide, 9500, 12000, boxGrow: 1f);
            Build.Feel(go, "Heavy+", "Strong", "Vehicle|Metal Hollow Big");
            SubSize = Build.Bounds(new[] { SubPart }).size;
            // The hull, and the tower on it. One box round everything would reach up to the tips of the masts.
            var box = Build.LastBox; float h = SubSize.y;
            CandyValuables.FitBox(box, new Bounds(new Vector3(0f, h * 0.2f, 0f), new Vector3(0.36f, h * 0.4f, SubSize.z * 0.96f)), 1f);
            Scp914.Wall(box, new Vector3(0f, h * 0.52f, TowerZ), new Vector3(0.2f, h * 0.26f, 0.58f));
            SubSize.y = h * 0.66f;
            go.AddComponent<Titan>().sub = true;
            Sub = Build.RegisterLoot(go, false);
        }

        void Start()
        {
            if (sub) return;
            alive = AliveFor;
            var model = transform.Find("SL Model");
            var mf = model ? model.GetComponentInChildren<MeshFilter>(true) : null;
            if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return;
            body = mf.mesh; body.MarkDynamic();
            rest = body.vertices; bent = new Vector3[rest.Length]; half = Mathf.Max(0.01f, body.bounds.extents.z);
        }

        void OnDestroy() { if (body) Destroy(body); }

        /// <summary>Host: off it goes, as soon as the game lets it move.</summary>
        internal void Launch(Vector3 dir, PlayerAvatar by)
        {
            shooter = by; launchVel = dir.normalized * (sub ? SubSpeed : FishSpeed);
            StartCoroutine(Away());
        }

        IEnumerator Away()
        {
            for (float t = 0f; t < 2f && (!physGrabObject || !physGrabObject.rb || !physGrabObject.spawned || physGrabObject.rb.isKinematic); t += Time.fixedDeltaTime)
            {
                if (physGrabObject) physGrabObject.OverrideIndestructible(0.5f);
                yield return new WaitForFixedUpdate();
            }
            if (!physGrabObject || !physGrabObject.rb) yield break;
            flying = 0f;
            physGrabObject.rb.linearVelocity = launchVel;
            physGrabObject.rb.angularVelocity = sub ? transform.forward * 1.2f : Random.insideUnitSphere * 8f;
        }

        void FixedUpdate()
        {
            if (!IsHost || !physGrabObject || !physGrabObject.rb || physGrabObject.rb.isKinematic) return;
            var rb = physGrabObject.rb;
            if (flying >= 0f)
            {
                flying += Time.fixedDeltaTime;
                physGrabObject.OverrideIndestructible(1.5f);   // landing is free: it only starts losing value once it has settled
                float v = rb.linearVelocity.magnitude;
                // It flies dead straight until it meets something (or a second and a half is up); then gravity has it.
                if (flying < 1.5f && v > launchVel.magnitude * 0.6f && physGrabObject.playerGrabbing.Count == 0)
                    physGrabObject.OverrideZeroGravity(0.1f);
                if (v > 5f) Strike(rb.linearVelocity); else if (flying > 0.3f) flying = -1f;
            }
            else if (!sub && alive > 0f && Time.time > nextFlop && physGrabObject.playerGrabbing.Count == 0)
            {
                nextFlop = Time.time + Random.Range(0.35f, 1.3f);
                physGrabObject.OverrideIndestructible(0.6f);
                if (rb.linearVelocity.sqrMagnitude < 1f)
                {
                    rb.AddForce(new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(1.5f, 2.6f), Random.Range(-0.7f, 0.7f)), ForceMode.VelocityChange);
                    rb.AddTorque(Random.insideUnitSphere * 9f, ForceMode.VelocityChange);
                }
            }
        }

        /// <summary>Host: whatever it flies into, once each.</summary>
        void Strike(Vector3 vel)
        {
            Vector3 dir = vel.normalized, size = sub ? SubSize * 0.5f : Vector3.one * 0.2f;
            foreach (var c in Physics.OverlapBox(physGrabObject.centerPoint + dir * 0.2f, size + Vector3.one * 0.15f, transform.rotation, LayerMask.GetMask("Enemy", "Player", "PhysGrabObject"), QueryTriggerInteraction.Collide))
            {
                Enemy en = c.GetComponentInParent<Enemy>();
                if (!en) { var er = c.GetComponentInParent<EnemyRigidbody>(); if (er) en = er.enemy; }
                if (en)
                {
                    if (!struck.Add(en)) continue;
                    if (en.HasHealth && en.Health) en.Health.Hurt(sub ? 150 : 25, dir);
                    if (en.HasStateStunned && en.StateStunned) en.StateStunned.Set(sub ? 4f : 1f);
                    if (en.Rigidbody && en.Rigidbody.rb) en.Rigidbody.rb.AddForce(dir * (sub ? 20f : 6f), ForceMode.VelocityChange);
                    continue;
                }
                var pl = c.GetComponentInParent<PlayerAvatar>();
                if (!pl) { var tumble = c.GetComponentInParent<PlayerTumble>(); if (tumble) pl = tumble.playerAvatar; }
                if (!pl || pl.isDisabled || (pl == shooter && flying < 0.5f) || !struck.Add(pl)) continue;
                if (pl.tumble) { pl.tumble.TumbleRequest(true, false); pl.tumble.TumbleOverrideTime(sub ? 3f : 1.5f); pl.tumble.TumbleForce(dir * (sub ? 30f : 8f)); }
                if (pl.playerHealth) pl.playerHealth.HurtOther(sub ? 30 : 5, pl.transform.position, false);
            }
        }

        protected override void Update()
        {
            base.Update();
            if (alive <= 0f) return;
            alive -= Time.deltaTime;
            if (!body) return;
            // Thrashing: the tail and head swing against each other, slowing down as it gives up.
            float amp = half * 0.35f * Mathf.Clamp01(alive / 5f), s = Mathf.Sin(Time.time * 19f) * (0.6f + 0.4f * Mathf.Sin(Time.time * 3.1f));
            for (int i = 0; i < rest.Length; i++)
            {
                Vector3 v = rest[i]; float k = v.z / half;
                v.x += amp * s * (k * k - 0.35f);
                bent[i] = v;
            }
            body.vertices = alive > 0f ? bent : rest;
        }
    }
}
