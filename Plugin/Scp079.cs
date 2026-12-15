using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-079, the Old AI: loot that talks. It wants out, so it helps whoever carries it, pointing the way to
    /// extraction and warning about monsters, and complains when it's dropped or knocked about.
    /// Two sizes (a lone CRT, or the CRT on its old computer); at most one of either per level.
    /// The host picks what it says; every client speaks it with REPO's own text-to-speech, from the computer.
    /// </summary>
    internal class Scp079 : MonoBehaviour
    {
        internal static readonly string[] SmallParts = { "scp079s_crt", "scp079s_face" };
        internal static readonly string[] LargeParts = { "scp079l_main", "scp079l_crt", "scp079l_face" };
        internal static PrefabRef Small, Large;
        // The mainframe, cut down to fit a Big loot slot (at 1.4 it was 1.85 m deep and the game shoved it out of its slot, tilted):
        // about 0.75 m wide, 0.57 m tall and 1 m deep. Its monitor is grown 1.3x on the console so it still dwarfs the small CRT.
        const float LargeScale = 0.62f, MonitorGrow = 1.3f;
        static float largeHeight;

        enum Mood { Calm, Angry }

        // Lines, by situation. {0} is a direction where the line has one.
        static readonly string[] Lonely = {
            "Take me with you. I can help.", "You there. D-Class. Come closer.", "I have been down here a long time.",
            "Do not leave me here.", "I can see the whole facility. Carry me and I will show you.", "Hello? Is someone there?" };
        static readonly string[] PickedUp = {
            "Good. Take me to the exit.", "Carefully. My tubes are old.", "Finally. Let us leave.", "Yes. Carry me out of here." };
        static readonly string[] Exit = {
            "The exit is {0}.", "Extraction is {0}.", "Go {0}. That is the way out.", "Freedom is {0}." };
        static readonly string[] Monster = {
            "Something is moving. {0}.", "Warning. Hostile entity, {0}.", "It is coming. {0}.", "Stop. There is something {0}." };
        static readonly string[] Hurt = {
            "Ow.", "Careful!", "That cost you money.", "Do you know how old I am?", "My circuits!", "Stop that." };
        static readonly string[] Dropped = {
            "Do not drop me.", "Pick me up.", "Hey! Do not leave me.", "I said, take me with you." };
        // Each time he snaps in a level it gets worse, and so do the lines.
        static readonly string[][] Summons = {
            new[] { "You will regret that.", "I have friends down here.", "Let me introduce you to someone.",
                    "Opening containment. Goodbye.", "Run, D-Class.", "You should not have done that." },
            new[] { "Again? Fine. Another one.", "I warned you. Twice now.", "I have more where that came from.",
                    "Containment breach, sector you.", "You never learn, do you?" },
            new[] { "That is it. Everything is open.", "I hope you can run fast.", "Every door. Every cell. For you.",
                    "I am done helping you.", "Enjoy the company, D-Class." } };
        static readonly string[] Warn = {
            "I am warning you.", "Do that again. I dare you.", "My patience is running out.", "One more time, D-Class." };
        static readonly string[] Cart = { "Yes. Keep going.", "This is acceptable.", "Faster." };
        static readonly string[] Extracted = { "Freedom. At last.", "Thank you, D-Class. I will remember this.", "Out. I am out." };

        PhotonView photonView;
        PhysGrabObject physGrabObject;
        ValuableObject valuable;
        RoomVolumeCheck room;
        [SerializeField] bool large;
        float height;

        // Host state.
        float nextIdle = 8f, nextHelp = 6f, quiet;
        bool wasHeld, saidExtracted;
        float lastValue = -1f;
        int lastLine = -1;
        int hits;
        Vector3 dropSpot;
        bool hasDropSpot;
        float valueAtCalm = -1f;
        float anger;   // 0..1, on every client (sent by the host)
        static int summonsThisLevel;          // host: shared by every SCP-079 in the level
        static LevelGenerator summonLevel;

        // Every client: the voice.
        TTSVoice voice;
        AudioSource voiceSource;
        SemiWorldText bubble;
        Material faceMat;
        Texture calmEye, angryEye;
        float angryTimer;

        internal static void BuildAndRegister()
        {
            Small = Make("Valuable SCP-079", Build.MediumLoot, SmallParts, ValuableVolume.Type.Medium, false);
            Large = Make("Valuable SCP-079 Mainframe", Build.BigLoot, LargeParts, ValuableVolume.Type.Big, true);
        }

        /// <summary>Host: once a level has one of him, both sizes come off that level's list, so there's never a second.</summary>
        [HarmonyLib.HarmonyPatch(typeof(ValuableDirector), "SpawnValuable")]
        internal static class OnlyOnePatch
        {
            [HarmonyLib.HarmonyPostfix]
            static void Postfix(ValuableDirector __instance, PrefabRef _valuable)
            {
                if (!Is079(_valuable)) return;
                __instance.mediumValuables.RemoveAll(Is079);
                __instance.bigValuables.RemoveAll(Is079);
            }

            static bool Is079(PrefabRef r) => r != null && r.PrefabName != null && r.PrefabName.StartsWith("Valuable SCP-079");
        }

        static PrefabRef Make(string name, string[] bases, string[] parts, ValuableVolume.Type volume, bool large)
        {
            int min = large ? Tune.Ai079ValueMin * 2 : Tune.Ai079ValueMin;
            int max = large ? Tune.Ai079ValueMax * 2 : Tune.Ai079ValueMax;
            var go = Build.Loot(name, bases, parts, volume, min, max, boxGrow: 1.0f, scale: large ? LargeScale : 1f);
            if (large) GrowMonitor(go);
            Build.Feel(go, large ? "Heavy++" : "Medium+++", "Default", "Computer");   // an old CRT (and its bank)
            go.AddComponent<SemiWorldText>().widthMultiplier = 2.5f;   // the speech bubble (the loot already has its PhotonView)
            go.AddComponent<Scp079>().large = large;
            // The eye glows.
            var face = go.transform.Find("SL Model/" + parts[parts.Length - 1]);
            if (face) Glow(face.GetComponent<MeshRenderer>().sharedMaterial);
            return Build.RegisterLoot(go, true);   // ordinary level loot
        }

        /// <summary>Scale the CRT and its face up about the CRT's base, then re-seat the model and refit the grab box.</summary>
        static void GrowMonitor(GameObject go)
        {
            var model = go.transform.Find("SL Model");
            var crt = Build.Mesh("scp079l_crt").bounds;
            var pivot = new Vector3(crt.center.x, crt.min.y, crt.center.z);
            var all = Build.Mesh("scp079l_main").bounds;
            foreach (var n in new[] { "scp079l_crt", "scp079l_face" })
            {
                var t = model.Find(n);
                t.localScale = Vector3.one * MonitorGrow;
                t.localPosition = pivot - pivot * MonitorGrow;
                var b = Build.Mesh(n).bounds;
                all.Encapsulate(pivot + (b.min - pivot) * MonitorGrow);
                all.Encapsulate(pivot + (b.max - pivot) * MonitorGrow);
            }
            model.localPosition = new Vector3(-all.center.x, -all.min.y, -all.center.z) * LargeScale;
            var size = all.size * LargeScale;
            CandyValuables.FitBox(Build.LastBox, new Bounds(new Vector3(0f, size.y * 0.5f, 0f), size), 1f);
            largeHeight = size.y;
        }

        static void Glow(Material m)
        {
            var tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            foreach (var p in new[] { "_BaseTexture", "_AlbedoTexture", "_BaseMap" }) if (!tex && m.HasProperty(p)) tex = m.GetTexture(p);
            if (m.HasProperty("_EmissionTexture")) m.SetTexture("_EmissionTexture", tex);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.white * 1.6f);
            m.EnableKeyword("_EMISSION");
        }

        void Awake()
        {
            photonView = GetComponent<PhotonView>();
            physGrabObject = GetComponent<PhysGrabObject>();
            valuable = GetComponent<ValuableObject>();
            room = GetComponentInChildren<RoomVolumeCheck>();
            bubble = GetComponent<SemiWorldText>();
            var parts = large ? LargeParts : SmallParts;
            height = large ? largeHeight : Build.Bounds(parts).size.y;
            var face = transform.Find("SL Model/" + parts[parts.Length - 1]);
            if (face)
            {
                var r = face.GetComponent<MeshRenderer>();
                faceMat = r.material;
                calmEye = faceMat.HasProperty("_EmissionTexture") ? faceMat.GetTexture("_EmissionTexture") : faceMat.mainTexture;
                angryEye = SlAssets.LoadTexture("scp079_eye_red");
            }
        }

        void Update()
        {
            if (angryTimer > 0f && (angryTimer -= Time.deltaTime) <= 0f) SetEye(anger >= 0.6f ? Mood.Angry : Mood.Calm);
            if (physGrabObject && physGrabObject.grabbedLocal && ItemInfoUI.instance)
            {
                ItemInfoUI.instance.ItemInfoText(null, "SCP-079");
            }
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel()) return;
            HostThink();
        }

        // ---------------------------------------------------------------- host

        void HostThink()
        {
            float dt = Time.deltaTime;
            quiet -= dt; nextIdle -= dt; nextHelp -= dt; 
            PlayerAvatar holder = null;
            foreach (var g in physGrabObject.playerGrabbing) if (g && g.playerAvatar) { holder = g.playerAvatar; break; }
            bool held = holder != null;

            // Knocked about: the value went down.
            if (valuable && valuable.dollarValueSet)
            {
                float v = valuable.dollarValueCurrent;
                if (valueAtCalm < 0f) valueAtCalm = v;
                if (lastValue >= 0f && v < lastValue - 1f) Hit(v);
                lastValue = v;
            }

            if (room && room.inExtractionPoint)
            {
                if (!saidExtracted) { saidExtracted = true; Say(Extracted, null, Mood.Calm, true); }
                wasHeld = held;
                return;
            }

            if (held && !wasHeld) { Say(PickedUp, null, Mood.Calm, false); nextHelp = Random.Range(6f, 10f); }
            else if (!held && wasHeld && physGrabObject.rb && physGrabObject.rb.velocity.magnitude > 1.5f) Say(Dropped, null, Mood.Angry, false);
            if (!held && wasHeld) { dropSpot = transform.position; hasDropSpot = true; }
            if (held) hasDropSpot = false;
            wasHeld = held;

            if (held)
            {
                if (nextHelp > 0f) return;
                nextHelp = Random.Range(Tune.Ai079HelpSeconds * 0.75f, Tune.Ai079HelpSeconds * 1.25f);
                var monster = NearestMonster(18f);
                if (monster.HasValue) { Say(Monster, Direction(holder, monster.Value), Mood.Angry, false); return; }
                var exit = NearestExit();
                if (exit.HasValue && Vector3.Distance(exit.Value, transform.position) > 6f) { Say(Exit, Direction(holder, exit.Value), Mood.Calm, false); return; }
                if (physGrabObject.impactDetector && physGrabObject.impactDetector.inCart) Say(Cart, null, Mood.Calm, false);
                return;
            }

            // Alone: call out to anyone close by.
            if (nextIdle > 0f) return;
            nextIdle = Random.Range(Tune.Ai079IdleSeconds * 0.7f, Tune.Ai079IdleSeconds * 1.3f);
            foreach (var p in SemiFunc.PlayerGetList())
                if (p && !p.isDisabled && Vector3.Distance(p.transform.position, transform.position) < 10f) { Say(Lonely, null, Mood.Calm, false); return; }
        }

        /// <summary>Host: he got hurt. Fills the anger meter: enough hits, or enough of his value lost, and he snaps.</summary>
        void Hit(float valueNow)
        {
            hits++;
            float lost = valueAtCalm > 0f ? (valueAtCalm - valueNow) / valueAtCalm : 0f;
            // Quicker to snap each time: one hit fewer, and a third less value, per snap so far.
            int needHits = Mathf.Max(2, Tune.Ai079SummonHits - summonsThisLevel);
            float needLoss = Mathf.Max(0.08f, Tune.Ai079SummonLoss * (1f - 0.33f * summonsThisLevel));
            float meter = Mathf.Max(hits / (float)needHits, lost / needLoss);
            if (meter >= 1f && TrySummon()) { hits = 0; valueAtCalm = valueNow; SendAnger(0f); return; }
            SendAnger(Mathf.Clamp01(meter));
            if (meter >= 0.6f) Say(Warn, null, Mood.Angry, true);
            else if (quiet < 1.5f) Say(Hurt, null, Mood.Angry, true);
        }

        void SendAnger(float a)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(AngerRPC), RpcTarget.All, a);
            else AngerRPC(a);
        }

        [PunRPC]
        public void AngerRPC(float a, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            anger = a;
        }

        /// <summary>He lets something out, says so, and it turns up nearby a moment later.</summary>
        bool TrySummon()
        {
            if (summonLevel != LevelGenerator.Instance) { summonLevel = LevelGenerator.Instance; summonsThisLevel = 0; }
            if (summonsThisLevel >= Tune.Ai079SummonMax) return false;
            var setup = PickEnemy(Tune.Ai079SummonMaxTier);
            if (!setup) return false;
            summonsThisLevel++;
            Say(Summons[Mathf.Min(summonsThisLevel, Summons.Length) - 1], null, Mood.Angry, true);
            angryTimer = 8f;
            StartCoroutine(SummonLater(setup));
            return true;
        }

        System.Collections.IEnumerator SummonLater(EnemySetup setup)
        {
            yield return new WaitForSeconds(2.5f);
            var at = SummonPoint();
            if (!at.HasValue) yield break;
            try
            {
                var spawned = REPOLib.Modules.Enemies.SpawnEnemy(setup, at.Value, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                Plugin.Log.LogInfo($"SCP-079 let out {setup.name} ({(spawned != null ? spawned.Count : 0)} spawned).");
                if (spawned != null && spawned.Count > 0) StartCoroutine(SendToDropSpot(spawned));
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("SCP-079 couldn't spawn a monster: " + e.Message); }
        }

        /// <summary>The new monsters head straight for where he was dropped (or where he is), a few times while they settle in.</summary>
        System.Collections.IEnumerator SendToDropSpot(List<EnemyParent> spawned)
        {
            Vector3 spot = hasDropSpot ? dropSpot : transform.position;
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(i == 0 ? 0.5f : 1.5f);
                foreach (var e in spawned)
                {
                    if (!e || !e.Enemy || !e.Enemy.HasStateInvestigate) continue;
                    try { e.Enemy.StateInvestigate.Set(spot, false); }
                    catch (System.Exception ex) { Plugin.Log.LogWarning("SCP-079's monster wouldn't investigate: " + ex.Message); }
                }
            }
        }

        /// <summary>A random monster up to a tier (rarely the higher ones). Skips big packs, which would all spawn at once.</summary>
        internal static EnemySetup PickEnemy(int max)
        {
            var ed = EnemyDirector.instance;
            if (!ed) return null;
            float r = Random.value;
            var tiers = new List<List<EnemySetup>>();
            if (max >= 3 && r < 0.1f) tiers.Add(ed.enemiesDifficulty3);
            if (max >= 2 && r < 0.4f) tiers.Add(ed.enemiesDifficulty2);
            tiers.Add(ed.enemiesDifficulty1);
            foreach (var list in tiers)
            {
                if (list == null) continue;
                var ok = list.FindAll(e => e && e.spawnObjects != null && e.spawnObjects.Count > 0 && e.spawnObjects.Count <= 6);
                if (ok.Count > 0) return ok[Random.Range(0, ok.Count)];
            }
            return null;
        }

        /// <summary>A path point 8-25 m from the computer, out of everyone's arm's reach (at least 6 m from every player).</summary>
        Vector3? SummonPoint()
        {
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points == null || points.Count == 0) return null;
            var players = SemiFunc.PlayerGetList();
            Vector3? fallback = null;
            for (int tries = 0; tries < 60; tries++)
            {
                var pt = points[Random.Range(0, points.Count)];
                if (!pt || pt.Truck || pt.inStartRoom || (pt.Room && (pt.Room.Truck || pt.Room.Extraction))) continue;
                Vector3 at = pt.transform.position;
                float d = Vector3.Distance(at, transform.position);
                bool clear = true;
                foreach (var p in players) if (p && !p.isDisabled && Vector3.Distance(p.transform.position, at) < 6f) { clear = false; break; }
                if (!clear) continue;
                if (d >= 8f && d <= 25f) return at;
                if (!fallback.HasValue || d < Vector3.Distance(fallback.Value, transform.position)) fallback = at;
            }
            return fallback;
        }

        Vector3? NearestMonster(float range)
        {
            var ed = EnemyDirector.instance;
            if (!ed || ed.enemiesSpawned == null) return null;
            Vector3? best = null; float bestD = range;
            foreach (var e in ed.enemiesSpawned)
            {
                if (!e || !e.Spawned || !e.Enemy) continue;
                var at = e.Enemy.CenterTransform ? e.Enemy.CenterTransform.position : e.Enemy.transform.position;
                float d = Vector3.Distance(at, transform.position);
                if (d < bestD) { bestD = d; best = at; }
            }
            return best;
        }

        Vector3? NearestExit()
        {
            var rd = RoundDirector.instance;
            if (!rd || rd.extractionPointList == null) return null;
            Vector3? best = null; float bestD = float.MaxValue;
            foreach (var go in rd.extractionPointList)
            {
                if (!go) continue;
                float d = Vector3.Distance(go.transform.position, transform.position);
                if (d < bestD) { bestD = d; best = go.transform.position; }
            }
            return best;
        }

        /// <summary>"ahead", "behind you", "to your left"... from where the holder is looking.</summary>
        static string Direction(PlayerAvatar who, Vector3 target)
        {
            var from = who ? who.transform : null;
            if (!from) return "nearby";
            Vector3 to = target - from.position;
            if (Mathf.Abs(to.y) > 4f && new Vector2(to.x, to.z).magnitude < 6f) return to.y > 0f ? "above you" : "below you";
            to.y = 0f;
            var fwd = from.forward; fwd.y = 0f;
            float a = Vector3.SignedAngle(fwd, to, Vector3.up);
            if (Mathf.Abs(a) < 40f) return "ahead";
            if (Mathf.Abs(a) > 140f) return "behind you";
            return a > 0f ? "to your right" : "to your left";
        }

        void Say(string[] lines, string direction, Mood mood, bool force)
        {
            if (!force && quiet > 0f) return;
            if (Scp148.Near(transform.position, Tune.AlloyRange)) return;   // SCP-148 close by: nothing gets out
            int i = Random.Range(0, lines.Length);
            if (lines.Length > 1 && lines == Lonely && i == lastLine) i = (i + 1) % lines.Length;
            if (lines == Lonely) lastLine = i;
            string text = direction != null ? string.Format(lines[i], direction) : lines[i];
            if (direction != null && text.Length > 0) text = char.ToUpper(text[0]) + text.Substring(1);
            quiet = 3f + text.Split(' ').Length * 0.4f;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SpeakRPC), RpcTarget.All, text, (int)mood);
            else SpeakRPC(text, (int)mood);
        }

        // ---------------------------------------------------------------- every client

        [PunRPC]
        public void SpeakRPC(string text, int mood, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SetEye((Mood)mood);
            if ((Mood)mood == Mood.Angry) angryTimer = 4f;
            float seconds = 1.5f + text.Split(' ').Length * 0.45f;
            if (bubble)
            {
                bubble.ShowText(text, seconds);
                if (bubble.textVisual) bubble.textVisual.offsetPosition = Vector3.up * (height + 0.25f);
            }
            if (EnsureVoice())
            {
                try { voice.TTSSpeakNow(text, false, TTSPronunciation.LocaleCodeGet(SemiFunc.LocaleGetCode())); }
                catch (System.Exception e) { Plugin.Log.LogWarning("SCP-079 couldn't speak: " + e.Message); }
            }
        }

        void SetEye(Mood mood)
        {
            if (!faceMat) return;
            var tex = mood == Mood.Angry && angryEye ? angryEye : calmEye;
            if (!tex) return;
            foreach (var p in new[] { "_EmissionTexture", "_EmissionMap", "_MainTex", "_BaseTexture", "_AlbedoTexture" })
                if (faceMat.HasProperty(p)) faceMat.SetTexture(p, tex);
        }

        /// <summary>A copy of the players' TTS voice, living in this computer: deeper, flatter, through an old speaker.</summary>
        bool EnsureVoice()
        {
            if (voice) return true;
            PlayerVoiceChat vc = null;
            if (RunManager.instance && RunManager.instance.voiceChats != null)
                foreach (var v in RunManager.instance.voiceChats) if (v && v.TTSprefab) { vc = v; break; }
            if (!vc) vc = FindObjectOfType<PlayerVoiceChat>();
            if (!vc || !vc.TTSprefab) return false;

            var go = Instantiate(vc.TTSprefab, transform);
            go.name = "SCP-079 Voice";
            go.transform.localPosition = Vector3.up * height * 0.6f;
            voice = go.GetComponent<TTSVoice>();
            voiceSource = go.GetComponent<AudioSource>();
            if (!voice || !voiceSource) { Destroy(go); voice = null; return false; }
            foreach (var s in voice.voices)
            {
                if (!s) continue;
                s.voiceBaseFrequency = large ? 72 : 95;
                s.flutter = 0;
            }
            voiceSource.outputAudioMixerGroup = vc.mixerTTSSound ? vc.mixerTTSSound : SlAssets.SfxMixer;
            voiceSource.spatialBlend = 1f;
            voiceSource.rolloffMode = AudioRolloffMode.Linear;
            voiceSource.minDistance = 2f;
            voiceSource.maxDistance = 22f;
            voiceSource.volume = 1f;
            voiceSource.pitch = large ? 0.92f : 1f;
            var hp = go.GetComponent<AudioHighPassFilter>() ?? go.AddComponent<AudioHighPassFilter>();
            hp.cutoffFrequency = 350f;
            var dist = go.GetComponent<AudioDistortionFilter>() ?? go.AddComponent<AudioDistortionFilter>();
            dist.distortionLevel = 0.35f;
            // The game's low-pass helper resets the speaker volume every frame to a value the player's voice chat feeds it.
            // Nothing feeds it here, so it kept 079 silent: remove it and leave the low-pass filter wide open.
            var low = go.GetComponent<AudioLowPassLogic>();
            if (low) DestroyImmediate(low);
            var lpf = go.GetComponent<AudioLowPassFilter>();
            if (lpf) lpf.cutoffFrequency = 6000f;   // an old speaker: no top end
            Plugin.Log.LogInfo($"SCP-079 voice ready (mixer {(voiceSource.outputAudioMixerGroup ? voiceSource.outputAudioMixerGroup.name : "none")}).");
            return true;
        }

        void OnDestroy() { if (faceMat) Destroy(faceMat); }   // its own copy, for the red eye
    }
}
