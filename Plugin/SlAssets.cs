using System.IO;
using UnityEngine;
using UnityEngine.Audio;

namespace SCPItems
{
    /// <summary>
    /// Models, textures and sounds taken from SCP: Secret Laboratory (Northwood Studios, CC BY-SA 3.0),
    /// converted by tools/pack268.py and embedded in the DLL:
    ///   *.mesh: int vertexCount, int indexCount, float3 positions, float3 normals, float2 uvs, int indices (metres, Unity axes)
    ///   *.png:  textures
    ///   *.pcm:  mono 16-bit 24 kHz sound
    /// The build embeds a shrunk copy (tools/pack_assets.py): same names, but meshes gzipped, sounds as 4-bit IMA ADPCM
    /// and most textures JPEG. The loaders take either form.
    /// </summary>
    internal static class SlAssets
    {
        const int SoundRate = 24000;

        static byte[] Bytes(string name)
        {
            using (var s = typeof(SlAssets).Assembly.GetManifestResourceStream("SCPItems." + name))
            {
                if (s == null) throw new FileNotFoundException("Embedded asset missing: " + name);
                var b = new byte[s.Length];
                int read = 0;
                while (read < b.Length) read += s.Read(b, read, b.Length - read);
                if (b.Length < 2 || b[0] != 0x1f || b[1] != 0x8b) return b;
                using (var gz = new System.IO.Compression.GZipStream(new MemoryStream(b), System.IO.Compression.CompressionMode.Decompress))
                using (var outp = new MemoryStream()) { gz.CopyTo(outp); return outp.ToArray(); }   // a gzipped mesh
            }
        }

        internal static string LoadText(string name) => System.Text.Encoding.UTF8.GetString(Bytes(name));

        internal static Mesh LoadMesh(string name)
        {
            var b = Bytes(name + ".mesh");
            int nv = System.BitConverter.ToInt32(b, 0), ni = System.BitConverter.ToInt32(b, 4), o = 8;
            var v = new Vector3[nv]; var n = new Vector3[nv]; var uv = new Vector2[nv]; var idx = new int[ni];
            for (int i = 0; i < nv; i++, o += 12) v[i] = new Vector3(F(b, o), F(b, o + 4), F(b, o + 8));
            for (int i = 0; i < nv; i++, o += 12) n[i] = new Vector3(F(b, o), F(b, o + 4), F(b, o + 8));
            for (int i = 0; i < nv; i++, o += 8) uv[i] = new Vector2(F(b, o), F(b, o + 4));
            for (int i = 0; i < ni; i++, o += 4) idx[i] = System.BitConverter.ToInt32(b, o);
            var m = new Mesh { name = name };
            m.vertices = v; m.normals = n; m.uv = uv; m.triangles = idx;
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        static float F(byte[] b, int o) => System.BitConverter.ToSingle(b, o);

        internal static Texture2D LoadTexture(string name, bool linear = false)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = name, wrapMode = TextureWrapMode.Repeat };
            t.LoadImage(Bytes(name + ".png"));
            return t;
        }

