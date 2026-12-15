using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;

namespace SCPItems
{
    /// <summary>The few things players get to change. The host's choices count for everyone. All other numbers are in Tune.</summary>
    internal static class Settings
    {
        internal static ConfigEntry<string> TurnedOff;
        internal static ConfigEntry<float> ShopPrices, LootValues;
        internal static ConfigEntry<int> MachinesPerLevel;

        internal static void Bind(ConfigFile file)
        {
            TurnedOff = file.Bind("General", "TurnedOff", "",
                "Items you don't want in the shop or in levels, separated by commas. Example: SCP-035, SCP-018, Jailbird. Takes effect after a restart.");
            ShopPrices = file.Bind("General", "ShopPrices", 1f,
                new ConfigDescription("Multiplies the shop price of every item in this mod. Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 5f)));
            LootValues = file.Bind("General", "LootValues", 1f,
                new ConfigDescription("Multiplies what this mod's loot is worth. Takes effect after a restart.", new AcceptableValueRange<float>(0.1f, 5f)));
            MachinesPerLevel = file.Bind("Machines", "MaxPerLevel", 2,
                new ConfigDescription("Most big SCP machines a level can have.", new AcceptableValueRange<int>(0, 5)));
            ClearOld(file);
        }

        /// <summary>Up to 0.9.15 every number was a setting. Drop those lines from the file, but keep what had been switched off.</summary>
        static void ClearOld(ConfigFile file)
        {
            if (!(AccessTools.Property(typeof(ConfigFile), "OrphanedEntries")?.GetValue(file) is Dictionary<ConfigDefinition, string> old) || old.Count == 0) return;
            foreach (var kv in old)
            {
                bool off = kv.Key.Key.EndsWith("SpawnsInLevels") && kv.Value.Trim().ToLowerInvariant() == "false" || kv.Key.Key == "Weight" && kv.Key.Section != "SCP-504" && kv.Value.Trim() == "0";
                if (off && !Off(kv.Key.Section)) TurnedOff.Value += (TurnedOff.Value.Length > 0 ? ", " : "") + kv.Key.Section;
            }
            old.Clear();
            file.Save();
        }

        /// <summary>Is this item on the TurnedOff list? SCPs go by number ("SCP-035", "035"), the rest by how their name starts.</summary>
        internal static bool Off(string label)
        {
            string number = Number(label), name = Plain(label);
            foreach (var part in TurnedOff.Value.Split(','))
            {
                string want = Plain(part);
                if (want.Length < 2) continue;
                if (number != null ? Number("SCP-" + want.Replace("scp", "")) == number : name.StartsWith(want)) return true;
            }
            return false;
        }

        static string Number(string s)
        {
            int at = s.IndexOf("SCP-");
            if (at < 0) return null;
            int end = at += 4;
            while (end < s.Length && char.IsDigit(s[end])) end++;
            return end > at ? s.Substring(at, end - at) : null;
        }

        static string Plain(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }
    }

    /// <summary>Buttons for ModTestKit's menu, which finds this by name. Nothing without it.</summary>
    internal static class TestKitCheats
    {
        internal static List<object[]> Entries() => new List<object[]>
        {
            new object[] { "SCPItems", "SCP-3788: submarine next", "The next spray brings the submarine, once there's room for it. Host only.",
                (System.Func<string>)(() => { Scp3788.TestSub = true; return "Spray SCP-3788 somewhere open"; }) },
        };
    }
}
