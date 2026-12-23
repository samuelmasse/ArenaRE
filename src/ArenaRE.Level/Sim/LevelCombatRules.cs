namespace ArenaRE;

/// <summary>Combat constants, thresholds, status bitmasks, and canonical class/race/creature/artifact IDs.</summary>
public static class LevelCombatRules
{
    /// <summary>Maximum melee reach in world units.</summary>
    public const int MeleeRangeUnits = 190;

    /// <summary>Maximum melee half-arc angle difference in 0..511 heading units.</summary>
    public const int MeleeHalfArc = 48;

    /// <summary>Post-hit attack cooldown in ticks.</summary>
    public const int AttackCooldownFrames = 20;

    /// <summary>Minimum enemy damage required for a heavy hurt flash.</summary>
    public const int HurtHeavyThreshold = 15;

    /// <summary>Delay ticks before playing the guard call vocal.</summary>
    public const int GuardDelayTicks = 15;

    /// <summary>Minimum weapon damage required to bash a door or breakable flat.</summary>
    public const int BashMinDamage = 6;

    /// <summary>Toughness value for bashing a breakable flat.</summary>
    public const int WallBreakToughness = 50;

    /// <summary>Minimum lock level that is magically barred and cannot be bashed.</summary>
    public const int MagicLockMinLevel = 20;

    /// <summary>Maximum simultaneous active projectiles.</summary>
    public const int MaxActiveProjectiles = 12;

    /// <summary>Arrow projectile flat sprite index.</summary>
    public const int ArrowMissileFlat = 0x1B;

    /// <summary>Maximum arrow flight steps.</summary>
    public const int ArrowRangeSteps = 30;

    /// <summary>Arrow speed in world units per step.</summary>
    public const int ArrowStepSpeed = 100;

    /// <summary>Default blood splatter effect flat index.</summary>
    public const int BloodDefaultSprite = 0x18;

    /// <summary>Self-cast and spell-reflection sparkle effect flat index.</summary>
    public const int SpellCastSparkleSprite = 0x19;

    /// <summary>Duration in ticks for blood splatter effect flats.</summary>
    public const int BloodEffectDurationTicks = 6;

    /// <summary>Vertical elevation of blood splatter flats above floor.</summary>
    public const int BloodEffectElevation = 30;

    /// <summary>HUD duration in ticks for critical strike banners.</summary>
    public const int CritBannerTicks = 15;

    /// <summary>HUD duration in ticks for broken item banners.</summary>
    public const int BrokenBannerTicks = 30;

    /// <summary>HUD duration in ticks for gold loot banners.</summary>
    public const int GoldBannerTicks = 30;

    /// <summary>Condition threshold detecting unsigned 16-bit wear underflow.</summary>
    public const ushort BrokenUnderflowThreshold = 50000;

    /// <summary>Condition wear inflicted when Volendrung paralyzes a target.</summary>
    public const ushort VolendrungProcWear = 800;

    /// <summary>Total minutes per calendar day.</summary>
    public const int MinutesPerDay = 1440;

    /// <summary>Minimum duration in days for timed diseases.</summary>
    public const int DiseaseMinDays = 3;

    /// <summary>Exclusive maximum duration in days for timed diseases.</summary>
    public const int DiseaseMaxDaysExclusive = 18;

    /// <summary>Map item slot ID for a breakable flat (locked chest).</summary>
    public const int BreakableFlatItemId = 7;

    /// <summary>Map item slot ID for a broken flat (smashed chest).</summary>
    public const int BrokenFlatItemId = 8;

    /// <summary>Template text ID shown when an artifact breaks and vanishes.</summary>
    public const int BrokenSpecialTemplateId = 0x01F8;

    /// <summary>Status flag bit indicating active disease.</summary>
    public const ushort StatusFlagDisease = 0b0000_0000_0000_0001;

    /// <summary>Status flag bit indicating paralysis.</summary>
    public const ushort StatusFlagParalyzed = 0b0000_0000_0100_0000;

    /// <summary>Status flag bit indicating player death.</summary>
    public const ushort StatusFlagDead = 0b0000_0001_0000_0000;

    /// <summary>Timed spell flag cleared after an actor kill check.</summary>
    public const ushort TimedFlagEndCheckBit = 0b0000_0000_0000_0010;

