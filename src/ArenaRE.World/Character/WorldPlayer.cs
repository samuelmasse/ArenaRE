namespace ArenaRE;

/// <summary>Playthrough-scoped player character state and core stat derivation.</summary>
[World]
public class WorldPlayer
{
    /// <summary>Number of primary character attributes (STR..LCK).</summary>
    public const int AttributeCount = 8;
    /// <summary>Maximum player inventory slots.</summary>
    public const int InventorySlotCount = 40;
    /// <summary>Maximum key ring slots (0xC5 = empty).</summary>
    public const int KeySlotCount = 12;
    /// <summary>Number of concurrent dual-phase active effect slots.</summary>
    public const int ActiveEffectSlotCount = ActiveEffectSlot.SlotCount;
    /// <summary>Maximum persisted lockpick-failed door coordinates per area.</summary>
    public const int MaxPickFailedSquares = 32;
    /// <summary>Maximum concurrent blacksmith repair jobs.</summary>
    public const int MaxRepairJobs = 5;
    /// <summary>Initial underwater breath reserve.</summary>
    public const int DefaultBreath = 200;
    /// <summary>Number of body hit locations (Cuirass, Gauntlets, Greaves, L.Pauldron, R.Pauldron, Helm, Boots).</summary>
    public const int HitLocationCount = 7;
    /// <summary>Flat starting HP bonus added to level-1 characters and NPCs.</summary>
    public const int StartingHpBonus = 25;
    /// <summary>Inclusive minimum starting gold rolled on character creation.</summary>
    public const int StartingGoldMin = 50;
    /// <summary>Exclusive upper bound for starting gold rolled on character creation.</summary>
    public const int StartingGoldMaxExclusive = 200;
    /// <summary>Minimum experience points awarded by quest completion.</summary>
    public const ushort MinQuestXpReward = 200;
    /// <summary>0-based level index where the XP multiplier shifts from 30/16 to 24/16.</summary>
    public const int HighLevelTierStart = 9;
    /// <summary>Fixed-point (x/16) XP threshold multiplier for levels 0..8 (1.875x).</summary>
    public const uint LowLevelThresholdMul = 30u;
    /// <summary>Fixed-point (x/16) XP threshold multiplier for levels 9+ (1.5x).</summary>
    public const uint HighLevelThresholdMul = 24u;
    /// <summary>Minimum bonus attribute points rolled per level gained.</summary>
    public const int LevelUpBonusMin = 3;
    /// <summary>Maximum bonus attribute points rolled per level gained.</summary>
    public const int LevelUpBonusMax = 6;
    /// <summary>Bonus attribute points awarded on the Main Quest finale level-up.</summary>
    public const int FinaleBonusPoints = 50;
    /// <summary>Passive fatigue drained per game minute.</summary>
    public const int FatigueMinuteDrain = 11;
    /// <summary>Additional per-minute fatigue ticks for non-Argonians swimming in unsafe water.</summary>
    public const int SwimTicksNormal = 30;
    /// <summary>Additional per-minute fatigue ticks for Argonians swimming in unsafe water.</summary>
    public const int SwimTicksArgonian = 12;
    /// <summary>Number of overlapping byte countdown timers ticked per minute.</summary>
    public const int CountdownTimerCount = 4;
    /// <summary>Base HP recovery rate factor during rest (60).</summary>
    public const int RestHpBaseFactor = 0x3C;
    /// <summary>Additional HP recovery rate bonus for Healers during rest (20).</summary>
    public const int HealerRestBonus = 0x14;
    /// <summary>Base fatigue recovery rate factor during rest (70).</summary>
    public const int RestFatigueBaseFactor = 0x46;
    /// <summary>Fixed divisor for rest HP and fatigue recovery.</summary>
    public const int RestDivisor = 1000;
    /// <summary>Fatigue tolerance below maximum fatigue considered fully rested (60).</summary>
    public const int FatigueRestThreshold = 0x3C;
    /// <summary>Raw class byte for Sorcerer (starts at 0 SP, does not regenerate SP on rest).</summary>
    public const byte ClassByteSorcerer = 0x23;
    /// <summary>Raw class byte for Healer (receives <see cref="HealerRestBonus"/> on rest).</summary>
    public const byte ClassByteHealer = 0x24;
    /// <summary>Raw class byte for Barbarian (adds positive HealMod per hour on rest).</summary>
    public const byte ClassByteBarbarian = 0x0F;
    /// <summary>Raw class byte for Knight (auto-repairs inventory equipment at midnight).</summary>
    public const byte ClassByteKnight = 0x11;
    /// <summary>Raw class byte for Bard (1x INT spell points).</summary>
    public const byte ClassByteBard = 0xE6;
    /// <summary>Status flag: diseased.</summary>
    public const ushort StatusFlagDiseased = 0b0000_0000_0000_0001;
    /// <summary>Status flag: poisoned.</summary>
    public const ushort StatusFlagPoisoned = 0b0000_0000_0000_0010;
    /// <summary>Status flag: cursed.</summary>
    public const ushort StatusFlagCursed = 0b0000_0000_0000_0100;
    /// <summary>Status flag: attribute fortified.</summary>
    public const ushort StatusFlagFortified = 0b0000_0000_0001_0000;
    /// <summary>Status flag: intoxicated / drunk.</summary>
    public const ushort StatusFlagDrunk = 0b0000_0000_0010_0000;
    /// <summary>Status flag: paralyzed / held.</summary>
    public const ushort StatusFlagParalyzed = 0b0000_0000_0100_0000;
    /// <summary>Status flag: regenerating.</summary>
    public const ushort StatusFlagRegenerating = 0b0000_0000_1000_0000;
    /// <summary>Status flag: dead.</summary>
    public const ushort StatusFlagDead = 0b0000_0001_0000_0000;
    /// <summary>Status flag: silenced / attribute drained.</summary>
    public const ushort StatusFlagDrained = 0b0000_0010_0000_0000;

