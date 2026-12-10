using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

namespace SCPItems
{
    /// <summary>
    /// SCP-529, "Josie the Half-Cat". Level loot: the front half of a tabby cat. Carry her like any loot; put her down
    /// and she gets up and wanders, follows players about, and purrs when you're close. She stays put in a cart
    /// or an extraction point. Monsters ignore her.
    /// </summary>
    internal class Scp529 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp529_body", "scp529_legL", "scp529_legR" };
        static AudioClip purr, purrHeld;
        static readonly AudioClip[] meows = new AudioClip[4];

        // Host
        Vector3[] path; int next; float think, repath, still, meowIn = 20f;
        Vector3 goal; bool walking;
        float standFor, restLeft;   // how long she has stood still; while restLeft runs she lies down and stays put
        // Every game
        Transform legL, legR, pawL, pawR, model;
        Vector3 lastPos, modelHome; float gait, speedSeen, idle, lie;
        AudioSource purrLoop, purrHeldLoop;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-529", Build.MediumLoot, Parts, ValuableVolume.Type.Medium,
                Plugin.CatValueMin.Value, Plugin.CatValueMax.Value, boxGrow: 1.0f);
            Build.Feel(go, "Medium+", "Strong", "Flesh Medium");        // a (half) cat
            go.AddComponent<Scp529>();
            Build.RegisterLoot(go, Plugin.CatInLevels.Value);
        }

        protected override void Awake()
        {
            base.Awake();
            model = transform.Find("SL Model");
            if (!model) return;
            legL = Pivot(model.Find("scp529_legL"), -1);
            legR = Pivot(model.Find("scp529_legR"), 1);
            pawL = Wrist(legL, model.Find("scp529_legL"), -1);
            pawR = Wrist(legR, model.Find("scp529_legR"), 1);
            modelHome = model.localPosition;
            lastPos = transform.position;
        }

        /// <summary>Hang a leg from its shoulder so it can swing.</summary>
        static Transform Pivot(Transform leg, int side)
        {
            if (!leg) return null;
            var pivot = new GameObject(leg.name + " Pivot") { layer = leg.gameObject.layer }.transform;
            pivot.SetParent(leg.parent, false);
            pivot.localPosition = new Vector3(side * 0.023f, 0.1115f, -0.018f);   // the top of each leg (tools/blender_529.py prints these)
            leg.SetParent(pivot, true);
            return pivot;
        }

        const float WristY = 0.024f;   // the legs are one mesh each: below this is the paw

        /// <summary>Cut the paw off the bottom of a leg onto its own wrist joint, so it can stay flat on the floor.</summary>
        static Transform Wrist(Transform legPivot, Transform leg, int side)
        {
            var mf = leg ? leg.GetComponent<MeshFilter>() : null;
            if (!legPivot || !mf || !mf.sharedMesh) return null;
            var src = mf.sharedMesh;
            var v = src.vertices; var tris = src.triangles;
            var upper = new System.Collections.Generic.List<int>(); var lower = new System.Collections.Generic.List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                float y = (v[tris[i]].y + v[tris[i + 1]].y + v[tris[i + 2]].y) / 3f;
                var to = y < WristY ? lower : upper;
                to.Add(tris[i]); to.Add(tris[i + 1]); to.Add(tris[i + 2]);
            }
            if (lower.Count == 0) return null;
            Mesh Part(System.Collections.Generic.List<int> t)
            {
                var m = Object.Instantiate(src); m.triangles = t.ToArray(); m.RecalculateBounds(); return m;
            }
            var paw = Object.Instantiate(leg.gameObject, leg.parent, false);
            paw.name = leg.name + " Paw";
            paw.GetComponent<MeshFilter>().sharedMesh = Part(lower);
            mf.sharedMesh = Part(upper);
            var wrist = new GameObject(leg.name + " Wrist") { layer = leg.gameObject.layer }.transform;
            wrist.SetParent(legPivot, false);
            wrist.position = leg.TransformPoint(new Vector3(side * 0.023f, WristY, -0.004f));
            paw.transform.SetParent(wrist, true);
            return wrist;
        }

        void Start()
        {
            // Real cat recordings: Kerzoven's "Cat Purr & Meow" (CC0, OpenGameArt).
            if (!purr)
            {
                purr = SlAssets.LoadSound("scp529_purr_sleepy"); purrHeld = SlAssets.LoadSound("scp529_purr_active");
                for (int i = 0; i < meows.Length; i++) meows[i] = SlAssets.LoadSound("scp529_meow" + (i + 1));
            }
            purrLoop = SlAssets.Loop(purr, transform, 0f, 4f);
            purrHeldLoop = SlAssets.Loop(purrHeld, transform, 0f, 4f);
        }

        bool InCart => physGrabObject && physGrabObject.impactDetector && physGrabObject.impactDetector.inCart;
        // At an extraction point she gets up, but stays where she is (just turns to watch you).
        bool StayPut => physGrabObject && physGrabObject.roomVolumeCheck &&
                        physGrabObject.roomVolumeCheck.inExtractionPoint;   // the truck is fine: they come along
        string lastState;
        float hopWait;

        void Report(string state)
        {
            if (state == lastState) return;
            lastState = state;
            Plugin.Log.LogDebug("SCP-529: " + state);
        }

        protected override void Update()
        {
            base.Update();
            Animate();
            if (!IsHost || !SemiFunc.RunIsLevel() || !physGrabObject || !physGrabObject.rb) return;
            if ((meowIn -= Time.deltaTime) <= 0f)
            {
                meowIn = Random.Range(25f, 50f);
                int which = Random.Range(0, meows.Length);
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(MeowRPC), RpcTarget.All, which);
                else MeowRPC(which);
            }
        }

        void FixedUpdate()
        {
            if (!IsHost || !SemiFunc.RunIsLevel() || !physGrabObject || !physGrabObject.rb) return;
            var rb = physGrabObject.rb;
            float dt = Time.fixedDeltaTime;
            // Picked up, thrown, or riding in a cart: she's just loot.
            if (physGrabObject.playerGrabbing.Count > 0) { still = 0f; walking = false; standFor = 0f; restLeft = 0f; Report("held"); return; }
            if (rb.isKinematic) { still = 0f; walking = false; Report("kinematic (game has her frozen)"); return; }
            if (InCart) { still = 0f; walking = false; Report("in a cart"); return; }
            still = rb.linearVelocity.magnitude < 0.6f || walking ? still + dt : 0f;
            if (still < 1f) { Report("settling"); return; }

            // Back on her feet.
            physGrabObject.OverrideIndestructible(0.3f);
            if (physGrabObject.impactDetector) physGrabObject.impactDetector.OverrideEnemyInvestigateDisable(1f);   // her own steps are not noise for monsters
            Vector3 fwd = transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = transform.up; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            // Lying on her side: a little hop to get up.
            if (hopWait > 0f) hopWait -= dt;
            else if (Vector3.Angle(transform.up, Vector3.up) > 35f) { rb.AddForce(Vector3.up * 1.2f, ForceMode.VelocityChange); hopWait = 1.2f; }

            bool stay = StayPut;
            if (stay)
            {
                walking = false;
                var p = NearestPlayer();
                if (p) { Vector3 f = p.transform.position - rb.position; f.y = 0f; if (f.sqrMagnitude > 0.01f) fwd = f; }
                Report("standing (at extraction: stays put)");
            }
            else
            {
                if ((think -= dt) <= 0f) Decide();
                // Stood still a few seconds: she lies down for a good while (Decide leaves her be unless you wander off).
                standFor = walking ? 0f : standFor + dt;
                if (walking) restLeft = 0f;
                else if (restLeft > 0f) restLeft -= dt;
                else if (standFor > 3f) { restLeft = Random.Range(20f, 45f); standFor = -999f; }
                Report(walking ? "walking" : restLeft > 0f ? "lying down" : "standing");
            }
            Vector3 move = Vector3.zero;
            if (walking && path != null)
            {
                if ((repath -= dt) <= 0f) PathTo(goal);
                if (next < path.Length)
                {
                    Vector3 to = path[next] - rb.position; to.y = 0f;
                    if (to.magnitude < 0.25f) next++;
                    else { move = to.normalized; fwd = move; }
                }
                else walking = false;
            }
            Vector3 v = move * Plugin.CatSpeed.Value;
            rb.linearVelocity = new Vector3(v.x, Mathf.Min(rb.linearVelocity.y, 1f), v.z);
            rb.angularVelocity = Vector3.zero;
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(fwd.normalized, Vector3.up), dt * 6f));
        }

        PlayerAvatar NearestPlayer()
        {
            PlayerAvatar near = null; float best = 30f;
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p.isDisabled || p.deadSet) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d < best) { best = d; near = p; }
            }
            return near;
        }

        /// <summary>Host: follow the nearest player, mooch about, or sit.</summary>
        void Decide()
        {
            think = Random.Range(2f, 5f);
            bool resting = restLeft > 0f;
            PlayerAvatar near = null; float best = Plugin.CatFollowRange.Value;
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p.isDisabled || p.deadSet) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d < best) { best = d; near = p; }
            }
            if (resting && (!near || best < 4f)) { walking = false; return; }   // lying down: only up if you've walked off
            if (near && best > 2f)
            {
                Vector3 off = (transform.position - near.transform.position); off.y = 0f;
                PathTo(near.transform.position + off.normalized * 1.2f);
                think = 1.5f;
            }
            else if (!near && Random.value < 0.35f) PathTo(transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1.5f, 4f));
            else walking = false;
        }

        void PathTo(Vector3 where)
        {
            goal = where; repath = 1f; walking = false;
            if (!NavMesh.SamplePosition(transform.position, out var a, 1.5f, NavMesh.AllAreas)) return;
            if (!NavMesh.SamplePosition(where, out var b, 2f, NavMesh.AllAreas)) return;
            var nav = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, nav) || nav.corners.Length < 2) return;
            path = nav.corners; next = 1; walking = true;
        }

        [PunRPC]
        public void MeowRPC(int which, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(meows[Mathf.Clamp(which, 0, meows.Length - 1)], transform.position, transform, 0.8f, 14f);
        }

        /// <summary>Every game: legs trot with her speed; she purrs when you're near or holding her.</summary>
        const float LieDrop = 0.09f;   // leg top (0.112) less the thickness of a folded leg

        void Animate()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.001f);
            Vector3 at = physGrabObject ? physGrabObject.centerPoint : transform.position;
            Vector3 d = at - lastPos; d.y = 0f;
            lastPos = at;
            bool held = physGrabObject && physGrabObject.playerGrabbing.Count > 0;
            speedSeen = Mathf.Lerp(speedSeen, held ? 0f : Mathf.Min(d.magnitude / dt, 3f), dt * 8f);
            gait += dt * speedSeen * 14f;
            float swing = Mathf.Clamp01(speedSeen * 1.2f) * 35f;
            // Held: legs dangle a little.
            float dangle = held ? Mathf.Sin(Time.time * 2.3f) * 8f + 10f : 0f;
            // Still for a while (on her feet, not held): she settles down like a sphinx, front legs stretched out ahead,
            // paws flat on the floor, chest down. Any movement and she's up again.
            bool upright = Vector3.Angle(transform.up, Vector3.up) < 20f;
            idle = !held && upright && speedSeen < 0.15f ? idle + dt : 0f;
            lie = idle > 3f ? Mathf.MoveTowards(lie, 1f, dt * 0.8f) : Mathf.MoveTowards(lie, 0f, dt * 4f);
            float ease = lie * lie * (3f - 2f * lie);
            float fold = -80f * ease;
            if (legL) legL.localRotation = Quaternion.Euler(Mathf.Sin(gait) * swing + dangle + fold, 0f, 0f);
            if (legR) legR.localRotation = Quaternion.Euler(-Mathf.Sin(gait) * swing + dangle * 0.8f + fold * 0.95f, 0f, 0f);
            if (pawL) pawL.localRotation = Quaternion.Euler(-fold, 0f, 0f);   // the wrist bends back so the pad meets the floor
            if (pawR) pawR.localRotation = Quaternion.Euler(-fold * 0.95f, 0f, 0f);
            if (model) model.localPosition = modelHome + Vector3.down * (LieDrop * ease);

            if (!purrLoop) return;
            var me = PlayerController.instance;
            bool mine = physGrabObject && physGrabObject.grabbedLocal;
            float dist = me ? Vector3.Distance(me.transform.position, transform.position) : 99f;
            // Held: the louder, livelier purr. Sitting near you: the sleepy one.
            float want = !mine && dist < 2f && speedSeen < 0.2f ? 0.35f : 0f;
            purrLoop.volume = Mathf.MoveTowards(purrLoop.volume, want, dt * 0.8f);
            if (purrHeldLoop) purrHeldLoop.volume = Mathf.MoveTowards(purrHeldLoop.volume, mine ? 0.5f : 0f, dt * 0.8f);
        }
    }
}
