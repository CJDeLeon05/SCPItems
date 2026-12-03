using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-131-A and -B, the "eye pods": two little teardrop creatures with one big eye each (on a wheel in the wiki; here they hover). They float after
    /// the nearest player and keep watch. When a monster comes into view nearby they squeak, stare at it, and hide behind
    /// the player. They're loot too: pick one up and it still squeaks a warning in your hands.
    /// </summary>
    internal class Scp131 : Creature
    {
        internal static PrefabRef PrefabA, PrefabB;
        static AudioClip squeak, chirp;

        Transform eye;
        float think, scan, squeakIn, chirpIn = 15f, blink;
        int side;                         // which side of the player it keeps to
        // Every game
        bool alarm; Vector3 lookAt; float wide;

        protected override float Speed => Plugin.PodSpeed.Value;
        protected override float SettleTime => 0.3f;   // it floats: it rights itself almost at once

        internal static void BuildAndRegister()
        {
            PrefabA = Make("Valuable SCP-131-A", "scp131a_body");
            PrefabB = Make("Valuable SCP-131-B", "scp131b_body");
        }

        static PrefabRef Make(string name, string body)
        {
            string[] parts = { body, "scp131_eye" };
            var go = Build.Loot(name, Build.SmallLoot, parts, ValuableVolume.Type.Small, Plugin.PodValueMin.Value, Plugin.PodValueMax.Value, boxGrow: 0.95f);
            Build.Feel(go, "Light++", "Strong", "Plastic Medium");     // a little eye on a wheel
            go.AddComponent<Scp131>();
            return Build.RegisterLoot(go, false);
        }

        protected override void Awake()
        {
            base.Awake();
            var model = transform.Find("SL Model");
            if (model)
            {
                eye = Pivot(model.Find("scp131_eye"), new Vector3(0f, 0.1495f, 0.0242f));   // the eyeball's centre: it turns in its socket
            }
            side = name.Contains("-B") ? 1 : -1;
            if (!squeak) { squeak = Chirp(2, 1300f, 2600f, 0.09f); chirp = Chirp(1, 1800f, 2300f, 0.07f); }
        }

        /// <summary>Wrap a part in a pivot at its centre (model space), so it can scale and move about that point.</summary>
        static Transform Pivot(Transform part, Vector3 centre)
        {
            if (!part) return null;
            var pivot = new GameObject(part.name + " Pivot") { layer = part.gameObject.layer }.transform;
            pivot.SetParent(part.parent, false);
            pivot.localPosition = centre;
            part.SetParent(pivot, true);
            return pivot;
        }

        Collider[] mine;
        float bobPhase = -1f;

        /// <summary>Host: it floats at hover height while it travels, and at eye level once it is circling a player (it ducks when they crouch).
        /// Never up into the ceiling, and it bobs gently while it's loose.</summary>
        protected override void FixedUpdate()
        {
            Orbit();
            base.FixedUpdate();
            if (!IsHost || !SemiFunc.RunIsLevel() || !physGrabObject || !physGrabObject.rb) return;
            var rb = physGrabObject.rb;
            if (Held || rb.isKinematic || InCart) return;
            if (mine == null) mine = GetComponentsInChildren<Collider>(true);
            if (bobPhase < 0f) bobPhase = Random.Range(0f, 10f);
            float ground = Nearest(rb.position + Vector3.up * 0.3f, Vector3.down, 3.5f, out bool hasGround);
            if (!hasGround) return;   // nothing under it (falling off a ledge): let it drop
            float ceiling = Nearest(rb.position, Vector3.up, 3f, out bool hasCeiling);
            if ((eyeCheck -= Time.fixedDeltaTime) <= 0f)
            {
                eyeCheck = 0.25f;
                // Like the Spewer: on the way somewhere it keeps its own height over the path it's following. Only once it's
                // circling a player does it come to their eye level, measured from the floor under them, so a jump doesn't
                // pull it up (a crouch still brings it down).
                var p = circling && !circling.isDisabled ? circling : null;
                if (p)
                {
                    float floor = Nearest(p.transform.position + Vector3.up * 0.3f, Vector3.down, 3f, out bool hasFloor);
                    eyeLevel = hasFloor ? floor + Mathf.Clamp(Eyes(p).y - p.transform.position.y, 0.5f, 1.8f) - 0.06f : float.NaN;
                }
                else eyeLevel = float.NaN;
            }
            float target = float.IsNaN(eyeLevel) ? ground + Plugin.PodHover.Value : eyeLevel;
            target = Mathf.Min(target, ground + 2.2f);                       // a player up a staircase doesn't drag it up to the roof
            if (hasCeiling) target = Mathf.Min(target, ceiling - 0.3f);
            target = Mathf.Max(target, ground + 0.15f) + Mathf.Sin((Time.time + bobPhase) * 2.2f) * 0.04f;
            float err = target - rb.position.y, vy = rb.linearVelocity.y;
            Vector3 lift = Vector3.up * (Mathf.Clamp(err, -0.8f, 0.8f) * 40f - vy * 8f);
            if (rb.useGravity) lift -= Physics.gravity;
            rb.AddForce(lift, ForceMode.Acceleration);
            // Flung or knocked: brake in the air (like a drone catching itself) rather than sailing on into a wall.
            if (!Free)
            {
                Vector3 h = rb.linearVelocity; h.y = 0f;
                rb.AddForce(-h * 5f, ForceMode.Acceleration);
                rb.angularVelocity *= 1f - Mathf.Min(1f, Time.fixedDeltaTime * 6f);
            }
        }

        float eyeCheck, eyeLevel = float.NaN;

        static Vector3 Eyes(PlayerAvatar p) => p.PlayerVisionTarget && p.PlayerVisionTarget.VisionTransform
            ? p.PlayerVisionTarget.VisionTransform.position : p.transform.position + Vector3.up * 1.4f;

        /// <summary>Height of the nearest thing along a vertical ray that isn't this pod.</summary>
        float Nearest(Vector3 from, Vector3 dir, float range, out bool found)
        {
            float y = 0f, best = range; found = false;
            foreach (var h in Physics.RaycastAll(from, dir, range, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= best || System.Array.IndexOf(mine, h.collider) >= 0) continue;
                if (h.collider.GetComponentInParent<PlayerAvatar>() || h.collider.GetComponentInParent<PlayerController>()) continue;
                best = h.distance; y = h.point.y; found = true;
            }
            return y;
        }


        string tag;

        void Update()
        {
            Look();
            // The name tag while you hold it, like the other SCP loot ("SCP-131-A").
            if (physGrabObject && physGrabObject.grabbedLocal && ItemInfoUI.instance)
            {
                if (tag == null) tag = name.Replace("(Clone)", "").Replace("Valuable ", "").Trim();
                ItemInfoUI.instance.ItemInfoText(null, tag);
            }
            if (!IsHost || !SemiFunc.RunIsLevel()) return;
            if ((scan -= Time.deltaTime) <= 0f) { scan = 0.3f; Watch(); }
            if (alarm && (squeakIn -= Time.deltaTime) <= 0f)
            {
                squeakIn = Random.Range(1.6f, 2.6f);
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SqueakRPC), RpcTarget.All, true);
                else SqueakRPC(true);
            }
            if (!alarm && (chirpIn -= Time.deltaTime) <= 0f)
            {
                chirpIn = Random.Range(18f, 40f);
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SqueakRPC), RpcTarget.All, false);
                else SqueakRPC(false);
            }
        }

        /// <summary>Host: is a monster in sight nearby? Then raise the alarm and hide behind the nearest player.</summary>
        void Watch()
        {
            Vector3 eyePos = transform.position + Vector3.up * 0.15f;
            Vector3 threat = default; float best = Plugin.PodWarnRange.Value; bool seen = false;
            int mask = SemiFunc.LayerMaskGetVisionObstruct();
            if (EnemyDirector.instance != null)
                foreach (var e in EnemyDirector.instance.enemiesSpawned)
                {
                    if (!e || !e.Spawned || !e.Enemy || !e.Enemy.CenterTransform) continue;
                    Vector3 at = e.Enemy.CenterTransform.position;
                    float d = Vector3.Distance(at, eyePos);
                    if (d >= best) continue;
                    if (Physics.Linecast(eyePos, at, out var hit, mask, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(e.transform)) continue;
                    best = d; threat = at; seen = true;
                }
            if (seen != alarm || (seen && Vector3.Distance(threat, lookAt) > 0.5f))
            {
                if (seen && !alarm) squeakIn = 0f;
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(AlarmRPC), RpcTarget.All, seen, threat);
                else AlarmRPC(seen, threat);
            }

            var player = Noticed(Plugin.PodFollowRange.Value, out float dist, out bool fresh);
            if (!Free) return;
            if (alarm)
            {
                Vector3 away = transform.position - threat; away.y = 0f;
                facing = -away.normalized;
                // Behind the player (from the monster's side of things), or just away from it.
                Vector3 hide = player ? player.transform.position + (player.transform.position - threat).normalized * 1.2f + Vector3.Cross(Vector3.up, away.normalized) * 0.4f * side
                                      : transform.position + away.normalized * 3f;
                WalkTo(hide);
                return;
            }
            facing = Vector3.zero;
            // Close by: circle them (Orbit flies it). Further off: find the way back to them on the nav mesh.
            if (player && fresh && dist < 4f && !Physics.Linecast(Eyes(player), transform.position, SemiFunc.LayerMaskGetVisionObstruct(), QueryTriggerInteraction.Ignore))
            {
                circling = player; Stop(); return;
            }
            circling = null;
            if ((think -= 0.3f) > 0f) return;
            think = Random.Range(1f, 2.5f);
            if (player && fresh)
                WalkTo(player.transform.position + (transform.position - player.transform.position).normalized * 1.5f);
            else if (player)
                WalkTo(seenAt);                // lost sight of them: go to where they were last seen, not where they are now
            else if (Random.value < 0.3f)
                WalkTo(transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1f, 3f));
        }

        // Who it's following. It has to see you to notice you (doors and walls hide you); once it loses sight it
        // goes to where it last saw you for a few seconds, then gives up.
        PlayerAvatar followed; float followedSeen = -99f; Vector3 seenAt;
        const float Memory = 8f;

        bool CanSee(PlayerAvatar p)
        {
            Vector3 from = transform.position + Vector3.up * 0.15f, to = Eyes(p);
            foreach (var h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), SemiFunc.LayerMaskGetVisionObstruct(), QueryTriggerInteraction.Ignore))
            {
                if (mine != null && System.Array.IndexOf(mine, h.collider) >= 0) continue;
                if (h.collider.GetComponentInParent<PlayerAvatar>() || h.collider.GetComponentInParent<PlayerController>() || h.collider.GetComponentInParent<PlayerTumble>()) continue;
                return false;
            }
            return true;
        }

        /// <summary>Host: the nearest player in range it can see (fresh), else the one it lost sight of in the last few seconds.</summary>
        PlayerAvatar Noticed(float range, out float dist, out bool fresh)
        {
            PlayerAvatar near = null; dist = range; fresh = false;
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p.isDisabled || p.deadSet) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d < dist && CanSee(p)) { dist = d; near = p; }
            }
            if (near) { fresh = true; followed = near; followedSeen = Time.time; seenAt = near.transform.position; return near; }
            if (followed && !followed.isDisabled && !followed.deadSet && Time.time - followedSeen < Memory)
            {
                dist = Vector3.Distance(followed.transform.position, transform.position);
                return followed;
            }
            followed = null;
            return null;
        }

        PlayerAvatar circling;
        float spotCheck; Vector3 spot;

        /// <summary>Host: hover round the player in a slow circle, the two pods on opposite sides, keeping out of their way.
        /// Where a wall cuts into the circle it takes the next clear spot round.</summary>
        void Orbit()
        {
            steering = false;
            if (!IsHost || alarm || StayPut || !circling || circling.isDisabled || !Free || !physGrabObject || !physGrabObject.rb) return;
            var rb = physGrabObject.rb;
            float dt = Time.fixedDeltaTime;
            Vector3 centre = circling.transform.position; centre.y = rb.position.y;
            if ((spotCheck -= dt) <= 0f)
            {
                spotCheck = 0.15f;
                float radius = 1.5f + Mathf.Sin(Time.time * 0.35f + bobPhase) * 0.25f;
                float baseAngle = Time.time * 18f + (side > 0 ? 180f : 0f);       // both go the same way round, half a turn apart
                Vector3 from = Eyes(circling);
                int mask = SemiFunc.LayerMaskGetVisionObstruct();
                spot = centre;
                for (int k = 0; k < 9; k++)
                {
                    float a = (baseAngle + k * 20f * side) * Mathf.Deg2Rad;
                    Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                    if (Physics.SphereCast(from, 0.15f, p - from, out var hit, Vector3.Distance(from, p), mask, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.distance < 0.9f) continue;                          // too tight there: try further round
                        p = from + (p - from).normalized * (hit.distance - 0.25f); p.y = rb.position.y;
                    }
                    spot = p; break;
                }
            }
            Vector3 to = spot - rb.position; to.y = 0f;
            Vector3 want = Vector3.ClampMagnitude(to * 2.2f, Speed);
            // Never into the player: ease away inside a metre.
            Vector3 off = rb.position - centre; off.y = 0f;
            if (off.magnitude < 1f) want += off.normalized * (1f - off.magnitude) * 5f;
            Vector3 cur = rb.linearVelocity; cur.y = 0f;
            steer = Vector3.Lerp(cur, want, dt * 5f);
            steering = true;
            Vector3 look = centre - rb.position; look.y = 0f;
            facing = look.sqrMagnitude > 0.01f ? look.normalized : facing;     // keeps an eye on them
        }

        [PunRPC]
        public void AlarmRPC(bool on, Vector3 at, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            alarm = on; lookAt = at;
        }

        [PunRPC]
        public void SqueakRPC(bool loud, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(loud ? squeak : chirp, transform.position, transform, loud ? 0.9f : 0.4f, loud ? 18f : 8f);
            if (loud) wide = 1f;
        }

        /// <summary>Every game: the eyeball turns to the monster (or looks ahead), bulges on alarm, and blinks now and then.</summary>
        void Look()
        {
            if (!eye) return;
            float dt = Time.deltaTime;
            wide = Mathf.MoveTowards(wide, alarm ? 0.6f : 0f, dt * 1.5f);
            Quaternion aim = Quaternion.identity;
            if (alarm)
            {
                Vector3 dir = eye.parent.InverseTransformDirection((lookAt - eye.position).normalized);
                if (dir.z > -0.5f) aim = Quaternion.RotateTowards(Quaternion.identity, Quaternion.LookRotation(dir), 40f);   // only as far as the socket lets it
            }
            eye.localRotation = Quaternion.Slerp(eye.localRotation, aim, dt * 10f);
            if ((blink -= dt) < 0f) blink = alarm ? 6f : Random.Range(2.5f, 6f);
            float shut = blink < 0.12f ? 1f - Mathf.Abs(blink - 0.06f) / 0.06f : 0f;
            float bulge = 1f + 0.12f * wide;
            eye.localScale = new Vector3(bulge, bulge * (1f - 0.9f * shut), bulge);
        }

        /// <summary>Quick rising chirps.</summary>
        static AudioClip Chirp(int count, float from, float to, float each)
        {
            int rate = 24000, n = (int)(rate * (each * count + 0.05f * (count - 1) + 0.02f));
            var d = new float[n]; float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, slot = each + 0.05f;
                int k = (int)(t / slot); float u = t - k * slot;
                if (k >= count || u > each) { d[i] = 0f; continue; }
                float f = Mathf.Lerp(from, to, u / each) * (k == 1 ? 1.15f : 1f);
                phase += 2f * Mathf.PI * f / rate;
                float env = Mathf.Sin(Mathf.PI * u / each);
                d[i] = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.2f) * env * 0.6f;
            }
            var c = AudioClip.Create("SCP-131 chirp", n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }
    }

    /// <summary>Host: some levels get a pair of SCP-131 somewhere away from the truck.</summary>
    internal class PodSpawner : MonoBehaviour
    {
        LevelGenerator done;

        void Update()
        {
            var level = LevelGenerator.Instance;
            if (!level || !level.Generated || level == done) return;
            done = level;
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel()) return;
            StartCoroutine(Place());
        }

        IEnumerator Place()
        {
            yield return new WaitForSeconds(2.5f);
            if (Scp131.PrefabA == null || Scp131.PrefabB == null) yield break;
            if (!Plugin.PodAlwaysSpawn.Value && Random.value >= Plugin.PodChance.Value) yield break;
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points == null || points.Count == 0) yield break;
            for (int tries = 0; tries < 30; tries++)
            {
                var pt = points[Random.Range(0, points.Count)];
                if (!pt || pt.Truck || pt.inStartRoom || (pt.Room && (pt.Room.Truck || pt.Room.Extraction))) continue;
                Vector3 at = pt.transform.position + Vector3.up * 0.1f;
                var rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                Build.Spawn(Scp131.PrefabA, at + rot * Vector3.right * 0.3f, rot);
                Build.Spawn(Scp131.PrefabB, at - rot * Vector3.right * 0.3f, rot);
                Plugin.Log.LogInfo("Placed a pair of SCP-131 in this level.");
                yield break;
            }
        }
    }
}
