using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-035, the "Possessive Mask". Small loot. Every player who sets eyes on it is remembered; some while after the
    /// first look it ends up on the face of one of them, and it won't come off. It talks while it's worn (Containment
    /// Breach's voice lines), and the wearer says things they didn't mean to. It's still loot: worn into the extraction
    /// point, it counts. While it's on, it slowly takes the wearer's health; somebody else can grab it off their face. Worked like LobCorpItems' Red Shoes: the host keeps who has seen it and picks the wearer, carries
    /// the (hidden, untouchable) valuable along with them, and every game draws the mask on the wearer's face.
    /// Model and voice from SCP: Containment Breach (CC BY-SA 3.0).
    /// </summary>
    internal class Scp035 : MonoBehaviour
    {
        internal static readonly string[] Parts = { "scp035" };
        const float MaskHeight = 0.22f;
        // Only CB's Whispers1: its Whispers2 is near-clipping noise, about 20 dB louder than this.
        static readonly AudioClip[] whispers = new AudioClip[1];

        // Said by the wearer, in their own TTS voice, as if it were them talking.
        static readonly string[] Taken = { "Oh. Oh, that's better.", "I can see so much more now.", "It fits. It fits perfectly." };
        static readonly string[] Wearing =
        {
            "I feel wonderful. Don't you want to feel like this?",
            "We should keep going. Deeper.",
            "Nobody's taking this off me.",
            "Why are you all looking at me like that?",
            "It's not talking to me. Stop asking.",
        };

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-035", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Tune.MaskValueMin, Tune.MaskValueMax, boxGrow: 1.05f, scale: 1.5f);   // Semibot-sized
            Build.Feel(go, "Light+", "Strong+", "Ceramic Small");     // a porcelain mask
            go.AddComponent<Scp035>();
            Build.RegisterLoot(go, true);
        }

        PhysGrabObject grab;
        PhotonView view;
        Collider[] colliders;
        Renderer[] modelRenderers;
        Mesh mesh; Material material;
        PlayerAvatar wearer;
        bool physicsSuspended, savedKinematic, savedGravity;
        LayerMask savedExclude;

        // A worn mask has no physical contacts, on every client. Excluded layers, not detectCollisions = false:
        // that one hides it from raycasts too, and a grab is a raycast, so nobody could take it off.
        void SuspendWornPhysics()
        {
            if (!grab || !grab.rb) return;
            var rb = grab.rb;
            if (!physicsSuspended)
            {
                savedKinematic = rb.isKinematic;
                savedGravity = rb.useGravity;
                savedExclude = rb.excludeLayers;
                physicsSuspended = true;
            }
            if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            grab.OverrideKinematic(0.2f);
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.excludeLayers = ~0;
        }

        void RestoreWornPhysics()
        {
            if (!physicsSuspended) return;
            physicsSuspended = false;
            if (!grab || !grab.rb) return;
            grab.OverrideKinematic(0f);
            grab.rb.isKinematic = savedKinematic;
            grab.rb.useGravity = savedGravity;
            grab.rb.excludeLayers = savedExclude;
        }

        // Host: who has seen it, and when it chooses (seconds left, from the first look).
        readonly HashSet<int> seenBy = new HashSet<int>();
        float chooseIn = -1f;
        PlayerAvatar heldBy; float heldFor;
        // This game: has its own player been reported as having seen it, and when to look next.
        bool reportedSeen; float lookTimer;
        float mutterIn, whisperIn, drainIn;

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            colliders = GetComponentsInChildren<Collider>(true);
            var model = transform.Find("SL Model");
            modelRenderers = model ? model.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            var mf = model ? model.GetComponentInChildren<MeshFilter>() : null;
            if (mf) { mesh = mf.sharedMesh; var r = mf.GetComponent<Renderer>(); if (r) material = r.sharedMaterial; }
            if (!whispers[0])
                for (int i = 0; i < whispers.Length; i++) whispers[i] = SlAssets.LoadSound("scp035_whispers" + (i + 1));
            whisperIn = Random.Range(20f, 40f);
        }

        void Send(string rpc, params object[] args)
        {
            bool toHost = rpc == nameof(SeenRPC) || rpc == nameof(PutOnRPC);
            if (SemiFunc.IsMultiplayer() && view) view.RPC(rpc, toHost ? RpcTarget.MasterClient : RpcTarget.All, args);
            else if (rpc == nameof(WearRPC)) WearRPC((int)args[0]);
            else if (rpc == nameof(PutOnRPC)) PutOnRPC((int)args[0]);
            else if (rpc == nameof(SeenRPC)) SeenRPC((int)args[0]);
            else TakeOffRPC();
        }

        void Update()
        {
            if (!grab) return;
            if (!wearer)
            {
                if (grab.grabbedLocal && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, Build.UseTag("SCP-035"));
                // Holding it, you can just put it on.
                if (grab.grabbedLocal && SemiFunc.RunIsLevel() && PlayerAvatar.instance && PlayerAvatar.instance.photonView
                    && PlayerController.instance && PlayerController.instance.InputDisableTimer <= 0f && SemiFunc.InputDown(InputKey.Interact))
                    Send(nameof(PutOnRPC), PlayerAvatar.instance.photonView.ViewID);
                if (!SemiFunc.RunIsLevel()) return;
                // Lying about: now and then a whisper, for whoever's close.
                if ((whisperIn -= Time.deltaTime) <= 0f)
                {
                    whisperIn = Random.Range(40f, 80f);
                    var me = PlayerAvatar.instance;
                    if (me && Vector3.Distance(me.transform.position, transform.position) < 6f)
                        SlAssets.Play(whispers[Random.Range(0, whispers.Length)], transform.position, transform, 0.35f, 6f);
                }
                if (IsHost) HeldTooLong();
                if (Secured) return;                              // in a cart, the truck or the extraction point: it waits
                Look();
                if (IsHost) Choose();
                return;
            }
            // Worn: nothing can break it, and the wearer can't take it off themselves (somebody else can grab it off).
            SuspendWornPhysics();
            grab.OverrideIndestructible(0.2f);
            if (wearer.isLocal && grab.grabbedLocal && PhysGrabber.instance) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
            PullOff();
            if (IsHost)
            {
                // Dead (or gone): it comes off where the wearer fell.
                if (wearer.deadSet || wearer.isDisabled || !wearer.gameObject.activeInHierarchy) { TakeOff(); return; }
                // Somebody else got hold of it: off it comes, in their hands.
                foreach (var g in grab.playerGrabbing)
                    if (g && g.playerAvatar && g.playerAvatar != wearer) { Plugin.Log.LogInfo($"SCP-035: {g.playerAvatar.name} pulled it off."); Send(nameof(TakeOffRPC)); grab.OverrideKinematic(0f); return; }
                // It feeds, slowly.
                if ((drainIn -= Time.deltaTime) <= 0f)
                {
                    drainIn = Tune.MaskDrainSeconds;
                    if (wearer.playerHealth) wearer.playerHealth.HurtOther(1, wearer.transform.position, false);
                }
            }
            // The wearer's own game: they say something now and then.
            if (wearer.isLocal && !wearer.isDisabled && (mutterIn -= Time.deltaTime) <= 0f)
            {
                mutterIn = NextVoice() * 1.5f;
                wearer.ChatMessageSend(Wearing[Random.Range(0, Wearing.Length)]);
            }
        }

        /// <summary>This game: its player clicks on the mask they see on somebody's face, and has hold of it, whatever part of the
        /// wearer the game would have grabbed first (knocked down, their whole body is in the way). The host then takes it off.</summary>
        void PullOff()
        {
            var hand = PhysGrabber.instance; var me = PlayerAvatar.instance;
            if (wearer.isLocal || !face || !face.activeInHierarchy || !hand || !me || me.isDisabled || grab.grabbedLocal) return;
            if (!SemiFunc.InputDown(InputKey.Grab) || !PlayerController.instance || PlayerController.instance.InputDisableTimer > 0f) return;
            // Hands free, or they've only just caught the wearer's body with this same click.
            if (hand.grabbed && !(wearer.tumble && hand.grabbedPhysGrabObject == wearer.tumble.physGrabObject)
                && !(wearer.healthGrab && hand.grabbedObjectTransform == wearer.healthGrab.transform)) return;
            var eye = me.localCamera.GetOverrideTransform();
            Vector3 to = face.transform.position - eye.position;
            float ahead = Vector3.Dot(to, eye.forward);
            if (ahead <= 0f || to.magnitude > hand.grabRange) return;
            float size = MaskHeight * face.transform.lossyScale.y;
            if ((to - eye.forward * ahead).magnitude > size * 0.6f) return;
            if (Physics.Linecast(eye.position, face.transform.position, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) return;   // a wall
            hand.OverrideMinimumGrabTime(grab, 0.25f);
        }

        /// <summary>It won't go on its own onto someone this close to dead.</summary>
        static bool Healthy(PlayerAvatar p) => p && p.playerHealth && p.playerHealth.health >= Tune.MaskMinHealth;

        static float NextVoice() { float a = Tune.MaskVoiceEvery; return Random.Range(a * 0.6f, a * 1.4f); }

        bool Secured => grab.impactDetector && grab.impactDetector.inCart
            || grab.roomVolumeCheck && (grab.roomVolumeCheck.inExtractionPoint || grab.roomVolumeCheck.inTruck);

        /// <summary>Host: hold it long enough without letting go and it goes on your face.</summary>
        void HeldTooLong()
        {
            var holder = grab.playerGrabbing.Count > 0 && grab.playerGrabbing[0] ? grab.playerGrabbing[0].playerAvatar : null;
            if (!holder || holder != heldBy) { heldBy = holder; heldFor = 0f; return; }
            float limit = Tune.MaskHoldSeconds;
            if (limit <= 0f || (heldFor += Time.deltaTime) < limit) return;
            heldBy = null; heldFor = 0f;
            if (!holder.isDisabled && holder.photonView && Healthy(holder) && !Scp714.Wearing(holder)) Send(nameof(WearRPC), holder.photonView.ViewID);
        }

        /// <summary>This game: does its player see the mask (on screen, near enough, nothing in the way)? Tell the host, once.</summary>
        void Look()
        {
            if (reportedSeen || (lookTimer -= Time.deltaTime) > 0f) return;
            lookTimer = 0.25f;
            var me = PlayerAvatar.instance;
            var cam = CameraUtils.Instance ? CameraUtils.Instance.MainCamera : Camera.main;
            if (!me || me.isDisabled || !me.photonView || !cam) return;
            Vector3 target = grab.centerPoint, from = cam.transform.position, d = target - from;
            if (d.magnitude > Tune.MaskSightRange) return;
            Vector3 vp = cam.WorldToViewportPoint(target);
            if (vp.z <= 0f || vp.x < 0.05f || vp.x > 0.95f || vp.y < 0.05f || vp.y > 0.95f) return;
            foreach (var hit in Physics.RaycastAll(from, d, d.magnitude, SemiFunc.LayerMaskGetVisionObstruct(), QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(me.transform)) continue;
                if (grab.playerGrabbing.Count > 0 && hit.rigidbody && hit.rigidbody == grab.rb) continue;
                return;
            }
            reportedSeen = true;
            Send(nameof(SeenRPC), me.photonView.ViewID);
        }

        /// <summary>Host: some while after the first look, it chooses one of the players who saw it.</summary>
        void Choose()
        {
            if (chooseIn < 0f || (chooseIn -= Time.deltaTime) > 0f) return;
            var pick = new List<PlayerAvatar>();
            foreach (var id in seenBy)
            {
                var p = SemiFunc.PlayerAvatarGetFromPhotonID(id);
                if (p && !p.isDisabled && p.gameObject.activeInHierarchy && p.photonView && Healthy(p) && !Scp714.Wearing(p)) pick.Add(p);   // SCP-714 carriers can't be taken
            }
            if (pick.Count == 0) { chooseIn = 2f; return; }                        // nobody fit to take: wait
            Send(nameof(WearRPC), pick[Random.Range(0, pick.Count)].photonView.ViewID);
        }

        [PunRPC]
        public void PutOnRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!IsHost || wearer) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (p && !p.isDisabled && p.photonView) Send(nameof(WearRPC), playerViewID);
        }

        [PunRPC]
        public void SeenRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!IsHost || wearer) return;
            if (seenBy.Add(playerViewID) && chooseIn < 0f)
                chooseIn = Random.Range(Tune.MaskChooseMin, Mathf.Max(Tune.MaskChooseMin, Tune.MaskChooseMax));
        }

        void FixedUpdate()
        {
            // Host: the valuable itself rides along with the wearer, so the extraction point (and the map) find it there.
            if (!wearer || !grab || !grab.rb) return;
            SuspendWornPhysics();
            if (!IsHost) return;
            if (wearer.deadSet || wearer.isDisabled) return;
            lastFeet = wearer.transform.position;
            lastFacing = Flat(wearer.transform.forward);
            grab.OverrideKinematic(0.2f);
            // On the face, where everybody else sees it (and can reach it to grab it off).
            Vector3 at = face ? face.transform.position : wearer.transform.position + Vector3.up * 1.2f;
            grab.rb.MovePosition(at);
            grab.rb.MoveRotation(Quaternion.LookRotation(lastFacing));
        }

        Vector3 lastFeet, lastFacing = Vector3.forward;

        /// <summary>Host: off the wearer, and dropped where they last stood.</summary>
        void TakeOff()
        {
            if (!wearer) return;
            Vector3 at = lastFeet != Vector3.zero ? lastFeet : wearer.transform.position;
            Send(nameof(TakeOffRPC));
            if (!grab || !grab.rb) return;
            grab.OverrideKinematic(0f);
            grab.rb.isKinematic = false;
            grab.Teleport(at + Vector3.up * 0.5f + lastFacing * 0.3f, Quaternion.LookRotation(lastFacing));
            grab.rb.linearVelocity = Vector3.up * 1.5f + lastFacing;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        [PunRPC]
        public void WearRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (SemiFunc.IsMultiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p || wearer) return;
            wearer = p; lastFeet = Vector3.zero;
            SuspendWornPhysics();
            drainIn = Tune.MaskDrainSeconds;
            // The wearer's own game: no colliders (they'd sit in front of the camera and catch every grab and look).
            // Everyone else's: still there, on the face, to grab it off by.
            if (p.isLocal) foreach (var c in colliders) if (c) c.enabled = false;
            foreach (var r in modelRenderers) if (r) r.enabled = false;
            if (p.isLocal)
            {
                if (PhysGrabber.instance && grab && grab.grabbedLocal) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
                p.ChatMessageSend(Taken[Random.Range(0, Taken.Length)]);
                mutterIn = NextVoice() * 1.5f;
            }
            Plugin.Log.LogInfo($"SCP-035 is on {p.name}'s face.");
            PutOnFace(p);
        }

        [PunRPC]
        public void TakeOffRPC(PhotonMessageInfo info = default)
        {
            if (SemiFunc.IsMultiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            if (!wearer) return;
            wearer = null;
            RestoreWornPhysics();
            ClearFace();
            seenBy.Clear(); chooseIn = -1f; reportedSeen = false;
            foreach (var c in colliders) if (c) c.enabled = true;
            foreach (var r in modelRenderers) if (r) r.enabled = true;
            if (IsHost && grab) grab.OverrideKinematic(0f);
        }

        void OnDisable() => RestoreWornPhysics();
        void OnDestroy() { RestoreWornPhysics(); ClearFace(); }

        // ------------------------------------------------------------------ the mask on the face (every player's game)

        GameObject face; Renderer faceRef;

        void ClearFace() { if (face) Destroy(face); face = null; faceRef = null; }

        /// <summary>Measure the wearer's head, and put the mask over the front of it, hung on the head so it moves with it.</summary>
        void PutOnFace(PlayerAvatar p)
        {
            ClearFace();
            var cos = p.playerCosmetics;
            Transform anchor = null;
            var meshes = new List<Renderer>();
            if (cos && cos.cosmeticParents != null)
            {
                foreach (var t in new[] { SemiFunc.CosmeticType.Eyewear, SemiFunc.CosmeticType.FaceTop, SemiFunc.CosmeticType.Hat })
                {
                    var cp = cos.cosmeticParents.Find(x => x.cosmeticType == t);
                    if (cp != null && cp.parent) { anchor = cp.parent; break; }
                }
                foreach (var t in new[] { SemiFunc.CosmeticType.HeadTopMesh, SemiFunc.CosmeticType.HeadBottomMesh })
                {
                    var cp = cos.cosmeticParents.Find(x => x.cosmeticType == t);
                    if (cp?.baseMeshes != null) foreach (var m in cp.baseMeshes) if (m) meshes.AddRange(m.GetComponentsInChildren<Renderer>(true));
                }
            }
            meshes.RemoveAll(r => !(r is MeshRenderer || r is SkinnedMeshRenderer));
            if (!anchor) { Plugin.Log.LogWarning($"SCP-035: {p.name} has no head attachment point."); return; }

            var body = p.playerAvatarVisuals ? p.playerAvatarVisuals.transform : p.transform;
            Vector3 fwd = Flat(body.forward);
            // The head's bounds, seen along the way the body faces: its height, and how far forward its face is.
            float minY = float.MaxValue, maxY = float.MinValue, front = float.MinValue; Vector3 sum = Vector3.zero; int n = 0;
            // World bounds: a skinned head's mesh bounds leave out its bones' scale, which made the mask far too small.
            foreach (var r in meshes)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f) continue;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
                    minY = Mathf.Min(minY, c.y); maxY = Mathf.Max(maxY, c.y); front = Mathf.Max(front, Vector3.Dot(c, fwd)); sum += c; n++;
                }
            }
            Vector3 centre; float headH;
            if (n > 0)
            {
                Vector3 mid = sum / n;
                headH = maxY - minY;
                centre = mid + fwd * (front - Vector3.Dot(mid, fwd) + 0.01f);
                centre.y = (minY + maxY) / 2f;
            }
            else { headH = 0.45f; centre = anchor.position + fwd * 0.25f; }
            if (headH < 0.15f || headH > 1.2f) { Plugin.Log.LogDebug($"SCP-035: measured head height {headH:0.00} m looks wrong; using 0.45."); headH = 0.45f; }
            Plugin.Log.LogDebug($"SCP-035: {p.name}'s head is {headH:0.00} m tall; the mask is {headH * Tune.MaskFit:0.00} m.");

            face = new GameObject("SCP-035 (worn)");
            face.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = face.AddComponent<MeshRenderer>(); mr.sharedMaterial = material;
            float k = headH * Tune.MaskFit / MaskHeight;
            face.transform.localScale = Vector3.one * k;
            face.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(fwd));
            face.transform.SetParent(anchor, true);
            faceRef = meshes.Count > 0 ? meshes[0] : null;
            Show();
        }

        void LateUpdate() { if (wearer) { SuspendWornPhysics(); Show(); } }

        /// <summary>Seen as the head is: shadow only on your own head in first person, hidden when the game hides it.</summary>
        void Show()
        {
            if (!face) return;
            bool show = faceRef ? faceRef.enabled && faceRef.gameObject.activeInHierarchy : true;
            if (face.activeSelf != show) face.SetActive(show);
            if (!show || !faceRef) return;
            face.layer = faceRef.gameObject.layer;
            var r = face.GetComponent<MeshRenderer>();
            if (r && r.shadowCastingMode != faceRef.shadowCastingMode) r.shadowCastingMode = faceRef.shadowCastingMode;
        }
    }
}
