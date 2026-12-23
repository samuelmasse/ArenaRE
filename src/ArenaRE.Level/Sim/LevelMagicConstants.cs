namespace ArenaRE;

/// <summary>Pure magic, status flag, timed buff, artifact, and projectile constants.</summary>
public static class LevelMagicConstants
{
    /// <summary>Maximum concurrent in-flight cast records.</summary>
    public const int CastRecordCount = 16;

    /// <summary>Maximum concurrent managed spell/light projectiles.</summary>
    public const int MaxProjectileSlots = 12;

    /// <summary>Maximum concurrent dynamic projectile point lights.</summary>
    public const int MaxDynamicLights = 32;

    /// <summary>Number of timed spell flag bits tracked per actor.</summary>
    public const int TimedFlagBitCount = 16;

    /// <summary>Maximum reflection iterations processed per cast dispatch.</summary>
    public const int MaxReflectedIterations = 32;

    /// <summary>Synthetic segment identifier used for creature targets in active effect slots.</summary>
    public const ushort CreatureTargetSegment = 0x6300;

    /// <summary>Status bit indicating active disease.</summary>
    public const ushort StatusFlagDisease = 0b0000_0000_0000_0001;

    /// <summary>Status bit indicating poison damage-over-time.</summary>
    public const ushort StatusFlagPoisonDot = 0b0000_0000_0000_0010;

    /// <summary>Status bit indicating attribute curse drain.</summary>
    public const ushort StatusFlagCurseDrain = 0b0000_0000_0000_0100;

    /// <summary>Status bit indicating attribute drain/fortify slot.</summary>
    public const ushort StatusFlagDrainAttr = 0b0000_0000_0001_0000;

    /// <summary>Stackable status flag bit.</summary>
    public const ushort StatusFlagStack20 = 0b0000_0000_0010_0000;

    /// <summary>Status bit indicating paralysis.</summary>
    public const ushort StatusFlagParalysis = 0b0000_0000_0100_0000;

    /// <summary>Status bit indicating HP/max-HP drain over time.</summary>
    public const ushort StatusFlagDrainsMax = 0b0000_0000_1000_0000;

    /// <summary>Status bit indicating death.</summary>
    public const ushort StatusFlagDead = 0b0000_0001_0000_0000;

    /// <summary>Status bit indicating temporary stat effect without flag exclusivity.</summary>
    public const ushort StatusFlagTempEffect = 0b0000_0010_0000_0000;

    /// <summary>Status bit mirroring active Magic Shield on the player.</summary>
    public const ushort StatusFlagShieldMirror = 0b0000_0100_0000_0000;

    /// <summary>Status bit identifying non-humanoid creature records.</summary>
    public const ushort StatusFlagCreature = 0b0001_0000_0000_0000;

    /// <summary>Status bit identifying player-like records.</summary>
    public const ushort StatusFlagPlayerLike = 0b0100_0000_0000_0000;

    /// <summary>Timed flag bit for Sanctuary.</summary>
    public const ushort TimedFlagSanctuary = 0b0000_0000_0000_0001;

    /// <summary>Timed flag bit for Invisibility / True Invisibility.</summary>
    public const ushort TimedFlagInvisibility = 0b0000_0000_0000_0010;

    /// <summary>Timed flag bit for Free Action.</summary>
    public const ushort TimedFlagFreeAction = 0b0000_0000_0100_0000;

    /// <summary>Timed flag bit for Levitate.</summary>
    public const ushort TimedFlagLevitate = 0b0000_0000_1000_0000;

    /// <summary>Timed flag bit for Light.</summary>
    public const ushort TimedFlagLight = 0b0000_0001_0000_0000;

    /// <summary>Timed flag bit for Silence.</summary>
    public const ushort TimedFlagSilence = 0b0000_0010_0000_0000;

    /// <summary>Timed flag bit for Spell Absorption.</summary>
    public const ushort TimedFlagAbsorb = 0b0000_0100_0000_0000;

    /// <summary>Timed flag bit for Spell Reflection.</summary>
    public const ushort TimedFlagReflect = 0b0000_1000_0000_0000;

    /// <summary>Timed flag bit for Resist Spells.</summary>
    public const ushort TimedFlagResistSpells = 0b0001_0000_0000_0000;

    /// <summary>Outer mask checking any elemental or spell defense timed flag.</summary>
    public const ushort TimedFlagStopOuterMask = 0b0001_1100_0111_1100;

    /// <summary>Inner mask checking Absorb, Reflect, or Resist Spells timed flags.</summary>
    public const ushort TimedFlagStopInnerMask = 0b0001_1100_0000_0000;

    /// <summary>Cast record flag indicating the slot is currently allocated.</summary>
    public const ushort CastFlagInUse = 0b0000_0000_0000_0001;

