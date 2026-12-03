using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SCPItems
{
    [HarmonyPatch]
    internal static class Patches
    {
        // ------------------------------------------------------------------ item messages stay up long enough to read

        /// <summary>While one of our items has a message up ("needs charging", Mr. Deeds' replies...), nothing else may
        /// replace it: the held item's own name tag asks for the same text box every frame.</summary>
        [HarmonyPatch(typeof(ItemInfoUI), nameof(ItemInfoUI.ItemInfoText))]
        [HarmonyPrefix]
        static bool HoldToldText(string message)
        {
            var now = UseItem.ShowingNow;
            return now == null || message == now;
        }

        // ------------------------------------------------------------------ SCP-714: no talking in your sleep

        static readonly System.Reflection.FieldInfo recorderField = AccessTools.Field(typeof(PlayerVoiceChat), "recorder");
        static System.Reflection.PropertyInfo transmit;

        /// <summary>Right after the game decides whether your mic is on this frame: asleep under the ring, it's off.</summary>
        [HarmonyPatch(typeof(PlayerVoiceChat), "TransmitEnabledTick")]
        [HarmonyPostfix]
        static void SleepMute(PlayerVoiceChat __instance)
        {
            if (!Drowsy.Asleep || !__instance.photonView || !__instance.photonView.IsMine || recorderField == null) return;
            var rec = recorderField.GetValue(__instance);
            if (rec == null) return;
            if (transmit == null) transmit = AccessTools.Property(rec.GetType(), "TransmitEnabled");
            transmit?.SetValue(rec, false);
        }

        // ------------------------------------------------------------------ monsters that scan by range

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.PlayerGetAllPlayerAvatarWithinRange))]
        [HarmonyPostfix]
        static void HideInRange(ref List<PlayerAvatar> __result) => Strip(ref __result);

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.PlayerGetAllPlayerAvatarWithinRangeAndVision))]
        [HarmonyPostfix]
        static void HideInRangeAndVision(ref List<PlayerAvatar> __result) => Strip(ref __result);

        static void Strip(ref List<PlayerAvatar> list)
        {
            if (!Unnoticed.Any || !EnemyScope.Active || list == null || list.Count == 0) return;
            list = new List<PlayerAvatar>(list);
            list.RemoveAll(Unnoticed.Is);
        }

        /// <summary>Same as the game's version, minus cap wearers, while a monster is asking.</summary>
        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.PlayerNearestDistance))]
        [HarmonyPrefix]
        static bool NearestDistance(Vector3 position, ref float __result)
        {
            if (!Unnoticed.Any || !EnemyScope.Active || !GameDirector.instance) return true;
            float best = 999f;
            __result = 9f;
            foreach (var p in GameDirector.instance.PlayerList)
            {
                if (!p || p.isDisabled || Unnoticed.Is(p)) continue;
                float d = Vector3.Distance(position, p.PlayerVisionTarget.VisionTransform.position);
                if (d < best) { best = d; __result = d; }
            }
            return false;
        }

        // ------------------------------------------------------------------ monsters that look directly

        [HarmonyPatch(typeof(EnemyOnScreen), nameof(EnemyOnScreen.GetOnScreen))]
        [HarmonyPostfix]
        static void HideOnScreen(PlayerAvatar _playerAvatar, ref bool __result)
        {
            if (__result && Unnoticed.Is(_playerAvatar)) __result = false;
        }

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.PlayerVisionCheck))]
        [HarmonyPostfix]
        static void HideVisionCheck(PlayerAvatar _player, ref bool __result)
        {
            if (__result && EnemyScope.Active && Unnoticed.Is(_player)) __result = false;
        }

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.PlayerVisionCheckPosition))]
        [HarmonyPostfix]
        static void HideVisionCheckPosition(PlayerAvatar _player, ref bool __result)
        {
            if (__result && EnemyScope.Active && Unnoticed.Is(_player)) __result = false;
        }

        /// <summary>
        /// The Huntsman normally locks onto a player standing at a noise. A cap wearer stays unnoticed:
        /// he still fires at the spot the noise came from, just not at the wearer.
        /// </summary>
        [HarmonyPatch(typeof(EnemyHunter), "InvestigateTransformGet")]
        [HarmonyPostfix]
        static void HunterIgnoresWearer(EnemyHunter __instance)
        {
            if (!Unnoticed.Any || !__instance.investigatePointHasTransform || !GameDirector.instance) return;
            foreach (var p in GameDirector.instance.PlayerList)
            {
                if (Unnoticed.Is(p) && p.PlayerVisionTarget && __instance.investigatePointTransform == p.PlayerVisionTarget.VisionTransform)
                {
                    __instance.investigatePointHasTransform = false;
                    __instance.investigatePointTransform = null;
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ touching gives you away

        /// <summary>Bumping a monster, or hitting it with something you're holding, takes the cap off first.</summary>
        [HarmonyPatch(typeof(EnemyRigidbody), "OnCollisionStay")]
        [HarmonyPrefix]
        static void TouchGivesAway(Collision other)
        {
            if (!Unnoticed.Any || other == null || !other.gameObject) return;
            var go = other.gameObject;
            PlayerAvatar who = null;
            if (go.CompareTag("Phys Grab Object"))
            {
                var obj = go.GetComponent<PhysGrabObject>() ?? go.GetComponentInParent<PhysGrabObject>();
                if (!obj) return;
                var tumble = obj.GetComponent<PlayerTumble>();
                if (tumble) who = tumble.playerAvatar;
                else
                    foreach (var g in obj.playerGrabbing)
                        if (g && Unnoticed.Is(g.playerAvatar)) { who = g.playerAvatar; break; }
            }
            else if (go.CompareTag("Player"))
            {
                var controller = go.GetComponentInParent<PlayerController>();
                who = controller ? controller.playerAvatarScript : go.GetComponentInParent<PlayerAvatar>();
            }
            if (Unnoticed.Is(who)) Unnoticed.GiveAway(who);
        }

        /// <summary>Grabbing a monster gives you away.</summary>
        [HarmonyPatch(typeof(EnemyRigidbody), "Update")]
        [HarmonyPrefix]
        static void GrabGivesAway(EnemyRigidbody __instance)
        {
            if (!Unnoticed.Any || !__instance.physGrabObject) return;
            var grabbing = __instance.physGrabObject.playerGrabbing;
            for (int i = grabbing.Count - 1; i >= 0; i--)
            {
                var p = grabbing[i] ? grabbing[i].playerAvatar : null;
                if (Unnoticed.Is(p)) Unnoticed.GiveAway(p);
            }
        }

        /// <summary>Using an item (firing a gun, pulling a pin, switching something on) takes the cap off.</summary>
        [HarmonyPatch(typeof(ItemToggle), "ToggleItemLogic")]
        [HarmonyPostfix]
        static void UsingItemGivesAway(ItemToggle __instance, bool toggle, int player)
        {
            if (!toggle || !Unnoticed.Any || !SemiFunc.IsMasterClientOrSingleplayer()) return;
            if (__instance.GetComponent<CapItem>()) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(player);
            if (Unnoticed.Is(p)) Unnoticed.GiveAway(p);
        }

        /// <summary>No hands (SCP-330 greed): no "you can grab this" or "you can climb this" crosshair.</summary>
        [HarmonyPatch(typeof(Aim), nameof(Aim.SetState))]
        [HarmonyPrefix]
        static void NoGrabHintWithoutHands(ref Aim.State _state)
        {
            if ((_state == Aim.State.Grabbable || _state == Aim.State.Climbable || _state == Aim.State.Grab || _state == Aim.State.PushPull || _state == Aim.State.Rotate)
                && CandyEffects.LocalHandless)
                _state = Aim.State.Default;
        }

        // ------------------------------------------------------------------ testing

        [HarmonyPatch(typeof(ItemManager), "GetPurchasedItems")]
        [HarmonyPrefix]
        static void GiveTestItems()
        {
            if (!Plugin.StartWithItems.Value || !StatsManager.instance) return;
            foreach (var name in new[] { CapBuilder.PrefabName, BallBuilder.PrefabName, ColaBuilder.PrefabName, PillBuilder.PrefabName,
                Phonograph.PrefabName, Vase.ShopPrefabName, Scp1853.PrefabName, KoBat.PrefabName, Resizer.PrefabName,
                Glasses.PrefabName, GasMask.PrefabName, Book.PrefabName,
                "Item 3-X Particle Disruptor", "Item Jailbird", "Item Micro HID", "Item A7", "Item COM-45", Cup294.PrefabName, Scp662.PrefabName })
            {
                if (!StatsManager.instance.itemDictionary.ContainsKey(name)) continue;
                var bought = StatsManager.instance.itemsPurchased;
                if (!bought.TryGetValue(name, out int n) || n < 1) bought[name] = 1;
            }
        }
    }
}
