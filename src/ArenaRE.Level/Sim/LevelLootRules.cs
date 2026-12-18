namespace ArenaRE;

/// <summary>Pure loot math, table lookup, pile gold/level formulas, and string formatting helpers.</summary>
public static class LevelLootRules
{
    /// <summary>Maximum number of 28-byte classic floor pile save records (200).</summary>
    public const int MaxDosFloorPiles = 200;

    /// <summary>Total byte length of the classic floor pile save block (200 × 28 = 5600 bytes).</summary>
    public const int DosFloorPilesBytes = MaxDosFloorPiles * DosFloorPileRecord.DosRecordBytes;

    /// <summary>Maximum items merged into a single floor loot container before opening a new pile.</summary>
    public const int MaxItemsPerPile = WorldPlayer.InventorySlotCount;

    /// <summary>Fixed item level forced by floor pile equipment generators.</summary>
    public const byte PileEquipmentLevel = 16;

    /// <summary>Minimum loot level required for Kind-1 attribute accessories.</summary>
    public const byte MinMagicShopLevel = 7;

    /// <summary>Level override applied when a specific weapon or armor type is forced.</summary>
    public const byte ForcedLevelOverride = 20;

    /// <summary>Number of Staff of Chaos pieces required before triggering the endgame sequence.</summary>
    public const byte StaffFinalPieceCount = 8;

    /// <summary>Per-level XP multiplier awarded on Staff of Chaos piece completion.</summary>
    public const ushort StaffPieceXpStep = 1000;

    /// <summary>Maximum XP awarded on Staff of Chaos piece completion.</summary>
    public const ushort MaxStaffPieceXp = 65000;

    /// <summary>First-time archive text base ID for Staff of Chaos pieces.</summary>
    public const ushort StaffTextBaseFirst = 0x0553;

    /// <summary>Repeat/completed archive text base ID for Staff of Chaos pieces.</summary>
    public const ushort StaffTextBaseRepeat = 0x055B;

    /// <summary>Endgame epilogue house archive text ID.</summary>
    public const ushort StaffEndHouseTextId = 0x0579;

    /// <summary>Mask selecting the magic-only pile flat slot 3.</summary>
    public const uint PileRollsMagicOnlyMask = 0x0100_0000u;

    /// <summary>Sentinel byte indicating no forced item or sub-kind.</summary>
    public const byte NoForcedByte = 0xFF;

    /// <summary>Sentinel word indicating no forced item type.</summary>
    public const ushort NoForcedWord = 0xFFFF;

    /// <summary>Number of base weapon types.</summary>
    public const int WeaponTypeCount = 18;

    /// <summary>Number of base armor and shield types.</summary>
    public const int ArmorTypeCount = 11;

    /// <summary>Number of enchantment suffix entries.</summary>
    public const int EnchantCount = 14;

    /// <summary>Number of base potion types.</summary>
    public const int PotionTypeCount = 15;

    /// <summary>Number of named dungeon key prefixes.</summary>
    public const int KeyNameCount = 12;

    /// <summary>Base byte offset used to encode taken pile spot indices.</summary>
    public const byte TakenSpotBaseCode = 0x64;

    /// <summary>Table handler code for generic building item level rolls.</summary>
    public const ushort HandlerPileLevelBuildingOther = 0x03D5;

    /// <summary>Table handler code for noble house item level rolls.</summary>
    public const ushort HandlerPileLevelBuildingKind3 = 0x03E1;

    /// <summary>Table handler code for fixed climate-indexed item levels.</summary>
    public const ushort HandlerPileLevelByClimate = 0x03ED;

    /// <summary>Table handler code for outdoor and dungeon item levels.</summary>
    public const ushort HandlerPileLevelOutdoors = 0x0405;

    /// <summary>Table handler code for crypt and tower item levels.</summary>
    public const ushort HandlerPileLevelPalace = 0x0411;

    /// <summary>Table handler code for small pile gold rolls.</summary>
    public const ushort HandlerPileGoldSmall = 0x052A;

    /// <summary>Table handler code for fixed climate-indexed royal treasury gold.</summary>
    public const ushort HandlerPileGoldByClimate = 0x0546;

    /// <summary>Table handler code for medium pile gold rolls.</summary>
    public const ushort HandlerPileGoldMedium = 0x0555;

    /// <summary>Table handler code for dungeon pile gold rolls.</summary>
    public const ushort HandlerPileGoldDungeon = 0x0561;

