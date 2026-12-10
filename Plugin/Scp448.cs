using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-448, the jack-in-the-box. Hold it and it cranks itself, playing its tune, and every few seconds it may pop.
    /// What comes out depends on the holder: at full health, a happy jester who cheers up everyone nearby; badly hurt,
    /// something else, that screams for the whole floor to hear and knocks you flat. Small loot.
    /// </summary>
    internal class Scp448 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp448_box", "scp448_lid", "scp448_crank", "scp448_spring", "scp448_happy", "scp448_scary" };
        // Model points (tools/convert_448.py prints them). The head is stored folded in the box, the spring at full stretch.
        const float Rise = 0.2204f, SpringShut = 0.09f;
        static readonly Vector3 LidHinge = new Vector3(0f, 0.1507f, -0.0532f), CrankAt = new Vector3(-0.0793f, 0.0824f, 0.0007f), SpringAt = new Vector3(0f, 0.0134f, 0f);

        static AudioClip tune, crankClip, pop, boing, cheer, scream;
        Transform model, lid, crank, spring, happy, scary;
        AudioSource music, ratchet;
        float roll, popT = -1f; int shown = -1;   // popT: seconds since it popped (every game), -1 while shut

        protected override bool Usable => false;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-448", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.JackValueMin.Value, Plugin.JackValueMax.Value, scale: 1.4f);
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
            happy = Pivot("scp448_happy", Vector3.zero);
            scary = Pivot("scp448_scary", Vector3.zero);
            if (happy) happy.gameObject.SetActive(false);
            if (scary) scary.gameObject.SetActive(false);
            if (spring) spring.localScale = new Vector3(1f, SpringShut, 1f);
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
            bool scared = frac >= 0.99f ? false : frac <= Plugin.JackLowHealth.Value ? true : Random.value < 0.5f;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(PopRPC), RpcTarget.All, scared ? 1 : 0, holder.photonView.ViewID);
            else PopRPC(scared ? 1 : 0, holder.photonView.ViewID);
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
            popT = 0f; shown = kind;
            if (happy) happy.gameObject.SetActive(kind == 0);
            if (scary) scary.gameObject.SetActive(kind == 1);
            if (pop) SlAssets.Play(pop, transform.position, transform, 1f, 14f);
            SlAssets.Play(boing, transform.position, transform, kind == 1 ? 0.5f : 0.8f, 10f);
            SlAssets.Play(kind == 1 ? scream : cheer, transform.position, transform, kind == 1 ? 1f : 0.7f, kind == 1 ? 40f : 12f);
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
                if (ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, kind == 1 ? "SCP-448 pops. That isn't the jester." : "SCP-448 pops! Everyone nearby feels better.");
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
            if (cranking && crank) crank.localRotation *= Quaternion.Euler(Time.deltaTime * 240f, 0f, 0f);

            float up = 0f, open = 0f;
            if (popT >= 0f)
            {
                popT += Time.deltaTime;
                const float stay = 3f, close = 0.8f;
                if (popT < stay) { up = 1f + Mathf.Sin(popT * 18f) * Mathf.Exp(-popT * 3f) * 0.35f; open = Mathf.Clamp01(popT / 0.08f); }
                else if (popT < stay + close) { float k = (popT - stay) / close; up = 1f - k; open = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f); }
                else { popT = -1f; if (happy) happy.gameObject.SetActive(false); if (scary) scary.gameObject.SetActive(false); shown = -1; }
            }
            if (lid) lid.localRotation = Quaternion.Euler(-115f * open, 0f, 0f);
            float headUp = up * Rise;
            if (spring) spring.localScale = new Vector3(1f, Mathf.Max(0.02f, Mathf.LerpUnclamped(SpringShut, 1f, up)), 1f);
            var head = shown == 1 ? scary : shown == 0 ? happy : null;
            if (head) head.localPosition = new Vector3(0f, headUp, 0f);
        }

        // ------------------------------------------------------------------ sounds (made here)

        static void Sounds()
        {
            if (tune) return;
            // Recordings (Freesound, CC0; see CREDITS.md), with the made-up ones as a fallback.
            tune = SlAssets.LoadSound("scp448_tune") ?? Tune(); boing = SlAssets.LoadSound("scp448_boing") ?? Boing();
            crankClip = SlAssets.LoadSound("scp448_crank"); pop = SlAssets.LoadSound("scp448_pop");
            cheer = SlAssets.LoadSound("scp448_cheer"); scream = SlAssets.LoadSound("scp448_scream");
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