    private readonly AppArenaContent content;
    private readonly PlayerIdentity identity = new();
    private readonly PlayerVitals vitals = new();
    private readonly PlayerStatusState status = new();
    private readonly PlayerHudAndDrinkState hud = new();
    private readonly PlayerAttributeSet attributes = new();
    private readonly PlayerPack pack = new();
    private readonly PlayerSpellTimers spellTimers = new();

    /// <summary>Gets the inclusive min and max bonus attribute points rolled per level gained.</summary>
    public static (int Min, int Max) LevelUpBonusRange => (LevelUpBonusMin, LevelUpBonusMax);
    /// <summary>Gets character identity (name, race, class, gender, level, portrait face, home city).</summary>
    public PlayerIdentity Identity => identity;
    /// <summary>Gets character vitals (HP, SP, fatigue, breath, magic shield, derived modifiers).</summary>
    public PlayerVitals Vitals => vitals;
    /// <summary>Gets progression, gold, status/spell bitflags, encumbrance, blessing, and disease state.</summary>
    public PlayerStatusState Status => status;
    /// <summary>Gets intoxication timers, last cast spell slot, and HUD portrait redraw tracking.</summary>
    public PlayerHudAndDrinkState Hud => hud;
    /// <summary>Gets 256-scale current/base attributes and 16 active dual-phase timed effect slots.</summary>
    public PlayerAttributeSet Attributes => attributes;
    /// <summary>Gets inventory, known spells, key ring, logbook notes, failed lockpicks, repairs, and rooms.</summary>
    public PlayerPack Pack => pack;
    /// <summary>Gets playthrough-scoped timed spell durations, strengths, and status effect reference counts.</summary>
    public PlayerSpellTimers SpellTimers => spellTimers;
    /// <summary>Gets whether the player is dead (HP &lt;= 0 or dead status flag set).</summary>
    public bool IsDead => vitals.Hp <= 0 || (status.StatusFlags & StatusFlagDead) != 0;

    /// <summary>Initializes a clean level-1 player record with pre-allocated effect slots and full breath.</summary>
    public WorldPlayer(AppArenaContent content)
    {
        this.content = content;
        Reset();
    }

    /// <summary>Resets all character fields to an empty level-1 slate.</summary>
    public void Reset()
    {
        identity.Reset();
        vitals.Reset();
        status.Reset();
        hud.Reset();
        attributes.Reset();
        pack.Reset();
        spellTimers.Reset();
    }

