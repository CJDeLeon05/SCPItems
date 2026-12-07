using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SCPItems
{
    /// <summary>
    /// SCP-513, "A Cowbell". Level loot. Ring it, or drop or throw it, and it rings, and whoever held it last is followed
    /// for the rest of the level by a copy of themselves that only they can see: it stands at the far end of corridors
    /// and doorways, or behind them, staring. Walk up to it or stare too long and the screen glitches and it's gone,
    /// until next time. It never does anything. Model and sounds from SCP: Containment Breach (CC BY-SA 3.0).
    /// </summary>
    internal class Scp513 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp513" };
        static readonly AudioClip[] rings = new AudioClip[3];
        const float HearRange = 30f;   // how far the ring sound carries

        protected override string Hint => Build.UseTag("SCP-513");

        // Host
        float ringWait, letGo = 99f; PlayerAvatar lastHolder;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-513", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.BellValueMin.Value, Plugin.BellValueMax.Value, boxGrow: 1.0f);
            Build.Feel(go, "Light+", "Strong+", "Metal Hollow Small");   // a tin cowbell
            go.AddComponent<Scp513>();
            Build.RegisterLoot(go, Plugin.BellInLevels.Value);
        }

        void Start()
        {
            if (!rings[0]) for (int i = 0; i < rings.Length; i++) rings[i] = SlAssets.LoadSound("scp513_bell" + (i + 1));
            var hit = physGrabObject ? physGrabObject.impactDetector : null;
            if (hit) { hit.onImpactMedium.AddListener(Knock); hit.onImpactHeavy.AddListener(Knock); }
        }

        /// <summary>Host: who has it, and how long since they let go.</summary>
        void FixedUpdate()
        {
            if (!IsHost || !physGrabObject) return;
            float dt = Time.fixedDeltaTime;
            if (ringWait > 0f) ringWait -= dt;
            letGo += dt;
            foreach (var g in physGrabObject.playerGrabbing)
                if (g && g.playerAvatar) { lastHolder = g.playerAvatar; letGo = 0f; break; }
        }

        /// <summary>Host: a real knock (the game's own medium or heavy impact) rings it, but only when it's been dropped or
        /// thrown: not while it's carried, not in the cart, and not when something bumps it long after it was let go.</summary>
        void Knock()
        {
            if (!IsHost || !SemiFunc.RunIsLevel() || ringWait > 0f || !lastHolder) return;
            if (physGrabObject.playerGrabbing.Count > 0 || letGo > 3f || InCartNow) return;
            Ring(lastHolder);
        }

        bool InCartNow => physGrabObject.impactDetector && physGrabObject.impactDetector.inCart;

        /// <summary>Host: [E] while holding it rings it, on purpose.</summary>
        protected override void HostWork(PlayerAvatar p)
        {
            if (!SemiFunc.RunIsLevel() || ringWait > 0f) return;
            lastHolder = p;
            Ring(p);
        }

        /// <summary>Host: it rings, and who rang it is followed.</summary>
        void Ring(PlayerAvatar by)
        {
            ringWait = 2.5f;
            int victim = by && by.photonView ? by.photonView.ViewID : -1;
            int which = Random.Range(0, rings.Length);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RingRPC), RpcTarget.All, which, victim);
            else RingRPC(which, victim);
        }

        /// <summary>In the room the bell is in: sharing one of its room volumes, or (where a volume is missing) right next to it.</summary>
        bool SameRoom(PlayerAvatar p)
        {
            if (Vector3.Distance(p.transform.position, transform.position) < 4f) return true;
            var mine = physGrabObject && physGrabObject.roomVolumeCheck ? physGrabObject.roomVolumeCheck.CurrentRooms : null;
            var theirs = p.RoomVolumeCheck ? p.RoomVolumeCheck.CurrentRooms : null;
            if (mine == null || theirs == null) return false;
            foreach (var r in mine) if (r && theirs.Contains(r)) return true;
            return false;
        }

        [PunRPC]
        public void RingRPC(int which, int victim, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(rings[Mathf.Clamp(which, 0, rings.Length - 1)], transform.position, transform, 1f, HearRange);
            // Whoever rang it, and everyone else in the same room, is followed (each by their own copy).
            var me = PlayerAvatar.instance;
            if (!me || me.isDisabled || me.deadSet) return;
            var who = victim >= 0 ? SemiFunc.PlayerAvatarGetFromPhotonID(victim) : null;
            if (who == me || SameRoom(me)) Scp513Follower.Begin();
        }
    }

    /// <summary>
    /// SCP-513-1, on the haunted player's own game only (nobody else has one, so nobody else can see it). A still copy of
    /// their robot, put somewhere it can be seen from a distance, staring at them.
    /// </summary>
    internal class Scp513Follower : MonoBehaviour
    {
        static Scp513Follower haunting;

        GameObject copy;
        float middle = 0.6f;   // height of the copy's middle above its feet: what you look at
        float wait, shownFor, staredFor, stareLimit, glanceAway, vanishing = -1f;
        bool glanced;

        internal static void Begin()
        {
            if (haunting) return;
            haunting = new GameObject("SCP-513-1").AddComponent<Scp513Follower>();   // part of the level: gone with it
            Plugin.Log.LogInfo("SCP-513: you rang it.");
        }

        void Awake() => wait = Random.Range(8f, 15f);   // the first one comes soon
        void OnDestroy() { if (copy) Destroy(copy); if (haunting == this) haunting = null; }

        static Transform Cam()
        {
            if (CameraUtils.Instance && CameraUtils.Instance.MainCamera) return CameraUtils.Instance.MainCamera.transform;
            return Camera.main ? Camera.main.transform : null;
        }

        void Update()
        {
            if (!SemiFunc.RunIsLevel()) { Destroy(gameObject); return; }
            var me = PlayerAvatar.instance; var cam = Cam();
            if (!me || !cam || me.isDisabled || me.deadSet) { Hide(); return; }
            float dt = Time.deltaTime;

            if (vanishing >= 0f)
            {
                // The glitch is up: it goes while the screen is a mess.
                if ((vanishing += dt) >= 0.12f) { Hide(); vanishing = -1f; wait = Next(); }
                return;
            }
            if (!copy)
            {
                if ((wait -= dt) > 0f) return;
                if (!Appear(me, cam)) wait = 3f;
                return;
            }

            // Stare back.
            Vector3 head = copy.transform.position + Vector3.up * middle;
            Vector3 face = me.transform.position - copy.transform.position; face.y = 0f;
            if (face.sqrMagnitude > 0.01f)
                copy.transform.rotation = Quaternion.Slerp(copy.transform.rotation, Quaternion.LookRotation(face), dt * 2f);

            shownFor += dt;
            float dist = Vector3.Distance(me.transform.position, copy.transform.position);
            Vector3 to = head - cam.position;
            float angle = Vector3.Angle(cam.forward, to);
            bool sight = Clear(cam.position, head);
            // On screen: inside the camera's picture (not just roughly ahead), with nothing in the way.
            var lens = cam.GetComponent<Camera>();
            Vector3 vp = lens ? lens.WorldToViewportPoint(head) : new Vector3(0.5f, 0.5f, angle < 40f ? 1f : -1f);
            bool inView = sight && vp.z > 0f && vp.x > 0.03f && vp.x < 0.97f && vp.y > 0.03f && vp.y < 0.97f;
            if (sight && angle < 10f) staredFor += dt;

            if (staredFor > stareLimit) { Vanish(); return; }
            // Seen up close (right in front of you): gone at once.
            if (inView && dist < Close) { Vanish(); return; }
            if (dist < Plugin.BellVanishDistance.Value)
            {
                // Walked up to it: gone in a glitch, if you've seen it. Never seen (you walked past it): it just isn't
                // there any more, and turns up somewhere else later.
                if (glanced || inView) Vanish(); else { Hide(); wait = Random.Range(5f, 15f); }
                return;
            }
            // Seen, then looked away from: sometimes it isn't there when you look back.
            if (inView) { glanced = true; glanceAway = 0f; }
            else if (glanced && (glanceAway += dt) > 2f) { if (Random.value < 0.5f) { Hide(); wait = Next(); } else glanced = false; return; }
            // Left behind, or never noticed: it moves on when nobody's looking.
            if (!inView && (dist > 40f || shownFor > 30f)) { Hide(); wait = Random.Range(5f, 15f); }
        }

        /// <summary>Closer than this and on screen, it goes straight away: twice the walk-up distance (8 m by default).</summary>
        static float Close => Plugin.BellVanishDistance.Value * 2f;

        static float Next() { float a = Plugin.BellEvery.Value; return Random.Range(a * 0.6f, a * 1.4f); }

        void Vanish()
        {
            if (CameraGlitch.Instance) CameraGlitch.Instance.PlayLong();
            vanishing = 0f;
        }

        void Hide()
        {
            if (copy) Destroy(copy);
            copy = null; shownFor = staredFor = glanceAway = 0f; glanced = false;
        }

        /// <summary>Somewhere it can be seen from: off to the side down a corridor ahead, or behind you.</summary>
        bool Appear(PlayerAvatar me, Transform cam)
        {
            Vector3 p = me.transform.position;
            Vector3 fwd = cam.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) fwd = me.transform.forward; fwd.Normalize();
            for (int i = 0; i < 30; i++)
            {
                bool behind = Random.value < 0.35f;
                float yaw = behind ? Random.Range(140f, 220f) : Random.Range(18f, 50f) * (Random.value < 0.5f ? -1f : 1f);
                float far = behind ? Random.Range(Close + 2f, Close + 6f) : Random.Range(Close + 2f, 22f);
                Vector3 want = p + Quaternion.Euler(0f, yaw, 0f) * fwd * far;
                if (!NavMesh.SamplePosition(want, out var hit, 2f, NavMesh.AllAreas)) continue;
                Vector3 at = hit.position;
                if (Mathf.Abs(at.y - p.y) > 3f) continue;
                float d = Vector3.Distance(at, p);
                if (d < Close + 2f) continue;   // far enough that you can look at it for a bit
                if (!Clear(cam.position, at + Vector3.up * 1.3f) || !Clear(cam.position, at + Vector3.up * 0.5f)) continue;
                float ang = Vector3.Angle(cam.forward, at + Vector3.up * 1.3f - cam.position);
                if (behind ? ang < 75f : ang < 15f) continue;   // never pops up where you're looking
                copy = CopyOf(me);
                if (!copy) return false;
                var rs = copy.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    middle = Mathf.Clamp(b.center.y - copy.transform.position.y, 0.3f, 1.5f);
                }
                Vector3 face = p - at; face.y = 0f;
                copy.transform.SetPositionAndRotation(at, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward));
                stareLimit = Random.Range(3.5f, 6f);   // long enough to get a good look at it
                return true;
            }
            return false;
        }

        // What blocks seeing it: walls, closed doors and furniture, like the game's own sight checks (less players).
        static readonly int Walls = LayerMask.GetMask("Default", "PhysGrabObject", "PhysGrabObjectCart", "PhysGrabObjectHinge", "StaticGrabObject");

        static bool Clear(Vector3 a, Vector3 b) => !Physics.Linecast(a, b, Walls, QueryTriggerInteraction.Ignore);

        /// <summary>The copy's part that matches <paramref name="part"/> of the original (same path under the root).</summary>
        static Transform Twin(Transform root, Transform copyRoot, Transform part)
        {
            if (!part || !part.IsChildOf(root)) return null;
            var path = new System.Collections.Generic.List<int>();
            for (var t = part; t != root; t = t.parent) path.Add(t.GetSiblingIndex());
            var c = copyRoot;
            for (int i = path.Count - 1; i >= 0; i--) { if (path[i] >= c.childCount) return null; c = c.GetChild(path[i]); }
            return c;
        }

        /// <summary>A still copy of your own robot (colour, cosmetics and all), with nothing in it that runs.</summary>
        static GameObject CopyOf(PlayerAvatar me)
        {
            var vis = me.playerAvatarVisuals;
            if (!vis) return null;
            // Copy it into an inactive holder, so none of its scripts wake up and start following the real you.
            var holder = new GameObject("SCP-513-1 holder"); holder.SetActive(false);
            var go = Instantiate(vis.gameObject, holder.transform);
            // Stand it up straight: the game twists the legs, upper body and head on their own every frame (walking
            // backwards, looking about), and the copy would keep that pose, its head or legs turned away from you.
            foreach (var t in new[] { vis.legTwistTransform, vis.headLookAtTransform, vis.headUpTransform, vis.headSideTransform,
                                      vis.bodyTopUpTransform, vis.bodyTopSideTransform, vis.leanTransform, vis.tiltTransform })
            {
                var twin = Twin(vis.transform, go.transform, t);
                if (twin) twin.localRotation = Quaternion.identity;
            }
            go.name = "SCP-513-1";
            // Scripts first, then audio filters, then audio sources, then the rest: each needs the one before it gone.
            for (int pass = 0; pass < 4; pass++)
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                {
                    if (!c || c is Transform || c is Renderer || c is MeshFilter || c is Animator) continue;
                    int order = c is MonoBehaviour ? 0 : c.GetType().Name.EndsWith("Filter") ? 1 : c is AudioSource ? 2 : 3;
                    if (order == pass) DestroyImmediate(c);
                }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) r.shadowCastingMode = ShadowCastingMode.On;   // your own body is drawn as a shadow only
            var anim = go.GetComponent<Animator>();
            if (anim) { anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
            go.transform.SetParent(null, false);
            go.transform.localScale = vis.transform.lossyScale;
            Destroy(holder);
            return go;
        }
    }
}
