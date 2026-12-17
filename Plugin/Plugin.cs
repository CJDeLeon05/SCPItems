using BepInEx;
using BepInEx.Logging;

namespace SCPItems
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency("REPOLib", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("bigbootyteam.slenderman", BepInDependency.DependencyFlags.SoftDependency)]   // loads first if present, for SCP-714
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "bigbootyteam.scpitems";
        public const string Name = "SCPItems";
        public const string Version = "0.9.17";   // keep in sync with manifest.json

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Settings.Bind(Config);

            gameObject.AddComponent<PodSpawner>();
            gameObject.AddComponent<LevelExtras>();

            var harmony = new HarmonyLib.Harmony(Guid);
            harmony.PatchAll(typeof(Patches));
            try { harmony.PatchAll(typeof(ArenaItems)); }
            catch (System.Exception e) { Log.LogError("The arena hook couldn't attach to the game (an update may have changed it): " + e.Message); }
            EnemyScope.PatchEnemyUpdates(harmony);
            harmony.PatchAll(typeof(Scp1853.GunPatch));
            harmony.PatchAll(typeof(DisruptorSounds.ChargePatch));
            harmony.PatchAll(typeof(Jailbird.SwingPatch));
            harmony.PatchAll(typeof(Blade1509.SwingPatch));
            harmony.PatchAll(typeof(Blade1509.DeathPatch));
            harmony.PatchAll(typeof(Jailbird.LungePatch));
            harmony.PatchAll(typeof(Scp294.ChatPatch));
            harmony.PatchAll(typeof(Scp714.PeeperPatch));
            harmony.PatchAll(typeof(Scp714.TiredPatch));
            harmony.PatchAll(typeof(Scp677.BouncePatch));
            harmony.PatchAll(typeof(Scp677.NoWalkPatch));
            harmony.PatchAll(typeof(Com45Burst.Patch));
            harmony.PatchAll(typeof(Scp079.OnlyOnePatch));
            harmony.PatchAll(typeof(LootSpotPatch));
            Scp714.PatchSlender(harmony);

            try { CapBuilder.BuildAndRegister(); }
            catch (System.Exception e) { Log.LogError("Failed to build SCP-268: " + e); }
            try { BallBuilder.BuildAndRegister(); }
            catch (System.Exception e) { Log.LogError("Failed to build SCP-018: " + e); }
            try { ColaBuilder.BuildAndRegister(); }
            catch (System.Exception e) { Log.LogError("Failed to build SCP-207: " + e); }
            try { PillBuilder.BuildAndRegister(); }
            catch (System.Exception e) { Log.LogError("Failed to build SCP-500: " + e); }
            try { CandyValuables.BuildAndRegister(); }
            catch (System.Exception e) { Log.LogError("Failed to build SCP-330: " + e); }
            Try("SCP-1576", Phonograph.BuildAndRegister);
            Try("SCP-244", Vase.BuildAndRegister);
            Try("SCP-2176", GhostBulb.BuildAndRegister);
            Try("SCP-1853", Scp1853.BuildAndRegister);
            Try("SCP-427", Locket.BuildAndRegister);
            Try("SCP-914", Scp914.BuildAndRegister);
            Try("SCP-1162", Scp1162.BuildAndRegister);
            Try("SCP-2398", KoBat.BuildAndRegister);
            Try("SCP-458", PizzaBox.BuildAndRegister);
            Try("SCP-1056", Resizer.BuildAndRegister);
            Try("SCP-178", Glasses.BuildAndRegister);
            Try("SCP-1499", GasMask.BuildAndRegister);
            Try("SCP-2295", Bear.BuildAndRegister);
            Try("SCP-1025", Book.BuildAndRegister);
            Try("SCP-063", Toothbrush.BuildAndRegister);
            Try("SCP-079", Scp079.BuildAndRegister);
            Try("3-X Particle Disruptor", Weapons.BuildDisruptor);
            Try("Jailbird", Weapons.BuildJailbird);
            Try("SCP-1509", Weapons.BuildBlade1509);
            Try("Micro H.I.D.", Weapons.BuildMicroHid);
            Try("A7", Weapons.BuildA7);
            Try("COM-45", Weapons.BuildCom45);
            Try("SCP-019", Scp019.BuildAndRegister);
            Try("SCP-504", Scp504.BuildAndRegister);
            Try("SCP-348", Scp348.BuildAndRegister);
            Try("SCP-999", Scp999.BuildAndRegister);
            Try("SCP-294", Scp294.BuildAndRegister);
            Try("SCP-294 cup", Cup294.BuildAndRegister);
            Try("SCP-714", Scp714.BuildAndRegister);
            Try("SCP-789-J", Scp789J.BuildAndRegister);
            Try("SCP-662", Scp662.BuildAndRegister);
            Try("SCP-403", Scp403.BuildAndRegister);
            Try("SCP-768", Scp768.BuildAndRegister);
            Try("SCP-3788", Scp3788.BuildAndRegister);
            Try("SCP-3788 fish", Titan.BuildFish);
            Try("SCP-3788 submarine", Titan.BuildSub);
            Try("SCP-677", Scp677.BuildAndRegister);
            Try("SCP-1068", Scp1068.BuildAndRegister);
            Try("SCP-142", Scp142.BuildAndRegister);
            Try("SCP-261", Scp261.BuildAndRegister);
            Try("SCP-485", Scp485.BuildAndRegister);
            Try("SCP-871", Scp871.BuildAndRegister);
            Try("SCP-448", Scp448.BuildAndRegister);
            Try("SCP-529", Scp529.BuildAndRegister);
            Try("SCP-066", Scp066.BuildAndRegister);
            Try("SCP-513", Scp513.BuildAndRegister);
            Try("SCP-035", Scp035.BuildAndRegister);
            Try("SCP-012", Scp012.BuildAndRegister);
            Try("SCP-148", Scp148.BuildAndRegister);
            Try("SCP-131", Scp131.BuildAndRegister);
            Settings.Done();
        }

        static void Try(string label, System.Action build)
        {
            try { build(); }
            catch (System.Exception e) { Log.LogError("Failed to build " + label + ": " + e); }
        }
    }
}
