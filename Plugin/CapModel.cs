using UnityEngine;

namespace SCPItems
{
    /// <summary>SCP-268's model, texture and sounds, from SCP: Secret Laboratory (see SlAssets).</summary>
    internal static class CapModel
    {
        static Mesh mesh;
        static AudioClip on, off;

        internal static Mesh Mesh => mesh ? mesh : (mesh = SlAssets.LoadMesh("scp268"));
        internal static AudioClip SoundOn => on ? on : (on = SlAssets.LoadSound("scp268_on"));
        internal static AudioClip SoundOff => off ? off : (off = SlAssets.LoadSound("scp268_off"));

        internal static Material MakeMaterial(Material baseMat) =>
            SlAssets.MakeMaterial(baseMat, "SCP-268", SlAssets.LoadTexture("scp268_albedo"), SlAssets.LoadTexture("scp268_normal", linear: true));
    }
}