    /// <summary>Cast record flag indicating an aimed or exploding projectile.</summary>
    public const ushort CastFlagAimed = 0b0000_0000_0010_0000;

    /// <summary>Spell flag selecting projected Light missile instead of personal Light.</summary>
    public const ushort SpellFlagLightMissile = 0b0000_0000_1000_0000;

    /// <summary>Spell flag selecting normal Invisibility rather than True Invisibility.</summary>
    public const ushort SpellFlagNormalInvis = 0b0000_0001_0000_0000;

    /// <summary>Pending flag cleared when unequipping Feather/Jumping enchanted gear.</summary>
    public const ushort PendingFlagSlowJump = 0b0001_0000_0000_0000;

    /// <summary>UI flag indicating no room to drop an item at the player's square.</summary>
    public const ushort UiFlagNoRoomDrop = 0b0000_0000_0010_0000;

    /// <summary>Enchantment payload sentinel for Feather/Jumping gear.</summary>
    public const byte EnchantValueSpecialC1 = 0xC1;

    /// <summary>Race index for Breton (magic resistance).</summary>
    public const byte RaceBreton = 0;

    /// <summary>Race index for Nord (cold resistance).</summary>
    public const byte RaceNord = 2;

    /// <summary>Race index for High Elf (paralysis immunity).</summary>
    public const byte RaceHighElf = 4;

    /// <summary>Raw class byte for Barbarian (poison/disease immunity).</summary>
    public const byte ClassBarbarian = 0x0F;

    /// <summary>Raw class byte for Knight (paralysis immunity).</summary>
    public const byte ClassKnight = 0x11;

    /// <summary>Raw class byte for Sorcerer (innate spell absorption).</summary>
    public const byte ClassSorcerer = 0x23;

    /// <summary>Maximum innate Sorcerer spell absorption chance byte.</summary>
    public const byte SorcererAbsorbCap = 0xC0;

    /// <summary>Willpower divisor for elemental damage mitigation.</summary>
    public const int WillpowerDivisor = 26;

    /// <summary>Creature type ID for Ice Golem.</summary>
    public const byte CreatureIceGolem = 17;

    /// <summary>Creature type ID for Stone Golem.</summary>
    public const byte CreatureStoneGolem = 18;

    /// <summary>Creature type ID for Iron Golem.</summary>
    public const byte CreatureIronGolem = 19;

    /// <summary>Raw item type ID for Volendrung.</summary>
    public const byte ArtifactVolendrung = 0x88;

    /// <summary>Raw item type ID for King Orgnum's Coffer.</summary>
    public const byte ArtifactGoldCharm = 0x8D;

    /// <summary>Raw item type ID for Oghma Infinium.</summary>
    public const byte ArtifactOghmaInfinium = 0x8E;

    /// <summary>Raw item type ID for Skeleton's Key.</summary>
    public const byte ArtifactOpenCharm = 0x8F;

    /// <summary>Open spell power sentinel granted by Skeleton's Key.</summary>
    public const ushort OpenSpellAlwaysPower = 2000;

    /// <summary>Maximum lock level automatically opened by Skeleton's Key.</summary>
    public const int OpenSpellAlwaysMaxLock = 25;

    /// <summary>Permanent attribute points granted by Oghma Infinium.</summary>
    public const int OghmaBonusPoints = 50;

    /// <summary>Tamriel minutes in one full day.</summary>
    public const ushort MinutesPerDay = 1440;

    /// <summary>Minimum inclusive days for timed diseases.</summary>
    public const ushort DiseaseMinDays = 3;

    /// <summary>Exclusive upper bound in days for timed diseases.</summary>
    public const ushort DiseaseMaxDaysExclusive = 18;

    /// <summary>Sprite flat index for Light Ball projectile.</summary>
    public const byte LightMissileFlat = 0x16;

    /// <summary>Default lifetime in ticks for newly launched projectiles.</summary>
    public const byte DefaultProjectileLife = 30;

    /// <summary>Dynamic light radius in world units for elemental spell bolts.</summary>
    public const ushort SpellLightRadius = 500;

    /// <summary>Distance per projectile half-step in world units.</summary>
    public const int ProjectileHalfStep = 50;

    /// <summary>Vertical Z drop applied when a spell bolt detonates.</summary>
    public const int ExplosionZDrop = 10;

    /// <summary>Offset added to impact flat base to obtain the in-flight bolt flat.</summary>
    public const int FlightFlatOffset = 12;

    /// <summary>Duration in rendered frames for Passwall and Create Wall fade animations.</summary>
    public const int TempWallAnimTicks = 13;

    /// <summary>Default guard response countdown in ticks after a city magic crime.</summary>
    public const int DefaultGuardTimerTicks = 15;

    /// <summary>Post-cast cooldown duration in ticks.</summary>
    public const int DefaultCastCooldown = 30;
}
