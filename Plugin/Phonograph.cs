using System.Collections.Generic;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-1576, the phonograph. It is always playing: in a level, dead players' voice chat comes out of its horn,
    /// thin and crackly like an old record. With more than one about, each living player hears the nearest.
    /// </summary>
    internal class Phonograph : UseItem
    {
        internal const string PrefabName = "Item SCP 1576";
        internal static readonly string[] Parts = { "scp1576_body", "scp1576_belt" };
        static AudioClip crank, off, loop;
        static readonly List<Phonograph> live = new List<Phonograph>();

        AudioSource crackle;
        readonly Dictionary<PlayerVoiceChat, Filters> routed = new Dictionary<PlayerVoiceChat, Filters>();

        class Filters { public AudioHighPassFilter high; public AudioDistortionFilter dist; public AudioEchoFilter echo; }

        protected override string Label => "SCP-1576";
        protected override bool Reusable => true;

        internal static void BuildAndRegister()
        {
            crank = SlAssets.LoadSound("scp1576_crank");
            off = SlAssets.LoadSound("scp1576_off"); loop = SlAssets.LoadSound("scp1576_loop");
            var go = Build.ShopItem(PrefabName, "SCP-1576", "A phonograph that never stops playing. The dead can be heard through its horn.",
                SemiFunc.itemType.tool, Plugin.PhonoPriceMin.Value, Plugin.PhonoPriceMax.Value, Parts, scale: 1.4f);
            Build.ShopSlot(go, SemiFunc.itemVolume.large);   // 0.7 m: too big for the health pack's slot
            go.AddComponent<Phonograph>();
            Build.Register(go, "SCP-1576");
        }

        // Nothing to press: it is always on.
        protected override void Awake()
        {
            base.Awake();
            if (itemToggle) itemToggle.disabled = true;   // nothing to use: no [E] on its name
        }

        protected override bool HostUse(PlayerAvatar player, out int data) { data = 0; return false; }
        protected override void OnUsed(PlayerAvatar player, int data, bool gone) { }

        void OnEnable() => live.Add(this);

        static bool Playing => SemiFunc.RunIsLevel() || SemiFunc.RunIsShop();   // the shop too: it never stops playing (nobody is dead there, so it only crackles)

        static Phonograph Nearest(Vector3 from)
        {
            Phonograph best = null; float bestD = float.MaxValue;
            foreach (var p in live)
            {
                if (!p) continue;
                float d = (p.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        void LateUpdate()
        {
            if (!Playing) { if (crackle) Stop(); return; }
            if (!crackle)
            {
                crackle = SlAssets.Loop(loop, transform, 0.14f, 10f);
                SlAssets.Play(crank, transform.position, transform, 0.42f);
            }

            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            bool listening = me && !me.isDisabled;   // the dead already hear each other
            if (!listening || !RunManager.instance || Nearest(me.transform.position) != this) { Unroute(); return; }
            Vector3 horn = transform.position + Vector3.up * 0.35f;
            foreach (var vc in RunManager.instance.voiceChats)
            {
                if (!vc || !vc.playerAvatar || vc.playerAvatar.isLocal || !vc.audioSource) continue;
                bool dead = vc.playerAvatar.isDisabled;
                if (!dead) { if (routed.ContainsKey(vc)) Restore(vc); continue; }
                if (!routed.ContainsKey(vc)) routed[vc] = AddFilters(vc.gameObject);
                // Out of the spectators' mix and into the room, at the horn.
                vc.audioSource.outputAudioMixerGroup = vc.mixerMicrophoneSound;
                vc.audioSource.spatialBlend = 1f;
                vc.audioSource.maxDistance = 14f;
                vc.transform.position = horn;
            }
        }

        static Filters AddFilters(GameObject go)
        {
            var f = new Filters
            {
                high = go.GetComponent<AudioHighPassFilter>() ?? go.AddComponent<AudioHighPassFilter>(),
                dist = go.GetComponent<AudioDistortionFilter>() ?? go.AddComponent<AudioDistortionFilter>(),
                echo = go.GetComponent<AudioEchoFilter>() ?? go.AddComponent<AudioEchoFilter>(),
            };
            f.high.cutoffFrequency = 900f; f.high.highpassResonanceQ = 1.6f;   // thin, boxy
            f.dist.distortionLevel = 0.55f;                                     // worn record
            f.echo.delay = 45f; f.echo.decayRatio = 0.3f; f.echo.wetMix = 0.245f; f.echo.dryMix = 0.7f;   // the horn (its mix also sets how loud the dead come through)
            f.high.enabled = f.dist.enabled = f.echo.enabled = true;
            return f;
        }

        void Restore(PlayerVoiceChat vc)
        {
            if (routed.TryGetValue(vc, out var f) && f != null)
            {
                if (f.high) f.high.enabled = false;
                if (f.dist) f.dist.enabled = false;
                if (f.echo) f.echo.enabled = false;
            }
            routed.Remove(vc);
            if (!vc || !vc.audioSource) return;
            if (vc.playerAvatar && vc.playerAvatar.isDisabled)
            {
                vc.audioSource.outputAudioMixerGroup = vc.mixerMicrophoneSpectate;   // back to where the game keeps the dead
                vc.audioSource.spatialBlend = 0f;
                vc.transform.position = new Vector3(1000f, 1000f, 1000f);
            }
        }

        void Unroute()
        {
            if (routed.Count == 0) return;
            foreach (var vc in new List<PlayerVoiceChat>(routed.Keys)) Restore(vc);
        }

        void Stop()
        {
            Unroute();
            if (crackle) Destroy(crackle.gameObject);
            crackle = null;
            if (Playing && isActiveAndEnabled) SlAssets.Play(off, transform.position, null, 0.56f);   // not parented: this may be mid-disable
        }

        void OnDisable() { live.Remove(this); if (crackle) Stop(); else Unroute(); }
    }
}
