using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Everyone plays by the host's settings. The host puts its whole config on the Photon room; the others take it on
    /// (in memory only: their own file is never written) and get their own values back when they leave the room.
    /// Values baked into the items when the game starts (prices, how many bars a battery shows) stay each player's own.
    /// </summary>
    internal class ConfigSync : MonoBehaviour
    {
        const string Key = "SCPItems.cfg";
        internal static ConfigFile File;
        string shared, applied;
        readonly Dictionary<ConfigDefinition, string> own = new Dictionary<ConfigDefinition, string>();
        float checkIn;

        void Update()
        {
            if ((checkIn -= Time.unscaledDeltaTime) > 0f) return;
            checkIn = 1f;
            if (File == null) return;
            if (!PhotonNetwork.InRoom) { Restore(); shared = null; return; }
            var room = PhotonNetwork.CurrentRoom;
            if (PhotonNetwork.IsMasterClient)
            {
                Restore();   // a client who became the host plays by their own settings again
                string mine = Serialise();
                if (mine != shared && (!room.CustomProperties.TryGetValue(Key, out var have) || (have as string) != mine))
                {
                    room.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { Key, mine } });
                    Plugin.Log.LogInfo("SCPItems: shared the host's settings with the room.");
                }
                shared = mine;
                return;
            }
            if (room.CustomProperties.TryGetValue(Key, out var got) && got is string host && host != applied) Apply(host);
        }

        static string Serialise()
        {
            var sb = new StringBuilder();
            foreach (var kv in File)
                sb.Append(kv.Key.Section).Append('\t').Append(kv.Key.Key).Append('\t').Append(kv.Value.GetSerializedValue()).Append('\n');
            return sb.ToString();
        }

        void Apply(string host)
        {
            bool save = File.SaveOnConfigSet;
            File.SaveOnConfigSet = false;
            int n = 0;
            try
            {
                foreach (var line in host.Split('\n'))
                {
                    var f = line.Split('\t');
                    if (f.Length != 3) continue;
                    var def = new ConfigDefinition(f[0], f[1]);
                    if (!File.ContainsKey(def)) continue;
                    var entry = File[def];
                    if (!own.ContainsKey(def)) own[def] = entry.GetSerializedValue();
                    if (entry.GetSerializedValue() != f[2]) { entry.SetSerializedValue(f[2]); n++; }
                }
            }
            finally { File.SaveOnConfigSet = save; }
            applied = host;
            Plugin.Log.LogInfo($"SCPItems: playing by the host's settings ({n} differ from yours).");
        }

        void Restore()
        {
            if (own.Count == 0) { applied = null; return; }
            bool save = File.SaveOnConfigSet;
            File.SaveOnConfigSet = false;
            try { foreach (var kv in own) if (File.ContainsKey(kv.Key)) File[kv.Key].SetSerializedValue(kv.Value); }
            finally { File.SaveOnConfigSet = save; }
            own.Clear();
            applied = null;
            Plugin.Log.LogInfo("SCPItems: back to your own settings.");
        }
    }
}
