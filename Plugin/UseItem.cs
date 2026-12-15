using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Shared flow of the "hold it and press use" items. The host decides (charge, cooldown, whether it works now),
    /// then every game runs <see cref="OnUsed"/>. With a battery, each use costs one bar; a battery that can't be
    /// recharged means the item is used up after its last bar. Without one, one use and it's gone (or, if
    /// <see cref="Reusable"/>, forever).
    /// </summary>
    internal abstract class UseItem : MonoBehaviour
    {
        protected PhotonView photonView;
        protected ItemToggle itemToggle;
        protected PhysGrabObject physGrabObject;
        protected ItemAttributes itemAttributes;
        protected ItemBattery battery;
        protected bool spent;
        float nextUse;
        string told; float toldUntil;   // this player's last message, kept up long enough to read

        protected virtual string Label => "This";
        protected virtual float Cooldown => 1f;
        protected virtual bool Reusable => false;
        protected virtual bool AllowedInShop => false;
        /// <summary>It drains its battery itself while it runs, instead of a bar per use.</summary>
        protected virtual bool Metered => false;
        bool Disposable => battery ? battery.isUnchargable : !Reusable;
        float Cost => 100f / (battery ? Mathf.Max(1, battery.batteryBars) : 1);

        protected static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        protected virtual void Awake()
        {
            photonView = GetComponent<PhotonView>();
            itemToggle = GetComponent<ItemToggle>();
            physGrabObject = GetComponent<PhysGrabObject>();
            itemAttributes = GetComponent<ItemAttributes>();
            battery = GetComponent<ItemBattery>();
        }

        protected virtual void Start()
        {
            var notValuable = GetComponent<NotValuableObject>();
            if (notValuable) notValuable.hasHealth = false;
        }

        protected virtual void Update()
        {
            if (told != null && ItemInfoUI.instance) { if (Time.time < toldUntil) ItemInfoUI.instance.ItemInfoText(null, told); else told = null; }
            if (spent || !IsHost || !itemToggle || !itemToggle.toggleState) return;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(itemToggle.playerTogglePhotonID);
            itemToggle.ToggleItem(false);
            if (!player || player.isDisabled) return;
            if (!AllowedInShop && (SemiFunc.RunIsShop() || RunManager.instance.levelIsShop)) return;
            if (Time.time < nextUse) return;
            if (battery && battery.batteryLife < (Metered ? 1f : Cost - 0.5f)) { Tell(player, Label + ": needs charging"); return; }
            if (!HostUse(player, out int data)) return;
            nextUse = Time.time + Cooldown;

            bool last = !Reusable && !battery;
            if (battery && !Metered)
            {
                float left = battery.batteryLife - Cost;
                last = left < Cost * 0.5f;
                battery.batteryLife = last ? 0f : left;   // no rounding crumb (REPO shows a bar for any charge)
            }
            bool gone = last && Disposable;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(UsedRPC), RpcTarget.All, player.photonView.ViewID, data, gone);
            else UsedRPC(player.photonView.ViewID, data, gone);
            if (!gone) return;
            spent = true;
            if (StatsManager.instance && itemAttributes) StatsManager.instance.ItemRemove(itemAttributes.instanceName);
            StartCoroutine(DestroySoon());
        }

        IEnumerator DestroySoon()
        {
            yield return new WaitForSeconds(0.3f);
            if (physGrabObject) physGrabObject.DestroyPhysGrabObject();
        }

        [PunRPC]
        public void UsedRPC(int playerViewID, int data, bool gone, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (gone) spent = true;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!player) return;
            if (gone && player.isLocal) Release(player);
            OnUsed(player, data, gone);
        }

        [PunRPC]
        public void TellRPC(int playerViewID, string text, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (player && player.isLocal && ItemInfoUI.instance) { toldUntil = Time.time + 3f; told = text; Showing = text; ShowingUntil = toldUntil; ItemInfoUI.instance.ItemInfoText(null, text); }
        }

        /// <summary>Host: a short message on one player's screen.</summary>
        /// <summary>The message on this player's screen and until when. While it shows, nothing else may take the text
        /// box (the held item's name tag would otherwise replace it the very next frame): see Patches.HoldToldText.</summary>
        internal static string Showing; internal static float ShowingUntil;
        internal static string ShowingNow => Showing != null && Time.time < ShowingUntil ? Showing : null;

        protected void Tell(PlayerAvatar player, string text)
        {
            if (!player) return;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(TellRPC), RpcTarget.All, player.photonView.ViewID, text);
            else TellRPC(player.photonView.ViewID, text);
        }

        protected void Release(PlayerAvatar player)
        {
            if (!player || !player.physGrabber) return;
            if (SemiFunc.IsMultiplayer()) player.physGrabber.OverrideGrabRelease(photonView.ViewID, 1f);
            else player.physGrabber.ReleaseObject(photonView.ViewID, 1f);
        }

        /// <summary>Host: may it be used now? data goes to every game with the use.</summary>
        protected abstract bool HostUse(PlayerAvatar player, out int data);

        /// <summary>Every game: it was used.</summary>
        protected abstract void OnUsed(PlayerAvatar player, int data, bool gone);
    }
}
