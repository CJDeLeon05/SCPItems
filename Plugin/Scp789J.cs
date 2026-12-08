using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-789-J, the Butt Ghost: a toilet (SCP: Containment Breach's, from its WC room), big loot. Walk up to it and it
    /// says its line. Harmless. The host hears the approach and tells every game to play it, so everyone nearby hears it together.
    /// </summary>
    internal class Scp789J : HeldLoot
    {
        internal static readonly string[] Parts = { "scp789j" };
        static AudioClip line;
        float quietFor = 3f;   // not the moment it spawns

        protected override bool Usable => false;

        internal static void BuildAndRegister()
        {
            line = SlAssets.LoadSound("scp789j");
            var go = Build.Loot("Valuable SCP-789-J", Build.BigLoot, Parts, ValuableVolume.Type.Big,
                Plugin.ToiletValueMin.Value, Plugin.ToiletValueMax.Value, boxGrow: 1.0f);
            Build.Feel(go, "Medium++++", "Default", "Ceramic Big");     // a porcelain toilet
            Build.Matte(go, 0.4f);   // glazed
            go.AddComponent<Scp789J>();
            Build.RegisterLoot(go, Plugin.ToiletInLevels.Value);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsHost || !SemiFunc.RunIsLevel() || !GameDirector.instance) return;
            if (quietFor > 0f) { quietFor -= Time.deltaTime; return; }
            float range = Plugin.ToiletRange.Value;
            foreach (var p in GameDirector.instance.PlayerList)
            {
                if (!p || p.isDisabled || Vector3.Distance(p.transform.position, transform.position) > range) continue;
                quietFor = Mathf.Max(line ? line.length : 8f, Plugin.ToiletCooldown.Value);
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SpeakRPC), RpcTarget.All);
                else SpeakRPC();
                return;
            }
        }

        [PunRPC]
        public void SpeakRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(line, transform.position, transform, 1f, 20f);
        }
    }
}
