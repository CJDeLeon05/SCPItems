using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-789-J, the Butt Ghost: a toilet (SCP: Containment Breach's, from its WC room), big loot, Semibot-sized. Hold it
    /// and press use and it says its line, for everyone nearby, its lid flapping along to the words. Harmless.
    /// </summary>
    internal class Scp789J : HeldLoot
    {
        internal static readonly string[] Parts = { "scp789j", "scp789j_lid" };
        // The lid's hinge and which way the toilet faces, from tools/split_789_lid.py.
        static readonly Vector3 Hinge = new Vector3(0.0072f, 0.522f, -0.1049f);
        static readonly Quaternion Facing = Quaternion.Euler(0f, 22.48f, 0f);
        const float Widest = 34f, Frame = 0.015f;   // degrees; seconds per step of `mouth`
        static AudioClip line;
        static float[] mouth;                       // how far open the lid is through the line, 0..1
        Transform lid; AudioSource voice; float angle;
        float speaking;   // host: the line is still playing

        protected override string Hint => Build.UseTag("SCP-789-J");

        internal static void BuildAndRegister()
        {
            line = SlAssets.LoadSound("scp789j");
            var go = Build.Loot("Valuable SCP-789-J", Build.BigLoot, Parts, ValuableVolume.Type.Big,
                Plugin.ToiletValueMin.Value, Plugin.ToiletValueMax.Value, boxGrow: 1.0f, scale: 1.35f);   // Semibot-sized
            Build.Feel(go, "Medium++++", "Default", "Ceramic Big");     // a porcelain toilet
            Build.Matte(go, 0.4f);   // glazed
            go.AddComponent<Scp789J>();
            Build.RegisterLoot(go, Plugin.ToiletInLevels.Value);
        }

        void Start()
        {
            var model = transform.Find("SL Model");
            var part = model ? model.Find("scp789j_lid") : null;
            if (!part) return;
            lid = new GameObject("Lid Hinge") { layer = part.gameObject.layer }.transform;
            lid.SetParent(model, false);
            lid.localPosition = Hinge; lid.localRotation = Facing;
            part.SetParent(lid, true);
        }

        protected override void Update()
        {
            base.Update();
            if (speaking > 0f) speaking -= Time.deltaTime;
            if (!lid) return;
            float want = 0f;
            if (voice && voice.isPlaying && mouth != null)
            {
                int i = (int)((voice.time + 0.02f) / Frame);   // a hair ahead: the lid takes a moment to get there
                if (i < mouth.Length) want = mouth[i] * Widest;
            }
            if (want == 0f && angle < 0.05f) { if (angle != 0f) { angle = 0f; lid.localRotation = Facing; } return; }
            angle = Mathf.Lerp(angle, want, 1f - Mathf.Exp(-Time.deltaTime * (want > angle ? 45f : 35f)));
            lid.localRotation = Facing * Quaternion.Euler(-angle, 0f, 0f);
        }

        /// <summary>
        /// The line turned into lid movement: how loud the voice itself is (200 to 1500 Hz, so not the hiss of an s) at each
        /// moment, against the loudest and quietest of the half second around it. Measured that way the lid shuts between
        /// syllables even though he hardly stops for breath.
        /// </summary>
        static float[] Mouth(AudioClip clip)
        {
            var d = new float[clip.samples * clip.channels];
            if (!clip.GetData(d, 0)) return null;
            int step = Mathf.Max(1, (int)(clip.frequency * Frame)) * clip.channels, n = d.Length / step;
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * 1500f / clip.frequency), b = 1f - Mathf.Exp(-2f * Mathf.PI * 200f / clip.frequency), hi = 0f, lo = 0f, top = 0f;
            var raw = new float[n]; var e = new float[n]; var open = new float[n];
            for (int i = 0; i < n; i++)
            {
                float sum = 0f;
                for (int k = i * step; k < (i + 1) * step; k += clip.channels) { hi += (d[k] - hi) * a; lo += (hi - lo) * b; sum += (hi - lo) * (hi - lo); }
                raw[i] = Mathf.Sqrt(sum / (step / clip.channels));
            }
            for (int i = 0; i < n; i++) { e[i] = (raw[Mathf.Max(0, i - 1)] + raw[i] * 2f + raw[Mathf.Min(n - 1, i + 1)]) * 0.25f; top = Mathf.Max(top, e[i]); }
            if (top <= 0f) return null;
            int near = Mathf.RoundToInt(0.25f / Frame);
            for (int i = 0; i < n; i++)
            {
                float max = 0f, min = top;
                for (int k = Mathf.Max(0, i - near); k <= Mathf.Min(n - 1, i + near); k++) { max = Mathf.Max(max, e[k]); min = Mathf.Min(min, e[k]); }
                float rel = Mathf.InverseLerp(0.2f, 0.85f, (e[i] - min) / Mathf.Max(max - min, top * 0.12f));
                open[i] = rel * Mathf.Clamp01(Mathf.Sqrt(e[i] / top) * 1.2f) * Mathf.InverseLerp(0.05f, 0.12f, e[i] / top);   // louder words, wider; silence, shut
            }
            return open;
        }

        protected override void HostWork(PlayerAvatar player)
        {
            if (speaking > 0f) return;   // one line at a time
            speaking = line ? line.length : 7.5f;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SpeakRPC), RpcTarget.All);
            else SpeakRPC();
        }

        [PunRPC]
        public void SpeakRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (!line) return;
            if (mouth == null) mouth = Mouth(line);
            if (voice) Destroy(voice.gameObject);
            voice = SlAssets.Loop(line, transform, 1f, 20f);
            voice.loop = false;
            Destroy(voice.gameObject, line.length + 0.5f);
        }
    }
}
