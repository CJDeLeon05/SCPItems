using BepInEx;
using BepInEx.Configuration;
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
        public const string Version = "0.9.16";   // keep in sync with manifest.json

        internal static ManualLogSource Log;

        // ---- SCP-268 -------------------------------------------------------------------------------
        internal static ConfigEntry<float> CapSeconds;
        internal static ConfigEntry<float> CapCooldown;
        internal static ConfigEntry<int> CapWearsPerCharge;
        internal static ConfigEntry<bool> CapBreakOnVoice;
        internal static ConfigEntry<int> CapPriceMin;
        internal static ConfigEntry<int> CapPriceMax;

        // ---- SCP-018 -------------------------------------------------------------------------------
        internal static ConfigEntry<float> BallSeconds;
        internal static ConfigEntry<float> BallWakeSpeed;
        internal static ConfigEntry<float> BallMaxSpeed;
        internal static ConfigEntry<float> BallScatter;
        internal static ConfigEntry<float> BallTargetChance, BallPlayerChance;
        internal static ConfigEntry<float> BallEnemyDamage;
        internal static ConfigEntry<bool> BallHurtsPlayers;
        internal static ConfigEntry<float> BallPlayerDamage;
        internal static ConfigEntry<int> BallPriceMin;
        internal static ConfigEntry<int> BallPriceMax;

        // ---- SCP-207 -------------------------------------------------------------------------------
        internal static ConfigEntry<float> ColaSeconds;
        internal static ConfigEntry<int> ColaMaxStacks;
        internal static ConfigEntry<int> ColaDrinksPerBottle;
        internal static ConfigEntry<float> ColaSpeedPerStack;
        internal static ConfigEntry<float> ColaDrainPerStack;
        internal static ConfigEntry<int> ColaPriceMin;
        internal static ConfigEntry<int> ColaPriceMax;

        // ---- SCP-500 -------------------------------------------------------------------------------
        internal static ConfigEntry<int> PillPriceMin;
        internal static ConfigEntry<int> PillPriceMax;

        // ---- SCP-330 -------------------------------------------------------------------------------
        internal static ConfigEntry<int> BowlSafeCandies;
        internal static ConfigEntry<int> BowlGreedDamage;
        internal static ConfigEntry<float> BowlPinkChance;
        internal static ConfigEntry<int> BowlPinkDamage;
        internal static ConfigEntry<int> BowlRedHeal;
        internal static ConfigEntry<int> BowlGreenHeal;
        internal static ConfigEntry<bool> BowlSpawns;
        internal static ConfigEntry<int> BowlCandiesMin;
        internal static ConfigEntry<int> BowlCandiesMax;
        internal static ConfigEntry<int> BowlValueMin;
        internal static ConfigEntry<int> BowlValueMax;
        internal static ConfigEntry<int> CandyValueMin;
        internal static ConfigEntry<int> CandyValueMax;
        internal static ConfigEntry<int> ArmValueMin;
        internal static ConfigEntry<int> ArmValueMax;

        // ---- Testing --------------------------------------------------------------------------------
        // SCP-1576
        internal static ConfigEntry<int> PhonoPriceMin, PhonoPriceMax;
        // SCP-244
        internal static ConfigEntry<float> VaseFogSeconds, VaseFogRadius, VaseSlow;
        internal static ConfigEntry<bool> VaseInLevels;
        internal static ConfigEntry<int> VaseValueMin, VaseValueMax, VasePriceMin, VasePriceMax;
        // SCP-2176
        internal static ConfigEntry<float> BulbSeconds, BulbRadius;
        internal static ConfigEntry<int> BulbValueMin, BulbValueMax;
        internal static ConfigEntry<bool> BulbInLevels;
        // SCP-1853
        internal static ConfigEntry<float> SteadySeconds, SteadyRecoil;
        internal static ConfigEntry<int> SteadyDoses, SteadyPriceMin, SteadyPriceMax;

        // SCP-427, SCP-914, SCP-1162
        internal static ConfigEntry<bool> LocketInLevels;
        internal static ConfigEntry<int> LocketValueMin, LocketValueMax, LocketHeal, LocketHurt;
        internal static ConfigEntry<float> LocketSafeSeconds;
        internal static ConfigEntry<float> Machine914Weight, Machine1162Weight, MachineVeryFineRisk, MachineRollChance;
        internal static ConfigEntry<int> MachinePicks;
        internal static ConfigEntry<int> MachineValueMin, MachineValueMax, HoleBloodPrice, HoleBloodRise;

        // SCP-019, SCP-504, A7, COM-45
        internal static ConfigEntry<bool> PotInLevels, TomatoInLevels;
        internal static ConfigEntry<float> PodChance, PodFollowRange, PodWarnRange, PodSpeed, PodHover;
        internal static ConfigEntry<int> PodValueMin, PodValueMax;
        internal static ConfigEntry<bool> PodAlwaysSpawn;
        internal static ConfigEntry<int> PotValueMin, PotValueMax, PotMaxSpills, PotMaxTier, TomatoValueMin, TomatoValueMax, TomatoDamage;
        internal static ConfigEntry<float> PotCooldown, PotTiltAngle, TomatoRange, TomatoLoudness, TomatoValueLoss, TomatoWeight, TomatoPlayerCooldown;
        internal static ConfigEntry<float> A7DamageMult, A7CooldownMult, Com45DamageMult, A7PlayerDamageMult, Com45PlayerDamageMult, JailbirdSwingMult;
        internal static ConfigEntry<bool> SoupInLevels;
        internal static ConfigEntry<int> SoupValueMin, SoupValueMax, SoupHeal;
        internal static ConfigEntry<float> SoupRange, SoupFillSeconds, SoupCooldown;
        internal static ConfigEntry<bool> JellyInLevels;
        internal static ConfigEntry<int> JellyValueMin, JellyValueMax, JellyHealHeld, JellyHealNear;
        internal static ConfigEntry<float> JellyRange, JellyGiggleSeconds, JellyGiggleHeard, JellyHopRange;
        internal static ConfigEntry<float> Machine294Weight, CoffeeOrderRange;
        internal static ConfigEntry<int> CoffeeValueMin, CoffeeValueMax, CoffeeNitrogenDamage, CoffeeAcidDamage, CupPriceMin, CupPriceMax;
        internal static ConfigEntry<int> RingPriceMin, RingPriceMax;
        internal static ConfigEntry<bool> ToiletInLevels;
        internal static ConfigEntry<int> ToiletValueMin, ToiletValueMax;
        internal static ConfigEntry<int> BellPriceMin, BellPriceMax, BellRings;
        internal static ConfigEntry<float> BellRange, BellSpeed;
        internal static ConfigEntry<int> LighterPriceMin, LighterPriceMax, LighterFlicks, LighterBlastDamage;
        internal static ConfigEntry<float> LighterCool, LighterDamage;
        internal static ConfigEntry<bool> PogoInLevels;
        internal static ConfigEntry<int> PogoValueMin, PogoValueMax;
        internal static ConfigEntry<float> PogoBounce;
        internal static ConfigEntry<bool> NukeInLevels;
        internal static ConfigEntry<int> NukeValueMin, NukeValueMax;
        internal static ConfigEntry<float> NukeFuse, NukeRadius, NukeStun, NukeDark, NukeHeard;
        internal static ConfigEntry<int> ClockPriceMin, ClockPriceMax, ClockUses, ClockAlarms;
        internal static ConfigEntry<float> ClockDelay, ClockRingSeconds;
        internal static ConfigEntry<int> SoakerPriceMin, SoakerPriceMax, SoakerShots, SoakerDamage, SoakerFish, SoakerSub;
        internal static ConfigEntry<float> SoakerSeconds, SoakerRange;
        internal static ConfigEntry<int> SlotValueMin, SlotValueMax, SlotMaxCopies;
        internal static ConfigEntry<float> SlotWeight, SlotWinChance;
        internal static ConfigEntry<int> VendValueMin, VendValueMax, VendPrice, SnackHeal;
        internal static ConfigEntry<float> VendWeight;
        internal static ConfigEntry<bool> PenInLevels;
        internal static ConfigEntry<int> PenValueMin, PenValueMax;
        internal static ConfigEntry<bool> CakeInLevels;
        internal static ConfigEntry<int> CakeValueMin, CakeValueMax, CakeBatch, CakeMax, CakeHeal;
        internal static ConfigEntry<float> CakeMinutes;
        internal static ConfigEntry<bool> JackInLevels;
        internal static ConfigEntry<int> JackValueMin, JackValueMax, JackHeal;
        internal static ConfigEntry<float> JackRollSeconds, JackPopChance, JackLowHealth, JackHeard;
        internal static ConfigEntry<bool> CatInLevels;
        internal static ConfigEntry<int> CatValueMin, CatValueMax;
        internal static ConfigEntry<float> CatSpeed, CatFollowRange;
        internal static ConfigEntry<bool> YarnInLevels;
        internal static ConfigEntry<bool> BellInLevels;
        internal static ConfigEntry<bool> MaskInLevels, ScoreInLevels, AlloyInLevels;
        internal static ConfigEntry<int> MaskValueMin, MaskValueMax, ScoreValueMin, ScoreValueMax, ScoreDropsPerStage, AlloyValueMin, AlloyValueMax, MaskMinHealth;
        internal static ConfigEntry<float> MaskChooseMin, MaskChooseMax, MaskSightRange, MaskHoldSeconds, MaskVoiceEvery, MaskFit, MaskDrainSeconds, ScoreDrainSeconds, AlloyRange;
        internal static ConfigEntry<int> BellValueMin, BellValueMax;
        internal static ConfigEntry<float> BellEvery, BellVanishDistance;
        internal static ConfigEntry<int> YarnValueMin, YarnValueMax;
        internal static ConfigEntry<float> YarnSpeed, YarnFollowRange, YarnAskRange, YarnAskEvery, YarnAnswerSeconds, YarnLoudness, YarnNoiseRange, YarnVolume;
        internal static ConfigEntry<float> RingStaminaShare;

        // SCP-079
        internal static ConfigEntry<float> Ai079HelpSeconds, Ai079IdleSeconds;
        internal static ConfigEntry<bool> Ai079InLevels;
        internal static ConfigEntry<int> Ai079ValueMin, Ai079ValueMax, Ai079SummonMax, Ai079SummonMaxTier, Ai079SummonHits;
        internal static ConfigEntry<float> Ai079SummonLoss;

        // SCP wiki items
        internal static ConfigEntry<float> BatSpeed;
        internal static ConfigEntry<int> BatEnemyDamage, BatPriceMin, BatPriceMax;
        internal static ConfigEntry<bool> PizzaInLevels;
        internal static ConfigEntry<int> PizzaValueMin, PizzaValueMax, PizzaHeal;
        internal static ConfigEntry<float> PizzaCooldown;
        internal static ConfigEntry<float> ResizerRange, ResizerDecaySeconds, ResizerDecayLoss;
        internal static ConfigEntry<int> ResizerPriceMin, ResizerPriceMax;
        internal static ConfigEntry<int> GlassesPriceMin, GlassesPriceMax;
        internal static ConfigEntry<float> GlassesSeconds, GlassesCooldown;
        internal static ConfigEntry<float> MaskSeconds;
        internal static ConfigEntry<int> MaskPriceMin, MaskPriceMax;
        internal static ConfigEntry<bool> BearInLevels;
        internal static ConfigEntry<int> BearValueMin, BearValueMax;
        internal static ConfigEntry<int> BookReads, BookBurnDamage, BookPriceMin, BookPriceMax;
        internal static ConfigEntry<float> BookOnsetSeconds;
        internal static ConfigEntry<float> BrushRange;
        internal static ConfigEntry<int> BrushValueMin, BrushValueMax;
        internal static ConfigEntry<bool> BrushInLevels;

        internal static ConfigEntry<bool> StartWithItems;
        internal static ConfigEntry<bool> SpawnBowlAtStart;
        internal static ConfigEntry<bool> SpawnLootAtStart;

        internal static ConfigEntry<float> BladePriceMult, BladeSwingMult;
        internal static ConfigEntry<int> BladePlayerDamage;
        internal static ConfigEntry<float> DisruptorPriceMult, JailbirdPriceMult, HidPriceMult, DisruptorChargeSeconds;
        internal static ConfigEntry<int> DisruptorEnemyDamage, DisruptorPlayerDamage, JailbirdEnemyDamage, JailbirdPlayerDamage, JailbirdSwingPlayerDamage;
        internal static ConfigEntry<float> JailbirdChargeTime, JailbirdLunge, JailbirdLungeSeconds, JailbirdStun, HidWindUp, HidBeamSeconds, HidDamageMult;

        private void Awake()
        {
            Log = Logger;
            BindWeapons();

            CapSeconds = Config.Bind("SCP-268", "Seconds", 15f,
                new ConfigDescription("How long monsters ignore you while you wear the cap.", new AcceptableValueRange<float>(3f, 120f)));
            CapCooldown = Config.Bind("SCP-268", "CooldownSeconds", 5f,
                new ConfigDescription("How long before the cap can be worn again after it comes off.", new AcceptableValueRange<float>(0f, 600f)));
            CapWearsPerCharge = Config.Bind("SCP-268", "WearsPerCharge", 3,
                new ConfigDescription("How many times a full battery lets you wear the cap. Recharge it at the truck.", new AcceptableValueRange<int>(1, 20)));
            CapBreakOnVoice = Config.Bind("SCP-268", "TalkingBreaksIt", true,
                "Host only. Speaking loud enough for monsters to hear takes the cap off.");
            CapPriceMin = Config.Bind("SCP-268", "PriceMin", 12000,
                new ConfigDescription("Lowest shop price, in dollars as the shop shows it.", new AcceptableValueRange<int>(1000, 200000)));
            CapPriceMax = Config.Bind("SCP-268", "PriceMax", 18000,
                new ConfigDescription("Highest shop price, in dollars as the shop shows it.", new AcceptableValueRange<int>(1000, 200000)));

            BallSeconds = Config.Bind("SCP-018", "Seconds", 10f,
                new ConfigDescription("How long SCP-018 keeps speeding up once a hard throw wakes it.", new AcceptableValueRange<float>(2f, 60f)));
            BallWakeSpeed = Config.Bind("SCP-018", "WakeSpeed", 6f,
                new ConfigDescription("How hard you have to throw it (metres per second) to wake it up. A gentle toss stays a normal ball.", new AcceptableValueRange<float>(2f, 20f)));
            BallMaxSpeed = Config.Bind("SCP-018", "MaxSpeed", 30f,
                new ConfigDescription("Top speed in metres per second. Very high speeds can slip through thin walls.", new AcceptableValueRange<float>(10f, 60f)));
            BallScatter = Config.Bind("SCP-018", "BounceScatter", 0.6f,
                new ConfigDescription("How far each bounce strays from a clean reflection. 0 = perfect mirror bounces (it ends up going back and forth in straight lines); 1 = wild.", new AcceptableValueRange<float>(0f, 1.5f)));
            BallTargetChance = Config.Bind("SCP-018", "MonsterTargetChance", 0.15f,
                new ConfigDescription("Chance each bounce sends it straight at a monster it can see.", new AcceptableValueRange<float>(0f, 1f)));
            BallPlayerChance = Config.Bind("SCP-018", "PlayerTargetChance", 0.05f,
                new ConfigDescription("Chance each bounce sends it straight at a player it can see (thrower included). Rolled after the monster chance.", new AcceptableValueRange<float>(0f, 1f)));
            BallEnemyDamage = Config.Bind("SCP-018", "MonsterDamage", 3f,
                new ConfigDescription("Damage to a monster per metre per second of speed (at 30 m/s: 90).", new AcceptableValueRange<float>(0f, 20f)));
            BallHurtsPlayers = Config.Bind("SCP-018", "HurtsPlayers", true,
                "Host only. SCP-018 hurts players it hits hard, the thrower included.");
            BallPlayerDamage = Config.Bind("SCP-018", "PlayerDamage", 1f,
                new ConfigDescription("Damage to a player per metre per second of speed (at 30 m/s: 30).", new AcceptableValueRange<float>(0f, 10f)));
            BallPriceMin = Config.Bind("SCP-018", "PriceMin", 8000,
                new ConfigDescription("Lowest shop price, in dollars as the shop shows it.", new AcceptableValueRange<int>(1000, 200000)));
            BallPriceMax = Config.Bind("SCP-018", "PriceMax", 12000,
                new ConfigDescription("Highest shop price, in dollars as the shop shows it.", new AcceptableValueRange<int>(1000, 200000)));

            ColaSeconds = Config.Bind("SCP-207", "Seconds", 90f,
                new ConfigDescription("How long the effect lasts after your last bottle.", new AcceptableValueRange<float>(10f, 600f)));
            ColaMaxStacks = Config.Bind("SCP-207", "MaxStacks", 4,
                new ConfigDescription("How many bottles stack. More bottles past this only refresh the timer.", new AcceptableValueRange<int>(1, 10)));
            ColaDrinksPerBottle = Config.Bind("SCP-207", "DrinksPerBottle", 4,
                new ConfigDescription("How many drinks one bottle holds (shown as its bars). Takes effect after a restart.", new AcceptableValueRange<int>(1, 10)));
            ColaSpeedPerStack = Config.Bind("SCP-207", "SpeedPerStack", 0.12f,
                new ConfigDescription("Extra movement speed per stack (0.12 = +12%).", new AcceptableValueRange<float>(0f, 1f)));
            ColaDrainPerStack = Config.Bind("SCP-207", "HealthDrainPerStack", 0.5f,
                new ConfigDescription("Health lost per second per stack. It can kill you.", new AcceptableValueRange<float>(0f, 10f)));
            ColaPriceMin = Config.Bind("SCP-207", "PriceMin", 4000,
                new ConfigDescription("Lowest shop price, in dollars as the shop shows it.", new AcceptableValueRange<int>(1000, 200000)));
            ColaPriceMax = Config.Bind("SCP-207", "PriceMax", 6000,
                new ConfigDescription("Highest shop price, in dollars as the shop shows it.", new AcceptableValueRange<int>(1000, 200000)));

            PillPriceMin = Config.Bind("SCP-500", "PriceMin", 10000,
                new ConfigDescription("Lowest shop price, in dollars as the shop shows it.", new AcceptableValueRange<int>(1000, 200000)));
            PillPriceMax = Config.Bind("SCP-500", "PriceMax", 15000,
                new ConfigDescription("Highest shop price, in dollars as the shop shows it.", new AcceptableValueRange<int>(1000, 200000)));

            BowlSafeCandies = Config.Bind("SCP-330", "SafeCandies", 2,
                new ConfigDescription("Candies each player can eat per level. One more and they lose their hands (no grabbing, no flashlight) until the next level.", new AcceptableValueRange<int>(1, 10)));
            BowlGreedDamage = Config.Bind("SCP-330", "GreedDamage", 25,
                new ConfigDescription("Damage for eating one candy too many.", new AcceptableValueRange<int>(0, 200)));
            BowlPinkChance = Config.Bind("SCP-330", "PinkChance", 0.05f,
                new ConfigDescription("Chance each candy in a bowl is pink (whoever eats it explodes). 0 = never.", new AcceptableValueRange<float>(0f, 1f)));
            BowlPinkDamage = Config.Bind("SCP-330", "PinkExplosionDamage", 60,
                new ConfigDescription("Damage the pink explosion does to players near the eater (monsters take three times this).", new AcceptableValueRange<int>(0, 300)));
            BowlRedHeal = Config.Bind("SCP-330", "RedHeal", 30,
                new ConfigDescription("Health the red candy restores at once.", new AcceptableValueRange<int>(0, 200)));
            BowlGreenHeal = Config.Bind("SCP-330", "GreenHeal", 40,
                new ConfigDescription("Health the green candy restores over 20 seconds.", new AcceptableValueRange<int>(0, 200)));
            BowlSpawns = Config.Bind("SCP-330", "BowlSpawnsInLevels", true,
                "Host only. The candy bowl turns up in levels as loot (with its candies). Takes effect after a restart.");
            BowlCandiesMin = Config.Bind("SCP-330", "CandiesMin", 4,
                new ConfigDescription("Fewest candies a bowl comes with.", new AcceptableValueRange<int>(1, 12)));
            BowlCandiesMax = Config.Bind("SCP-330", "CandiesMax", 6,
                new ConfigDescription("Most candies a bowl comes with.", new AcceptableValueRange<int>(1, 12)));
            BowlValueMin = Config.Bind("SCP-330", "BowlValueMin", 1500,
                new ConfigDescription("Lowest value of the bowl as loot, in dollars. Takes effect after a restart.", new AcceptableValueRange<int>(100, 50000)));
            BowlValueMax = Config.Bind("SCP-330", "BowlValueMax", 3000,
                new ConfigDescription("Highest value of the bowl as loot, in dollars. Takes effect after a restart.", new AcceptableValueRange<int>(100, 50000)));
            CandyValueMin = Config.Bind("SCP-330", "CandyValueMin", 200,
                new ConfigDescription("Lowest value of a candy as loot, in dollars. Takes effect after a restart.", new AcceptableValueRange<int>(0, 10000)));
            CandyValueMax = Config.Bind("SCP-330", "CandyValueMax", 500,
                new ConfigDescription("Highest value of a candy as loot, in dollars. Takes effect after a restart.", new AcceptableValueRange<int>(0, 10000)));

            ArmValueMin = Config.Bind("SCP-330", "SeveredArmValueMin", 100,
                new ConfigDescription("Lowest value of a severed arm as loot, in dollars. Takes effect after a restart.", new AcceptableValueRange<int>(0, 10000)));
            ArmValueMax = Config.Bind("SCP-330", "SeveredArmValueMax", 300,
                new ConfigDescription("Highest value of a severed arm as loot, in dollars. Takes effect after a restart.", new AcceptableValueRange<int>(0, 10000)));

            PhonoPriceMin = Config.Bind("SCP-1576", "PriceMin", 6000, "Lowest shop price, in dollars. Takes effect after a restart.");
            PhonoPriceMax = Config.Bind("SCP-1576", "PriceMax", 9000, "Highest shop price, in dollars. Takes effect after a restart.");

            VaseFogSeconds = Config.Bind("SCP-244", "FogSeconds", 25f, "How long the freezing fog lasts.");
            VaseFogRadius = Config.Bind("SCP-244", "FogRadius", 4.5f, "Radius of the fog, in metres.");
            VaseSlow = Config.Bind("SCP-244", "SpeedInFog", 0.4f, new ConfigDescription("Speed of players and monsters in the fog (1 = normal).", new AcceptableValueRange<float>(0.05f, 1f)));
            VaseInLevels = Config.Bind("SCP-244", "LootSpawnsInLevels", true, "SCP-244-A appears in levels as loot. Takes effect after a restart.");
            VaseValueMin = Config.Bind("SCP-244", "LootValueMin", 2000, "Lowest value of SCP-244-A as loot, in dollars. Takes effect after a restart.");
            VaseValueMax = Config.Bind("SCP-244", "LootValueMax", 4000, "Highest value of SCP-244-A as loot, in dollars. Takes effect after a restart.");
            VasePriceMin = Config.Bind("SCP-244", "PriceMin", 5000, "Lowest shop price of SCP-244-B, in dollars. Takes effect after a restart.");
            VasePriceMax = Config.Bind("SCP-244", "PriceMax", 8000, "Highest shop price of SCP-244-B, in dollars. Takes effect after a restart.");

            BulbSeconds = Config.Bind("SCP-2176", "DarkSeconds", 30f, "How long the lights stay out.");
            BulbRadius = Config.Bind("SCP-2176", "Radius", 12f, "Radius of the blackout and the confused monsters, in metres.");
                        BulbInLevels = Config.Bind("SCP-2176", "SpawnsInLevels", true, "The bulb appears in levels as loot. Takes effect after a restart.");
            BulbValueMin = Config.Bind("SCP-2176", "ValueMin", 1500, "Lowest value as loot, in dollars. Takes effect after a restart.");
            BulbValueMax = Config.Bind("SCP-2176", "ValueMax", 3000, "Highest value as loot, in dollars. Takes effect after a restart.");

            SteadySeconds = Config.Bind("SCP-1853", "Seconds", 90f, "How long one dose lasts.");
            SteadyRecoil = Config.Bind("SCP-1853", "RecoilMultiplier", 0.3f, new ConfigDescription("Gun kick and spread while it lasts (1 = normal).", new AcceptableValueRange<float>(0f, 1f)));
            SteadyDoses = Config.Bind("SCP-1853", "DosesPerBottle", 2, new ConfigDescription("Doses per bottle. Takes effect after a restart.", new AcceptableValueRange<int>(1, 10)));
            SteadyPriceMin = Config.Bind("SCP-1853", "PriceMin", 4000, "Lowest shop price, in dollars. Takes effect after a restart.");
            SteadyPriceMax = Config.Bind("SCP-1853", "PriceMax", 6000, "Highest shop price, in dollars. Takes effect after a restart.");

            LocketInLevels = Config.Bind("SCP-427", "SpawnsInLevels", true, "SCP-427 appears in levels as loot. Takes effect after a restart.");
            LocketValueMin = Config.Bind("SCP-427", "ValueMin", 3000, "Lowest value as loot, in dollars. Takes effect after a restart.");
            LocketValueMax = Config.Bind("SCP-427", "ValueMax", 6000, "Highest value as loot, in dollars. Takes effect after a restart.");
            LocketHeal = Config.Bind("SCP-427", "HealPerSecond", 3, "Health healed each second while holding it.");
            LocketSafeSeconds = Config.Bind("SCP-427", "SafeSeconds", 20f, "Seconds you can hold it in one go before it starts changing you.");
            LocketHurt = Config.Bind("SCP-427", "HurtPerSecond", 6, "Damage each second once it's changing you (until you let go).");

            MachinePicks = Config.Bind("Machines", "MaxPerLevel", 2, new ConfigDescription("Most big SCP machines (914, 1162, 294, 142, 261) a level can have. Each is a separate roll; the same machine never comes twice.", new AcceptableValueRange<int>(0, 5)));

            MachineRollChance = Config.Bind("Machines", "ChancePerRoll", 0.5f, new ConfigDescription("Chance each of those rolls gives the level a machine (at 2 rolls and 0.5: a quarter of levels get two, half get one).", new AcceptableValueRange<float>(0f, 1f)));

            Machine914Weight = Config.Bind("SCP-914", "Weight", 1f, new ConfigDescription("How likely SCP-914 is to be picked when a level rolls for a machine, against the other machines' weights (0: never). See [Machines].", new AcceptableValueRange<float>(0f, 10f)));
            MachineVeryFineRisk = Config.Bind("SCP-914", "VeryFineExplodeChance", 0.4f, new ConfigDescription("Chance that Very Fine blows the loot up instead of refining it.", new AcceptableValueRange<float>(0f, 1f)));
            MachineValueMin = Config.Bind("SCP-914", "ValueMin", 6000, "Lowest value of SCP-914 itself, in dollars (SCP-1162 is worth half). Takes effect after a restart.");
            MachineValueMax = Config.Bind("SCP-914", "ValueMax", 10000, "Highest value of SCP-914 itself, in dollars (SCP-1162 is worth half). Takes effect after a restart.");
            Machine1162Weight = Config.Bind("SCP-1162", "Weight", 1f, new ConfigDescription("How likely SCP-1162 is to be picked when a level rolls for a machine, against the other machines' weights (0: never). See [Machines].", new AcceptableValueRange<float>(0f, 10f)));
            HoleBloodPrice = Config.Bind("SCP-1162", "EmptyHandDamage", 25, "Damage for the first reach in with nothing.");
            HoleBloodRise = Config.Bind("SCP-1162", "EmptyHandDamageRise", 15, "Extra damage for every reach in with nothing after the first (the same hole, this level). With the defaults: 25, 40, 55...");

            Ai079InLevels = Config.Bind("SCP-079", "SpawnsInLevels", true, "Both SCP-079s (the small one, and the large one on its old computer) appear in levels as loot. Takes effect after a restart.");
            Ai079ValueMin = Config.Bind("SCP-079", "ValueMin", 3000, "Lowest value of the small one, in dollars (the large one is worth double). Takes effect after a restart.");
            Ai079ValueMax = Config.Bind("SCP-079", "ValueMax", 6000, "Highest value of the small one, in dollars (the large one is worth double). Takes effect after a restart.");
            Ai079HelpSeconds = Config.Bind("SCP-079", "HelpSeconds", 14f, "Roughly how often it gives directions or warnings while carried.");
            Ai079IdleSeconds = Config.Bind("SCP-079", "CallOutSeconds", 45f, "Roughly how often it calls out to nearby players when nobody is carrying it.");

            Ai079SummonHits = Config.Bind("SCP-079", "HitsToSnap", 5, "Hits that fill its anger meter; when full it lets a monster out nearby, and the meter empties. Each later snap in a level needs one hit fewer (at least 2).");
            Ai079SummonLoss = Config.Bind("SCP-079", "ValueLossToSnap", 0.3f, new ConfigDescription("Share of its value lost (since the meter last emptied) that also fills the meter. A third less for each later snap in a level.", new AcceptableValueRange<float>(0.05f, 1f)));
            Ai079SummonMax = Config.Bind("SCP-079", "SummonsPerLevel", 3, "Most monsters it can let out in one level.");
            Ai079SummonMaxTier = Config.Bind("SCP-079", "SummonMaxTier", 2, new ConfigDescription("Toughest monster tier it can let out (1 = weakest only, 3 = any).", new AcceptableValueRange<int>(1, 3)));

            BatSpeed = Config.Bind("SCP-2398", "ExplodeSwingSpeed", 6f, "How fast (m/s) the bat's head must be moving for a hit to make its target explode.");
            BatEnemyDamage = Config.Bind("SCP-2398", "MonsterDamage", 300, "Damage to a monster that explodes.");
            BatPriceMin = Config.Bind("SCP-2398", "PriceMin", 9000, "Lowest shop price, in dollars. Takes effect after a restart.");
            BatPriceMax = Config.Bind("SCP-2398", "PriceMax", 14000, "Highest shop price, in dollars. Takes effect after a restart.");

            PizzaInLevels = Config.Bind("SCP-458", "SpawnsInLevels", true, "The pizza box appears in levels as loot. Takes effect after a restart.");
            PizzaValueMin = Config.Bind("SCP-458", "ValueMin", 1000, "Lowest value of the box as loot, in dollars. Takes effect after a restart.");
            PizzaValueMax = Config.Bind("SCP-458", "ValueMax", 2500, "Highest value of the box as loot, in dollars. Takes effect after a restart.");
            PizzaHeal = Config.Bind("SCP-458", "SliceHeal", 15, "Health from eating a slice.");
            PizzaCooldown = Config.Bind("SCP-458", "SecondsBetweenSlices", 45f, "How long the box needs between slices.");

            ResizerRange = Config.Bind("SCP-1056", "Range", 1.5f, "How close (m) loot must be to be resized.");
            ResizerDecaySeconds = Config.Bind("SCP-1056", "DecaySeconds", 60f, "How long after resizing a thing decays.");
            ResizerDecayLoss = Config.Bind("SCP-1056", "DecayValueLoss", 0.3f, new ConfigDescription("Share of its value a resized thing loses when it decays.", new AcceptableValueRange<float>(0f, 1f)));
            ResizerPriceMin = Config.Bind("SCP-1056", "PriceMin", 7000, "Lowest shop price, in dollars. Takes effect after a restart.");
            ResizerPriceMax = Config.Bind("SCP-1056", "PriceMax", 11000, "Highest shop price, in dollars. Takes effect after a restart.");

            GlassesSeconds = Config.Bind("SCP-178", "WearSeconds", 20f, "How long they stay on once put on.");
            GlassesCooldown = Config.Bind("SCP-178", "Cooldown", 30f, "Seconds after they come off before they'll go on again.");
            GlassesPriceMin = Config.Bind("SCP-178", "PriceMin", 5000, "Lowest shop price, in dollars. Takes effect after a restart.");
            GlassesPriceMax = Config.Bind("SCP-178", "PriceMax", 8000, "Highest shop price, in dollars. Takes effect after a restart.");

            MaskSeconds = Config.Bind("SCP-1499", "Seconds", 12f, "How long you're away.");
            MaskPriceMin = Config.Bind("SCP-1499", "PriceMin", 10000, "Lowest shop price, in dollars. Takes effect after a restart.");
            MaskPriceMax = Config.Bind("SCP-1499", "PriceMax", 15000, "Highest shop price, in dollars. Takes effect after a restart.");

            BearInLevels = Config.Bind("SCP-2295", "SpawnsInLevels", true, "The bear appears in levels as loot. Takes effect after a restart.");
            BearValueMin = Config.Bind("SCP-2295", "ValueMin", 1500, "Lowest value as loot, in dollars. Takes effect after a restart.");
            BearValueMax = Config.Bind("SCP-2295", "ValueMax", 3000, "Highest value as loot, in dollars. Takes effect after a restart.");

            BookReads = Config.Bind("SCP-1025", "Reads", 3, new ConfigDescription("Reads before the book falls apart. Takes effect after a restart.", new AcceptableValueRange<int>(1, 10)));
            BookOnsetSeconds = Config.Bind("SCP-1025", "OnsetSeconds", 3f, "Delay between reading and catching it.");
            BookBurnDamage = Config.Bind("SCP-1025", "CombustionDamage", 40, "Damage from Spontaneous Combustion.");
            BookPriceMin = Config.Bind("SCP-1025", "PriceMin", 3000, "Lowest shop price, in dollars. Takes effect after a restart.");
            BookPriceMax = Config.Bind("SCP-1025", "PriceMax", 5000, "Highest shop price, in dollars. Takes effect after a restart.");

            BrushRange = Config.Bind("SCP-063", "TouchRange", 0.12f, "How close (m) to the bristles a thing must be to be erased. The bristles are always on.");
            BrushInLevels = Config.Bind("SCP-063", "SpawnsInLevels", true, "SCP-063 appears in levels as loot. Takes effect after a restart.");
            BrushValueMin = Config.Bind("SCP-063", "ValueMin", 1500, "Lowest value, in dollars. Takes effect after a restart.");
            BrushValueMax = Config.Bind("SCP-063", "ValueMax", 3000, "Highest value, in dollars. Takes effect after a restart.");

            StartWithItems = Config.Bind("Testing", "StartWithItems", false,
                "Host only. Every run starts with one of each SCP item in the truck.");

            SpawnBowlAtStart = Config.Bind("Testing", "SpawnBowlAtStart", false,
                "Host only. A full SCP-330 bowl appears in front of you at the start of every level.");
            SpawnLootAtStart = Config.Bind("Testing", "SpawnLootAtStart", false,
                "Host only. One of each newer SCP loot appears around you at the start of every level, and the big machines (914, 294, 1162) are always placed somewhere in the level.");
            PodChance = Config.Bind("SCP-131", "ChancePerLevel", 0.4f, new ConfigDescription("Chance a level has a pair of SCP-131.", new AcceptableValueRange<float>(0f, 1f)));
            PodFollowRange = Config.Bind("SCP-131", "FollowRange", 15f, "They follow the nearest player they can see within this range (m).");
            PodWarnRange = Config.Bind("SCP-131", "WarnRange", 10f, "How close (m) a monster in sight has to be before they squeak.");
            PodSpeed = Config.Bind("SCP-131", "Speed", 2.2f, new ConfigDescription("How fast (m/s) they move.", new AcceptableValueRange<float>(0.2f, 8f)));
            PodHover = Config.Bind("SCP-131", "HoverHeight", 1.45f, new ConfigDescription("How high (m) they float with no player nearby. Near a player they float at that player's eye level.", new AcceptableValueRange<float>(0.1f, 2f)));
            PodValueMin = Config.Bind("SCP-131", "ValueMin", 400, "Lowest value of each pod as loot, in dollars. Takes effect after a restart.");
            PodValueMax = Config.Bind("SCP-131", "ValueMax", 900, "Highest value of each pod as loot, in dollars. Takes effect after a restart.");
            PodAlwaysSpawn = Config.Bind("Testing", "AlwaysSpawn131", false, "Host only. Every level gets a pair of SCP-131.");
            gameObject.AddComponent<PodSpawner>();
            gameObject.AddComponent<BowlTestSpawner>();
            gameObject.AddComponent<LevelExtras>();
            ConfigSync.File = Config;
            gameObject.AddComponent<ConfigSync>();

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
        }

        void BindWeapons()
        {
            DisruptorPriceMult = Config.Bind("3-X Particle Disruptor", "PriceMultiplier", 1.8f, "Shop price as a multiple of the vanilla handgun's. Takes effect after a restart.");
            DisruptorChargeSeconds = Config.Bind("3-X Particle Disruptor", "ChargeSeconds", 2.2f, new ConfigDescription("How long it charges after the trigger is pulled before it fires (SL's is about 2.2). 0 fires at once.", new AcceptableValueRange<float>(0f, 2.2f)));
            DisruptorEnemyDamage = Config.Bind("3-X Particle Disruptor", "MonsterDamage", 160, "Damage per shot to a monster.");
            DisruptorPlayerDamage = Config.Bind("3-X Particle Disruptor", "PlayerDamage", 80, "Damage per shot to a player.");
            BladePriceMult = Config.Bind("SCP-1509", "PriceMultiplier", 1.8f, "Shop price as a multiple of the vanilla stun baton's. Takes effect after a restart.");
            BladeSwingMult = Config.Bind("SCP-1509", "SwingMonsterDamageMultiplier", 4f, "A swing's damage to monsters, as a multiple of the stun baton's. Takes effect after a restart.");
            BladePlayerDamage = Config.Bind("SCP-1509", "SwingPlayerDamage", 25, "A swing's damage to a player.");
            JailbirdPriceMult = Config.Bind("Jailbird", "PriceMultiplier", 2.2f, "Shop price as a multiple of the vanilla stun baton's. Takes effect after a restart.");
            JailbirdChargeTime = Config.Bind("Jailbird", "ChargeSeconds", 1.0f, "How long a charge takes after pressing use.");
            JailbirdLunge = Config.Bind("Jailbird", "LungeSpeed", 11f, new ConfigDescription("How fast (m/s) a charge carries you forward.", new AcceptableValueRange<float>(2f, 30f)));
            JailbirdLungeSeconds = Config.Bind("Jailbird", "LungeSeconds", 0.9f, new ConfigDescription("How long a charge carries you, unless the hit lands or you let go first.", new AcceptableValueRange<float>(0.1f, 2.2f)));
            JailbirdEnemyDamage = Config.Bind("Jailbird", "ChargedMonsterDamage", 250, "Damage of a charged hit to a monster.");
            JailbirdSwingMult = Config.Bind("Jailbird", "SwingMonsterDamageMultiplier", 6f, "An ordinary swing's damage to monsters, as a multiple of the stun baton's. Takes effect after a restart.");
            JailbirdPlayerDamage = Config.Bind("Jailbird", "ChargedPlayerDamage", 60, "Damage of a charged hit to a player.");
            JailbirdSwingPlayerDamage = Config.Bind("Jailbird", "SwingPlayerDamage", 20, "An ordinary swing's damage to a player. Takes effect after a restart.");
            JailbirdStun = Config.Bind("Jailbird", "ChargedStunSeconds", 5f, "How long a charged hit stuns a monster.");
            HidPriceMult = Config.Bind("Micro H.I.D.", "PriceMultiplier", 1.6f, "Shop price as a multiple of the vanilla photon blaster's. Takes effect after a restart.");
            HidWindUp = Config.Bind("Micro H.I.D.", "WindUpSeconds", 2.5f, "How long it spins up before firing. Takes effect after a restart.");
            HidBeamSeconds = Config.Bind("Micro H.I.D.", "BeamSeconds", 6f, "How long one shot's beam lasts. Takes effect after a restart.");
            HidDamageMult = Config.Bind("Micro H.I.D.", "DamageMultiplier", 2.5f, "Beam damage as a multiple of the photon blaster's. Takes effect after a restart.");
            A7DamageMult = Config.Bind("A7", "DamageMultiplier", 1.5f, "Bullet damage to monsters as a multiple of the handgun's. Only from SCP-914 (put a handgun in on Fine). Takes effect after a restart.");
            A7CooldownMult = Config.Bind("A7", "FireDelayMultiplier", 0.45f, "Time between shots as a multiple of the handgun's (lower = faster). Takes effect after a restart.");
            Com45DamageMult = Config.Bind("COM-45", "DamageMultiplier", 1.3f, "Damage to monsters, as a multiple of the shotgun's (a whole three-round burst does about what one shotgun blast does). Only from SCP-914 (put a shotgun in on Fine). Takes effect after a restart.");
            A7PlayerDamageMult = Config.Bind("A7", "PlayerDamageMultiplier", 1f, "Bullet damage to players as a multiple of the handgun's. Takes effect after a restart.");
            Com45PlayerDamageMult = Config.Bind("COM-45", "PlayerDamageMultiplier", 1f, "Damage to players, as a multiple of the shotgun's (per burst, as above). Takes effect after a restart.");

            PotInLevels = Config.Bind("SCP-019", "SpawnsInLevels", true, "SCP-019 appears in levels as loot. Takes effect after a restart.");
            PotValueMin = Config.Bind("SCP-019", "ValueMin", 8000, "Lowest value, in dollars. Takes effect after a restart.");
            PotValueMax = Config.Bind("SCP-019", "ValueMax", 14000, "Highest value, in dollars. Takes effect after a restart.");
            PotTiltAngle = Config.Bind("SCP-019", "TipAngle", 60f, "How far over (degrees) it has to tip before something spills out.");
            PotCooldown = Config.Bind("SCP-019", "SpillCooldown", 40f, "Seconds after a spill before it can spill again.");
            PotMaxSpills = Config.Bind("SCP-019", "MaxSpills", 3, "Most monsters one pot lets out (breaking it lets out a last one).");
            PotMaxTier = Config.Bind("SCP-019", "MaxMonsterTier", 2, new ConfigDescription("Strongest tier of monster that can crawl out (higher tiers are rarer).", new AcceptableValueRange<int>(1, 3)));
            TomatoInLevels = Config.Bind("SCP-504", "SpawnsInLevels", true, "SCP-504 appears in levels as loot. Takes effect after a restart.");
            TomatoValueMin = Config.Bind("SCP-504", "ValueMin", 2500, "Lowest value, in dollars. Takes effect after a restart.");
            TomatoValueMax = Config.Bind("SCP-504", "ValueMax", 5000, "Highest value, in dollars. Takes effect after a restart.");
            TomatoDamage = Config.Bind("SCP-504", "Damage", 4, "Damage when a tomato hits.");
            TomatoRange = Config.Bind("SCP-504", "Range", 9f, "How close you have to be talking for it to throw.");
            TomatoLoudness = Config.Bind("SCP-504", "Loudness", 0.02f, "How loud you have to talk (REPO's voice loudness; 0.015 is quiet talking).");
            TomatoPlayerCooldown = Config.Bind("SCP-504", "PlayerCooldown", 20f, "Seconds it leaves a player alone after throwing at them (others can still be hit).");
            SoupInLevels = Config.Bind("SCP-348", "SpawnsInLevels", true, "SCP-348 appears in levels as loot. Takes effect after a restart.");
            SoupValueMin = Config.Bind("SCP-348", "ValueMin", 1500, "Lowest value, in dollars. Takes effect after a restart.");
            SoupValueMax = Config.Bind("SCP-348", "ValueMax", 3000, "Highest value, in dollars. Takes effect after a restart.");
            SoupHeal = Config.Bind("SCP-348", "Heal", 30, "Health one bowl of soup heals.");
            SoupRange = Config.Bind("SCP-348", "Range", 3f, "How close a hurt player has to be for it to fill.");
            SoupFillSeconds = Config.Bind("SCP-348", "FillSeconds", 5f, "How long a hurt player has to hold it or stay near before it is full.");
            SoupCooldown = Config.Bind("SCP-348", "Cooldown", 60f, "Seconds after drinking before it can fill again.");
            TomatoValueLoss = Config.Bind("SCP-504", "ValueLossPerThrow", 0.04f, "Share of its value lost with each tomato thrown (it throws one per tomato in the crate).");
            TomatoWeight = Config.Bind("SCP-504", "Weight", 0.7f, new ConfigDescription("Its weight as a share of a normal medium valuable's (0.7 = 30% lighter).", new AcceptableValueRange<float>(0.1f, 2f)));

            JellyInLevels = Config.Bind("SCP-999", "SpawnsInLevels", true, "SCP-999 appears in levels as loot. Takes effect after a restart.");
            JellyValueMin = Config.Bind("SCP-999", "ValueMin", 2000, "Lowest value, in dollars. Takes effect after a restart.");
            JellyValueMax = Config.Bind("SCP-999", "ValueMax", 4000, "Highest value, in dollars. Takes effect after a restart.");
            JellyHealHeld = Config.Bind("SCP-999", "HealPerSecondHeld", 2, "Health healed each second for whoever holds it.");
            JellyHealNear = Config.Bind("SCP-999", "HealPerSecondNear", 1, "Health healed each second for other players close to it.");
            JellyRange = Config.Bind("SCP-999", "Range", 3f, "How close (m) other players have to be to be healed.");
            JellyGiggleSeconds = Config.Bind("SCP-999", "GiggleSeconds", 9f, new ConfigDescription("Roughly how often the holder giggles out loud.", new AcceptableValueRange<float>(2f, 120f)));
            JellyGiggleHeard = Config.Bind("SCP-999", "GiggleHeardRange", 12f, "How far (m) monsters hear the giggling.");
            JellyHopRange = Config.Bind("SCP-999", "HopRange", 8f, "Left alone, it hops toward hurt players within this range (m). 0 = never.");
            Machine294Weight = Config.Bind("SCP-294", "Weight", 1f, new ConfigDescription("How likely SCP-294 is to be picked when a level rolls for a machine, against the other machines' weights (0: never). See [Machines].", new AcceptableValueRange<float>(0f, 10f)));
            CoffeeValueMin = Config.Bind("SCP-294", "ValueMin", 4000, "Lowest value of the machine, in dollars. Takes effect after a restart.");
            CoffeeValueMax = Config.Bind("SCP-294", "ValueMax", 7000, "Highest value of the machine, in dollars. Takes effect after a restart.");
            CoffeeOrderRange = Config.Bind("SCP-294", "OrderRange", 3f, new ConfigDescription("How close (m) you have to be when you say your order in chat.", new AcceptableValueRange<float>(0.5f, 20f)));
            CoffeeNitrogenDamage = Config.Bind("SCP-294", "LiquidNitrogenDamage", 15, "Damage from drinking liquid nitrogen.");
            CoffeeAcidDamage = Config.Bind("SCP-294", "AcidDamage", 30, "Damage from drinking acid.");
            CupPriceMin = Config.Bind("SCP-294", "CupPriceMin", 1000, "Lowest shop price of the cup, in dollars. Takes effect after a restart.");
            CupPriceMax = Config.Bind("SCP-294", "CupPriceMax", 2000, "Highest shop price of the cup, in dollars. Takes effect after a restart.");
            RingPriceMin = Config.Bind("SCP-714", "PriceMin", 3000, "Lowest shop price, in dollars. Takes effect after a restart.");
            RingPriceMax = Config.Bind("SCP-714", "PriceMax", 5000, "Highest shop price, in dollars. Takes effect after a restart.");
            RingStaminaShare = Config.Bind("SCP-714", "StaminaShare", 0.25f, new ConfigDescription("How full your sprint bar can get while you carry the ring (0.25 = a quarter).", new AcceptableValueRange<float>(0.05f, 1f)));
            ToiletInLevels = Config.Bind("SCP-789-J", "SpawnsInLevels", true, "SCP-789-J appears in levels as loot. Takes effect after a restart.");
            ToiletValueMin = Config.Bind("SCP-789-J", "ValueMin", 2000, "Lowest value, in dollars. Takes effect after a restart.");
            ToiletValueMax = Config.Bind("SCP-789-J", "ValueMax", 5000, "Highest value, in dollars. Takes effect after a restart.");
            BellPriceMin = Config.Bind("SCP-662", "PriceMin", 6000, "Lowest shop price, in dollars. Takes effect after a restart.");
            BellPriceMax = Config.Bind("SCP-662", "PriceMax", 9000, "Highest shop price, in dollars. Takes effect after a restart.");
            BellRings = Config.Bind("SCP-662", "RingsPerCharge", 6, new ConfigDescription("Rings per full charge (battery bars). Takes effect after a restart.", new AcceptableValueRange<int>(1, 10)));
            BellRange = Config.Bind("SCP-662", "Range", 30f, "How far (m) from the ringer Mr. Deeds looks for small or medium loot.");
            BellSpeed = Config.Bind("SCP-662", "CarrySpeed", 2.4f, "How fast (m/s) Mr. Deeds walks with it.");
            LighterPriceMin = Config.Bind("SCP-403", "PriceMin", 3000, "Lowest shop price, in dollars. Takes effect after a restart.");
            LighterPriceMax = Config.Bind("SCP-403", "PriceMax", 5000, "Highest shop price, in dollars. Takes effect after a restart.");
            LighterFlicks = Config.Bind("SCP-403", "FlicksPerCharge", 10, new ConfigDescription("Flicks per full charge (battery bars). Takes effect after a restart.", new AcceptableValueRange<int>(1, 10)));
            LighterCool = Config.Bind("SCP-403", "CoolSeconds", 10f, "How long (seconds) it takes to cool down by one flame size when left alone.");
            LighterDamage = Config.Bind("SCP-403", "DamageMultiplier", 1f, "Multiplies the flame's damage (45, 75, 110, 150 and 220 a second to monsters, by size; other players take about a third).");
            LighterBlastDamage = Config.Bind("SCP-403", "BlastDamage", 60, "Damage to players when it goes off in your hand (monsters take the game's grenade damage).");
            PogoInLevels = Config.Bind("SCP-677", "SpawnsInLevels", true, "SCP-677 appears in levels as loot. Takes effect after a restart.");
            PogoValueMin = Config.Bind("SCP-677", "ValueMin", 1500, "Lowest value, in dollars. Takes effect after a restart.");
            PogoValueMax = Config.Bind("SCP-677", "ValueMax", 4000, "Highest value, in dollars. Takes effect after a restart.");
            PogoBounce = Config.Bind("SCP-677", "BounceMultiplier", 1f, new ConfigDescription("Multiplies how high its bounces go.", new AcceptableValueRange<float>(0.1f, 3f)));
            NukeInLevels = Config.Bind("SCP-1068", "SpawnsInLevels", true, "SCP-1068 appears in levels as loot. Takes effect after a restart.");
            NukeValueMin = Config.Bind("SCP-1068", "ValueMin", 2000, "Lowest value, in dollars. Takes effect after a restart.");
            NukeValueMax = Config.Bind("SCP-1068", "ValueMax", 5000, "Highest value, in dollars. Takes effect after a restart.");
            NukeFuse = Config.Bind("SCP-1068", "FuseSeconds", 4f, "How long the fuse burns before it takes off.");
            NukeRadius = Config.Bind("SCP-1068", "FlashRange", 15f, "How far (m) the flash dazzles monsters (they lose whoever they were after, and are stunned if they can see it). The lights go out half as far again.");
            NukeStun = Config.Bind("SCP-1068", "StunSeconds", 4f, "How long monsters that see the flash are stunned.");
            NukeDark = Config.Bind("SCP-1068", "LightsOutSeconds", 30f, "How long the lights stay out after the pulse.");
            NukeHeard = Config.Bind("SCP-1068", "HeardRange", 60f, "How far (m) monsters hear the bang and come to look.");
            ClockPriceMin = Config.Bind("SCP-768", "PriceMin", 3000, "Lowest shop price, in dollars. Takes effect after a restart.");
            ClockPriceMax = Config.Bind("SCP-768", "PriceMax", 5000, "Highest shop price, in dollars. Takes effect after a restart.");
            ClockUses = Config.Bind("SCP-768", "UsesPerCharge", 3, new ConfigDescription("How many times a full charge sets it (battery bars). Takes effect after a restart.", new AcceptableValueRange<int>(1, 10)));
            ClockDelay = Config.Bind("SCP-768", "DelaySeconds", 10f, "How long after you set it before it goes off.");
            ClockRingSeconds = Config.Bind("SCP-768", "RingSeconds", 15f, "How long all the alarms ring (and keep calling monsters to them).");
            ClockAlarms = Config.Bind("SCP-768", "Alarms", 8, new ConfigDescription("How many alarms go off around the level, besides the clock itself.", new AcceptableValueRange<int>(0, 30)));
            SoakerPriceMin = Config.Bind("SCP-3788", "PriceMin", 5000, "Lowest shop price, in dollars. Takes effect after a restart.");
            SoakerPriceMax = Config.Bind("SCP-3788", "PriceMax", 8000, "Highest shop price, in dollars. Takes effect after a restart.");
            SoakerShots = Config.Bind("SCP-3788", "BlastsPerCharge", 8, new ConfigDescription("Battery bars. Takes effect after a restart.", new AcceptableValueRange<int>(1, 10)));
            SoakerSeconds = Config.Bind("SCP-3788", "BlastSeconds", 1.5f, "Seconds of spraying per battery bar.");
            SoakerRange = Config.Bind("SCP-3788", "Range", 10f, "How far (m) the jet reaches.");
            SoakerFish = Config.Bind("SCP-3788", "FishChance", 6, new ConfigDescription("One in this many, for every 1.5 seconds of spraying (0 = never).", new AcceptableValueRange<int>(0, 10000)));
            SoakerSub = Config.Bind("SCP-3788", "SubmarineChance", 150, new ConfigDescription("One in this many, for every 1.5 seconds of spraying (0 = never).", new AcceptableValueRange<int>(0, 10000)));
            SoakerDamage = Config.Bind("SCP-3788", "DamagePerSecond", 40, "Damage per second to a monster in the jet.");
            SlotWeight = Config.Bind("SCP-142", "Weight", 1f, new ConfigDescription("How likely SCP-142 is to be picked when a level rolls for a machine, against the other machines' weights (0: never). See [Machines].", new AcceptableValueRange<float>(0f, 10f)));
            SlotValueMin = Config.Bind("SCP-142", "ValueMin", 3000, "Lowest value of the machine itself, in dollars. Takes effect after a restart.");
            SlotValueMax = Config.Bind("SCP-142", "ValueMax", 6000, "Highest value of the machine itself, in dollars. Takes effect after a restart.");
            SlotWinChance = Config.Bind("SCP-142", "WinChance", 0.3f, new ConfigDescription("Chance a bet wins.", new AcceptableValueRange<float>(0f, 1f)));
            SlotMaxCopies = Config.Bind("SCP-142", "MaxCopies", 6, new ConfigDescription("Most copies a win pays out (the jackpot). Most wins pay 2 or 3.", new AcceptableValueRange<int>(2, 30)));
            VendWeight = Config.Bind("SCP-261", "Weight", 1f, new ConfigDescription("How likely SCP-261 is to be picked when a level rolls for a machine, against the other machines' weights (0: never). See [Machines].", new AcceptableValueRange<float>(0f, 10f)));
            VendValueMin = Config.Bind("SCP-261", "ValueMin", 3000, "Lowest value of the machine itself, in dollars. Takes effect after a restart.");
            VendValueMax = Config.Bind("SCP-261", "ValueMax", 6000, "Highest value of the machine itself, in dollars. Takes effect after a restart.");
            VendPrice = Config.Bind("SCP-261", "PriceK", 1, new ConfigDescription("What a snack costs, in thousands of dollars of the team's money.", new AcceptableValueRange<int>(0, 20)));
            SnackHeal = Config.Bind("SCP-261", "SnackHeal", 20, "About how much health a snack gives back.");
            PenInLevels = Config.Bind("SCP-485", "SpawnsInLevels", true, "Whether SCP-485 can turn up as loot. Takes effect after a restart.");
            PenValueMin = Config.Bind("SCP-485", "ValueMin", 1500, "Lowest value, in dollars. Takes effect after a restart.");
            PenValueMax = Config.Bind("SCP-485", "ValueMax", 4000, "Highest value, in dollars. Takes effect after a restart.");
            CakeInLevels = Config.Bind("SCP-871", "SpawnsInLevels", true, "Whether SCP-871 can turn up as loot. Takes effect after a restart.");
            CakeValueMin = Config.Bind("SCP-871", "ValueMin", 1000, "Lowest value of the first cake, in dollars (copies are worth $1). Takes effect after a restart.");
            CakeValueMax = Config.Bind("SCP-871", "ValueMax", 2500, "Highest value of the first cake, in dollars. Takes effect after a restart.");
            CakeMinutes = Config.Bind("SCP-871", "MinutesBetween", 3f, "Minutes between each time it makes more of itself.");
            CakeBatch = Config.Bind("SCP-871", "MaxPerBatch", 4, new ConfigDescription("Most copies it makes at once (1 to this, at random).", new AcceptableValueRange<int>(1, 20)));
            CakeHeal = Config.Bind("SCP-871", "Heal", 20, new ConfigDescription("Health from eating one.", new AcceptableValueRange<int>(0, 200)));
            CakeMax = Config.Bind("SCP-871", "MaxCopies", 30, new ConfigDescription("Most copies there can be in a level at once.", new AcceptableValueRange<int>(0, 200)));
            JackInLevels = Config.Bind("SCP-448", "SpawnsInLevels", true, "Whether SCP-448 can turn up as loot. Takes effect after a restart.");
            JackValueMin = Config.Bind("SCP-448", "ValueMin", 1500, "Lowest value, in dollars. Takes effect after a restart.");
            JackValueMax = Config.Bind("SCP-448", "ValueMax", 3500, "Highest value, in dollars. Takes effect after a restart.");
            JackRollSeconds = Config.Bind("SCP-448", "SecondsBetweenRolls", 3f, "While it's held, how often it may pop.");
            JackPopChance = Config.Bind("SCP-448", "PopChance", 0.2f, new ConfigDescription("Chance it pops on each roll.", new AcceptableValueRange<float>(0f, 1f)));
            JackLowHealth = Config.Bind("SCP-448", "LowHealth", 0.4f, new ConfigDescription("At or under this share of health, it's always the scary one (at full health, always the happy one; between, either).", new AcceptableValueRange<float>(0f, 1f)));
            JackHeal = Config.Bind("SCP-448", "HappyHeal", 10, "Health the happy one gives everyone nearby.");
            JackHeard = Config.Bind("SCP-448", "ScreamHeard", 25f, "How far (m) monsters hear the scary one's scream.");
            CatInLevels = Config.Bind("SCP-529", "SpawnsInLevels", true, "Josie appears in levels as loot. Takes effect after a restart.");
            CatValueMin = Config.Bind("SCP-529", "ValueMin", 2000, "Lowest value, in dollars. Takes effect after a restart.");
            CatValueMax = Config.Bind("SCP-529", "ValueMax", 4500, "Highest value, in dollars. Takes effect after a restart.");
            CatSpeed = Config.Bind("SCP-529", "WalkSpeed", 1.3f, new ConfigDescription("How fast (m/s) she trots.", new AcceptableValueRange<float>(0.2f, 6f)));
            CatFollowRange = Config.Bind("SCP-529", "FollowRange", 10f, "She follows players within this range (m) when put down. 0 = she only wanders.");
            YarnInLevels = Config.Bind("SCP-066", "SpawnsInLevels", true, "SCP-066 appears in levels as loot. Takes effect after a restart.");
            YarnValueMin = Config.Bind("SCP-066", "ValueMin", 2000, "Lowest value, in dollars. Takes effect after a restart.");
            YarnValueMax = Config.Bind("SCP-066", "ValueMax", 4500, "Highest value, in dollars. Takes effect after a restart.");
            YarnSpeed = Config.Bind("SCP-066", "RollSpeed", 0.9f, new ConfigDescription("How fast (m/s) it rolls.", new AcceptableValueRange<float>(0.2f, 6f)));
            YarnFollowRange = Config.Bind("SCP-066", "FollowRange", 10f, "It rolls after players within this range (m) when put down. 0 = it only wanders.");
            YarnAskRange = Config.Bind("SCP-066", "AskRange", 6f, "It only asks when someone is this close (m), and only they can answer.");
            YarnAskEvery = Config.Bind("SCP-066", "AskEvery", 40f, "Seconds between questions, on average.");
            YarnAnswerSeconds = Config.Bind("SCP-066", "AnswerSeconds", 4f, "How long it waits for someone to say something.");
            YarnLoudness = Config.Bind("SCP-066", "Loudness", 0.015f, "How loud an answer has to be (REPO's voice loudness; 0.015 is quiet talking).");
            YarnNoiseRange = Config.Bind("SCP-066", "NoiseRange", 35f, "Monsters within this range (m) come to see when it plays.");
            YarnVolume = Config.Bind("SCP-066", "Volume", 0.6f, new ConfigDescription("Loudness of the Beethoven.", new AcceptableValueRange<float>(0f, 1f)));
            BellInLevels = Config.Bind("SCP-513", "SpawnsInLevels", true, "SCP-513 appears in levels as loot. Takes effect after a restart.");
            BellValueMin = Config.Bind("SCP-513", "ValueMin", 1500, "Lowest value, in dollars. Takes effect after a restart.");
            BellValueMax = Config.Bind("SCP-513", "ValueMax", 3500, "Highest value, in dollars. Takes effect after a restart.");
            BellEvery = Config.Bind("SCP-513", "SightingEvery", 35f, "Seconds between sightings, on average, once you've rung it.");
            BellVanishDistance = Config.Bind("SCP-513", "VanishDistance", 4f, "It's gone when you get this close (m), and as soon as you see it within twice this. Farther off, it goes when you stare at it for a few seconds.");
            MaskInLevels = Config.Bind("SCP-035", "SpawnsInLevels", true, "SCP-035 appears in levels as loot. Takes effect after a restart.");
            MaskValueMin = Config.Bind("SCP-035", "ValueMin", 2000, "Lowest value, in dollars. Takes effect after a restart.");
            MaskValueMax = Config.Bind("SCP-035", "ValueMax", 4000, "Highest value, in dollars. Takes effect after a restart.");
            MaskChooseMin = Config.Bind("SCP-035", "ChooseAfterMin", 60f, "Seconds after someone first sees it before it goes on one of their faces: at least this...");
            MaskChooseMax = Config.Bind("SCP-035", "ChooseAfterMax", 150f, "...and at most this.");
            MaskSightRange = Config.Bind("SCP-035", "SightRange", 10f, "How close (m) you have to be for seeing it to count.");
            MaskHoldSeconds = Config.Bind("SCP-035", "HoldSeconds", 20f, "Hold it this long without letting go and it goes on your face. 0 = never.");
            MaskVoiceEvery = Config.Bind("SCP-035", "VoiceEvery", 40f, "Seconds between the wearer's chat lines while it's worn, on average (they come 1.5 times this apart).");
            MaskFit = Config.Bind("SCP-035", "Fit", 1.05f, new ConfigDescription("How big the worn mask is, as a share of the wearer's head height.", new AcceptableValueRange<float>(0.3f, 1.5f)));
            MaskDrainSeconds = Config.Bind("SCP-035", "DrainSeconds", 6f, "While it's worn, it takes 1 health every this many seconds. Host only.");
            MaskMinHealth = Config.Bind("SCP-035", "MinHealth", 5, "It won't go on its own onto anyone with less health than this (putting it on yourself still works).");
            ScoreInLevels = Config.Bind("SCP-012", "SpawnsInLevels", true, "SCP-012 appears in levels as loot. Takes effect after a restart.");
            ScoreValueMin = Config.Bind("SCP-012", "ValueMin", 1500, "Lowest value, in dollars. Takes effect after a restart.");
            ScoreValueMax = Config.Bind("SCP-012", "ValueMax", 3000, "Highest value, in dollars. Takes effect after a restart.");
            ScoreDrainSeconds = Config.Bind("SCP-012", "DrainSeconds", 5f, "While you hold it, it takes 1 health every this many seconds. Host only.");
            ScoreDropsPerStage = Config.Bind("SCP-012", "DropsPerStage", 4, "Health it takes before the score on it gets further written (3 stages).");
            AlloyInLevels = Config.Bind("SCP-148", "SpawnsInLevels", true, "SCP-148 appears in levels as loot. Takes effect after a restart.");
            AlloyValueMin = Config.Bind("SCP-148", "ValueMin", 1000, "Lowest value, in dollars. Takes effect after a restart.");
            AlloyValueMax = Config.Bind("SCP-148", "ValueMax", 2500, "Highest value, in dollars. Takes effect after a restart.");
            AlloyRange = Config.Bind("SCP-148", "SilenceRange", 3f, "SCP-079 can't talk with a lump of SCP-148 this close (m) to it. Host only.");
        }

        static void Try(string label, System.Action build)
        {
            try { build(); }
            catch (System.Exception e) { Log.LogError("Failed to build " + label + ": " + e); }
        }
    }
}
