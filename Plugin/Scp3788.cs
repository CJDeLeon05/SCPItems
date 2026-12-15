using System.Collections.Generic;
using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-3788, the Titanic Super Soaker. Its tank goes somewhere else: hold [E] and it fires a long, high-pressure
    /// jet of liquid ammonia. Burns monsters and shoves them (and anything loose) back; other players get knocked
    /// about and stung. Now and then something comes out with it (see Titan). Shop item with a rechargeable battery that
    /// runs down while it sprays.
    /// </summary>
    internal class Scp3788 : UseItem
    {
        internal const string PrefabName = "Item SCP 3788";
        internal static readonly string[] Parts = { "scp3788" };
        const float Scale = 1.5f;   // 0.75 m long
        static AudioClip squirt, spray;
        AudioSource hose;
        ParticleSystem jet, mist, drops, splash;
        LineRenderer stream;
        const float JetSpeed = 20f, JetGravity = 0.35f;
        PlayerAvatar shooter; bool spraying, stopSent; float sprayed;
        int subsDue;   // host: submarines still to come out, waiting for room

        protected override string Label => "SCP-3788";
        protected override float Cooldown => 0.3f;
        protected override bool Metered => true;

        internal static void BuildAndRegister()
        {
            var go = Build.ShopItem(PrefabName, "SCP-3788", "A huge plastic water gun. It never needs filling, and it isn't water.",
                SemiFunc.itemType.gun, Tune.SoakerPriceMin, Tune.SoakerPriceMax, Parts, scale: Scale);
            Build.ShopSlot(go, SemiFunc.itemVolume.medium);
            BatteryGraft.Add(go, Build.Bounds(Parts).size.y * Scale, "SCP-3788", bars: Mathf.Clamp(Tune.SoakerShots, 1, 10), chargeable: true);
            go.AddComponent<Scp3788>();
            Build.Register(go, "SCP-3788");
        }

        Vector3 Nozzle => transform.TransformPoint(new Vector3(-0.008f, 0.16f, 0.25f) * Scale);

        static Vector3 Look(PlayerAvatar p) =>
            p.isLocal && p.localCamera ? p.localCamera.transform.forward : p.clientCameraRotation * Vector3.forward;

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = 0;
            if (spraying) return false;
            if (!SemiFunc.RunIsLevel() && !SemiFunc.RunIsShop() && !SemiFunc.RunIsArena()) return false;
            StartCoroutine(HostSpray(player));
            return true;
        }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            if (!squirt) { squirt = SlAssets.LoadSound("scp3788_squirt"); spray = SlAssets.LoadSound("scp3788_spray"); }   // tools/sounds_3788.py
            SlAssets.Play(squirt, transform.position, transform, 0.9f, 14f);
            if (hose) Destroy(hose.gameObject);
            hose = SlAssets.Loop(spray, transform, 0f, 14f);   // swells and dies with the jet (Update)
            shooter = player; spraying = true; stopSent = false; sprayed = 0f;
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
            if (hose)
            {
                hose.volume = Mathf.MoveTowards(hose.volume, spraying ? 0.35f : 0f, Time.deltaTime * (spraying ? 1.5f : 2.5f));
                if (!spraying && hose.volume <= 0f) { Destroy(hose.gameObject); hose = null; }
            }
            if (spraying)
            {
                sprayed += Time.deltaTime;
                if (!shooter) spraying = false;
                // The one holding it says when they've let go of the button (or the gun).
                else if (shooter.isLocal && !stopSent && sprayed > 0.25f && (!SemiFunc.InputHold(InputKey.Interact) || !physGrabObject || !physGrabObject.grabbedLocal)) { stopSent = true; Stop(); }
            }
            if (!jet) return;
            bool on = spraying && shooter;
            bool hit = false;
            if (on)
            {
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

        void Stop()
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(StopRPC), RpcTarget.All); else StopRPC();
        }

        /// <summary>Every game: from the host (empty, let go of) or whoever is spraying.</summary>
        [PunRPC]
        public void StopRPC(PhotonMessageInfo info = default)
        {
            if (SemiFunc.IsMultiplayer() && !(info.Sender != null && (info.Sender.IsMasterClient || (shooter && shooter.photonView.Owner == info.Sender)))) return;
            spraying = false;
        }

        // ------------------------------------------------------------------ what else comes out

        /// <summary>Host, ten times a second of spraying: did something come down the pipe?</summary>
        void Roll(PlayerAvatar holder, Vector3 from, Vector3 dir)
        {
            if (!SemiFunc.RunIsLevel()) return;
            if (Titan.Sub != null && Chance(Settings.SubmarineChance.Value)) subsDue = Mathf.Max(subsDue, 1);
            subsDue += TestSubs; TestSubs = 0;
            if (Titan.Sub != null && subsDue > 0 && Room(from, dir, out var at))
            {
                subsDue--;
                Shoot(Titan.Sub, at, dir, holder, true);
                return;
            }
            if (Titan.Fish.Count > 0 && Chance(Tune.SoakerFish) && !Physics.Raycast(from, dir, 0.8f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                Shoot(Titan.Fish[Random.Range(0, Titan.Fish.Count)], from + dir * 0.4f, dir, holder, false);
        }

        internal static int TestSubs;   // the test kit's button: one submarine per press

        /// <summary>One in n for every 1.5 seconds, asked every tenth of a second.</summary>
        static bool Chance(int n) => n > 0 && Random.value < (n == 1 ? 1f : 1f - Mathf.Pow(1f - 1f / n, 0.1f / 1.5f));

        /// <summary>Is there room for the whole submarine in front of the nozzle, and a clear run of a few metres after that?</summary>
        static bool Room(Vector3 from, Vector3 dir, out Vector3 at)
        {
            Vector3 size = Titan.SubSize, half = size * 0.5f;
            var rot = Quaternion.LookRotation(dir);
            Vector3 centre = from + dir * (half.z + 0.5f);
            at = centre - rot * Vector3.up * half.y;   // loot's own origin is at its base
            if (Physics.CheckBox(centre, half + Vector3.one * 0.05f, rot, LayerMask.GetMask("Default", "PhysGrabObject", "PhysGrabObjectCart", "PhysGrabObjectHinge", "Enemy", "Player"), QueryTriggerInteraction.Ignore)) return false;
            return !Physics.BoxCast(centre, half, dir, rot, 4f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);
        }

        void Shoot(PrefabRef prefab, Vector3 at, Vector3 dir, PlayerAvatar holder, bool sub)
        {
            var made = Build.Spawn(prefab, at, Quaternion.LookRotation(dir));
            var titan = made ? made.GetComponent<Titan>() : null;
            if (!titan) return;
            titan.Launch(dir, holder);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SpatRPC), RpcTarget.All, sub); else SpatRPC(sub);
        }

        /// <summary>Every game: the splash and the thump of something coming out.</summary>
        [PunRPC]
        public void SpatRPC(bool sub, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            var src = SlAssets.Loop(squirt, transform, 1f, sub ? 30f : 14f);
            src.loop = false; src.pitch = sub ? 0.45f : 0.75f;
            Destroy(src.gameObject, 3f);
            if (sub) SlAssets.Play(SlAssets.LoadSound("scp1068_launch"), transform.position, transform, 0.9f, 35f);
            var water = new SlFx.Spec
            {
                tex = "fx_glow", lifeMin = 0.3f, lifeMax = 0.8f, speedMin = 2f, speedMax = sub ? 14f : 7f, sizeMin = 0.06f, sizeMax = sub ? 0.4f : 0.16f,
                colorA = new Color(0.75f, 0.9f, 1f, 1f), colorB = new Color(0.9f, 1f, 1f, 0.8f), burst = sub ? 140 : 40, world = true, radius = sub ? 0.25f : 0.05f, angle = 35f, gravity = 1f,
            };
            SlFx.Burst(Nozzle, Quaternion.LookRotation(shooter ? Look(shooter) : transform.forward), 2f, ("SCP-3788 Burst", water));
            if (GameDirector.instance) GameDirector.instance.CameraImpact.ShakeDistance(sub ? 8f : 2f, 1f, sub ? 12f : 5f, transform.position, sub ? 0.4f : 0.1f);
        }

        static readonly Vector3[] arcPoints = new Vector3[24];

        /// <summary>Every game: the solid stream, a falling arc from the nozzle to whatever it hits first. False if it
        /// reaches its full range without hitting anything.</summary>
        bool Arc(Vector3 from, Vector3 dir, out Vector3 at, out Vector3 normal)
        {
            at = from; normal = -dir;
            int mask = LayerMask.GetMask("Default", "PhysGrabObject", "PhysGrabObjectCart", "Enemy", "Player");
            float reach = Tune.SoakerRange, step = reach / JetSpeed / (arcPoints.Length - 1);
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

        static readonly Collider[] touched = new Collider[64];
        readonly HashSet<Object> soaked = new HashSet<Object>();

        /// <summary>Host: push and hurt everything along the stream, each thing once. It follows the same arc as the water you
        /// see (Arc) and ends at the first wall or floor.</summary>
        void Soak(PlayerAvatar holder, Vector3 from, Vector3 dir)
        {
            const int steps = 12;
            int walls = LayerMask.GetMask("Default"), things = LayerMask.GetMask("PhysGrabObject", "PhysGrabObjectCart", "PhysGrabObjectHinge", "Enemy", "Player");
            float step = Tune.SoakerRange / JetSpeed / steps;
            Vector3 v = dir * JetSpeed, g = Physics.gravity * JetGravity, p = from;
            soaked.Clear();
            for (int i = 0; i < steps; i++)
            {
                Vector3 next = p + v * step + 0.5f * g * step * step;
                v += g * step;
                bool wall = Physics.Linecast(p, next, out var h, walls, QueryTriggerInteraction.Ignore);
                if (wall) next = h.point;
                int n = Physics.OverlapCapsuleNonAlloc(p, next, 0.25f, touched, things, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++) Wet(touched[k], holder, v.normalized);
                if (wall) { Wet(h.collider, holder, v.normalized); return; }
                p = next;
            }
        }

        void Wet(Collider c, PlayerAvatar holder, Vector3 dir)
        {
            if (!c || c.GetComponentInParent<Scp3788>() == this) return;
            Enemy en = c.GetComponentInParent<Enemy>();   // (no ?? on Unity objects: a destroyed one isn't null)
            if (!en) { var er = c.GetComponentInParent<EnemyRigidbody>(); if (er) en = er.enemy; }
            if (en)
            {
                if (!soaked.Add(en)) return;
                if (en.HasHealth && en.Health) en.Health.Hurt(Mathf.Max(1, Mathf.RoundToInt(Tune.SoakerDamage * 0.1f)), dir);
                if (en.Rigidbody && en.Rigidbody.rb) en.Rigidbody.rb.AddForce(dir * 6f, ForceMode.VelocityChange);
                return;
            }
            var pl = c.GetComponentInParent<PlayerAvatar>();
            if (!pl) { var tumble = c.GetComponentInParent<PlayerTumble>(); if (tumble) pl = tumble.playerAvatar; }
            if (pl)
            {
                if (pl == holder || pl.isDisabled || !soaked.Add(pl)) return;
                if (pl.tumble) { pl.tumble.TumbleRequest(true, false); pl.tumble.TumbleOverrideTime(1.5f); pl.tumble.TumbleForce(dir * 8f); }
                if (Random.value < 0.25f && pl.playerHealth) pl.playerHealth.HurtOther(1, pl.transform.position, false);
                return;
            }
            var pgo = c.GetComponentInParent<PhysGrabObject>();
            if (pgo && pgo.rb && !pgo.rb.isKinematic && pgo.playerGrabbing.Count == 0 && soaked.Add(pgo)) pgo.rb.AddForce(dir * 3f, ForceMode.VelocityChange);
        }

        /// <summary>Host: the spray, ten times a second until it's let go of or runs dry.</summary>
        IEnumerator HostSpray(PlayerAvatar holder)
        {
            float drain = 10f / (battery ? Mathf.Max(1, battery.batteryBars) : 1) / Mathf.Max(0.1f, Tune.SoakerSeconds);   // per tick
            yield return null;   // UsedRPC starts the spray
            while (spraying && holder && !holder.isDisabled && physGrabObject)
            {
                Vector3 from = Nozzle, dir = Look(holder).normalized;
                Roll(holder, from, dir);
                Soak(holder, from, dir);
                bool held = false;
                foreach (var g in physGrabObject.playerGrabbing) held |= g && g.playerAvatar == holder;
                if (battery) battery.batteryLife = Mathf.Max(0f, battery.batteryLife - drain);
                if (!held || (battery && battery.batteryLife <= 0.5f)) { if (battery && battery.batteryLife <= 0.5f) battery.batteryLife = 0f; break; }
                yield return new WaitForSeconds(0.1f);
            }
            if (spraying) Stop();
        }
    }
}
