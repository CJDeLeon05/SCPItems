using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-207 bottle: hold it and press use to take a drink. A few drinks per bottle, shown as battery bars
    /// that don't recharge; the last one finishes the bottle. The host decides; the drinker's game runs the effect.
    /// </summary>
    internal class ColaItem : MonoBehaviour
    {
        PhotonView photonView;
        ItemToggle itemToggle;
        PhysGrabObject physGrabObject;
        ItemAttributes itemAttributes;
        ItemBattery battery;
        bool used;   // the bottle is finished
        float nextDrink;   // host: one swig at a time

        void Awake()
        {
            photonView = GetComponent<PhotonView>();
            itemToggle = GetComponent<ItemToggle>();
            physGrabObject = GetComponent<PhysGrabObject>();
            itemAttributes = GetComponent<ItemAttributes>();
            battery = GetComponent<ItemBattery>();
        }

        float DrinkCost => 100f / (battery ? Mathf.Max(1, battery.batteryBars) : 1);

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
            if (SemiFunc.RunIsShop() || RunManager.instance.levelIsShop || !player || player.isDisabled) return;
            if (Time.time < nextDrink) return;
            nextDrink = Time.time + 3f;
            bool last = true;
            if (battery)
            {
                float left = battery.batteryLife - DrinkCost;
                last = left < DrinkCost * 0.5f;
                battery.batteryLife = last ? 0f : left;   // no rounding crumb (REPO shows a bar for any charge)
            }
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(DrinkRPC), RpcTarget.All, player.photonView.ViewID, last);
            else DrinkRPC(player.photonView.ViewID, last);
            if (!last) return;
            used = true;
            if (StatsManager.instance && itemAttributes) StatsManager.instance.ItemRemove(itemAttributes.instanceName);
            StartCoroutine(DestroySoon());
        }

        IEnumerator DestroySoon()
        {
            yield return new WaitForSeconds(0.25f);
            if (physGrabObject) physGrabObject.DestroyPhysGrabObject();
        }

        [PunRPC]
        void DrinkRPC(int playerViewID, bool last, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (last) used = true;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!player) return;
            SlAssets.Play(ColaBuilder.DrinkSound, player.transform.position, player.transform, 0.9f);
            if (!player.isLocal) return;
            if (last && player.physGrabber)
            {
                if (SemiFunc.IsMultiplayer()) player.physGrabber.OverrideGrabRelease(photonView.ViewID, 1f);
                else player.physGrabber.ReleaseObject(photonView.ViewID, 1f);
            }
            ColaEffect.Drink();
        }
    }

    /// <summary>
    /// The drinker's own effect: faster, endless stamina, health ticking away. Stacks up to a limit;
    /// lasts a while after the last drink. Runs only on the drinker's game (speed and stamina are local in REPO).
    /// </summary>
    internal class ColaEffect : MonoBehaviour
    {
        static ColaEffect instance;
        int stacks;
        float timeLeft, drainOwed, drainTick;
        PlayerController controller;

        const float DrainEvery = 4f;   // health comes off in small chunks, not a hurt flash every second


        /// <summary>SCP-500: the local player's SCP-207 is gone.</summary>
        internal static void Cure()
        {
            if (!instance) return;
            instance.stacks = 0;
            instance.drainOwed = 0f;
        }

        internal static void Drink()
        {
            if (!instance)
            {
                var go = new GameObject("SCPItems SCP-207 Effect");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ColaEffect>();
            }
            instance.Add();
        }

        void Add()
        {
            if (controller != PlayerController.instance) { stacks = 0; drainOwed = 0f; }
            controller = PlayerController.instance;
            stacks = Mathf.Min(stacks + 1, Mathf.Max(1, Plugin.ColaMaxStacks.Value));
            timeLeft = Plugin.ColaSeconds.Value;
            drainTick = DrainEvery;
        }

        void Update()
        {
            if (stacks <= 0) return;
            var pc = PlayerController.instance;
            var me = pc ? pc.playerAvatarScript : null;
            if (pc != controller || !me || me.isDisabled || me.deadSet) { stacks = 0; return; }   // new level or dead: it's over

            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f) { stacks = 0; return; }

            if (!FogCloud.Inside(me.transform.position)) pc.OverrideSpeed(1f + Plugin.ColaSpeedPerStack.Value * stacks, 0.2f);   // fog slows you anyway
            pc.EnergyCurrent = pc.EnergyStart;

            drainOwed += Plugin.ColaDrainPerStack.Value * stacks * Time.deltaTime;
            drainTick -= Time.deltaTime;
            if (drainTick <= 0f)
            {
                drainTick = DrainEvery;
                int dmg = Mathf.FloorToInt(drainOwed);
                if (dmg > 0 && me.playerHealth)
                {
                    drainOwed -= dmg;
                    me.playerHealth.Hurt(dmg, false);
                }
            }
        }

        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (stacks <= 0 || Event.current.type != EventType.Repaint) return;
            int secs = Mathf.CeilToInt(timeLeft);
            string text = $"SCP-207 ×{stacks}   {secs / 60}:{secs % 60:00}";
            var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 55), fontStyle = FontStyle.Bold };
            var rect = new Rect(Screen.width * 0.02f, Screen.height * 0.80f, Screen.width * 0.3f, style.fontSize * 2f);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, style);
            style.normal.textColor = new Color(0.95f, 0.35f, 0.3f, 0.95f);
            GUI.Label(rect, text, style);
        }
    }
}