        /// <summary>A flat-colour palette (the primitive props): no mipmaps, no filtering, so colours don't bleed.</summary>
        internal static Texture2D LoadPalette(string name)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            t.LoadImage(Bytes(name + ".png"));
            return t;
        }

        static readonly System.Collections.Generic.Dictionary<string, AudioClip> soundCache = new System.Collections.Generic.Dictionary<string, AudioClip>();

        /// <summary>Load once, then reuse (for sounds played over and over).</summary>
        internal static AudioClip LoadSoundCached(string name)
        {
            if (!soundCache.TryGetValue(name, out var c) || !c) soundCache[name] = c = LoadSound(name);
            return c;
        }

        internal static AudioClip LoadSound(string name)
        {
            var b = Bytes(name + ".pcm");
            float[] samples;
            if (b.Length >= 12 && b[0] == 'A' && b[1] == 'D' && b[2] == 'P' && b[3] == '1') samples = Adpcm(b);
            else
            {
                samples = new float[b.Length / 2];
                for (int i = 0; i < samples.Length; i++) samples[i] = System.BitConverter.ToInt16(b, i * 2) / 32768f;
            }
            var clip = AudioClip.Create(name, samples.Length, 1, SoundRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static readonly int[] AdpcmSteps = {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
            107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871,
            5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623,
            27086, 29794, 32767 };
        static readonly int[] AdpcmIndex = { -1, -1, -1, -1, 2, 4, 6, 8 };

        /// <summary>"ADP1", int samples, int first sample, then 4-bit IMA ADPCM codes, low nibble first.</summary>
        static float[] Adpcm(byte[] b)
        {
            int n = System.BitConverter.ToInt32(b, 4), pred = System.BitConverter.ToInt32(b, 8), idx = 0;
            var o = new float[n];
            if (n == 0) return o;
            o[0] = pred / 32768f;
            for (int i = 1; i < n; i++)
            {
                int k = i - 1, code = (b[12 + (k >> 1)] >> ((k & 1) * 4)) & 15, step = AdpcmSteps[idx];
                int delta = step >> 3;
                if ((code & 4) != 0) delta += step;
                if ((code & 2) != 0) delta += step >> 1;
                if ((code & 1) != 0) delta += step >> 2;
                pred += (code & 8) != 0 ? -delta : delta;
                if (pred < -32768) pred = -32768; else if (pred > 32767) pred = 32767;
                idx += AdpcmIndex[code & 7];
                if (idx < 0) idx = 0; else if (idx > 88) idx = 88;
                o[i] = pred / 32768f;
            }
            return o;
        }

        /// <summary>One-shot 3D sound at a position, optionally following a transform, on the game's sound-effects mixer.</summary>
        internal static void Play(AudioClip clip, Vector3 at, Transform follow = null, float volume = 1f, float maxDistance = 15f)
        {
            if (!clip) return;
            var go = new GameObject("SCPItems Sound " + clip.name);
            if (follow) go.transform.SetParent(follow, false); else go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.outputAudioMixerGroup = Mixer;
            src.Play();
            Object.Destroy(go, clip.length + 0.2f);
        }

        /// <summary>A looping 3D sound on a transform; destroy the returned source's GameObject to stop it.</summary>
        internal static AudioSource Loop(AudioClip clip, Transform follow, float volume = 1f, float maxDistance = 15f)
        {
            var go = new GameObject("SCPItems Loop " + (clip ? clip.name : "?"));
            go.transform.SetParent(follow, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.outputAudioMixerGroup = Mixer;
            if (clip) src.Play();
            return src;
        }

        internal static AudioMixerGroup SfxMixer => Mixer;

        /// <summary>A copy of an item's REPO material showing SL textures.</summary>
        internal static Material MakeMaterial(Material baseMat, string name, Texture2D albedo, Texture2D normal)
        {
            var mat = baseMat ? new Material(baseMat) : new Material(Shader.Find("Standard"));
            mat.name = name;
            foreach (var p in new[] { "_BaseTexture", "_MainTex", "_BaseMap", "_AlbedoTexture" })
                if (mat.HasProperty(p)) mat.SetTexture(p, albedo);
            if (normal)
                foreach (var p in new[] { "_NormalTexture", "_BumpMap" })
                    if (mat.HasProperty(p)) mat.SetTexture(p, normal);
            foreach (var p in new[] { "_BaseColor", "_Color", "_AlbedoColor" })
                if (mat.HasProperty(p)) mat.SetColor(p, Color.white);
            // The base loot (a gold trophy, say) brings its own metal and shine maps: drop them, so cardboard isn't gold.
            foreach (var p in new[] { "_MetallicTexture", "_SmoothnessTexture", "_MetallicGlossMap", "_SpecGlossMap" })
                if (mat.HasProperty(p)) mat.SetTexture(p, null);
            // ...and the switches that tell the shader to read them. Left on with no map, Unity samples plain white:
            // fully metal, so cloth and fur came out as dark chrome.
            mat.DisableKeyword("_METALLICGLOSSMAP"); mat.DisableKeyword("_SPECGLOSSMAP");
            if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
            if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", 1f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            foreach (var p in new[] { "_Smoothness", "_Glossiness" })
                if (mat.HasProperty(p)) mat.SetFloat(p, 0.25f);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            if (mat.HasProperty("_EmissionTexture")) mat.SetTexture("_EmissionTexture", null);
            // REPO materials ship with a UV offset of 1 (see the Zap Gun).
            if (mat.HasProperty("_TilingX")) { mat.SetFloat("_TilingX", 1f); mat.SetFloat("_TilingY", 1f); }
            if (mat.HasProperty("_OffsetX")) { mat.SetFloat("_OffsetX", 0f); mat.SetFloat("_OffsetY", 0f); }
            return mat;
        }

        static AudioMixerGroup mixer;
        static AudioMixerGroup Mixer
        {
            get
            {
                if (mixer || !AudioManager.instance || !AudioManager.instance.SoundMasterGroup) return mixer;
                var groups = AudioManager.instance.SoundMasterGroup.audioMixer.FindMatchingGroups("Sound Effects");
                mixer = groups.Length > 0 ? groups[0] : AudioManager.instance.SoundMasterGroup;
                return mixer;
            }
        }
    }
}
