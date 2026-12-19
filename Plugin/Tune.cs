namespace SCPItems
{
    /// <summary>Every item's numbers. Prices and values are in dollars, times in seconds, distances in metres.</summary>
    internal static class Tune
    {
        // SCP-268
        internal const float CapSeconds = 15f;   // How long monsters ignore you while you wear the cap.
        internal const float CapCooldown = 5f;   // How long before the cap can be worn again after it comes off.
        internal const int CapWearsPerCharge = 3;   // How many times a full battery lets you wear the cap. Recharge it at the truck.
        internal const int CapPriceMin = 12000;
        internal const int CapPriceMax = 18000;

        // SCP-018
        internal const float BallSeconds = 10f;   // How long SCP-018 keeps speeding up once a hard throw wakes it.
        internal const float BallWakeSpeed = 6f;   // How hard you have to throw it (metres per second) to wake it up. A gentle toss stays a normal ball.
        internal const float BallMaxSpeed = 30f;   // Top speed in metres per second. Very high speeds can slip through thin walls.
        internal const float BallScatter = 0.6f;   // How far each bounce strays from a clean reflection. 0 = perfect mirror bounces (it ends up going back and forth in straight lines); 1 = wild.
        internal const float BallTargetChance = 0.15f;   // Chance each bounce sends it straight at a monster it can see.
        internal const float BallPlayerChance = 0.05f;   // Chance each bounce sends it straight at a player it can see (thrower included). Rolled after the monster chance.
        internal const float BallEnemyDamage = 3f;   // Damage to a monster per metre per second of speed (at 30 m/s: 90).
        internal const float BallPlayerDamage = 1f;   // Damage to a player per metre per second of speed (at 30 m/s: 30).
        internal const int BallPriceMin = 8000;
        internal const int BallPriceMax = 12000;

        // SCP-207
        internal const float ColaSeconds = 90f;   // How long the effect lasts after your last bottle.
        internal const int ColaMaxStacks = 4;   // How many bottles stack. More bottles past this only refresh the timer.
        internal const int ColaDrinksPerBottle = 4;   // How many drinks one bottle holds (shown as its bars).
        internal const float ColaSpeedPerStack = 0.12f;   // Extra movement speed per stack (0.12 = +12%).
        internal const float ColaDrainPerStack = 0.5f;   // Health lost per second per stack. It can kill you.
        internal const int ColaPriceMin = 4000;
        internal const int ColaPriceMax = 6000;

        // SCP-500
        internal const int PillPriceMin = 10000;
        internal const int PillPriceMax = 15000;

        // SCP-330
        internal const int BowlSafeCandies = 2;   // Candies each player can eat per level. One more and they lose their hands (no grabbing, no flashlight) until the next level.
        internal const int BowlGreedDamage = 25;   // Damage for eating one candy too many.
        internal const float BowlPinkChance = 0.05f;   // Chance each candy in a bowl is pink (whoever eats it explodes). 0 = never.
        internal const int BowlPinkDamage = 60;   // Damage the pink explosion does to players near the eater (monsters take three times this).
        internal const int BowlRedHeal = 30;   // Health the red candy restores at once.
        internal const int BowlGreenHeal = 40;   // Health the green candy restores over 20 seconds.
        internal const int BowlCandiesMin = 4;   // Fewest candies a bowl comes with.
        internal const int BowlCandiesMax = 6;   // Most candies a bowl comes with.
        internal const int BowlValueMin = 1500;
        internal const int BowlValueMax = 3000;
        internal const int CandyValueMin = 200;
        internal const int CandyValueMax = 500;
        internal const int ArmValueMin = 100;
        internal const int ArmValueMax = 300;

        // SCP-1576
        internal const int PhonoPriceMin = 6000;
        internal const int PhonoPriceMax = 9000;

        // SCP-244
        internal const float VaseFogSeconds = 25f;   // How long the freezing fog lasts.
        internal const float VaseFogRadius = 4.5f;   // Radius of the fog, in metres.
        internal const float VaseSlow = 0.4f;   // Speed of players and monsters in the fog (1 = normal).
        internal const int VaseValueMin = 2000;
        internal const int VaseValueMax = 4000;
        internal const int VasePriceMin = 5000;
        internal const int VasePriceMax = 8000;

        // SCP-2176
        internal const float BulbSeconds = 30f;   // How long the lights stay out.
        internal const float BulbRadius = 12f;   // Radius of the blackout and the confused monsters, in metres.
        internal const int BulbValueMin = 1500;
        internal const int BulbValueMax = 3000;

        // SCP-1853
        internal const float SteadySeconds = 90f;   // How long one dose lasts.
        internal const float SteadyRecoil = 0.3f;   // Gun kick and spread while it lasts (1 = normal).
        internal const int SteadyDoses = 2;   // Doses per bottle.
        internal const int SteadyPriceMin = 4000;
        internal const int SteadyPriceMax = 6000;

        // SCP-427
        internal const int LocketValueMin = 3000;
        internal const int LocketValueMax = 6000;
        internal const int LocketHeal = 3;   // Health healed each second while holding it.
        internal const float LocketSafeSeconds = 20f;   // Seconds you can hold it in one go before it starts changing you.
        internal const int LocketHurt = 6;   // Damage each second once it's changing you (until you let go).

        // Machines
        internal const float MachineRollChance = 0.5f;   // Chance each of those rolls gives the level a machine (at 2 rolls and 0.5: a quarter of levels get two, half get one).

        // SCP-914
        internal const float MachineVeryFineRisk = 0.4f;   // Chance that Very Fine blows the loot up instead of refining it.
        internal const int MachineValueMin = 6000;
        internal const int MachineValueMax = 10000;

        // SCP-1162
        internal const int HoleBloodPrice = 25;   // Damage for the first reach in with nothing.
        internal const int HoleBloodRise = 15;   // Extra damage for every reach in with nothing after the first (the same hole, this level). With the defaults: 25, 40, 55...

        // SCP-079
        internal const int Ai079ValueMin = 3000;
        internal const int Ai079ValueMax = 6000;
        internal const float Ai079HelpSeconds = 14f;   // Roughly how often it gives directions or warnings while carried.
        internal const float Ai079IdleSeconds = 45f;   // Roughly how often it calls out to nearby players when nobody is carrying it.
        internal const int Ai079SummonHits = 5;   // Hits that fill its anger meter; when full it lets a monster out nearby, and the meter empties. Each later snap in a level needs one hit fewer (at least 2).
        internal const float Ai079SummonLoss = 0.3f;   // Share of its value lost (since the meter last emptied) that also fills the meter. A third less for each later snap in a level.
        internal const int Ai079SummonMax = 3;   // Most monsters it can let out in one level.
        internal const int Ai079SummonMaxTier = 2;   // Toughest monster tier it can let out (1 = weakest only, 3 = any).

        // SCP-2398
        internal const float BatSpeed = 6f;   // How fast (m/s) the bat's head must be moving for a hit to make its target explode.
        internal const int BatEnemyDamage = 300;   // Damage to a monster that explodes.
        internal const int BatPriceMin = 9000;
        internal const int BatPriceMax = 14000;

        // SCP-458
        internal const int PizzaValueMin = 1000;
        internal const int PizzaValueMax = 2500;
        internal const int PizzaHeal = 15;   // Health from eating a slice.
        internal const float PizzaCooldown = 45f;   // How long the box needs between slices.

        // SCP-1056
        internal const float ResizerRange = 1.5f;   // How close (m) loot must be to be resized.
        internal const float ResizerDecaySeconds = 60f;   // How long after resizing a thing decays.
        internal const float ResizerDecayLoss = 0.3f;   // Share of its value a resized thing loses when it decays.
        internal const int ResizerPriceMin = 7000;
        internal const int ResizerPriceMax = 11000;

        // SCP-178
        internal const float GlassesSeconds = 20f;   // How long they stay on once put on.
        internal const float GlassesCooldown = 30f;   // Seconds after they come off before they'll go on again.
        internal const int GlassesPriceMin = 5000;
        internal const int GlassesPriceMax = 8000;

        // SCP-1499
        internal const float MaskSeconds = 12f;   // How long you're away.
        internal const int MaskPriceMin = 10000;
        internal const int MaskPriceMax = 15000;

        // SCP-2295
        internal const int BearValueMin = 1500;
        internal const int BearValueMax = 3000;

        // SCP-1025
        internal const int BookReads = 3;   // Reads before the book falls apart.
        internal const float BookOnsetSeconds = 3f;   // Delay between reading and catching it.
        internal const int BookBurnDamage = 40;   // Damage from Spontaneous Combustion.
        internal const int BookPriceMin = 3000;
        internal const int BookPriceMax = 5000;

        // SCP-063
        internal const float BrushRange = 0.12f;   // How close (m) to the bristles a thing must be to be erased. The bristles are always on.
        internal const int BrushValueMin = 1500;
        internal const int BrushValueMax = 3000;

        // SCP-131
        internal const float PodChance = 0.4f;   // Chance a level has a pair of SCP-131.
        internal const float PodFollowRange = 15f;   // They follow the nearest player they can see within this range (m).
        internal const float PodWarnRange = 10f;   // How close (m) a monster in sight has to be before they squeak.
        internal const float PodSpeed = 2.2f;   // How fast (m/s) they move.
        internal const float PodHover = 1.45f;   // How high (m) they float with no player nearby. Near a player they float at that player's eye level.
        internal const int PodValueMin = 400;
        internal const int PodValueMax = 900;

        // 3-X Particle Disruptor
        internal const float DisruptorPriceMult = 1.8f;   // Shop price as a multiple of the vanilla handgun's.
        internal const float DisruptorChargeSeconds = 2.2f;   // How long it charges after the trigger is pulled before it fires (SL's is about 2.2). 0 fires at once.
        internal const int DisruptorEnemyDamage = 160;   // Damage per shot to a monster.
        internal const int DisruptorPlayerDamage = 80;   // Damage per shot to a player.

        // SCP-1509
        internal const float BladePriceMult = 1.8f;   // Shop price as a multiple of the vanilla stun baton's.
        internal const float BladeSwingMult = 4f;   // A swing's damage to monsters, as a multiple of the stun baton's.
        internal const int BladePlayerDamage = 25;   // A swing's damage to a player.

        // Jailbird
        internal const float JailbirdPriceMult = 2.2f;   // Shop price as a multiple of the vanilla stun baton's.
        internal const float JailbirdChargeTime = 1.0f;   // How long a charge takes after pressing use.
        internal const float JailbirdLunge = 11f;   // How fast (m/s) a charge carries you forward.
        internal const float JailbirdLungeSeconds = 0.9f;   // How long a charge carries you, unless the hit lands or you let go first.
        internal const int JailbirdEnemyDamage = 250;   // Damage of a charged hit to a monster.
        internal const float JailbirdSwingMult = 6f;   // An ordinary swing's damage to monsters, as a multiple of the stun baton's.
        internal const int JailbirdPlayerDamage = 60;   // Damage of a charged hit to a player.
        internal const int JailbirdSwingPlayerDamage = 20;   // An ordinary swing's damage to a player.
        internal const float JailbirdStun = 5f;   // How long a charged hit stuns a monster.

        // Micro H.I.D.
        internal const float HidPriceMult = 1.6f;   // Shop price as a multiple of the vanilla photon blaster's.
        internal const float HidWindUp = 2.5f;   // How long it spins up before firing.
        internal const float HidBeamSeconds = 6f;   // How long one shot's beam lasts.
        internal const float HidDamageMult = 2.5f;   // Beam damage as a multiple of the photon blaster's.

        // A7
        internal const float A7DamageMult = 1.5f;   // Bullet damage to monsters as a multiple of the handgun's. Only from SCP-914 (put a handgun in on Fine).
        internal const float A7CooldownMult = 0.45f;   // Time between shots as a multiple of the handgun's (lower = faster).

        // COM-45
        internal const float Com45DamageMult = 1.3f;   // Damage to monsters, as a multiple of the shotgun's (a whole three-round burst does about what one shotgun blast does). Only from SCP-914 (put a shotgun in on Fine).

        // A7
        internal const float A7PlayerDamageMult = 1f;   // Bullet damage to players as a multiple of the handgun's.

        // COM-45
        internal const float Com45PlayerDamageMult = 1f;   // Damage to players, as a multiple of the shotgun's (per burst, as above).

        // SCP-019
        internal const int PotValueMin = 8000;
        internal const int PotValueMax = 14000;
        internal const float PotTiltAngle = 60f;   // How far over (degrees) it has to tip before something spills out.
        internal const float PotCooldown = 40f;   // Seconds after a spill before it can spill again.
        internal const int PotMaxSpills = 3;   // Most monsters one pot lets out (breaking it lets out a last one).
        internal const int PotMaxTier = 2;   // Strongest tier of monster that can crawl out (higher tiers are rarer).

        // SCP-504
        internal const int TomatoValueMin = 2500;
        internal const int TomatoValueMax = 5000;
        internal const int TomatoDamage = 4;   // Damage when a tomato hits.
        internal const float TomatoRange = 9f;   // How close you have to be talking for it to throw.
        internal const float TomatoLoudness = 0.02f;   // How loud you have to talk (REPO's voice loudness; 0.015 is quiet talking).
        internal const float TomatoPlayerCooldown = 20f;   // Seconds it leaves a player alone after throwing at them (others can still be hit).

        // SCP-348
        internal const int SoupValueMin = 1500;
        internal const int SoupValueMax = 3000;
        internal const int SoupHeal = 30;   // Health one bowl of soup heals.
        internal const float SoupRange = 3f;   // How close a hurt player has to be for it to fill.
        internal const float SoupFillSeconds = 5f;   // How long a hurt player has to hold it or stay near before it is full.
        internal const float SoupCooldown = 60f;   // Seconds after drinking before it can fill again.

        // SCP-504
        internal const float TomatoValueLoss = 0.04f;   // Share of its value lost with each tomato thrown (it throws one per tomato in the crate).
        internal const float TomatoWeight = 0.7f;   // Its weight as a share of a normal medium valuable's (0.7 = 30% lighter).

        // SCP-999
        internal const int JellyValueMin = 2000;
        internal const int JellyValueMax = 4000;
        internal const int JellyHealHeld = 2;   // Health healed each second for whoever holds it.
        internal const int JellyHealNear = 1;   // Health healed each second for other players close to it.
        internal const float JellyRange = 3f;   // How close (m) other players have to be to be healed.
        internal const float JellyGiggleSeconds = 9f;   // Roughly how often the holder giggles out loud.
        internal const float JellyGiggleHeard = 12f;   // How far (m) monsters hear the giggling.
        internal const float JellyHopRange = 8f;   // Left alone, it hops toward hurt players within this range (m). 0 = never.

        // SCP-294
        internal const int CoffeeValueMin = 4000;
        internal const int CoffeeValueMax = 7000;
        internal const float CoffeeOrderRange = 3f;   // How close (m) you have to be when you say your order in chat.
        internal const int CoffeeNitrogenDamage = 15;   // Damage from drinking liquid nitrogen.
        internal const int CoffeeAcidDamage = 30;   // Damage from drinking acid.
        internal const int CupPriceMin = 1000;
        internal const int CupPriceMax = 2000;

        // SCP-714
        internal const int RingPriceMin = 3000;
        internal const int RingPriceMax = 5000;
        internal const float RingStaminaShare = 0.25f;   // How full your sprint bar can get while you carry the ring (0.25 = a quarter).

        // SCP-789-J
        internal const int ToiletValueMin = 2000;
        internal const int ToiletValueMax = 5000;

        // SCP-662
        internal const int BellPriceMin = 6000;
        internal const int BellPriceMax = 9000;
        internal const int BellRings = 6;   // Rings per full charge (battery bars).
        internal const float BellRange = 30f;   // How far (m) from the ringer Mr. Deeds looks for small or medium loot.
        internal const float BellSpeed = 2.4f;   // How fast (m/s) Mr. Deeds walks with it.

        // SCP-403
        internal const int LighterPriceMin = 3000;
        internal const int LighterPriceMax = 5000;
        internal const int LighterFlicks = 10;   // Flicks per full charge (battery bars).
        internal const float LighterCool = 10f;   // How long (seconds) it takes to cool down by one flame size when left alone.
        internal const float LighterDamage = 1f;   // Multiplies the flame's damage (45, 75, 110, 150 and 220 a second to monsters, by size; other players take about a third).
        internal const int LighterBlastDamage = 60;   // Damage to players when it goes off in your hand (monsters take the game's grenade damage).

        // SCP-677
        internal const int PogoValueMin = 1500;
        internal const int PogoValueMax = 4000;
        internal const float PogoBounce = 1f;   // Multiplies how high its bounces go.

        // SCP-1068
        internal const int NukeValueMin = 2000;
        internal const int NukeValueMax = 5000;
        internal const float NukeFuse = 4f;   // How long the fuse burns before it takes off.
        internal const float NukeRadius = 15f;   // How far (m) the flash dazzles monsters (they lose whoever they were after, and are stunned if they can see it). The lights go out half as far again.
        internal const float NukeStun = 4f;   // How long monsters that see the flash are stunned.
        internal const float NukeDark = 30f;   // How long the lights stay out after the pulse.
        internal const float NukeHeard = 60f;   // How far (m) monsters hear the bang and come to look.

        // SCP-768
        internal const int ClockPriceMin = 3000;
        internal const int ClockPriceMax = 5000;
        internal const int ClockUses = 3;   // How many times a full charge sets it (battery bars).
        internal const float ClockDelay = 10f;   // How long after you set it before it goes off.
        internal const float ClockRingSeconds = 15f;   // How long all the alarms ring (and keep calling monsters to them).
        internal const int ClockAlarms = 8;   // How many alarms go off around the level, besides the clock itself.
        internal const float ClockForgetSeconds = 3f;   // When it goes off, how long no monster can see anyone (long enough to drop a chase).

        // SCP-3788
        internal const int SoakerValueMin = 2000;
        internal const int SoakerValueMax = 4500;
        internal const float SoakerFindSeconds = 24f;   // Seconds of spraying, per level, that can bring up fish or a submarine. Only liquid after that.
        internal const float SoakerRange = 10f;   // How far (m) the jet reaches.
        internal const int SoakerFish = 6;   // One in this many, for every 1.5 seconds of spraying (0 = never).
        internal const int SoakerDamage = 40;   // Damage per second to a monster in the jet.

        // SCP-142
        internal const int SlotValueMin = 3000;
        internal const int SlotValueMax = 6000;
        internal const float SlotWinChance = 0.3f;   // Chance a bet wins.
        internal const int SlotMaxCopies = 6;   // Most copies a win pays out (the jackpot). Most wins pay 2 or 3.

        // SCP-261
        internal const int VendValueMin = 3000;
        internal const int VendValueMax = 6000;
        internal const int VendPrice = 1;   // What a snack costs, in thousands of dollars of the team's money.
        internal const int SnackHeal = 20;   // About how much health a snack gives back.

        // SCP-485
        internal const int PenValueMin = 1500;
        internal const int PenValueMax = 4000;

        // SCP-871
        internal const int CakeValueMin = 1000;
        internal const int CakeValueMax = 2500;
        internal const float CakeMinutes = 3f;   // Minutes between each time it makes more of itself.
        internal const int CakeBatch = 4;   // Most copies it makes at once (1 to this, at random).
        internal const int CakeHeal = 20;   // Health from eating one.
        internal const int CakeMax = 30;   // Most copies there can be in a level at once.

        // SCP-448
        internal const int JackValueMin = 1500;
        internal const int JackValueMax = 3500;
        internal const float JackRollSeconds = 3f;   // While it's held, how often it may pop.
        internal const float JackPopChance = 0.2f;   // Chance it pops on each roll.
        internal const float JackLowHealth = 0.4f;   // At or under this share of health, it's always the scary one (at full health, always the happy one; between, either).
        internal const int JackHeal = 10;   // Health the happy one gives everyone nearby.
        internal const float JackHeard = 25f;   // How far (m) monsters hear the scary one's scream.

        // SCP-529
        internal const int CatValueMin = 2000;
        internal const int CatValueMax = 4500;
        internal const float CatSpeed = 1.3f;   // How fast (m/s) she trots.
        internal const float CatFollowRange = 10f;   // She follows players within this range (m) when put down. 0 = she only wanders.

        // SCP-066
        internal const int YarnValueMin = 2000;
        internal const int YarnValueMax = 4500;
        internal const float YarnSpeed = 0.9f;   // How fast (m/s) it rolls.
        internal const float YarnFollowRange = 10f;   // It rolls after players within this range (m) when put down. 0 = it only wanders.
        internal const float YarnAskRange = 6f;   // It only asks when someone is this close (m), and only they can answer.
        internal const float YarnAskEvery = 40f;   // Seconds between questions, on average.
        internal const float YarnAnswerSeconds = 4f;   // How long it waits for someone to say something.
        internal const float YarnLoudness = 0.015f;   // How loud an answer has to be (REPO's voice loudness; 0.015 is quiet talking).
        internal const float YarnNoiseRange = 35f;   // Monsters within this range (m) come to see when it plays.
        internal const float YarnVolume = 0.6f;   // Loudness of the Beethoven.

        // SCP-513
        internal const int BellValueMin = 1500;
        internal const int BellValueMax = 3500;
        internal const float BellEvery = 35f;   // Seconds between sightings, on average, once you've rung it.
        internal const float BellVanishDistance = 4f;   // It's gone when you get this close (m), and as soon as you see it within twice this. Farther off, it goes when you stare at it for a few seconds.

        // SCP-035
        internal const int MaskValueMin = 2000;
        internal const int MaskValueMax = 4000;
        internal const float MaskChooseMin = 60f;   // Seconds after someone first sees it before it goes on one of their faces: at least this...
        internal const float MaskChooseMax = 150f;   // ...and at most this.
        internal const float MaskSightRange = 10f;   // How close (m) you have to be for seeing it to count.
        internal const float MaskHoldSeconds = 20f;   // Hold it this long without letting go and it goes on your face. 0 = never.
        internal const float MaskVoiceEvery = 40f;   // Seconds between the wearer's chat lines while it's worn, on average (they come 1.5 times this apart).
        internal const float MaskFit = 1.05f;   // How big the worn mask is, as a share of the wearer's head height.
        internal const float MaskDrainSeconds = 6f;   // While it's worn, it takes 1 health every this many seconds. Host only.
        internal const int MaskMinHealth = 5;   // It won't go on its own onto anyone with less health than this (putting it on yourself still works).

        // SCP-012
        internal const int ScoreValueMin = 1500;
        internal const int ScoreValueMax = 3000;
        internal const float ScoreDrainSeconds = 5f;   // While you hold it, it takes 1 health every this many seconds. Host only.
        internal const int ScoreDropsPerStage = 4;   // Health it takes before the score on it gets further written (3 stages).

        // SCP-148
        internal const int AlloyValueMin = 1000;
        internal const int AlloyValueMax = 2500;
        internal const float AlloyRange = 3f;   // SCP-079 can't talk with a lump of SCP-148 this close (m) to it. Host only.
    }
}
