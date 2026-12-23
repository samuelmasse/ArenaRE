namespace ArenaRE;

/// <summary>Pure 14x85 encounter matrix selection, folded target-level rolling, and daytime ambush filter rules.</summary>
public static class LevelEncounterRules
{
    /// <summary>Maximum capped encounter level used for matrix rolls.</summary>
    public const int EncounterMaxCappedLevel = 20;

    /// <summary>Returns whether a wall-plane tile word represents a city building square.</summary>
    public static bool IsBuildingWallSquare(ushort wallWord) =>
        (short)wallWord > 0 && (wallWord >> 8) != (wallWord & 0xFF);

    /// <summary>Returns whether <paramref name="creatureType"/> is blocked from daytime quest ambushes.</summary>
    public static bool IsCreatureBlockedInDaytime(byte[] dayExcludedCreatures, byte creatureType)
    {
        for (var i = 0; i < dayExcludedCreatures.Length; i++)
        {
            if (dayExcludedCreatures[i] == 0)
                return false;

            if (dayExcludedCreatures[i] == creatureType)
                return true;
        }

        return false;
    }

    /// <summary>Rolls a folded encounter matrix target level for the clock encounter roller.</summary>
    public static byte RollEncounterTargetLevel(ArenaRng rng, int effectiveLevel, int playerLevel, bool mainQuestEncounter)
    {
        var cappedLevel = Math.Min(effectiveLevel + 1, EncounterMaxCappedLevel);
        var bound = rng.RollExclusive(4) + cappedLevel;
        var chosen = 0;

        for (var guard = 0; guard < 128; guard++)
        {
            var rolled = rng.RollCappedDice(bound << 1);
            chosen = rolled > bound ? bound - (rolled - bound) : rolled;
            var half = bound >> 1;

            if (chosen >= half)
                break;

            bound = half + half;
        }

        if (chosen == 0)
            chosen = 1;

        if (playerLevel == 0 && chosen >= 2)
            chosen = rng.RollExclusive(3);

        if (mainQuestEncounter && (byte)(chosen & 0xFF) < playerLevel)
            chosen = (byte)(playerLevel - rng.RollExclusive(3));

        return (byte)(chosen & 0xFF);
    }

    /// <summary>
    /// Picks a matching column index in <paramref name="matrix"/> for <paramref name="tableRow"/> and <paramref name="targetLevel"/>.
    /// </summary>
    public static int PickMatrixSlot(ArenaRng rng, byte[] matrix, int tableRow, byte targetLevel)
    {
        var rowBase = tableRow * EncounterTables.MatrixCols;
        Span<int> matched = stackalloc int[2];
        var matchedCount = 0;

        for (var idx = 0; idx < EncounterTables.MatrixCols && rowBase + idx < matrix.Length; idx++)
        {
            if (matrix[rowBase + idx] != targetLevel)
                continue;

            matched[matchedCount++] = idx;

            if (matchedCount == 2)
                break;
        }

        if (matchedCount == 0)
            return -1;

        var pickSlot = (rng.Next() & 1u) != 0 && matchedCount > 1 ? 1 : 0;
        return matched[pickSlot];
    }

    /// <summary>Picks a 3-byte encounter descriptor from the 14x85 encounter matrix for the AI encounter director.</summary>
    public static EncounterEntry PickDirectorEncounterEntry(
        ArenaRng rng,
        EncounterTables enc,
        int level,
        int tableRow,
        byte playerLevel,
        bool isMainQuestBoost)
    {
        var clampedRow = Math.Clamp(tableRow, 0, EncounterTables.MatrixRows - 1);
        var cappedLevel = Math.Min(Math.Max(0, level) + 1, LevelAiRules.EncounterMaxCappedLevel);
        var chosen = RollDirectorTargetLevel(rng, cappedLevel, playerLevel, isMainQuestBoost);
        var targetLevel = (byte)(chosen & 0xFF);
        var rowBase = clampedRow * EncounterTables.MatrixCols;
        var slot0 = 0;
        var slot1 = 0;
        var matched = 0;

        for (var col = 0; col < EncounterTables.MatrixCols; col++)
        {
            if (enc.EncounterLevelMatrix[rowBase + col] != targetLevel)
                continue;

            if (matched == 0)
                slot0 = col;
            else slot1 = col;

            if (++matched == 2)
                break;
        }

        if (matched == 1)
            slot1 = slot0;

        var pickedIdx = (rng.Next() & 1) != 0 ? slot1 : slot0;
        return enc.EncounterEntries[Math.Clamp(pickedIdx, 0, enc.EncounterEntries.Length - 1)];
    }

    private static int RollDirectorTargetLevel(ArenaRng rng, int cappedLevel, byte playerLevel, bool isMainQuestBoost)
    {
        var bound = rng.RollExclusive(4) + cappedLevel;
        var chosen = Math.Max(1, cappedLevel);

        for (var guard = 0; guard < 1024; guard++)
        {
            var rolled = LevelAiRules.RollFoldedDice(rng, bound, bound);
            var half = bound >> 1;

            if (rolled >= half)
            {
                chosen = rolled;
                break;
            }

            bound = half + half;
        }

        if (chosen == 0)
            chosen = 1;

        if (playerLevel == 0 && chosen >= 2)
            chosen = rng.RollExclusive(3);

        if (isMainQuestBoost && (byte)(chosen & 0xFF) < playerLevel)
        {
            var negDelta = (ushort)(0 - rng.RollExclusive(3));
            var lowByte = (byte)((negDelta & 0xFF) + playerLevel);
            chosen = (negDelta & 0xFF00) | lowByte;
        }

        return chosen;
    }
}
