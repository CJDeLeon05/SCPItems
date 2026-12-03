using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-1853, the steadying drink. For a while after a dose your hands are steady: guns you fire kick much less
    /// and shoot straighter. Like in SL, it sharpens you to danger: your heart pounds when a monster is close.
    /// A bottle holds a few doses (bars that don't recharge).
    /// </summary>
    internal class Scp1853 : UseItem
    {
        internal const string PrefabName = "Item SCP 1853";
        internal static readonly string[] Parts = { "scp1853_body", "scp1853_glass", "scp1853_liquid" };
        static AudioClip use, danger, heartbeat;
        internal static readonly Dictionary<PlayerAvatar, float> until = new Dictionary<PlayerAvatar, float>();   // every game

        protected override string Label => "SCP-1853";
        protected override float Cooldown => 3f;   // one dose at a time (and one gulp sound)

        internal static void BuildAndRegister()
        {
            use = SlAssets.LoadSound("scp1853_use"); danger = SlAssets.LoadSound("scp1853_danger"); heartbeat = SlAssets.LoadSound("scp1853_heartbeat");
            var go = Build.ShopItem(PrefabName, "SCP-1853", "A steadying drink. For a while, guns kick much less and shoot straighter in your hands, and your heart warns you when danger is near.",
                SemiFunc.itemType.healthPack, Plugin.SteadyPriceMin.Value, Plugin.SteadyPriceMax.Value, Parts, scale: 1.3f);
            BatteryGraft.Add(go, Build.Bounds(Parts).size.y * 1.3f, "SCP-1853", bars: Mathf.Clamp(Plugin.SteadyDoses.Value, 1, 10), chargeable: false);
            go.AddComponent<Scp1853>();
            Build.Register(go, "SCP-1853");
        }

        internal static bool Steady(PlayerAvatar p) => p && until.TryGetValue(p, out float t) && Time.time < t && !p.isDisabled;

        protected override bool HostUse(PlayerAvatar player, out int data) { data = 0; return true; }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            SlAssets.Play(use, player.transform.position, player.transform, 0.9f);
            until[player] = Time.time + Plugin.SteadySeconds.Value;
            SteadyHud.Ensure();
            if (player.isLocal) SteadyHud.Begin(Plugin.SteadySeconds.Value, danger, heartbeat);
        }

        /// <summary>The host fires guns: a steady holder's gun kicks less and spreads less.</summary>
        [HarmonyPatch(typeof(ItemGun), nameof(ItemGun.ShootRPC))]
        internal static class GunPatch
        {
            [HarmonyPrefix]
            static void Before(ItemGun __instance, out float[] __state)
            {
                __state = null;
                var holder = __instance.physGrabObject ? __instance.physGrabObject.lastPlayerGrabbing : null;
                if (!Steady(holder)) return;
                __state = new[] { __instance.gunRecoilForce, __instance.gunRandomSpread };
                __instance.gunRecoilForce *= Plugin.SteadyRecoil.Value;
                __instance.gunRandomSpread *= Plugin.SteadyRecoil.Value;
            }

            [HarmonyPostfix]
            static void After(ItemGun __instance, float[] __state)
            {
                if (__state == null) return;
                __instance.gunRecoilForce = __state[0];
                __instance.gunRandomSpread = __state[1];
            }
        }
    }

    /// <summary>The drinker's own screen: the time left, and a heartbeat that quickens as monsters come near.</summary>
    internal class SteadyHud : MonoBehaviour
    {
        static SteadyHud instance;
        float left, beatIn;
        bool warned;
        AudioClip danger, heartbeat;

        internal static void Ensure()
        {
            if (instance) return;
            var go = new GameObject("SCPItems SCP-1853");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SteadyHud>();
        }

        internal static void Begin(float seconds, AudioClip danger, AudioClip heartbeat)
        {
            Ensure();
            instance.left = seconds; instance.danger = danger; instance.heartbeat = heartbeat;
        }

        static readonly List<PlayerAvatar> ended = new List<PlayerAvatar>();

        void Update()
        {
            // Every game: dying ends the dose (so a revived player doesn't come back still steady, with no timer showing).
            if (Scp1853.until.Count > 0)
            {
                ended.Clear();
                foreach (var kv in Scp1853.until) if (!kv.Key || kv.Key.deadSet || kv.Key.isDisabled || Time.time >= kv.Value) ended.Add(kv.Key);
                foreach (var p in ended) Scp1853.until.Remove(p);
            }
            if (left <= 0f) return;
            left -= Time.deltaTime;
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            if (!me || me.isDisabled) { left = 0f; return; }

            float nearest = 999f;
            var dir = EnemyDirector.instance;
            if (dir && dir.enemiesSpawned != null)
                foreach (var parent in dir.enemiesSpawned)
                {
                    var e = parent ? parent.Enemy : null;
                    if (e && parent.Spawned) nearest = Mathf.Min(nearest, Vector3.Distance(e.transform.position, me.transform.position));
                }
            if (nearest > 14f) { warned = false; return; }
            if (!warned) { warned = true; SlAssets.Play(danger, me.transform.position, me.transform, 0.5f); }
            beatIn -= Time.deltaTime;
            if (beatIn <= 0f)
            {
                beatIn = Mathf.Lerp(0.45f, 1.4f, nearest / 14f);
                SlAssets.Play(heartbeat, me.transform.position, me.transform, Mathf.Lerp(0.9f, 0.35f, nearest / 14f));
            }
        }

        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (left <= 0f || Event.current.type != EventType.Repaint) return;
            int secs = Mathf.CeilToInt(left);
            string text = $"SCP-1853   {secs / 60}:{secs % 60:00}";
            var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 55), fontStyle = FontStyle.Bold };
            var rect = new Rect(Screen.width * 0.02f, Screen.height * 0.76f, Screen.width * 0.3f, style.fontSize * 2f);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, style);
            style.normal.textColor = new Color(0.45f, 0.9f, 0.35f, 0.95f);
            GUI.Label(rect, text, style);
        }
    }
}
