using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-066, "Eric's Toy". Level loot: a tangle of red yarn with eyes. Put down, it rolls after the nearest player.
    /// Now and then it asks "Eric?" and waits for an answer. Say something (voice chat) and it plays a few happy notes;
    /// stay quiet and it blares Beethoven's Second at full volume, and every monster in earshot comes to see.
    /// Model and sounds from SCP: Containment Breach (CC BY-SA 3.0).
    /// </summary>
    internal class Scp066 : Creature
    {
        internal static readonly string[] Parts = { "scp066" };
        const float Scale = 1.5f;                   // Semibot-sized: the CB model is a human-sized ball of yarn
        const float Height = 0.32f * Scale;
        static AudioClip blast, rolling;
        static readonly AudioClip[] erics = new AudioClip[3], notes = new AudioClip[6];

        // Host
        float askIn, waiting = -1f, heard, think, noteIn; bool listening, secured;
        SemiWorldText words;
        // Every game
        Transform spin; Vector3 lastPos; float speedSeen;
        AudioSource rollLoop;

        protected override float Speed => Tune.YarnSpeed;
        readonly CartRide cart = new CartRide();
        protected override bool InCart => cart.On(physGrabObject);

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-066", Build.MediumLoot, Parts, ValuableVolume.Type.Medium,
                Tune.YarnValueMin, Tune.YarnValueMax, boxGrow: 0.95f, scale: Scale);
            Build.Feel(go, "Light++", "Strong+", "Leather Medium");   // a soft ball of yarn
            var w = go.AddComponent<SemiWorldText>(); w.widthMultiplier = 1.5f; w.rowGrowth = SemiWorldText.RowGrowth.Upwards;
            go.AddComponent<Scp066>();
            Build.RegisterLoot(go, true);
        }

        protected override void Awake()
        {
            base.Awake();
            words = GetComponent<SemiWorldText>();
            // Roll the model about its middle as it moves.
            var model = transform.Find("SL Model");
            if (model)
            {
                spin = new GameObject("SCP-066 Spin") { layer = model.gameObject.layer }.transform;
                spin.SetParent(model.parent, false);
                spin.localPosition = model.localPosition + Vector3.up * Height * 0.5f;
                model.SetParent(spin, true);
            }
            lastPos = transform.position;
            askIn = Random.Range(15f, 30f);
            noteIn = Random.Range(20f, 60f);
        }

        void Start()
        {
            if (!blast)
            {
                blast = SlAssets.LoadSound("scp066_beethoven"); rolling = SlAssets.LoadSound("scp066_rolling");
                for (int i = 0; i < erics.Length; i++) erics[i] = SlAssets.LoadSound("scp066_eric" + (i + 1));
                for (int i = 0; i < notes.Length; i++) notes[i] = SlAssets.LoadSound("scp066_notes" + (i + 1));
            }
            rollLoop = SlAssets.Loop(rolling, transform, 0f, 8f);
        }

        void Update()
        {
            Animate();
            // The name tag while you hold it, like the other SCP loot.
            if (physGrabObject && physGrabObject.grabbedLocal && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "SCP-066");
            if (!IsHost || !SemiFunc.RunIsLevel() || !physGrabObject) return;
            float dt = Time.deltaTime;
            // In the cart, the truck or the extraction point it's been caught: it still asks, but nobody answering
            // doesn't set it off.
            secured = InCart || physGrabObject.roomVolumeCheck && (physGrabObject.roomVolumeCheck.inExtractionPoint || physGrabObject.roomVolumeCheck.inTruck);
            if (listening) { Listen(dt); return; }
            var near = NearestPlayer(Tune.YarnAskRange, out _);
            if ((askIn -= dt) <= 0f)
            {
                if (near)
                {
                    // "Eric?": listening starts once it has finished asking, so its own voice (picked up by a mic
                    // next to speakers) doesn't count as an answer.
                    int e = Random.Range(0, erics.Length); Send(0, e);
                    waiting = erics[e] ? -erics[e].length - 0.2f : 0f; heard = 0f; listening = true;
                }
                else askIn = 5f;                             // nobody to ask: try again soon
            }
            else if ((noteIn -= dt) <= 0f)
            {
                noteIn = Random.Range(30f, 70f);
                if (near) Send(1, Random.Range(0, notes.Length));
            }
        }

        /// <summary>Host: after "Eric?", anyone close who talks is an answer. Silence, and it plays.</summary>
        void Listen(float dt)
        {
            waiting += dt;
            if (waiting < 0f) return;                    // still asking
            // Someone close has to actually talk (a moment of it, not a click or a breath).
            bool loud = false;
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p.isDisabled || p.deadSet || !p.voiceChat) continue;
                if (p.voiceChat.clipLoudness < Tune.YarnLoudness) continue;
                if (Vector3.Distance(p.transform.position, transform.position) > Tune.YarnAskRange + 2f) continue;
                loud = true; break;
            }
            if (loud && (heard += dt) >= 0.3f)
            {
                listening = false; askIn = Next();
                Plugin.Log.LogInfo("SCP-066: somebody answered.");
                Send(1, Random.Range(0, notes.Length));     // happy
                return;
            }
            if (waiting < Tune.YarnAnswerSeconds) return;
            if (secured) { listening = false; askIn = Next(); return; }   // caught: it lets it go
            listening = false; askIn = Next() + blast.length;
            Send(2, 0);
            // Every monster within range comes to see what the noise is.
            SemiFunc.EnemyInvestigate(transform.position, Tune.YarnNoiseRange);
            Plugin.Log.LogInfo("SCP-066: nobody answered. Beethoven.");
        }

        static float Next() { float a = Tune.YarnAskEvery; return Random.Range(a * 0.7f, a * 1.3f); }

        void Send(int what, int which)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SoundRPC), RpcTarget.All, what, which);
            else SoundRPC(what, which);
        }

        /// <summary>0 = "Eric?", 1 = a few notes, 2 = Beethoven.</summary>
        [PunRPC]
        public void SoundRPC(int what, int which, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (what == 0)
            {
                SlAssets.Play(erics[Mathf.Clamp(which, 0, erics.Length - 1)], transform.position, transform, 0.9f, 12f);
                // A speech bubble, like the players' TTS text, so everyone can see where it came from.
                if (words) words.ShowText("Eric?", 2.5f);
            }
            else if (what == 1) SlAssets.Play(notes[Mathf.Clamp(which, 0, notes.Length - 1)], transform.position, transform, 0.7f, 14f);
            else SlAssets.Play(blast, transform.position, transform, Tune.YarnVolume, 60f);
        }

        // ---------------------------------------------------------------- host: where to roll

        protected override void FixedUpdate()
        {
            if (IsHost && SemiFunc.RunIsLevel() && Free && (think -= Time.fixedDeltaTime) <= 0f) Decide();
            base.FixedUpdate();
        }

        void Decide()
        {
            think = Random.Range(1.5f, 4f);
            var near = NearestPlayer(Tune.YarnFollowRange, out float d);
            if (near && d > 2f)
            {
                Vector3 off = transform.position - near.transform.position; off.y = 0f;
                WalkTo(near.transform.position + off.normalized * 1.5f);
                think = 1.5f;
            }
            else if (!near && Random.value < 0.3f)
                WalkTo(transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1.5f, 4f));
            else Stop();
        }

        // ---------------------------------------------------------------- every game

        /// <summary>It rolls forward as it goes, and the rolling sound follows its speed. Pushed along in a cart, it isn't rolling.</summary>
        void Animate()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.001f);
            Vector3 d = transform.position - lastPos; d.y = 0f;
            lastPos = transform.position;
            float speed = Held || InCart ? 0f : Mathf.Min(d.magnitude / dt, 4f);
            speedSeen = Mathf.Lerp(speedSeen, speed, dt * 8f);
            if (spin && speed > 0.05f)
                spin.localRotation = Quaternion.AngleAxis(speed * dt / (Height * 0.5f) * Mathf.Rad2Deg, Vector3.right) * spin.localRotation;
            if (rollLoop) rollLoop.volume = Mathf.MoveTowards(rollLoop.volume, Mathf.Clamp01(speedSeen * 0.8f) * 0.5f, dt * 2f);
        }
    }
}
