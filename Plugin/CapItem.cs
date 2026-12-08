using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-268. Hold it and use it to put it on: it jumps onto your head and monsters stop noticing you
    /// for a while, and nobody can see you (as in SL). Talking, or touching or grabbing a monster, takes it off early (that's what breaks
    /// the effect in the SCP entry). Noise still draws monsters to the spot, they just don't notice you there.
    /// The host decides everything; every game hides the wearer.
    /// </summary>
    internal class CapItem : MonoBehaviour
    {
        internal static readonly List<CapItem> All = new List<CapItem>();
        internal static Material HeadMaterial;

        const float VoiceLoudness = 0.025f;   // the level at which the game lets monsters hear you talk
        const float VoiceGrace = 0.15f;       // seconds of talking before it counts (a click or a breath doesn't)
        const float HeadDrop = 0.12f;         // metres the cap sits down over the top of the head

        PhotonView photonView;
        ItemToggle itemToggle;
        PhysGrabObject physGrabObject;
        ItemBattery battery;
        Renderer[] renderers;
        Collider[] colliders;

        // Everyone.
        PlayerAvatar wearer;
        GameObject headCap;
        float wornSeconds, wornLeft, cooldownLeft;

        // Host.
        float until, cooldownUntil, talkTime;

        static Texture2D vignette;

        void Awake()
        {
            photonView = GetComponent<PhotonView>();
            itemToggle = GetComponent<ItemToggle>();
            physGrabObject = GetComponent<PhysGrabObject>();
            battery = GetComponent<ItemBattery>();
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
        }

        void OnEnable()
        {
            All.Add(this);
            Unnoticed.OnGivenAway = GivenAway;
        }

        void OnDisable()
        {
            All.Remove(this);
            if (wearer)
            {
                if (SemiFunc.IsMasterClientOrSingleplayer()) Unnoticed.Remove(wearer);
                Unhide();
                ShowCap(true);
                ClearHead();
                wearer = null;
            }
        }

        void Start()
        {
            var notValuable = GetComponent<NotValuableObject>();
            if (notValuable) notValuable.hasHealth = false;    // a cap doesn't break
        }

        bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        static float WearCost => 100f / Mathf.Max(1, Plugin.CapWearsPerCharge.Value);
        // REPO shows a bar for any charge above zero, so any charge at all is a wear: the bars never lie.
        bool Charged => !battery || battery.batteryLife > 0.5f;

        void Update()
        {
            if (wearer) wornLeft -= Time.deltaTime;
            if (cooldownLeft > 0f) cooldownLeft -= Time.deltaTime;
            if (!wearer && physGrabObject && physGrabObject.grabbedLocal && ItemInfoUI.instance && !SemiFunc.RunIsShop())
            {
                if (!Charged) ItemInfoUI.instance.ItemInfoText(null, "SCP-268: needs charging");
                else if (cooldownLeft > 0f) ItemInfoUI.instance.ItemInfoText(null, $"SCP-268: ready in {Mathf.CeilToInt(cooldownLeft)}s");
            }
            if (!IsHost) return;
            Unnoticed.Tick();

            if ((object)wearer != null && !wearer)
            {
                // The wearer left the game: the cap drops where it was riding.
                Vector3 at = transform.position;
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(TakeOffRPC), RpcTarget.All, 0f);
                else TakeOffRPC(0f);
                physGrabObject.rb.isKinematic = false;
                physGrabObject.Teleport(at, Quaternion.identity);
                return;
            }
            if (wearer)
            {
                HostWorn();
                return;
            }

            if (!itemToggle || !itemToggle.toggleState) return;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(itemToggle.playerTogglePhotonID);
            itemToggle.ToggleItem(false);
            if (SemiFunc.RunIsShop() || RunManager.instance.levelIsShop) return;
            if (!player || player.isDisabled || IsWearingAnother(player)) return;
            if (Time.time < cooldownUntil || !Charged) { Reject(player); return; }
            Wear(player);
        }

        static bool IsWearingAnother(PlayerAvatar p)
        {
            foreach (var cap in All) if (cap.wearer == p) return true;
            return false;
        }

        // ------------------------------------------------------------------ host

        void Wear(PlayerAvatar player)
        {
            float seconds = Plugin.CapSeconds.Value;
            until = Time.time + seconds;
            if (battery)
            {
                float left = battery.batteryLife - WearCost;
                // REPO shows a bar for any charge above zero: don't leave a rounding crumb behind.
                // SetBatteryLife also tells the other players, so their bars and "needs charging" match the host.
                battery.SetBatteryLife(left < WearCost * 0.5f ? 0 : Mathf.Max(1, Mathf.RoundToInt(left)));
            }
            talkTime = 0f;
            int id = player.photonView.ViewID;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(WearRPC), RpcTarget.All, id, seconds);
            else WearRPC(id, seconds);
            Unnoticed.Add(player);
        }

        void HostWorn()
        {
            // Ride along (hidden) so the cap drops where the wearer is when it comes off.
            physGrabObject.rb.isKinematic = true;
            transform.position = wearer.transform.position + Vector3.up * 0.4f;

            bool talking = Plugin.CapBreakOnVoice.Value && wearer.voiceChat && wearer.voiceChat.clipLoudness > VoiceLoudness;
            talkTime = talking ? talkTime + Time.deltaTime : 0f;

            if (wearer.isDisabled || Time.time >= until || talkTime >= VoiceGrace || !Unnoticed.Is(wearer))
                TakeOff();
        }

        static void GivenAway(PlayerAvatar p)
        {
            foreach (var cap in All.ToArray())
                if (cap.wearer == p) cap.TakeOff();
        }

        void TakeOff()
        {
            if (!wearer) return;
            var w = wearer;
            Unnoticed.Remove(w);
            float cooldown = Plugin.CapCooldown.Value;
            cooldownUntil = Time.time + cooldown;

            Vector3 pos = w.transform.position + w.transform.forward * 0.4f + Vector3.up * 0.7f;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(TakeOffRPC), RpcTarget.All, cooldown);
            else TakeOffRPC(cooldown);

            physGrabObject.rb.isKinematic = false;
            physGrabObject.Teleport(pos, Quaternion.Euler(0f, w.transform.eulerAngles.y, 0f));
            physGrabObject.rb.linearVelocity = Vector3.up * 1.5f + w.transform.forward;
        }

        /// <summary>Still recharging: the cap jumps out of your hand, like a health pack you can't use.</summary>
        void Reject(PlayerAvatar player)
        {
            int id = player.photonView.ViewID;
            float left = Mathf.Max(0f, cooldownUntil - Time.time);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RejectRPC), RpcTarget.All, id, left);
            else RejectRPC(id, left);
            physGrabObject.rb.AddForce(Vector3.up * 1.2f, ForceMode.Impulse);
            physGrabObject.rb.AddTorque(Random.insideUnitSphere * 0.05f, ForceMode.Impulse);
        }

        // ------------------------------------------------------------------ everyone

        [PunRPC]
        void RejectRPC(int playerViewID, float left, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            cooldownLeft = left;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (player && player.isLocal && player.physGrabber)
            {
                if (SemiFunc.IsMultiplayer()) player.physGrabber.OverrideGrabRelease(photonView.ViewID, 0.5f);
                else player.physGrabber.ReleaseObject(photonView.ViewID, 0.5f);
            }
            SlAssets.Play(CapModel.SoundOff, transform.position, null, 0.35f, 8f);
            GameDirector.instance.CameraImpact.ShakeDistance(2f, 1f, 6f, transform.position, 0.1f);
        }

        [PunRPC]
        void WearRPC(int playerViewID, float seconds, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!player) return;
            wearer = player;
            wornSeconds = wornLeft = seconds;

            if (player.isLocal && player.physGrabber)
            {
                if (SemiFunc.IsMultiplayer()) player.physGrabber.OverrideGrabRelease(photonView.ViewID, 1f);
                else player.physGrabber.ReleaseObject(photonView.ViewID, 1f);
            }
            ShowCap(false);
            Hide(player);   // SL: the wearer (cap and all) can't be seen by anyone
            SlAssets.Play(CapModel.SoundOn, player.transform.position, player.transform, player.isLocal ? 0.8f : 1f);
            GameDirector.instance.CameraImpact.ShakeDistance(3f, 1f, 6f, transform.position, 0.15f);
        }

        [PunRPC]
        void TakeOffRPC(float cooldown, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            cooldownLeft = cooldown;
            if (wearer) SlAssets.Play(CapModel.SoundOff, wearer.transform.position, wearer.transform, wearer.isLocal ? 0.8f : 1f);
            Unhide();
            wearer = null;
            ShowCap(true);
            ClearHead();
        }

        // ------------------------------------------------------------------ invisibility (everyone's game)

        readonly List<Renderer> hidden = new List<Renderer>();
        GameObject hiddenName;
        bool flashlightWasHidden;

        void Hide(PlayerAvatar player)
        {
            Unhide();
            if (player.flashlightController) { flashlightWasHidden = player.flashlightController.hideFlashlight; }
            KeepHidden();
        }

        /// <summary>Every frame while worn: cosmetics, the flashlight and the name tag can come back on their own.</summary>
        void KeepHidden()
        {
            if (!wearer) return;
            if (wearer.playerAvatarVisuals)
                foreach (var r in wearer.playerAvatarVisuals.GetComponentsInChildren<Renderer>(true))
                    if (r && r.enabled) { r.enabled = false; hidden.Add(r); }
            if (wearer.flashlightController) wearer.flashlightController.hideFlashlight = true;
            var tag = wearer.worldSpaceUIPlayerName ? wearer.worldSpaceUIPlayerName.gameObject : null;
            if (tag && tag.activeSelf) { tag.SetActive(false); hiddenName = tag; }
        }

        void Unhide()
        {
            foreach (var r in hidden) if (r) r.enabled = true;   // SCP-330's missing arms re-hide themselves
            hidden.Clear();
            if (hiddenName) hiddenName.SetActive(true);
            hiddenName = null;
            if (wearer && wearer.flashlightController && !CandyEffects.IsHandless(wearer))
                wearer.flashlightController.hideFlashlight = flashlightWasHidden;
        }

        void LateUpdate() { if (wearer) KeepHidden(); }

        void ShowCap(bool show)
        {
            foreach (var r in renderers) if (r && r.name == CapBuilder.ModelName) r.enabled = show;
            foreach (var c in colliders) if (c) c.enabled = show;
        }

        void PutOnHead(PlayerAvatar player)
        {
            ClearHead();
            var visuals = player.playerAvatarVisuals;
            var anchor = visuals ? visuals.attachPointTopHeadMiddle : null;
            if (!anchor) return;
            headCap = new GameObject("SCP-268 (worn)") { layer = anchor.gameObject.layer };
            headCap.transform.SetParent(anchor, false);
            float world = anchor.lossyScale.x > 0.0001f ? 1f / anchor.lossyScale.x : 1f;
            var b = CapModel.Mesh.bounds;
            float k = CapBuilder.Scale;
            headCap.transform.localScale = Vector3.one * k * world;
            // Centred on the head, base pulled down so it covers the head top instead of perching on it.
            headCap.transform.localPosition = new Vector3(-b.center.x * k, -b.min.y * k - HeadDrop, -b.center.z * k) * world;
            headCap.transform.localRotation = Quaternion.identity;
            headCap.AddComponent<MeshFilter>().sharedMesh = CapModel.Mesh;
            headCap.AddComponent<MeshRenderer>().sharedMaterial = HeadMaterial;
        }

        void ClearHead()
        {
            if (headCap) Destroy(headCap);
            headCap = null;
        }

        // ------------------------------------------------------------------ the wearer's own view

        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (!wearer || !wearer.isLocal || Event.current.type != EventType.Repaint) return;
            if (!vignette) vignette = MakeVignette();
            float left = Mathf.Clamp01(wornLeft / Mathf.Max(0.01f, wornSeconds));
            float alpha = 0.55f;
            if (wornLeft < 3f) alpha *= 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 6f));   // running out
            var old = GUI.color;
            GUI.color = new Color(0.55f, 0.6f, 0.7f, alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignette, ScaleMode.StretchToFill);
            // Thin timer line at the bottom of the screen.
            float w = Screen.width * 0.18f * left, h = Mathf.Max(2f, Screen.height * 0.004f);
            GUI.color = new Color(0.85f, 0.88f, 0.95f, 0.6f);
            GUI.DrawTexture(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.93f, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }

        static Texture2D MakeVignette()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SCP-268 Vignette" };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, d));
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
