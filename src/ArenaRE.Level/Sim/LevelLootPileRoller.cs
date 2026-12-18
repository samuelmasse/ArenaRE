namespace ArenaRE;

/// <summary>Rolls treasure pile drop masks, gold curves, item levels, and floor container contents.</summary>
[Level]
public class LevelLootPileRoller(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelLootEquipmentRoller equipmentRoller,
    LevelLootAccessoryRoller accessoryRoller)
{
    private const ushort FlagLevelWilderness = 0b0000_0010_0000_0000;
    private const ushort FlagMapOutdoors = 0b0000_0000_0000_0100;

    /// <summary>Determines the location place category for the active map and geography state.</summary>
    public PilePlaceKind DeterminePilePlaceKind()
    {
        if ((session.State.Save.Meta.SavedLevelFlags & FlagLevelWilderness) != 0
            || grid.Meta.AreaKind == ArenaAreaKind.Wilderness)
        {
            return PilePlaceKind.Wilderness;
        }

        if ((session.State.Save.Meta.SavedMapFlags & FlagMapOutdoors) != 0
            || grid.Meta.AreaKind != ArenaAreaKind.Interior)
        {
            return PilePlaceKind.Outdoors;
        }

        return session.Geography.Place.BuildingKind switch
        {
            WorldGeography.BuildingKindPalace => PilePlaceKind.BuildingKind1,
            WorldGeography.BuildingKindNobleHouse => PilePlaceKind.BuildingKind3,
            WorldGeography.BuildingKindCrypt or WorldGeography.BuildingKindTower => PilePlaceKind.PalaceOrSpecial,
            _ => PilePlaceKind.BuildingOther,
        };
    }

    /// <summary>Rolls four d100 checks against the place pile-chance table and returns packed roll flags.</summary>
    public uint RollPileTreasureKinds(PilePlaceKind placeKind, ArenaRng rng)
    {
        var chances = content.Catalog.Tables.Domains.LevelSim.Loot.PileTables.PileChances;
        var baseOffset = (int)placeKind * 4;
        uint rollsMask = 0;

        for (var i = 0; i < 4; i++)
        {
            var rolled = (byte)LevelLootRules.RollD100(rng);
            var threshold = (uint)(baseOffset + i) < (uint)chances.Length ? chances[baseOffset + i] : (byte)0;

            if (rolled <= threshold)
                rollsMask |= 1u << (i * 8);
        }

        return rollsMask;
    }

    /// <summary>Lazily rolls contents for an unrolled map-placed container on first inspection.</summary>
    public void RollUnrolledMapPile(LootPileData pile)
    {
        pile.IsUnrolledMapPile = false;
        RollMapPileContents(pile.MapItemId, out var gold, pile.Items);
        pile.Gold = gold;
    }

    /// <summary>Rolls gold and items for a map-placed item flat (<paramref name="mapItemId"/> 2..8).</summary>
    public void RollMapPileContents(int mapItemId, out int gold, List<InventoryItem> items)
    {
        var rng = session.Rng;
        var floorLvl = (byte)session.Geography.Place.CurrentFloorLevel;
        var climate = session.Geography.Weather.ClimateCode;
        var placeKind = DeterminePilePlaceKind();
        gold = 0;

        if (mapItemId == 2)
        {
            gold = LevelLootRules.PileGoldSmall(climate, rng, out _);
            var potion = accessoryRoller.RollPotion(rng);
            potion.IsUnidentified = true;
            items.Add(potion);
            return;
        }

        if (mapItemId == 3)
        {
            var goldVal = GeneratePileGold(placeKind, climate, floorLvl, rng, out var goldDropped);

            if (!goldDropped)
                gold = goldVal;

            if (TryGeneratePilePlainEquipment(placeKind, climate, floorLvl, rng, out var equip))
                items.Add(equip);

            return;
        }

        var rollsMask = RollPileTreasureKinds(placeKind, rng);
        RollPileContentsFromMask(rollsMask, placeKind, climate, floorLvl, rng, ref gold, items);

        if (gold == 0 && items.Count == 0)
            gold = DosFloorPileRecord.DefaultEmptyGold;
    }

    /// <summary>Rolls gold and items for each active lane in <paramref name="rollsMask"/>.</summary>
    public void RollPileContentsFromMask(
        uint rollsMask,
        PilePlaceKind placeKind,
        byte climate,
        byte floorLvl,
        ArenaRng rng,
        ref int gold,
        List<InventoryItem> items)
    {
        if ((rollsMask & 0x0000_00FFu) != 0)
        {
            var rolledGold = GeneratePileGold(placeKind, climate, floorLvl, rng, out var goldDropped);

            if (!goldDropped)
                gold += rolledGold;
        }

        if ((rollsMask & 0x0000_FF00u) != 0
            && TryGeneratePilePotionOrMagic(placeKind, climate, floorLvl, rng, out var trinket, out var trinketDropped)
            && !trinketDropped)
        {
            items.Add(trinket);
        }

        if ((rollsMask & 0x00FF_0000u) != 0
            && TryGeneratePilePlainEquipment(placeKind, climate, floorLvl, rng, out var plainEquip))
        {
            items.Add(plainEquip);
        }

        if ((rollsMask & 0xFF00_0000u) != 0
            && TryGeneratePileMagicEquipment(placeKind, climate, floorLvl, rng, out var magicEquip))
        {
            items.Add(magicEquip);
        }
    }

    private ushort GeneratePileGold(
        PilePlaceKind placeKind, byte climate, byte levelNumber, ArenaRng rng, out bool dropped)
    {
        var pileTables = content.Catalog.Tables.Domains.LevelSim.Loot.PileTables;
        var tableKind = (int)placeKind;
        var handler = (uint)tableKind < (uint)pileTables.GoldRoutineHandlers.Length
            ? pileTables.GoldRoutineHandlers[tableKind]
            : (ushort)0;

        switch (handler)
        {
            case LevelLootRules.HandlerPileGoldSmall:
                return LevelLootRules.PileGoldSmall(climate, rng, out dropped);
            case LevelLootRules.HandlerPileGoldByClimate:
                dropped = false;
                return climate < pileTables.GoldByClimate.Length
                    ? pileTables.GoldByClimate[climate]
                    : pileTables.GoldByClimate[0];
            case LevelLootRules.HandlerPileGoldMedium:
                return LevelLootRules.PileGoldMedium(climate, rng, out dropped);
            case LevelLootRules.HandlerPileGoldDungeon:
            case LevelLootRules.HandlerPileGoldPalace:
                return LevelLootRules.PileGoldDungeon(levelNumber, rng, out dropped);
            case LevelLootRules.HandlerPileLevelBuildingOther:
                dropped = false;
                return LevelLootRules.PileLevelBuildingOther(rng, out _);
            default:
                dropped = true;
                return 0;
        }
    }

    private bool TryGeneratePilePotionOrMagic(
        PilePlaceKind placeKind,
        byte climate,
        byte levelNumber,
        ArenaRng rng,
        out InventoryItem item,
        out bool dropped)
    {
        item = default;
        dropped = false;

        if (!TryDispatchPileLevel(placeKind, climate, levelNumber, rng, out var rolledLevel, out _))
            return false;

        if ((rng.Seed & 1u) == 0)
            item = accessoryRoller.RollPotion(rng);
        else
        {
            if (rolledLevel < 3)
            {
                dropped = true;
                return true;
            }

            if (!accessoryRoller.TryRollMagicItem(rolledLevel, LevelLootRules.NoForcedByte, rng, out item, out var created))
                return false;

            if (!created)
            {
                dropped = true;
                return true;
            }
        }

        item.IsUnidentified = true;
        return true;
    }

    private bool TryGeneratePilePlainEquipment(
        PilePlaceKind placeKind, byte climate, byte levelNumber, ArenaRng rng, out InventoryItem item)
    {
        item = default;

        if (!TryDispatchPileLevel(placeKind, climate, levelNumber, rng, out _, out _))
            return false;

        var coin = rng.Next();

        if ((coin & 1) == 0)
        {
            if (!equipmentRoller.TryGenerateLootArmor(
                LevelLootRules.PileEquipmentLevel, LevelLootRules.NoForcedByte, LevelLootRules.NoForcedByte, rng, out item))
            {
                return false;
            }
        }
        else if (!equipmentRoller.TryGenerateLootWeapon(
            LevelLootRules.PileEquipmentLevel, LevelLootRules.NoForcedByte, rng, out item))
        {
            return false;
        }

        var pileTables = content.Catalog.Tables.Domains.LevelSim.Loot.PileTables;
        var tableKind = (int)placeKind;
        var fineFlag = (uint)tableKind < (uint)pileTables.PileFineFlags.Length ? pileTables.PileFineFlags[tableKind] : (byte)0;
        var shareIdx = fineFlag != 0 ? Math.Min(2, (int)rng.Range(1, 4)) : rng.Range(0, 3);
        var sharePct = (uint)((uint)shareIdx < (uint)pileTables.PileConditionShares.Length
            ? pileTables.PileConditionShares[shareIdx]
            : 100);
        var scaledQuotient = (sharePct * item.Durability.MaxCondition) / 100u;

        if (scaledQuotient > 0xFFFFu)
            return false;

        item.Durability.Condition = scaledQuotient == 0 ? (ushort)1 : (ushort)scaledQuotient;
        return true;
    }

    private bool TryGeneratePileMagicEquipment(
        PilePlaceKind placeKind, byte climate, byte levelNumber, ArenaRng rng, out InventoryItem item)
    {
        item = default;

        if (!TryDispatchPileLevel(placeKind, climate, levelNumber, rng, out _, out var leftoverForced))
            return false;

        var coin = rng.Next();

        if ((coin & 1) != 0)
        {
            if (!equipmentRoller.TryGenerateLootMagicWeapon(LevelLootRules.PileEquipmentLevel, leftoverForced, rng, out item))
                return false;
        }
        else if (!equipmentRoller.TryGenerateLootMagicArmor(LevelLootRules.PileEquipmentLevel, leftoverForced, rng, out item))
            return false;

        if (item.Enchant.Suffix != InventoryItem.EnchantNone)
            item.IsUnidentified = true;

        return true;
    }

    private bool TryDispatchPileLevel(
        PilePlaceKind placeKind,
        byte climate,
        byte levelNumber,
        ArenaRng rng,
        out byte level,
        out ushort leftoverForced)
    {
        level = 0;
        leftoverForced = 0;
        var handlers = content.Catalog.Tables.Domains.LevelSim.Loot.PileTables.LevelRoutineHandlers;
        var tableKind = (int)placeKind;
        var handler = (uint)tableKind < (uint)handlers.Length ? handlers[tableKind] : (ushort)0;

        switch (handler)
        {
            case LevelLootRules.HandlerPileLevelBuildingOther:
                level = LevelLootRules.PileLevelBuildingOther(rng, out leftoverForced);
                return true;
            case LevelLootRules.HandlerPileLevelBuildingKind3:
                level = LevelLootRules.PileLevelBuildingKind3(rng, out leftoverForced);
                return true;
            case LevelLootRules.HandlerPileLevelByClimate:
                level = LevelLootRules.PileLevelByClimate(climate);
                leftoverForced = (ushort)(tableKind * 2);
                return true;
            case LevelLootRules.HandlerPileLevelOutdoors:
                level = LevelLootRules.PileLevelOutdoors(levelNumber);
                leftoverForced = 5;
                return true;
            case LevelLootRules.HandlerPileLevelPalace:
                level = LevelLootRules.PileLevelPalace(levelNumber);
                leftoverForced = 3;
                return true;
            default:
                return false;
        }
    }
}
