using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

namespace SCPItems
{
    /// <summary>
    /// A friendly creature that is also loot: players can pick it up and carry it like any valuable, and monsters
    /// ignore it. When it's left alone and has settled, the host walks it along the nav mesh by steering its rigidbody,
    /// keeping it upright. In a cart it's just loot; in the truck or an extraction point it stands but stays where it is.
    /// </summary>
    internal abstract class Creature : MonoBehaviour
    {
        protected PhotonView photonView;
        protected PhysGrabObject physGrabObject;
        protected static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        Vector3[] path; int next; float repath, still;
        Vector3 goal;
        protected bool walking;
        protected bool steering;            // host: a subclass is flying it itself (steer is the velocity), no path
        protected Vector3 steer;
        protected Vector3 facing;           // host: where to look when standing still (zero = keep heading)

        protected abstract float Speed { get; }
        /// <summary>How long it must be nearly still (after a throw or a fall) before it moves itself again.</summary>
        protected virtual float SettleTime => 1f;

        protected virtual void Awake()
        {
            photonView = GetComponent<PhotonView>();
            physGrabObject = GetComponent<PhysGrabObject>();
        }

        protected bool Held => physGrabObject && physGrabObject.playerGrabbing.Count > 0;

        protected virtual bool InCart => physGrabObject && physGrabObject.impactDetector && physGrabObject.impactDetector.inCart;
        /// <summary>At an extraction point it stands up, but doesn't wander off (it would walk out of the sale).</summary>
        protected bool StayPut => physGrabObject && physGrabObject.roomVolumeCheck &&
            physGrabObject.roomVolumeCheck.inExtractionPoint;   // the truck is fine: they come along
        float hopWait;

        /// <summary>Host: on its feet and free to move (not held, thrown, stowed or still tumbling).</summary>
        protected bool Free { get; private set; }

        protected virtual void FixedUpdate()
        {
            Free = false;
            if (!IsHost || !SemiFunc.RunIsLevel() || !physGrabObject || !physGrabObject.rb) return;
            var rb = physGrabObject.rb;
            float dt = Time.fixedDeltaTime;
            if (Held || rb.isKinematic || InCart) { still = 0f; walking = false; return; }
            still = rb.linearVelocity.magnitude < 0.6f || walking || steering ? still + dt : 0f;
            if (still < SettleTime) return;
            Free = true;
            physGrabObject.OverrideIndestructible(0.3f);
            // Its own little steps and hops aren't noise for monsters to come and investigate (SCP-939 hears everything).
            if (physGrabObject.impactDetector) physGrabObject.impactDetector.OverrideEnemyInvestigateDisable(1f);   // long enough to cover a hop landing
            if (StayPut) walking = false;
            // Lying on its side: a little hop to get up.
            if (hopWait > 0f) hopWait -= dt;
            else if (Vector3.Angle(transform.up, Vector3.up) > 35f) { rb.AddForce(Vector3.up * 1.2f, ForceMode.VelocityChange); hopWait = 1.2f; }

            Vector3 fwd = transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Vector3 move = Vector3.zero;
            if (walking && path != null)
            {
                if ((repath -= dt) <= 0f) WalkTo(goal);
                if (next < path.Length)
                {
                    Vector3 to = path[next] - rb.position; to.y = 0f;
                    if (to.magnitude < 0.25f) next++;
                    else { move = to.normalized; fwd = move; }
                }
                else walking = false;
            }
            if (move == Vector3.zero && facing.sqrMagnitude > 0.01f) fwd = facing;
            Vector3 v = move * Speed;
            if (steering) { v = steer; walking = false; }
            rb.linearVelocity = new Vector3(v.x, Mathf.Min(rb.linearVelocity.y, 1f), v.z);
            rb.angularVelocity = Vector3.zero;
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(fwd.normalized, Vector3.up), dt * 6f));
        }

        /// <summary>Host: head for a spot (re-planned every second while walking).</summary>
        protected void WalkTo(Vector3 where)
        {
            goal = where; repath = 1f; walking = false;
            if (StayPut) return;
            if (!NavMesh.SamplePosition(transform.position, out var a, 2.5f, NavMesh.AllAreas)) return;   // floaters can be well above it
            if (!NavMesh.SamplePosition(where, out var b, 2f, NavMesh.AllAreas)) return;
            var nav = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, nav) || nav.corners.Length < 2) return;
            path = nav.corners; next = 1; walking = true;
        }

        protected void Stop() => walking = false;

        /// <summary>Host: the nearest living player within range, or null.</summary>
        protected PlayerAvatar NearestPlayer(float range, out float dist)
        {
            PlayerAvatar near = null; dist = range;
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p.isDisabled || p.deadSet) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d < dist) { dist = d; near = p; }
            }
            return near;
        }
    }
}