    /// <summary>Table handler code for palace and special pile gold rolls.</summary>
    public const ushort HandlerPileGoldPalace = 0x0573;

    /// <summary>Rolls a uniform percentage in 1..100.</summary>
    public static ushort RollD100(ArenaRng rng) => rng.Range(1, 101);

    /// <summary>Sets gold to 15 gp if <paramref name="record"/> has no gold, no name, and zero item price.</summary>
    public static void FixEmptyPileGold(ref DosFloorPileRecord record)
    {
        if (record.Gold == DosFloorPileRecord.NoGoldSentinel
            && record.NameIndex == DosFloorPileRecord.NoNameSentinel
            && record.Item.Value == 0)
        {
            record.Gold = DosFloorPileRecord.DefaultEmptyGold;
        }
    }

    /// <summary>Computes the maximum treasure piles spawned on a level (<c>max(1, spotsCount * 50 / 100)</c>).</summary>
    public static int ComputeLevelPileLimit(int spotsCount)
    {
        var limit = (spotsCount * 50) / 100;
        return limit <= 0 ? 1 : limit;
    }

    /// <summary>Small pile gold roll (halves in climate 2 with odd-drop carry flag).</summary>
    public static ushort PileGoldSmall(byte climate, ArenaRng rng, out bool dropped)
    {
        var rolled = rng.Range(2, 11);

        if (climate == 2)
        {
            dropped = (rolled & 1) != 0;
            return (ushort)(rolled >> 1);
        }

        dropped = false;
        return (ushort)(rolled + rolled);
    }

    /// <summary>Medium pile gold roll (<c>PileGoldSmall * 10</c> with 16-bit overflow carry flag).</summary>
    public static ushort PileGoldMedium(byte climate, ArenaRng rng, out bool dropped)
    {
        var baseGold = PileGoldSmall(climate, rng, out _);
        var product = (uint)baseGold * 10u;
        dropped = product > 0xFFFFu;
        return (ushort)(product & 0xFFFFu);
    }

    /// <summary>Dungeon or palace pile gold roll (<c>level^2 + d100</c>).</summary>
    public static ushort PileGoldDungeon(byte levelNumber, ArenaRng rng, out bool dropped)
    {
        var rolled = RollD100(rng);
        var levelSq = (uint)levelNumber * levelNumber;
        var sum = (levelSq & 0xFFFFu) + rolled;
        dropped = sum > 0xFFFFu;
        return (ushort)(sum & 0xFFFFu);
    }

    /// <summary>Item level roll 1..5 for generic building interiors.</summary>
    public static byte PileLevelBuildingOther(ArenaRng rng, out ushort leftoverForced)
    {
        leftoverForced = 5;
        return (byte)(rng.Range(1, 6) & 0xFF);
    }

    /// <summary>Item level roll 2..10 for noble houses.</summary>
    public static byte PileLevelBuildingKind3(ArenaRng rng, out ushort leftoverForced)
    {
        leftoverForced = 9;
        return (byte)(rng.Range(2, 11) & 0xFF);
    }

    /// <summary>Fixed item level by climate (0 -&gt; 16, 1 -&gt; 14, else 12).</summary>
    public static byte PileLevelByClimate(byte climate) => climate switch
    {
        0 => 16,
        1 => 14,
        _ => 12,
    };

    /// <summary>Item level for dungeons and outdoors (<c>(level + 1) * 5</c>).</summary>
    public static byte PileLevelOutdoors(byte levelNumber) => (byte)(((levelNumber + 1) * 5) & 0xFF);

    /// <summary>Item level for crypts and towers (<c>level * 3</c>).</summary>
    public static byte PileLevelPalace(byte levelNumber) => (byte)((levelNumber * 3) & 0xFF);

    /// <summary>Rejection-samples an index in <c>0..count-1</c> whose minimum level is at most <paramref name="maxLevel"/>.</summary>
    public static bool TryRollAllowedIndex(byte[] minLevels, int count, byte maxLevel, ArenaRng rng, out int picked)
    {
        picked = 0;

        if (!AnyMinLevelAllowed(minLevels, count, maxLevel))
            return false;

        var cycle = new LootRngCycleDetector(rng);

        while (true)
        {
            var idx = rng.Range(0, count);

            if (maxLevel >= minLevels[idx])
            {
                picked = idx;
                return true;
            }

            if (cycle.CheckCycled(rng))
                return false;
        }
    }

