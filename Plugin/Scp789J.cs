using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-789-J, the Butt Ghost: a toilet (SCP: Containment Breach's, from its WC room), big loot, Semibot-sized. Hold it
    /// and press use and it says its line, for everyone nearby. Harmless.
    /// </summary>
    internal class Scp789J : HeldLoot
    {
        internal static readonly string[] Parts = { "scp789j" };
        static AudioClip line;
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

        protected override void Update()
        {
            base.Update();
            if (speaking > 0f) speaking -= Time.deltaTime;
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
            SlAssets.Play(line, transform.position, transform, 1f, 20f);
        }
    }
}
