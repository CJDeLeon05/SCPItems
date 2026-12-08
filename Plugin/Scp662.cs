using Photon.Pun;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SCPItems
{
    /// <summary>
    /// SCP-662, the butler's hand bell. Ring it (use) and Mr. Deeds, an invisible and very polite butler, picks up the
    /// nearest small or medium piece of loot and carries it to the extraction point, opening doors on the way.
    /// Nothing bigger. Six rings per charge.
    /// </summary>
    internal class Scp662 : UseItem
    {
        internal const string PrefabName = "Item SCP 662";
        internal static readonly string[] Parts = { "scp662" };
        static AudioClip ding, indubitably;
        internal const float PickUpDelay = 0.5f;

        protected override string Label => "SCP-662";
        protected override float Cooldown => 2f;

        internal static void BuildAndRegister()
        {
            var go = Build.ShopItem(PrefabName, "SCP-662", "A butler's hand bell. Ring it and Mr. Deeds will carry the nearest small or medium piece of loot to the extraction point.",
                SemiFunc.itemType.healthPack, Plugin.BellPriceMin.Value, Plugin.BellPriceMax.Value, Parts, scale: 1.4f);
            BatteryGraft.Add(go, Build.Bounds(Parts).size.y * 1.4f, "SCP-662", bars: Mathf.Clamp(Plugin.BellRings.Value, 1, 10), chargeable: true);
            // One per run: never more than one in the shop, and once it's been bought the shop doesn't stock it again.
            var item = go.GetComponent<ItemAttributes>().item;
            item.maxAmountInShop = 1;
            item.maxAmount = Mathf.Max(item.maxAmount, 1);
            item.maxPurchase = true;
            item.maxPurchaseAmount = 1;
            go.AddComponent<Scp662>();
            Build.Register(go, "SCP-662");
        }

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = 0;
            if (!SemiFunc.RunIsLevel()) return false;
            if (!Butler.Destination(player.transform.position, out Vector3 to))
            {
                Tell(player, "Mr. Deeds: I'm afraid there is nowhere to take it, sir.");
                return false;
            }
            PhysGrabObject best = null; float bestD = Plugin.BellRange.Value;
            foreach (var v in Object.FindObjectsByType<ValuableObject>(FindObjectsSortMode.None))
            {
                if (!v || v.volumeType > ValuableVolume.Type.Medium) continue;
                var pgo = v.GetComponent<PhysGrabObject>();
                if (!pgo || pgo.dead || pgo.playerGrabbing.Count > 0 || v.GetComponent<Butler>()) continue;
                if (pgo.impactDetector && pgo.impactDetector.inCart) continue;   // already on its way out in a cart
                if (Vector3.Distance(v.transform.position, to) < 3f) continue;   // already there
                float d = Vector3.Distance(v.transform.position, player.transform.position);
                if (d < bestD && InSight(player, pgo, physGrabObject)) { bestD = d; best = pgo; }
            }
            Plugin.Log.LogInfo($"SCP-662: rung by {player.playerName} ({(player.isLocal ? "host" : Time.time - viewTime < 1f && viewPlayer == player.photonView.ViewID ? "client, view sent" : "client, no view")}): {(best ? best.name : "nothing in sight")}");
            if (!best)
            {
                Tell(player, "Mr. Deeds: I see nothing in sight I could carry, sir.");
                return false;
            }
            if (!Butler.Carry(best, to))
            {
                Tell(player, "Mr. Deeds: I can't find the way, sir.");
                return false;
            }
            Butler.Last = best;
            data = best.photonView ? best.photonView.ViewID : 0;   // so everyone hears him from the right piece of loot
            return true;
        }

        // The holder's own camera, sent to the host while they hold the bell: the host's copy of another player's
        // body doesn't face quite where they look, and its eye height lags, so it judged clients unable to see anything.
        int viewPlayer; Vector3 viewFrom, viewLook; float viewTime = -99f, viewSend;

        protected override void Update()
        {
            base.Update();
            var me = PlayerAvatar.instance;
            if (!SemiFunc.IsMultiplayer() || IsHost || !me || !me.localCamera || !physGrabObject || !physGrabObject.grabbedLocal) return;
            if ((viewSend -= Time.deltaTime) > 0f) return;
            viewSend = 0.1f;
            var cam = me.localCamera.transform;
            photonView.RPC(nameof(ViewRPC), RpcTarget.MasterClient, me.photonView.ViewID, cam.position, cam.forward);
        }

        [PunRPC]
        public void ViewRPC(int playerViewID, Vector3 from, Vector3 look, PhotonMessageInfo info = default)
        {
            if (!IsHost) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p || p.photonView.Owner != info.Sender) return;   // only your own view
            if (Vector3.Distance(from, p.transform.position) > 4f) return;
            viewPlayer = playerViewID; viewFrom = from; viewLook = look; viewTime = Time.time;
        }

        /// <summary>Can the ringer see this piece of loot? It has to be in front of them, with no wall, door or anything else in between.</summary>
        bool InSight(PlayerAvatar player, PhysGrabObject loot, PhysGrabObject bell)
        {
            bool sent = !player.isLocal && viewPlayer == player.photonView.ViewID && Time.time - viewTime < 1f;
            Vector3 from = sent ? viewFrom : player.isLocal && player.localCamera ? player.localCamera.transform.position
                : player.PlayerVisionTarget && player.PlayerVisionTarget.VisionTransform
                ? player.PlayerVisionTarget.VisionTransform.position : player.transform.position + Vector3.up * 1.4f;
            Vector3 to = loot.midPoint;
            // In front of them: where their camera looks (their own game's, sent over), else the way their body faces.
            // Within 70 degrees either side, flat.
            Vector3 look = sent ? viewLook : player.isLocal && player.localCamera ? player.localCamera.transform.forward : player.transform.forward;
            Vector3 flatLook = look, flatTo = to - from; flatLook.y = 0f; flatTo.y = 0f;
            if (flatTo.sqrMagnitude > 0.25f && flatLook.sqrMagnitude > 0.0001f && Vector3.Angle(flatLook, flatTo) > 70f) return false;
            foreach (var h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), SemiFunc.LayerMaskGetVisionObstruct(), QueryTriggerInteraction.Ignore))
            {
                var hp = h.collider.GetComponentInParent<PhysGrabObject>();
                if (hp == loot || (bell && hp == bell)) continue;
                if (h.collider.GetComponentInParent<PlayerAvatar>() || h.collider.GetComponentInParent<PlayerController>() || h.collider.GetComponentInParent<PlayerTumble>()) continue;
                if (hp && hp.playerGrabbing.Exists(g => g && g.playerAvatar == player)) continue;   // what you're holding up
                return false;
            }
            return true;
        }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            if (!ding) ding = Bell();
            SlAssets.Play(ding, transform.position, transform, 0.8f, 18f);
            if (player.isLocal && ItemInfoUI.instance) { Showing = "Mr. Deeds: Right away, sir."; ShowingUntil = Time.time + 2f; ItemInfoUI.instance.ItemInfoText(null, Showing); }
            var pv = data != 0 ? PhotonView.Find(data) : null;
            var loot = pv ? pv.transform : Butler.Last ? Butler.Last.transform : null;
            if (loot) StartCoroutine(Indubitably(loot));
        }

        /// <summary>As he picks it up, he says so.</summary>
        System.Collections.IEnumerator Indubitably(Transform loot)
        {
            yield return new WaitForSeconds(PickUpDelay);
            if (!loot) yield break;
            if (!indubitably) indubitably = SlAssets.LoadSound("scp662_indubitably");
            SlAssets.Play(indubitably, loot.position, loot, 1f, 18f);
        }

        /// <summary>A small brass bell: a few inharmonic partials ringing out, struck twice.</summary>
        static AudioClip Bell()
        {
            int rate = 32000, n = rate * 2;
            var d = new float[n];
            float[] hz = { 1760f, 2830f, 4120f, 5480f }, amp = { 0.5f, 0.3f, 0.18f, 0.1f }, decay = { 2.2f, 3f, 4.5f, 6f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, s = 0f;
                for (int k = 0; k < hz.Length; k++) s += Mathf.Sin(2f * Mathf.PI * hz[k] * t) * amp[k] * Mathf.Exp(-t * decay[k]);
                if (t > 0.18f)
                {
                    float u = t - 0.18f;
                    for (int k = 0; k < 2; k++) s += Mathf.Sin(2f * Mathf.PI * hz[k] * u) * amp[k] * 0.6f * Mathf.Exp(-u * decay[k]);
                }
                d[i] = Mathf.Clamp(s * Mathf.Min(1f, t * 400f) * 0.7f, -1f, 1f);
            }
            var c = AudioClip.Create("SCP-662 bell", n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }
    }

    /// <summary>
    /// Host: Mr. Deeds carrying one piece of loot along the nav mesh, at about chest height, to the extraction point.
    /// If a player grabs it, he politely lets go.
    /// </summary>
    internal class Butler : MonoBehaviour
    {
        internal static PhysGrabObject Last;   // host: the last piece he was sent for
        PhysGrabObject pgo;
        List<Vector3> path;
        float wait = Scp662.PickUpDelay;   // he takes a moment to arrive after the bell
        int next;
        float age, stride;
        Vector3 carried;       // where the tray is along the path, before the bob
        bool started;
        const float Height = 0.9f;

        // Doors: he opens the next one before he gets there and holds it until he's through.
        PhysGrabHinge door;
        Rigidbody doorRb;
        float doorWait, doorPush, doorSign, doorFrom, doorLog;
        readonly HashSet<PhysGrabHinge> stuckDoors = new HashSet<PhysGrabHinge>();

        /// <summary>The active extraction point, or else the nearest one not yet done.</summary>
        internal static bool Destination(Vector3 from, out Vector3 to)
        {
            to = default;
            var rd = RoundDirector.instance;
            if (!rd) return false;
            ExtractionPoint pick = rd.extractionPointActive ? rd.extractionPointCurrent : null;
            if (!pick)
            {
                float best = float.MaxValue;
                foreach (var go in rd.extractionPointList)
                {
                    var ep = go ? go.GetComponent<ExtractionPoint>() : null;
                    if (!ep || ep.currentState == ExtractionPoint.State.Complete || ep.currentState == ExtractionPoint.State.Surplus ||
                        ep.currentState == ExtractionPoint.State.TaxReturn) continue;
                    float d = Vector3.Distance(ep.transform.position, from);
                    if (d < best) { best = d; pick = ep; }
                }
            }
            if (!pick) return false;
            to = pick.extractionArea ? pick.extractionArea.transform.position : pick.transform.position;
            return true;
        }

        internal static bool Carry(PhysGrabObject loot, Vector3 to)
        {
            if (!NavMesh.SamplePosition(loot.transform.position, out var a, 3f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(to, out var b, 4f, NavMesh.AllAreas)) return false;
            var nav = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, nav) ||
                nav.status == NavMeshPathStatus.PathInvalid || nav.corners.Length == 0) return false;
            var butler = loot.gameObject.AddComponent<Butler>();
            butler.pgo = loot;
            // First lift it straight up from where it lies, then follow the path.
            var pts = new List<Vector3> { loot.transform.position + Vector3.up * 0.4f, a.position + Vector3.up * Height };
            for (int i = 1; i < nav.corners.Length; i++) pts.Add(nav.corners[i] + Vector3.up * Height);
            butler.path = pts;
            Plugin.Log.LogDebug($"SCP-662: carrying {loot.name} to extraction.");
            return true;
        }

        void FixedUpdate()
        {
            if (!pgo || pgo.dead || !pgo.rb || !SemiFunc.IsMasterClientOrSingleplayer()) { Destroy(this); return; }
            age += Time.fixedDeltaTime;
            if (pgo.playerGrabbing.Count > 0 || age > 120f || next >= path.Count) { LetGo(); return; }
            if (wait > 0f) { wait -= Time.fixedDeltaTime; return; }
            pgo.OverrideKinematic(0.3f);
            pgo.OverrideIndestructible(0.5f);
            if (!started) { carried = pgo.rb.position; started = true; }
            if (Doors(carried, path[next])) { pgo.rb.MovePosition(carried); return; }   // waiting for a door to swing open
            if (Avoid(carried)) { pgo.rb.MovePosition(carried); return; }                 // something in the way and no room to pass
            Vector3 at = carried, target = path[next];
            float step = Plugin.BellSpeed.Value * Time.fixedDeltaTime;
            if (Vector3.Distance(at, target) <= step) { at = target; next++; }
            else at = Vector3.MoveTowards(at, target, step);
            Vector3 moved = at - carried; moved.y = 0f;
            carried = at;
            Vector3 dir = target - at; dir.y = 0f;
            Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.Slerp(pgo.rb.rotation, Quaternion.LookRotation(dir), Time.fixedDeltaTime * 2f) : pgo.rb.rotation;
            // Footsteps: the tray dips and rises with each stride while he walks (not while lifting it off the floor).
            stride += moved.magnitude / 0.35f * Mathf.PI;
            float bob = moved.sqrMagnitude > 0f ? Mathf.Abs(Mathf.Sin(stride)) * 0.03f : 0f;
            pgo.rb.MovePosition(at + Vector3.up * bob);
            pgo.rb.MoveRotation(rot);
        }

        /// <summary>
        /// Opens the closed door just ahead the way a push would (turning it on its hinge, which is what makes the
        /// game count it as opened), keeps it from swinging shut, and says to wait while it's still in the way.
        /// A door that won't open within a few seconds is left alone, and he carries on as he did before.
        /// </summary>
        bool Doors(Vector3 at, Vector3 target)
        {
            Vector3 dir = target - at; dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return false;
            dir.Normalize();
            if (door && (door.dead || door.broken || !door.joint || !doorRb)) door = null;
            if (!door)
            {
                // Every layer: REPO only puts a door's top object and its direct children on the hinge layer.
                foreach (var c in Physics.OverlapCapsule(at, at + dir * 1.8f, 0.45f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var h = c.GetComponentInParent<PhysGrabHinge>();
                    if (!h || h.dead || h.broken || !h.joint || stuckDoors.Contains(h) || Mathf.Abs(h.joint.angle) >= 60f) continue;
                    var rb = h.GetComponent<Rigidbody>();
                    if (!rb) continue;
                    door = h; doorRb = rb; doorWait = 0f; doorPush = 0f; doorSign = 0f;
                    Plugin.Log.LogInfo($"SCP-662: door ahead: {h.name}, angle {h.joint.angle:0}, closed {h.closed}, kinematic {rb.isKinematic}");
                    break;
                }
                if (!door) return false;
            }
            Vector3 toDoor = doorRb.worldCenterOfMass - at; toDoor.y = 0f;
            if (Vector3.Dot(toDoor, dir) < -0.6f) { Plugin.Log.LogInfo($"SCP-662: through {door.name}"); door = null; return false; }      // he's through
            door.closeDisableTimer = 1f;                                              // don't swing shut on him
            float angle = Mathf.Abs(door.joint.angle);
            if (angle < 70f)
            {
                Vector3 axis = door.transform.TransformDirection(door.joint.axis).normalized;
                if (doorSign == 0f)
                {
                    // Swing it away from him, the way he's walking.
                    Vector3 r = doorRb.worldCenterOfMass - door.hingePoint.position;
                    doorSign = Vector3.Dot(Vector3.Cross(r, dir), axis) < 0f ? -1f : 1f;
                    doorFrom = door.joint.angle;
                }
                doorPush += Time.fixedDeltaTime;
                if (doorPush > 0.8f && Mathf.Abs(door.joint.angle - doorFrom) < 5f)
                {
                    doorSign = -doorSign; doorPush = 0f; doorFrom = door.joint.angle;  // it won't go that way: try the other
                }
                doorRb.WakeUp();
                doorRb.angularVelocity = axis * doorSign * 2.5f;
                if ((doorLog -= Time.fixedDeltaTime) <= 0f) { doorLog = 0.5f; Plugin.Log.LogInfo($"SCP-662: pushing {door.name}: angle {door.joint.angle:0}, closed {door.closed}, kinematic {doorRb.isKinematic}, way {doorSign}"); }
            }
            if (angle >= 50f || toDoor.magnitude > 1.1f) return false;
            doorWait += Time.fixedDeltaTime;
            if (doorWait > 4f) { Plugin.Log.LogInfo($"SCP-662: gave up on {door.name} (angle {door.joint.angle:0})"); stuckDoors.Add(door); door = null; return false; }
            return true;
        }

        // ---------------------------------------------------------------- loot in the way
        // The nav mesh only knows the level, not what's lying about in it. Anything loose just ahead, he steps round:
        // a waypoint beside it, on whichever side has room. With no room either side he waits a moment, then edges past.
        float avoidScan, blockedFor, myRadius = -1f, myBelow = -1f;
        PhysGrabObject sidestepped;

        static bool Bounds(Component c, out Bounds b)
        {
            bool any = false; b = default;
            foreach (var col in c.GetComponentsInChildren<Collider>())
            {
                if (!col || col.isTrigger || !col.enabled) continue;
                if (!any) { b = col.bounds; any = true; } else b.Encapsulate(col.bounds);
            }
            return any;
        }

        bool Mine(Collider c) => c.GetComponentInParent<PhysGrabObject>() == pgo;

        bool Clear(Vector3 from, Vector3 to, float r)
        {
            Vector3 d = to - from;
            foreach (var h in Physics.SphereCastAll(from, r, d, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Mine(h.collider) || h.collider.GetComponentInParent<PlayerAvatar>() || h.collider.GetComponentInParent<PlayerController>()) continue;
                return false;
            }
            return true;
        }

        /// <summary>True while he has to stand and wait for a way past.</summary>
        bool Avoid(Vector3 at)
        {
            if (myRadius < 0f) myRadius = Bounds(pgo, out var mb) ? Mathf.Clamp(Mathf.Max(mb.extents.x, mb.extents.z), 0.08f, 0.45f) : 0.2f;
            if ((avoidScan -= Time.fixedDeltaTime) > 0f) return blockedFor > 0f;
            avoidScan = 0.15f;
            Vector3 dir = path[next] - at; dir.y = 0f;
            float look = Mathf.Min(1.3f, dir.magnitude + 0.2f);
            if (dir.sqrMagnitude < 0.0004f) { blockedFor = 0f; return false; }
            dir.Normalize();
            PhysGrabObject block = null; float nearest = float.MaxValue;
            foreach (var h in Physics.SphereCastAll(at, myRadius * 0.9f, dir, look, ~0, QueryTriggerInteraction.Ignore))
            {
                var o = h.collider.GetComponentInParent<PhysGrabObject>();
                if (!o || o == pgo || o.dead || o.GetComponent<PhysGrabHinge>()) continue;        // walls are the nav mesh's job, doors are Doors()'
                if (o.GetComponent<PlayerTumble>() || o.GetComponent<EnemyRigidbody>() || o.playerGrabbing.Count > 0) continue;
                if (h.distance < nearest) { nearest = h.distance; block = o; }
            }
            if (!block || block == sidestepped) { blockedFor = 0f; return false; }
            if (!Bounds(block, out var bb)) { blockedFor = 0f; return false; }
            Vector3 c = bb.center; c.y = at.y;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            float off = Mathf.Max(bb.extents.x, bb.extents.z) + myRadius + 0.15f;
            float lean = Vector3.Dot(c - at, side);                                    // go round on the side it leans away from
            foreach (float sgn in lean > 0f ? new[] { -1f, 1f } : new[] { 1f, -1f })
            {
                Vector3 cand = c + side * sgn * off;
                if (!NavMesh.SamplePosition(cand - Vector3.up * Height, out var hit, 0.6f, NavMesh.AllAreas)) continue;
                cand = hit.position + Vector3.up * Height;
                if (!Clear(at, cand, myRadius * 0.8f) || !Clear(cand, path[next], myRadius * 0.8f)) continue;
                path.Insert(next, cand);
                sidestepped = block; blockedFor = 0f;
                return false;
            }
            // No room either side (a cart in a corridor, say): lift it over the top, if the ceiling allows, and carry on.
            if (myBelow < 0f) myBelow = Bounds(pgo, out var lb) ? Mathf.Max(0f, pgo.rb.position.y - lb.min.y) : 0.2f;
            float top = Mathf.Max(at.y, bb.max.y + myBelow + 0.15f);
            float past = Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(dir.x), 0f, Mathf.Abs(dir.z)))) + myRadius + 0.3f;
            Vector3 up = new Vector3(at.x, top, at.z);
            Vector3 beyond = c + dir * past; beyond.y = top;
            if (Clear(at, up, myRadius * 0.8f) && Clear(up, beyond, myRadius * 0.8f))
            {
                path.Insert(next, beyond);
                path.Insert(next, up);
                sidestepped = block; blockedFor = 0f;
                Plugin.Log.LogInfo($"SCP-662: lifting over {block.name}");
                return false;
            }
            // No way over either: wait a moment (it may get moved), then push on past it as before.
            blockedFor += 0.15f;
            if (blockedFor > 1.5f) { sidestepped = block; blockedFor = 0f; return false; }
            return true;
        }

        void LetGo()
        {
            if (pgo && pgo.rb)
            {
                pgo.OverrideIndestructible(1f);   // set down gently: no damage from the short drop
                pgo.OverrideKinematic(0f);
            }
            Destroy(this);
        }
    }
}