    /// <summary>Timed spell flag granting Free Action immunity to paralysis and disease.</summary>
    public const ushort TimedFlagImmuneSpecial = 0b0000_0000_0100_0000;

    /// <summary>Pending flag set while rolling door/flat bash damage.</summary>
    public const ushort PendingFlagBashing = 0b0000_0000_0010_0000;

    /// <summary>Pending flag indicating an active quest target that can surrender.</summary>
    public const ushort PendingFlagQuestTarget = 0b0000_0000_0100_0000;

    /// <summary>Pending flag set when an actor is killed.</summary>
    public const ushort PendingFlagKillOccurred = 0b0000_0001_0000_0000;

    /// <summary>Pending flag set when breaking into a closed building.</summary>
    public const ushort PendingFlagBrokenIn = 0b0000_1000_0000_0000;

    /// <summary>Class byte flag bit allowing critical strikes.</summary>
    public const byte ClassCanCritMask = 0b0100_0000;

    /// <summary>Low 5-bit mask extracting 0..17 class index.</summary>
    public const byte ClassIndexMask = 0b0001_1111;

    /// <summary>Thief class index.</summary>
    public const byte ClassIndexThief = 0x0A;

    /// <summary>Ranger class byte.</summary>
    public const byte ClassRanger = 0x0E;

    /// <summary>Barbarian class byte.</summary>
    public const byte ClassBarbarian = 0x0F;

    /// <summary>Knight class byte.</summary>
    public const byte ClassKnight = 0x11;

    /// <summary>Monk class byte.</summary>
    public const byte ClassMonk = 0x4C;

    /// <summary>Archer class byte.</summary>
    public const byte ClassArcher = 0x4D;

    /// <summary>Acrobat class byte.</summary>
    public const byte ClassAcrobat = 0xC9;

    /// <summary>Assassin class byte.</summary>
    public const byte ClassAssassin = 0xCB;

    /// <summary>Redguard race index.</summary>
    public const int RaceRedguard = 1;

    /// <summary>Dark Elf race index.</summary>
    public const int RaceDarkElf = 3;

    /// <summary>High Elf race index.</summary>
    public const int RaceHighElf = 4;

    /// <summary>Wood Elf race index.</summary>
    public const int RaceWoodElf = 5;

    /// <summary>Lizard Man creature type ID.</summary>
    public const int CreatureTypeLizardMan = 3;

    /// <summary>Skeleton creature type ID.</summary>
    public const int CreatureTypeSkeleton = 7;

    /// <summary>Spider creature type ID.</summary>
    public const int CreatureTypeSpider = 9;

    /// <summary>Ice Golem creature type ID.</summary>
    public const int CreatureTypeIceGolem = 0x11;

    /// <summary>Iron Golem creature type ID.</summary>
    public const int CreatureTypeIronGolem = 0x13;

    /// <summary>Fire Daemon creature type ID.</summary>
    public const int CreatureTypeFireDaemon = 0x14;

    /// <summary>Vampire creature type ID.</summary>
    public const int CreatureTypeVampire = 0x16;

    /// <summary>Jagar Tharn creature type ID.</summary>
    public const int CreatureTypeJagarTharn = 0x2A;

    /// <summary>Ebony Blade raw artifact type.</summary>
    public const byte ArtifactEbonyBlade = 0x84;

    /// <summary>Auriel's Bow raw artifact type.</summary>
    public const byte ArtifactAurielsBow = 0x85;

    /// <summary>Volendrung raw artifact type.</summary>
    public const byte ArtifactVolendrung = 0x88;

    /// <summary>First special armor accessory raw type (Ring of Phynaster).</summary>
    public const byte SpecialArmorFirst = 0x8A;

    /// <summary>Last special armor accessory raw type (Necromancer's Amulet).</summary>
    public const byte SpecialArmorLast = 0x8C;

    /// <summary>Bow weapon class.</summary>
    public const byte WeaponClassBow = 6;

    /// <summary>Minimum hand/gauntlet weapon class.</summary>
    public const byte WeaponClassHandsMin = 7;

    /// <summary>Maximum bare-hand weapon class.</summary>
    public const byte WeaponClassHandsMax = 9;
}