    /// <summary>Recomputes derived modifiers and level-tier saving throws from current 256-scale attributes.</summary>
    public void RecomputeDerivedStats()
    {
        var attrs = attributes.Attrs256;
        var d = PlayerDerivedStats.Compute(attrs);

        if (identity.Level > 0)
        {
            var tiers = content.Catalog.Tables.Domains.WorldDomain.ClockAndPlayer.LevelTiers;
            vitals.Derived = d.WithPlayerLevelTierStats(identity.ClassByte, identity.Level, tiers, true);
            return;
        }

        var tierC = (byte)ArenaRng.Scale256ToPercentSigned(d.Vitals.MagicDef);
        var sumWilEnd8 = (byte)(attrs[(int)PlayerAttribute.Willpower] + attrs[(int)PlayerAttribute.Endurance]);
        var sumStrInt8 = (byte)(attrs[(int)PlayerAttribute.Strength] + attrs[(int)PlayerAttribute.Intelligence]);
        var tierB = (byte)ArenaRng.Scale256ToPercentUnsigned(attrs[(int)PlayerAttribute.Endurance] >> 2);

        vitals.Derived = d with
        {
            Tiers = d.Tiers with
            {
                AttrSumWilEnd = (byte)(sumWilEnd8 / 200),
                AttrSumStrInt = (byte)(sumStrInt8 / 400),
                TierB = tierB,
                TierC = tierC,
            },
        };
    }

    /// <summary>Recomputes derived modifiers from current 256-scale attributes.</summary>
    public PlayerDerivedStats RecomputeDerived()
    {
        RecomputeDerivedStats();
        return vitals.Derived;
    }

    /// <summary>Recomputes derived modifiers and updates <see cref="PlayerVitals.MaxSp"/> from Intelligence.</summary>
    public PlayerDerivedStats RecomputeDerived(ClassDef? classDef)
    {
        RecomputeDerivedStats();

        if (classDef.HasValue)
            RecomputeMaxSpellPoints(classDef.Value, false);

        return vitals.Derived;
    }

    /// <summary>Recomputes <see cref="PlayerVitals.MaxSp"/> from current 256-scale Intelligence.</summary>
    public int RecomputeMaxSpellPoints(ClassDef classDef) => RecomputeMaxSpellPoints(classDef, false);

    /// <summary>Recomputes <see cref="PlayerVitals.MaxSp"/> and optionally resets <see cref="PlayerVitals.Sp"/>.</summary>
    public int RecomputeMaxSpellPoints(ClassDef classDef, bool resetCurrent)
    {
        var intelPct = ArenaRng.Scale256ToPercentSigned(attributes.Attrs256[(int)PlayerAttribute.Intelligence]);
        var (current, max) = PlayerXpRules.ComputeStartingSpellPoints(classDef, intelPct);
        vitals.MaxSp = max;

        if (resetCurrent)
            vitals.Sp = current;

        return vitals.MaxSp;
    }

    /// <summary>Recomputes level-tier saving-throw bytes for <paramref name="classDef"/> and current level.</summary>
    public void RecomputeLevelTierStats(ClassDef classDef)
    {
        var tiers = content.Catalog.Tables.Domains.WorldDomain.ClockAndPlayer.LevelTiers;
        vitals.Derived = vitals.Derived.WithPlayerLevelTierStats(classDef.ClassId, identity.Level, tiers);
    }

    /// <summary>Rolls all 8 primary attributes into <see cref="PlayerAttributeSet.Attrs256"/> from race base tables.</summary>
    public void RollAttributes(ArenaRng rng, RaceDef race, bool isFemale)
    {
        var raceBase = isFemale ? race.FemaleBaseAttrs256 : race.MaleBaseAttrs256;
        var attrs = attributes.Attrs256;

        for (var i = 0; i < AttributeCount; i++)
        {
            var rolled = rng.RollCappedDice(20);
            var scaled = ArenaRng.ScalePercentTo256Signed(rolled + 1);
            attrs[i] = (byte)((byte)scaled + raceBase[i]);
        }
    }

    /// <summary>Rolls initial level-1 <see cref="PlayerVitals.MaxHp"/> and <see cref="PlayerVitals.Hp"/>.</summary>
    public int RollMaxHp(ArenaRng rng, ClassDef classDef)
    {
        var rolled = rng.RollCappedDice(classDef.HitDie);
        var hp = (ushort)(rolled + (ushort)(short)vitals.Derived.Vitals.HpMod);

        if (hp < 1)
            hp = 1;

        vitals.MaxHp = hp;
        vitals.Hp = hp;
        return hp;
    }

