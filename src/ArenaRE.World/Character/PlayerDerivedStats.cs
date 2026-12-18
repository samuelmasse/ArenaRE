namespace ArenaRE;

/// <summary>Derived combat, carry, saving-throw tier, and regeneration modifiers computed from 256-scale attributes.</summary>
public readonly record struct PlayerDerivedStats(
    PlayerCombatModifiers Combat,
    PlayerVitalModifiers Vitals,
    PlayerSavingThrowTiers Tiers)
{
    /// <summary>Barbarian class byte (0x0F) that zeroes <see cref="PlayerSavingThrowTiers.TierB"/>.</summary>
    public const byte BarbarianClassByte = 0x0F;

    /// <summary>Computes derived modifiers from 8 256-scale attribute bytes.</summary>
    public static PlayerDerivedStats Compute(ReadOnlySpan<byte> attrs256)
    {
        int str = attrs256[(int)PlayerAttribute.Strength];
        int intel = attrs256[(int)PlayerAttribute.Intelligence];
        int wil = attrs256[(int)PlayerAttribute.Willpower];
        int agi = attrs256[(int)PlayerAttribute.Agility];
        int spd = attrs256[(int)PlayerAttribute.Speed];
        int end = attrs256[(int)PlayerAttribute.Endurance];
        int per = attrs256[(int)PlayerAttribute.Personality];

        var damageMod = (str - 128 + 6) / 13;
        var magicDef = -(wil - 128);
        var wilModHalf = (ushort)(wil - 128) >> 1;
        var agiMod = agi - 128;
        var speedMod = (256 - spd + 12) / 25;
        var hpMod = (end - 128 + 12) / 25;
        var maxFatigue = (str + end) << 6;

        var sumWilEnd8 = (byte)(attrs256[(int)PlayerAttribute.Willpower] + attrs256[(int)PlayerAttribute.Endurance]);
        var sumStrInt8 = (byte)(attrs256[(int)PlayerAttribute.Strength] + attrs256[(int)PlayerAttribute.Intelligence]);
        var attrSumWilEnd = (byte)((sumWilEnd8 + 0x200) / 0x400);
        var attrSumStrInt = (byte)((sumStrInt8 + 0x400) / 0x800);
        var tierB = (byte)(end >> 2);
        var tierC = (byte)(magicDef & 0xFF);

        return new(
            new(damageMod, agiMod, agiMod, agiMod, speedMod, 50),
            new(str * 2, intel - 128, magicDef, wilModHalf, hpMod, end * 2, hpMod, per - 128),
            new(maxFatigue, attrSumWilEnd, attrSumStrInt, 0, 0, 0, tierB, tierC));
    }

    /// <summary>Returns a copy with all saving-throw tier bytes updated from <paramref name="tiers"/>.</summary>
    public PlayerDerivedStats WithPlayerLevelTierStats(byte classByte, int level, LevelTierTables tiers) =>
        WithPlayerLevelTierStats(classByte, level, tiers, false);

    /// <summary>Returns a copy with player level-tier saving-throw bytes updated from <paramref name="tiers"/>.</summary>
    public PlayerDerivedStats WithPlayerLevelTierStats(
        byte classByte,
        int level,
        LevelTierTables tiers,
        bool preserveModifierTiers)
    {
        var idx = Math.Clamp(ComputeTierTableIndex(classByte, level), 0, tiers.PlayerTierA.Length - 1);
        var tierA = tiers.PlayerTierA[idx];
        var tierB = preserveModifierTiers
            ? Tiers.TierB
            : (classByte == BarbarianClassByte ? (byte)0 : tiers.PlayerTierB[idx]);
        var tierC = preserveModifierTiers ? Tiers.TierC : tiers.PlayerTierC[idx];
        return WithTiers(tierA, tierB, tierC);
    }

    /// <summary>Returns a copy with only the TierA saving-throw bytes replaced by <paramref name="tierA"/>.</summary>
    public PlayerDerivedStats WithTierA(byte tierA) =>
        this with { Tiers = Tiers with { TierA1 = tierA, TierA2 = tierA, TierA3 = tierA } };

    /// <summary>Returns a copy with TierA, TierB, and TierC saving-throw bytes replaced.</summary>
    public PlayerDerivedStats WithTiers(byte tierA, byte tierB, byte tierC) =>
        this with
        {
            Tiers = Tiers with
            {
                TierA1 = tierA,
                TierA2 = tierA,
                TierA3 = tierA,
                TierB = tierB,
                TierC = tierC,
            },
        };

    private static int ComputeTierTableIndex(byte classByte, int level)
    {
        var classGroup = classByte & 0x1F;
        var clampedLevel = Math.Clamp(level, 0, 255);
        var tableIndex = 0;
        var levelThreshold = 0;

        for (var step = 0; step < 7; step++)
        {
            if (clampedLevel <= levelThreshold)
                break;

            levelThreshold += 3;
            tableIndex++;
        }

        if (classGroup > 6)
        {
            tableIndex += 6;

            if (classGroup > 12)
                tableIndex += 6;
        }

        return tableIndex;
    }
}
