using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-500: hold it, press use, it's swallowed and gone. Heals to full and cures what ails you
    /// (SCP-207's stacks included). It can be taken at full health too.
    /// </summary>
    internal class PillItem : MonoBehaviour
    {
        PhotonView photonView;
        ItemToggle itemToggle;
        PhysGrabObject physGrabObject;
        ItemAttributes itemAttributes;
        bool used;

        void Awake()
        {
            photonView = GetComponent<PhotonView>();
            itemToggle = GetComponent<ItemToggle>();
            physGrabObject = GetComponent<PhysGrabObject>();
            itemAttributes = GetComponent<ItemAttributes>();
        }

        void Start()
        {
            var notValuable = GetComponent<NotValuableObject>();
            if (notValuable) notValuable.hasHealth = false;
        }

        void Update()
        {
            if (used || !SemiFunc.IsMasterClientOrSingleplayer() || !itemToggle || !itemToggle.toggleState) return;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(itemToggle.playerTogglePhotonID);
            itemToggle.ToggleItem(false);
            if (SemiFunc.RunIsShop() || RunManager.instance.levelIsShop || !player || player.isDisabled || !player.playerHealth) return;

            var health = player.playerHealth;
            int missing = health.maxHealth - health.health;

            used = true;
            if (missing > 0) health.HealOther(missing, true);
            if (StatsManager.instance && itemAttributes) StatsManager.instance.ItemRemove(itemAttributes.instanceName);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SwallowRPC), RpcTarget.All, player.photonView.ViewID);
            else SwallowRPC(player.photonView.ViewID);
            StartCoroutine(DestroySoon());
        }

        IEnumerator DestroySoon()
        {
            yield return new WaitForSeconds(0.25f);
            if (physGrabObject) physGrabObject.DestroyPhysGrabObject();
        }

        [PunRPC]
        void SwallowRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            used = true;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!player) return;
            SlAssets.Play(PillBuilder.UseSound, player.transform.position, player.transform, 0.9f);
            if (!player.isLocal) return;
            if (player.physGrabber)
            {
                if (SemiFunc.IsMultiplayer()) player.physGrabber.OverrideGrabRelease(photonView.ViewID, 1f);
                else player.physGrabber.ReleaseObject(photonView.ViewID, 1f);
            }
            ColaEffect.Cure();
        }
    }
}