    /// <summary>Computes creation and sheet derived modifiers, fatigue, and spell points from 0..100 percent attributes.</summary>
    public void ApplyPlayerDerivedStatsFromPercent(
        ReadOnlySpan<byte> percentAttrs,
        ClassDef classDef,
        bool createMode,
        bool grantStartingSp)
    {
        if (createMode)
        {
            var (startSp, maxSp) = PlayerXpRules.ComputeStartingSpellPoints(
                classDef,
                percentAttrs[(int)PlayerAttribute.Intelligence]);
            vitals.MaxSp = maxSp;

            if (grantStartingSp)
                vitals.Sp = startSp;
        }

        Span<byte> scaled256 = stackalloc byte[AttributeCount];

        for (var i = 0; i < AttributeCount; i++)
            scaled256[i] = ArenaRng.AttrPercentTo256(percentAttrs[i]);

        scaled256.CopyTo(attributes.Attrs256);
        RecomputeDerived(classDef);

        var tierC = (byte)ArenaRng.Scale256ToPercentSigned(vitals.Derived.Vitals.MagicDef);
        var sumWilEnd8 = (byte)(scaled256[(int)PlayerAttribute.Willpower] + scaled256[(int)PlayerAttribute.Endurance]);
        var sumStrInt8 = (byte)(scaled256[(int)PlayerAttribute.Strength] + scaled256[(int)PlayerAttribute.Intelligence]);
        var fatigue = (ushort)((scaled256[(int)PlayerAttribute.Strength] + scaled256[(int)PlayerAttribute.Endurance]) << 6);
        var tierB = (byte)ArenaRng.Scale256ToPercentUnsigned(scaled256[(int)PlayerAttribute.Endurance] >> 2);

        vitals.Derived = vitals.Derived with
        {
            Tiers = vitals.Derived.Tiers with
            {
                AttrSumWilEnd = (byte)(sumWilEnd8 / 200),
                AttrSumStrInt = (byte)(sumStrInt8 / 400),
                TierB = tierB,
                TierC = tierC,
            },
        };
        vitals.SetFatigueRaw(fatigue);
    }

    /// <summary>Rolls starting gold in [50, 200) and stores it in <see cref="PlayerStatusState.Gold"/>.</summary>
    public uint RollStartingGold(ArenaRng rng)
    {
        status.Gold = rng.Range(StartingGoldMin, StartingGoldMaxExclusive);
        return status.Gold;
    }

    /// <summary>Executes the full initial stat rolling sequence returning initial <see cref="PlayerVitals.MaxHp"/>.</summary>
    public int CreatePlayerStats(ArenaRng rng, RaceDef race, ClassDef classDef, bool isFemale)
    {
        identity.RaceIndex = race.Index;
        identity.ClassIndex = classDef.Index;
        identity.ClassByte = classDef.ClassId;
        identity.IsFemale = isFemale;

        RollAttributes(rng, race, isFemale);

        Span<byte> pctAttrs = stackalloc byte[AttributeCount];
        var attrs = attributes.Attrs256;

        for (var i = 0; i < AttributeCount; i++)
            pctAttrs[i] = (byte)ArenaRng.Attr256ToPercent(attrs[i]);

        ApplyPlayerDerivedStatsFromPercent(pctAttrs, classDef, true, true);
        attrs.CopyTo(attributes.BaseAttrs256);

        var rolledHp = RollMaxHp(rng, classDef);
        var maxHp = (ushort)(rolledHp + StartingHpBonus);
        vitals.MaxHp = maxHp;
        vitals.Hp = maxHp;
        return maxHp;
    }

    /// <summary>Computes walk-speed encumbrance byte from current carried inventory weight against Strength limits.</summary>
    public EncumbranceCheckResult ComputeEncumbranceByte() => ComputeEncumbranceByte(0);

    /// <summary>Computes walk-speed encumbrance byte including an optional prospective item weight word.</summary>
    public EncumbranceCheckResult ComputeEncumbranceByte(ushort extraItemWeightWord)
    {
        var result = PlayerArmorRules.ComputeEncumbrance(
            pack.Inventory,
            attributes.Attrs256[(int)PlayerAttribute.Strength],
            status.EncumbranceByte,
            extraItemWeightWord);

        if (!result.TooHeavy)
            status.EncumbranceByte = result.EncumbranceByte;

        return result;
    }

    /// <summary>Computes Arena Armor Class at <paramref name="hitLocation"/> (0..6).</summary>
    public int ComputeArmorClassAt(int hitLocation) =>
        PlayerArmorRules.ComputeArmorClassAt(pack.Inventory, vitals.Derived, hitLocation);

    /// <summary>Computes average armor rating across all 7 hit locations plus agility defense modifier.</summary>
    public int GetTotalArmorRating() =>
        PlayerArmorRules.GetTotalArmorRating(pack.Inventory, vitals.Derived);
}
