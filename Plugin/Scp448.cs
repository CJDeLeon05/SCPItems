using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-448, the jack-in-the-box. Hold it and it cranks itself, playing its tune, and every few seconds it may pop.
    /// What comes out depends on the holder: at full health, a happy jester who cheers up everyone nearby; badly hurt,
    /// something else, that screams for the whole floor to hear and knocks you flat. The head lunges at whoever's holding
    /// it and bobs there on its spring, and a moment later the tune finishes. In low health the tune runs down as it winds. Small loot.
    /// </summary>
    internal class Scp448 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp448_box", "scp448_lid", "scp448_crank", "scp448_spring", "scp448_happy", "scp448_scary" };
        // Model points (tools/convert_448.py prints them). The head is stored folded in the box, the spring at full stretch.
        const float Scale = 1.82f, SpringShut = 0.09f, HeadGrow = 3f;   // the head swells to three times its size as it comes out
        static readonly Vector3 HeadAt = new Vector3(0f, 0.024f, 0f), Mouth = new Vector3(0f, 0.15f, 0f);   // the head's neck, folded; the box's opening
        static readonly Vector3 LidHinge = new Vector3(0f, 0.1507f, -0.0532f), CrankAt = new Vector3(-0.0793f, 0.0824f, 0.0007f), SpringAt = new Vector3(0f, 0.0134f, 0f);

        static AudioClip tune, crankClip, pop, boing, cheer, scream, weasel, weaselLow, screamLow;
        Transform model, lid, crank, spring, happy, scary;
        AudioSource music, ratchet, voice;
        PlayerAvatar prey; bool sung, sinister;
        Vector3 headPos, headVel;              // where the neck is (world) and how fast it's going
        Mesh coil; Vector3[] coilAt, coilOut, coilN, coilNOut; float coilLo, coilLen;
        float roll, popT = -1f; int shown = -1;   // popT: seconds since it popped (every game), -1 while shut

        protected override bool Usable => false;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-448", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.JackValueMin.Value, Plugin.JackValueMax.Value, scale: Scale);
            Build.Feel(go, "Light+", "Strong", "Metal Hollow Small");   // a tin box
            go.AddComponent<Scp448>();
            Build.RegisterLoot(go, Plugin.JackInLevels.Value);
        }

        protected override void Awake()
        {
            base.Awake();
            model = transform.Find("SL Model");
            if (!model) return;
            lid = Pivot("scp448_lid", LidHinge);
            crank = Pivot("scp448_crank", CrankAt);
            spring = Pivot("scp448_spring", SpringAt);
            happy = Pivot("scp448_happy", HeadAt);
            scary = Pivot("scp448_scary", HeadAt);
            if (happy) happy.gameObject.SetActive(false);
            if (scary) scary.gameObject.SetActive(false);
            var mf = spring ? spring.GetComponentInChildren<MeshFilter>(true) : null;
            if (mf && mf.sharedMesh)
            {
                spring.localPosition = Vector3.zero; mf.transform.localPosition = Vector3.zero;
                coil = mf.mesh;   // this box's own copy, bent every frame it's out
                coil.MarkDynamic();
                coilAt = coil.vertices; coilN = coil.normals; coilOut = new Vector3[coilAt.Length]; coilNOut = new Vector3[coilAt.Length];
                coilLo = coil.bounds.min.y; coilLen = Mathf.Max(0.01f, coil.bounds.size.y);
                ShutCoil();
            }
        }

        Transform Pivot(string part, Vector3 at)
        {
            var t = model.Find(part);
            if (!t) return null;
            var pivot = new GameObject(part + " Pivot") { layer = t.gameObject.layer }.transform;
            pivot.SetParent(model, false); pivot.localPosition = at;
            t.SetParent(pivot, true);
            return pivot;
        }

        void OnDestroy() { if (coil) Destroy(coil); }

        bool Held => physGrabObject && physGrabObject.playerGrabbing.Count > 0;

        protected override void Update()
        {
            base.Update();
            Animate();
            if (!IsHost || !SemiFunc.RunIsLevel() || popT >= 0f || !Held) { roll = 0f; return; }
            if ((roll += Time.deltaTime) < Plugin.JackRollSeconds.Value) return;
            roll = 0f;
            if (Random.value >= Plugin.JackPopChance.Value) return;
            var g = physGrabObject.playerGrabbing[0];
            var holder = g ? g.playerAvatar : null;
            if (!holder || !holder.playerHealth) return;
            float frac = holder.playerHealth.health / (float)Mathf.Max(1, holder.playerHealth.maxHealth);
            bool low = frac <= Plugin.JackLowHealth.Value;
            bool scared = frac >= 0.99f ? false : low ? true : Random.value < 0.5f;
            int kind = !scared ? 0 : low ? 2 : 1;   // 2: the scary one, with its voice gone deep
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(PopRPC), RpcTarget.All, kind, holder.photonView.ViewID);
            else PopRPC(kind, holder.photonView.ViewID);
            HostEffect(scared, holder);
        }

        void HostEffect(bool scared, PlayerAvatar holder)
        {
            if (!scared)
            {
                foreach (var pl in SemiFunc.PlayerGetAll())
                    if (pl && !pl.isDisabled && pl.playerHealth && Vector3.Distance(pl.transform.position, transform.position) < 5f)
                        pl.playerHealth.HealOther(Plugin.JackHeal.Value, true);
                return;
            }
            if (EnemyDirector.instance) EnemyDirector.instance.SetInvestigate(transform.position, Plugin.JackHeard.Value);
            if (holder.tumble)
            {
                Vector3 back = (holder.transform.position - transform.position); back.y = 0f;
                back = (back.sqrMagnitude < 0.01f ? -holder.transform.forward : back.normalized) * 6f + Vector3.up * 3f;
                holder.tumble.TumbleRequest(true, false); holder.tumble.TumbleOverrideTime(2f); holder.tumble.TumbleForce(back);
            }
        }

        [PunRPC]
        public void PopRPC(int kind, int holderViewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            Sounds();
            sinister = kind == 2; if (sinister) kind = 1;
            popT = 0f; shown = kind; sung = false;
            prey = SemiFunc.PlayerAvatarGetFromPhotonID(holderViewID);
            if (model) { headPos = model.TransformPoint(Mouth); headVel = transform.up * 5f + ToPrey() * 4f; }
            if (happy) happy.gameObject.SetActive(kind == 0);
            if (scary) scary.gameObject.SetActive(kind == 1);
            if (pop) SlAssets.Play(pop, transform.position, transform, 1f, 14f);
            SlAssets.Play(boing, transform.position, transform, kind == 1 ? 0.5f : 0.8f, 10f);
            if (voice) Destroy(voice.gameObject);
            voice = SlAssets.Loop(kind == 1 ? (sinister && screamLow ? screamLow : scream) : cheer, transform, kind == 1 ? 1f : 0.7f, kind == 1 ? 40f : 12f);
            voice.loop = false;
            if (kind == 0)
            {
                var confetti = new SlFx.Spec
                {
                    tex = "fx_glow", lifeMin = 0.8f, lifeMax = 1.4f, speedMin = 1.5f, speedMax = 3.5f, sizeMin = 0.02f, sizeMax = 0.04f,
                    colorA = new Color(1f, 0.3f, 0.4f), colorB = new Color(0.3f, 0.7f, 1f), burst = 40, world = true, radius = 0.03f, angle = 40f, gravity = 0.5f,
                };
                var gold = confetti; gold.colorA = new Color(1f, 0.85f, 0.3f); gold.colorB = new Color(0.5f, 1f, 0.4f);
                SlFx.Burst(transform.position + Vector3.up * 0.25f, Quaternion.LookRotation(Vector3.up), 2f, ("SCP-448 Confetti", confetti), ("SCP-448 Confetti 2", gold));
            }
            var holder = SemiFunc.PlayerAvatarGetFromPhotonID(holderViewID);
            if (holder && holder.isLocal)
            {
                if (kind == 1 && GameDirector.instance) GameDirector.instance.CameraImpact.ShakeDistance(6f, 1f, 6f, transform.position, 0.3f);
            }
        }

        /// <summary>Every game: the crank turns and the tune plays while it's held and shut; once popped, the head
        /// springs up, wobbles a while, then folds back in.</summary>
        void Animate()
        {
            if (!model) return;
            bool cranking = Held && popT < 0f && SemiFunc.RunIsLevel();
            Sounds();
            if (cranking && !music) { music = SlAssets.Loop(tune, transform, 0.6f, 10f); if (crankClip) ratchet = SlAssets.Loop(crankClip, transform, 0.25f, 6f); }
            if (!cranking && music) { Destroy(music.gameObject); music = null; if (ratchet) Destroy(ratchet.gameObject); ratchet = null; }
            if (music)
            {
                // Badly hurt, the tune sags and drags as it winds: a warning of what's coming.
                var g = physGrabObject.playerGrabbing.Count > 0 ? physGrabObject.playerGrabbing[0] : null;
                var hp = g && g.playerAvatar ? g.playerAvatar.playerHealth : null;
                bool low = hp && hp.health <= hp.maxHealth * Plugin.JackLowHealth.Value;
                float want = low ? 0.62f + 0.05f * Mathf.Sin(Time.time * 2.3f) + 0.02f * Mathf.Sin(Time.time * 9f) : 1f;
                music.pitch = Mathf.MoveTowards(music.pitch, want, Time.deltaTime * 0.5f);
                if (ratchet) ratchet.pitch = music.pitch;
            }
            if (cranking && crank) crank.localRotation *= Quaternion.Euler(Time.deltaTime * 240f * (music ? music.pitch : 1f), 0f, 0f);

            if (popT < 0f) return;
            popT += Time.deltaTime;
            float stay = sinister ? 7f : 4.4f;
            const float close = 0.7f;
            float sing = sinister ? 2.1f : 1.6f;
            if (!sung && popT >= sing)   // "Pop! goes the weasel", once the fright has landed
            {
                sung = true;
                SlAssets.Play(sinister ? weaselLow : weasel, transform.position, transform, 0.9f, sinister ? 18f : 14f);
            }
            if (sung && voice) { voice.volume = Mathf.MoveTowards(voice.volume, 0f, Time.deltaTime * 1.2f); if (voice.volume <= 0f || !voice.isPlaying) { Destroy(voice.gameObject); voice = null; } }   // the scream dies away under the tune
            var head = shown == 1 ? scary : happy;
            if (popT >= stay + close)
            {
                popT = -1f; shown = -1;
                if (happy) happy.gameObject.SetActive(false);
                if (scary) scary.gameObject.SetActive(false);
                if (lid) lid.localRotation = Quaternion.identity;
                ShutCoil();
                return;
            }
            float back = Mathf.Clamp01((popT - stay) / close);   // folding away
            if (lid) lid.localRotation = Quaternion.Euler(-115f * (back > 0f ? 1f - Mathf.Clamp01((back - 0.6f) / 0.4f) : Mathf.Clamp01(popT / 0.08f)), 0f, 0f);
            if (!head) return;

            // The neck is a weight on a soft spring: it shoots out, overshoots, and bobs there, and lags when the box is moved.
            float grow = Mathf.Lerp(1f, HeadGrow, Mathf.SmoothStep(0f, 1f, popT / 0.16f));
            Vector3 goal = Goal() + Vector3.up * 0.03f * Mathf.Sin(popT * 6f) + transform.right * 0.04f * Mathf.Sin(popT * 3.7f);   // never quite still
            for (float left = Mathf.Min(Time.deltaTime, 0.1f); left > 0f; left -= 0.01f)
            {
                float dt = Mathf.Min(left, 0.01f);
                headVel += ((goal - headPos) * 130f - headVel * 3.6f) * dt;   // about two bobs a second, dying away over a couple of seconds
                headPos += headVel * dt;
            }
            Vector3 mouth = model.TransformPoint(Mouth);
            if ((headPos - mouth).sqrMagnitude > 4f) { headPos = goal; headVel = Vector3.zero; }   // the box was teleported
            Vector3 folded = model.TransformPoint(HeadAt), at = Vector3.Lerp(headPos, folded, Mathf.SmoothStep(0f, 1f, back));
            head.position = at;
            head.localScale = Vector3.one * Mathf.Lerp(grow, 1f, Mathf.SmoothStep(0f, 1f, back / 0.8f));
            // It faces whoever it's after, and nods with the bobbing.
            Vector3 face = ToPrey(), nod = Vector3.ClampMagnitude(headVel * 0.12f + (headPos - goal) * 0.8f, 0.6f);
            var want2 = Quaternion.FromToRotation(Vector3.up, (Vector3.up + nod).normalized) * Quaternion.LookRotation(new Vector3(face.x, face.y * 0.4f, face.z));
            head.rotation = Quaternion.Slerp(want2, model.rotation, back);
            Bend(model.InverseTransformPoint(at));
        }

        static Vector3 Eyes(PlayerAvatar p) =>
            p.isLocal && p.localCamera ? p.localCamera.transform.position
            : p.PlayerVisionTarget && p.PlayerVisionTarget.VisionTransform ? p.PlayerVisionTarget.VisionTransform.position : p.transform.position + Vector3.up;

        /// <summary>From the box towards the holder's face (forwards, if they've gone).</summary>
        Vector3 ToPrey()
        {
            Vector3 d = prey ? Eyes(prey) - transform.position : transform.forward;
            return d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
        }

        /// <summary>Where the neck settles: up out of the box and over towards the holder, stopping short of their face.</summary>
        Vector3 Goal()
        {
            Vector3 mouth = model.TransformPoint(Mouth), rest = mouth + (transform.up * 0.6f + Vector3.up * 0.4f) * 0.36f;
            if (!prey) return rest;
            const float chin = 0.3f;   // the face is about this far above the neck
            Vector3 eyes = Eyes(prey), to = eyes - Vector3.up * chin - rest;
            float reach = Mathf.Clamp(to.magnitude - 0.75f, 0f, 0.6f);
            return rest + to.normalized * reach;
        }

        /// <summary>The spring, squashed flat in the box.</summary>
        void ShutCoil() { if (coil) Bend(HeadAt); }

        /// <summary>Bend the spring in a curve: straight up out of the box, then over to the neck (model space).</summary>
        void Bend(Vector3 neck)
        {
            if (!coil) return;
            Vector3 a = SpringAt, c = neck;
            float far = (c - a).magnitude;
            Vector3 b = a + Vector3.up * Mathf.Min(far * 0.6f, Mathf.Max(0.16f, far * 0.45f));
            for (int i = 0; i < coilAt.Length; i++)
            {
                Vector3 v = coilAt[i];
                float t = Mathf.Clamp01((v.y - coilLo) / coilLen), u = 1f - t;
                Vector3 p = a * (u * u) + b * (2f * u * t) + c * (t * t);
                Vector3 along = (b - a) * u + (c - b) * t;
                var turn = along.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(Vector3.up, along) : Quaternion.identity;
                coilOut[i] = p + turn * new Vector3(v.x, 0f, v.z);
                coilNOut[i] = turn * coilN[i];
            }
            coil.vertices = coilOut; coil.normals = coilNOut; coil.RecalculateBounds();
        }

        // ------------------------------------------------------------------ sounds (made here)

        static void Sounds()
        {
            if (tune) return;
            // Recordings (Freesound, CC0; see CREDITS.md), with the made-up ones as a fallback.
            tune = SlAssets.LoadSound("scp448_tune") ?? Tune(); boing = SlAssets.LoadSound("scp448_boing") ?? Boing();
            crankClip = SlAssets.LoadSound("scp448_crank"); pop = SlAssets.LoadSound("scp448_pop");
            cheer = SlAssets.LoadSound("scp448_cheer"); scream = SlAssets.LoadSound("scp448_scream");
            weasel = SlAssets.LoadSound("scp448_weasel"); weaselLow = SlAssets.LoadSound("scp448_weasel_low"); screamLow = SlAssets.LoadSound("scp448_scream_low");   // tools/sounds_448.py
        }

        static AudioClip Make(string name, float seconds, System.Func<float, float> f)
        {
            int rate = 24000, n = (int)(rate * seconds);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)rate), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>"Pop Goes the Weasel" (traditional) on a music box, looped.</summary>
        static AudioClip Tune()
        {
            // Semitones above C5, in eighth notes; -1 a rest.
            int[] notes = { 0, -1, 0, 2, 2, -1, 4, 7, 4, 0, -1, -1, 0, -1, 0, 2, 2, -1, 4, -1, 0, -1, -1, -1,
                            0, -1, 0, 2, 2, -1, 4, 7, 4, 0, -1, -1, 9, -1, 2, -1, 5, -1, 4, -1, 0, -1, -1, -1 };
            const float step = 0.19f;
            return Make("SCP-448 tune", notes.Length * step, t =>
            {
                int i = (int)(t / step); float a = t - i * step, v = 0f;
                for (int back = 0; back < 3; back++)   // let the last notes ring on
                {
                    int j = i - back; if (j < 0) break;
                    int n = notes[j]; if (n < 0) continue;
                    float age = a + back * step, f = 523.25f * Mathf.Pow(2f, n / 12f);
                    v += (Mathf.Sin(2f * Mathf.PI * f * age) + 0.3f * Mathf.Sin(2f * Mathf.PI * f * 4.2f * age) * Mathf.Exp(-age * 20f)) * Mathf.Exp(-age * 6f);
                }
                return v * 0.35f;
            });
        }

        static AudioClip Boing() => Make("SCP-448 boing", 0.6f, t =>
            Mathf.Sin(2f * Mathf.PI * (180f + 90f * Mathf.Sin(t * 40f) * Mathf.Exp(-t * 4f)) * t) * Mathf.Exp(-t * 5f) * 0.6f);

        static AudioClip Cheer() => Make("SCP-448 cheer", 0.9f, t =>
        {
            float[] up = { 784f, 988f, 1175f, 1568f };
            int k = Mathf.Min(3, (int)(t / 0.1f)); float a = t - k * 0.1f;
            return (Mathf.Sin(2f * Mathf.PI * up[k] * a) + 0.3f * Mathf.Sin(4f * Mathf.PI * up[k] * a)) * Mathf.Exp(-a * (k == 3 ? 3f : 10f)) * 0.4f;
        });

        static readonly System.Random rng = new System.Random(448);
        /// <summary>A shrieking, wavering scream.</summary>
        static AudioClip Scream() => Make("SCP-448 scream", 1.6f, t =>
        {
            float f = 700f + 250f * Mathf.Sin(t * 31f) + 120f * Mathf.Sin(t * 7f);
            float ph = 2f * Mathf.PI * f * t;
            float v = Mathf.Sin(ph) + 0.6f * Mathf.Sin(ph * 2.01f) + 0.4f * Mathf.Sin(ph * 3.03f) + ((float)rng.NextDouble() * 2f - 1f) * 0.5f;
            float env = Mathf.Clamp01(t / 0.03f) * (t > 1.1f ? Mathf.Exp(-(t - 1.1f) * 6f) : 1f);
            return v * env * 0.35f;
        });
    }
}
