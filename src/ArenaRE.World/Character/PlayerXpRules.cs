namespace ArenaRE;

/// <summary>Pure XP curve, spell-point, hit-die, attribute-headroom, and name-resolution domain functions.</summary>
public static class PlayerXpRules
{
    /// <summary>Advances <paramref name="threshold"/> iteratively while <paramref name="xp"/> meets it, stopping at level 9.</summary>
    public static int CountXpLevels(uint xp, int startLevel, ref uint threshold, uint multiplier)
    {
        var level = startLevel;

        while (xp >= threshold)
        {
            level++;

            if (level == WorldPlayer.HighLevelTierStart)
                return level;

            threshold = (threshold * multiplier) >> 4;
        }

        return level;
    }

    /// <summary>Computes total XP required to reach the next level for <paramref name="currentLevel"/>.</summary>
    public static uint GetNextLevelXpThreshold(ClassDef classDef, int currentLevel)
    {
        uint threshold = classDef.BaseXp;

        for (var lvl = 0; lvl < currentLevel; lvl++)
        {
            var mul = lvl < WorldPlayer.HighLevelTierStart
                ? WorldPlayer.LowLevelThresholdMul
                : WorldPlayer.HighLevelThresholdMul;
            threshold = (threshold * mul) >> 4;
        }

        return threshold;
    }

    /// <summary>Rolls a single class hit die clamped to at least 1.</summary>
    public static int RollHitDie(ArenaRng rng, ClassDef classDef)
    {
        var rolled = rng.RollCappedDice(classDef.HitDie);
        return rolled < 1 ? 1 : rolled;
    }

    /// <summary>Rolls total HP for a leveled NPC or actor across <c>level + 1</c> hit dice plus 25.</summary>
    public static int RollLevelHitPoints(ArenaRng rng, ClassDef classDef, int level)
    {
        var diceCount = Math.Max(0, level) + 1;
        ushort sum = 0;

        for (var i = 0; i < diceCount; i++)
            sum = (ushort)(sum + (ushort)RollHitDie(rng, classDef));

        return (ushort)(sum + WorldPlayer.StartingHpBonus);
    }

    /// <summary>Rolls bonus attribute points for <paramref name="levelsGained"/> (3..6 per level).</summary>
    public static int RollLevelUpBonusPoints(ArenaRng rng, int levelsGained) =>
        RollLevelUpBonusPoints(rng, levelsGained, false);

    /// <summary>Rolls bonus attribute points for <paramref name="levelsGained"/> (or 50 on finale).</summary>
    public static int RollLevelUpBonusPoints(ArenaRng rng, int levelsGained, bool isFinale)
    {
        if (isFinale)
            return WorldPlayer.FinaleBonusPoints;

        if (levelsGained <= 0)
            return 0;

        ushort total = 0;

        for (var i = 0; i < levelsGained; i++)
            total = (ushort)(total + (ushort)(rng.RollExclusive(4) + WorldPlayer.LevelUpBonusMin));

        return total;
    }

    /// <summary>Computes remaining percentage headroom across 8 percentage attributes, stopping once sum reaches 256.</summary>
    public static int ComputeAttributeRoom(ReadOnlySpan<int> percentAttrs)
    {
        ushort room = 0;
        var count = Math.Min(WorldPlayer.AttributeCount, percentAttrs.Length);

        for (var i = 0; i < count; i++)
        {
            var deficit = (byte)(100 - percentAttrs[i]);
            room = (ushort)(room + deficit);

            if ((room >> 8) != 0)
                break;
        }

        return room;
    }

    /// <summary>Calculates starting current and maximum spell points from class and Intelligence percentage.</summary>
    public static (int Current, int Max) ComputeStartingSpellPoints(ClassDef classDef, int intelPercent)
    {
        var intel = Math.Max(0, intelPercent);
        var current = 0;

        if (classDef.CanCastMagic && classDef.ClassId != WorldPlayer.ClassByteSorcerer)
        {
            current = intel;

            if (classDef.ClassId != WorldPlayer.ClassByteBard)
            {
                if (classDef.SpellPointsKind == 2)
                    current += intel;
                else
                {
                    if (classDef.SpellPointsKind != 0)
                        current += intel >> 2;

                    current += intel >> 1;
                }
            }
        }

        var max = classDef.ClassId == WorldPlayer.ClassByteSorcerer ? intel * 3 : current;
        return (current, max);
    }

    /// <summary>Calculates maximum spell points for <paramref name="classDef"/> and Intelligence percentage.</summary>
    public static int ComputeMaxSpellPoints(ClassDef classDef, int intelPercent) =>
        ComputeStartingSpellPoints(classDef, intelPercent).Max;

    /// <summary>Advances past <paramref name="count"/> NUL-terminated strings in <paramref name="buffer"/>.</summary>
    public static int SkipNullStrings(ReadOnlySpan<byte> buffer, int count)
    {
        var cursor = 0;

        for (var i = 0; i < count && cursor < buffer.Length; i++)
        {
            while (cursor < buffer.Length)
            {
                if (buffer[cursor++] == 0)
                    break;
            }
        }

        return cursor;
    }

    /// <summary>Resolves a creature or character class display name from <paramref name="catalog"/>.</summary>
    public static string ResolveClassOrCreatureName(
        ExeDataCatalog catalog,
        bool isCreature,
        byte raceOrCreatureKind,
        byte classByte)
    {
        if (isCreature)
        {
            var names = catalog.Tables.Text.CreatureNames;
            return raceOrCreatureKind < names.Length ? names[raceOrCreatureKind] : string.Empty;
        }

        var classIdx = classByte & 0x1F;
        return (uint)classIdx < (uint)catalog.Characters.Classes.Count
            ? catalog.Characters.Classes[classIdx].Name
            : string.Empty;
    }
}