    /// <summary>Returns the first index whose threshold strictly exceeds <paramref name="value"/>, or <c>-1</c>.</summary>
    public static int FindStrictThresholdIndex(byte[] thresholds, byte value)
    {
        for (var i = 0; i < thresholds.Length; i++)
        {
            if (value < thresholds[i])
                return i;
        }

        return -1;
    }

    /// <summary>Counts leading threshold entries less than or equal to <paramref name="rolled"/>.</summary>
    public static int CountThresholdSteps(byte[] table, int count, byte rolled)
    {
        var step = 0;

        while (step < count && step < table.Length && rolled >= table[step])
            step++;

        return step;
    }

    /// <summary>Returns whether any entry in <paramref name="table"/> has a minimum level at most <paramref name="level"/>.</summary>
    public static bool AnyMinLevelAllowed(byte[] table, int count, byte level)
    {
        var limit = Math.Min(count, table.Length);

        for (var i = 0; i < limit; i++)
        {
            if (table[i] <= level)
                return true;
        }

        return false;
    }

    /// <summary>Scans a 0xFF-terminated equipment list starting at <paramref name="listOffset"/> with optional spell overlay.</summary>
    public static bool ByteInDataList(byte[] dataSegmentBytes, byte[]? spellsOverlay, ushort listOffset, byte target)
    {
        var cursor = listOffset;

        for (var step = 0; step < 0x10000; step++)
        {
            var entry = spellsOverlay != null && cursor < spellsOverlay.Length
                ? spellsOverlay[cursor]
                : dataSegmentBytes[cursor];

            if (entry == 0xFF)
                return false;

            if (entry == target)
                return true;

            cursor = (ushort)((cursor + 1) & 0xFFFF);
        }

        return false;
    }

    /// <summary>Returns the armor minimum-level table for the specified plain armor kind.</summary>
    public static byte[] GetArmorMinLevelsForKind(byte armorKind, in ItemTables items) => armorKind switch
    {
        InventoryItem.ArmorKindPlate => items.ArmorPlateMinLevels,
        InventoryItem.ArmorKindChain => items.ArmorChainMinLevels,
        _ => items.ArmorLeatherMinLevels,
    };

    /// <summary>Returns the base gold price for armor type <paramref name="armorType"/> and kind <paramref name="armorKind"/>.</summary>
    public static uint GetArmorBasePrice(int armorType, byte armorKind, in ItemTables items)
    {
        var idx = Math.Clamp(armorType, 0, ArmorTypeCount - 1);
        var table = armorKind switch
        {
            InventoryItem.ArmorKindPlate => items.ArmorPlatePrices,
            InventoryItem.ArmorKindChain => items.ArmorChainPrices,
            _ => items.ArmorLeatherPrices,
        };
        return table[idx];
    }

    /// <summary>Returns the base condition/weight word for <paramref name="armorIdx"/> and <paramref name="armorKind"/>.</summary>
    public static ushort GetArmorConditionWord(int armorIdx, byte armorKind, in ItemTables items)
    {
        var table = armorKind switch
        {
            InventoryItem.ArmorKindPlate => items.ArmorPlateConditions,
            InventoryItem.ArmorKindChain => items.ArmorChainConditions,
            _ => items.ArmorLeatherConditions,
        };
        return table[armorIdx];
    }

    /// <summary>Returns the signed material bonus encoded as an unsigned byte.</summary>
    public static byte GetMaterialBonusByte(byte material, in ItemTables items)
    {
        var idx = Math.Clamp((int)material, 0, 7);
        return (byte)(items.MaterialBonuses[idx] & 0xFF);
    }

    /// <summary>Replaces the first <c>%s</c> token in <paramref name="fmt"/> with <paramref name="value"/>.</summary>
    public static string FormatSingleStringPrintf(string fmt, string value)
    {
        var idx = fmt.IndexOf("%s", StringComparison.Ordinal);
        return idx >= 0 ? string.Concat(fmt.AsSpan(0, idx), value, fmt.AsSpan(idx + 2)) : fmt;
    }

    /// <summary>Replaces the first <c>%u</c> or <c>%d</c> token in <paramref name="fmt"/> with <paramref name="value"/>.</summary>
    public static string FormatSingleUintPrintf(string fmt, uint value)
    {
        var text = value.ToString(CultureInfo.InvariantCulture);
        var idx = fmt.IndexOf("%u", StringComparison.Ordinal);

        if (idx < 0)
            idx = fmt.IndexOf("%d", StringComparison.Ordinal);

        return idx >= 0 ? string.Concat(fmt.AsSpan(0, idx), text, fmt.AsSpan(idx + 2)) : fmt;
    }
}
