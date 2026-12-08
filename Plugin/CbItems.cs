using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-012, "A Bad Composition": a sheet of unfinished music, small loot. Whoever holds it bleeds into it, a point of
    /// health at a time, slowly, and the score gets further written as they do; they hear themselves thinking about it.
    /// Put it down and it stops. Textures and voice from SCP: Containment Breach (CC BY-SA 3.0).
    /// </summary>
    internal class Scp012 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp012" };
        static readonly Texture2D[] stages = new Texture2D[4];
        static readonly AudioClip[] speech = new AudioClip[7];

        protected override bool Usable => false;
        protected override string Hint => "SCP-012";

        // Host
        float drainIn; int drops;
        // Every game
        int stage; Material[] mats; float thinkIn = 8f;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-012", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.ScoreValueMin.Value, Plugin.ScoreValueMax.Value, boxGrow: 1.0f, scale: 1.5f);   // Semibot-sized
            Build.Feel(go, "Light++", "Strong+", "Leather Medium");    // a sheet of paper
            go.AddComponent<Scp012>();
            Build.RegisterLoot(go, Plugin.ScoreInLevels.Value);
        }

        void Start()
        {
            if (!stages[0])
            {
                for (int i = 0; i < stages.Length; i++) stages[i] = SlAssets.LoadTexture("scp012_" + i + "_albedo");
                for (int i = 0; i < speech.Length; i++) speech[i] = SlAssets.LoadSound("scp012_speech" + (i + 1));
            }
            var rs = GetComponentsInChildren<MeshRenderer>(true);
            mats = new Material[rs.Length];
            for (int i = 0; i < rs.Length; i++) mats[i] = rs[i].material;   // its own copy, so each sheet is written on its own
            drainIn = Plugin.ScoreDrainSeconds.Value;
        }

        protected override void Update()
        {
            base.Update();
            if (!SemiFunc.RunIsLevel() || !physGrabObject) return;
            // The holder's own game: their thoughts about it, now and then.
            if (physGrabObject.grabbedLocal && (thinkIn -= Time.deltaTime) <= 0f)
            {
                thinkIn = Random.Range(30f, 50f);
                var me = PlayerAvatar.instance;
                if (me) SlAssets.Play(speech[Random.Range(0, speech.Length)], me.transform.position, me.transform, 0.5f, 4f);
            }
            if (!IsHost) return;
            PlayerAvatar holder = null;
            foreach (var g in physGrabObject.playerGrabbing) if (g && g.playerAvatar) { holder = g.playerAvatar; break; }
            if (!holder || holder.isDisabled || !holder.playerHealth || Scp714.Wearing(holder)) { drainIn = Plugin.ScoreDrainSeconds.Value; return; }   // SCP-714 carriers don't bleed
            if ((drainIn -= Time.deltaTime) > 0f) return;
            drainIn = Plugin.ScoreDrainSeconds.Value;
            holder.playerHealth.HurtOther(1, holder.transform.position, false);
            drops++;
            int s = Mathf.Min(3, drops / Mathf.Max(1, Plugin.ScoreDropsPerStage.Value));
            if (s == stage) return;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(StageRPC), RpcTarget.All, s);
            else StageRPC(s);
        }

        [PunRPC]
        public void StageRPC(int s, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            stage = Mathf.Clamp(s, 0, 3);
            var tex = stages[stage];
            if (!tex || mats == null) return;
            foreach (var m in mats)
                foreach (var p in new[] { "_AlbedoTexture", "_BaseTexture", "_MainTex", "_BaseMap" })
                    if (m && m.HasProperty(p)) m.SetTexture(p, tex);
        }
    }

    /// <summary>
    /// SCP-148, the "Telekill" alloy: a lump of dull grey metal, small loot. Nothing gets through it: SCP-079 can't talk
    /// with a lump of it close by. Model from SCP: Containment Breach (CC BY-SA 3.0).
    /// </summary>
    internal class Scp148 : HeldLoot
    {
        protected override bool Usable => false;   // nothing to use: just its name tag while held
        internal static readonly string[] Parts = { "scp148" };
        static readonly List<Scp148> live = new List<Scp148>();

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-148", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.AlloyValueMin.Value, Plugin.AlloyValueMax.Value, boxGrow: 1.0f);
            Build.Feel(go, "Medium+", "Strong+", "Metal Hollow Small");    // a heavy little lump (Strong+ is the toughest preset)
            go.AddComponent<Scp148>();
            Build.RegisterLoot(go, Plugin.AlloyInLevels.Value);
        }

        void OnEnable() => live.Add(this);
        void OnDisable() => live.Remove(this);

        /// <summary>Is there a lump of it within range of this spot?</summary>
        internal static bool Near(Vector3 at, float range)
        {
            foreach (var a in live) if (a && Vector3.Distance(a.transform.position, at) < range) return true;
            return false;
        }
    }
}
