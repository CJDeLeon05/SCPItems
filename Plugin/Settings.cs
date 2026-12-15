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
        static ConfigFile file;
        internal static ConfigEntry<int> MachinesPerLevel, SubmarineChance;

        internal static void Bind(ConfigFile config)
        {
            file = config;
            file.SaveOnConfigSet = false;   // once, at the end (Done)
            TurnedOff = file.Bind("General", "TurnedOff", "",
                "Items you don't want in the shop or in levels, separated by commas. Example: SCP-035, SCP-018, Jailbird. Takes effect after a restart.");
            MachinesPerLevel = file.Bind("Machines", "MaxPerLevel", 2,
                new ConfigDescription("Most big SCP machines a level can have.", new AcceptableValueRange<int>(0, 5)));
            SubmarineChance = file.Bind("SCP-3788", "SubmarineChance", 150,
                new ConfigDescription("How rare the submarine is: one in this many, for every 1.5 seconds of spraying. Lower is more often: 1 = right away, 0 = never.", new AcceptableValueRange<int>(0, 10000)));
            KeepOff();
        }

        /// <summary>The player's price for a shop item. min and max come in as its normal price.</summary>
        internal static void Price(string label, ref int min, ref int max)
        {
            string section = label == "SCP-244-B" ? "SCP-244" : label == "SCP-294 cup" ? "SCP-294" : label, cup = label == "SCP-294 cup" ? "Cup" : "";
            var range = new AcceptableValueRange<int>(0, 1000000);
            min = file.Bind(section, cup + "PriceMin", min, new ConfigDescription("Lowest shop price, in dollars. Takes effect after a restart.", range)).Value;
            max = file.Bind(section, cup + "PriceMax", max, new ConfigDescription("Highest shop price, in dollars. Takes effect after a restart.", range)).Value;
        }

        static Dictionary<ConfigDefinition, string> Old => AccessTools.Property(typeof(ConfigFile), "OrphanedEntries")?.GetValue(file) as Dictionary<ConfigDefinition, string>;

        /// <summary>When everything is built: drop the settings that no longer exist from the file.</summary>
        internal static void Done()
        {
            Old?.Clear();
            file.SaveOnConfigSet = true;
            file.Save();
        }

        /// <summary>Items could be switched off one by one up to 0.9.15. Those stay off.</summary>
        static void KeepOff()
        {
            var old = Old;
            if (old == null) return;
            foreach (var kv in old)
            {
                bool off = kv.Key.Key.EndsWith("SpawnsInLevels") && kv.Value.Trim().ToLowerInvariant() == "false" || kv.Key.Key == "Weight" && kv.Key.Section != "SCP-504" && kv.Value.Trim() == "0";
                if (off && !Off(kv.Key.Section)) TurnedOff.Value += (TurnedOff.Value.Length > 0 ? ", " : "") + kv.Key.Section;
            }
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
            new object[] { "SCPItems", "SCP-3788: add a submarine", "The next spray fires one submarine per press, as soon as there's room for each. Host only.",
                (System.Func<string>)(() => { Scp3788.TestSubs++; return Scp3788.TestSubs + " loaded: spray SCP-3788 somewhere open"; }) },
        };
    }
}
