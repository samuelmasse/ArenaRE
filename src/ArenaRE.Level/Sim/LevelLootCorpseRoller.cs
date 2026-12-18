namespace ArenaRE;

/// <summary>Rolls monster and NPC corpse gold, trinkets, plain equipment, and magical equipment.</summary>
[Level]
public class LevelLootCorpseRoller(
    AppArenaContent content,
    LevelLootEquipmentRoller equipmentRoller,
    LevelLootAccessoryRoller accessoryRoller)
{
    private const int CorpseEquipmentMaxTries = 20;

    private byte[]? cachedDataSpellsOverlay;
    private bool triedLoadDataSpellsOverlay;

    /// <summary>Rolls corpse gold and items for a monster or humanoid NPC.</summary>
    public bool RollCorpseLoot(CreatureDef creature, ArenaRng rng, bool isMonster, out int gold, List<InventoryItem> items)
    {
        var corpseRawClass = isMonster ? ResolveMonsterCorpseRawClass(creature.Id) : null;
        var corpseClass = corpseRawClass is { } raw ? TryGetPlayableClass(raw) : null;
        var lootFlags = RollCorpseLootFlags(creature.Id, rng);
        return DispatchCorpseLoot(creature, lootFlags, rng, corpseClass, corpseRawClass, isMonster, out gold, items);
    }

    private uint RollCorpseLootFlags(int creatureId, ArenaRng rng)
    {
        Span<byte> chances = stackalloc byte[4];
        GetCorpseLootChances(creatureId, chances);
        uint flagsMask = 0;

        for (var i = 0; i < 4; i++)
        {
            var rolled = (byte)LevelLootRules.RollD100(rng);

            if (rolled <= chances[i])
                flagsMask |= 1u << (i * 8);
        }

        return flagsMask;
    }

    private ushort RollCorpseGold(int creatureId, int creatureLevel, ArenaRng rng)
    {
        Span<byte> chances = stackalloc byte[4];
        GetCorpseLootChances(creatureId, chances);
        var rolled = rng.Range(0, 101);

        if (chances[0] > rolled)
            return 0;

        var baseGold = rng.Range(1, 11);
        return (ushort)(baseGold * (creatureLevel + 1));
    }

    private bool DispatchCorpseLoot(
        CreatureDef creature,
        uint lootFlagsMask,
        ArenaRng rng,
        ClassDef? corpseClass,
        byte? corpseRawClass,
        bool isMonster,
        out int gold,
        List<InventoryItem> items)
    {
        gold = 0;
        var itemLevel = (byte)Math.Clamp(creature.Combat.Level + 1, 1, 255);

        if (lootFlagsMask == 0)
            return false;

        if ((lootFlagsMask & 0x0000_00FFu) != 0)
            gold = RollCorpseGold(creature.Id, creature.Combat.Level, rng);

        if ((lootFlagsMask & 0x0000_FF00u) != 0 && itemLevel > 3 && RollCorpseTrinket(itemLevel, rng, out var trinket))
            items.Add(trinket);

        if ((lootFlagsMask & 0x00FF_0000u) != 0
            && RollCorpseEquipment(itemLevel, rng, corpseClass, corpseRawClass, isMonster, out var equip))
        {
            items.Add(equip);
        }

        if ((lootFlagsMask & 0xFF00_0000u) != 0
            && itemLevel > 7
            && RollCorpseMagicEquipment(rng, corpseClass, corpseRawClass, out var magicEquip))
        {
            items.Add(magicEquip);
        }

        return true;
    }

    private bool RollCorpseTrinket(byte itemLevel, ArenaRng rng, out InventoryItem item)
    {
        if (rng.Range(0, 2) != 0)
        {
            if (!accessoryRoller.TryRollMagicItem(itemLevel, LevelLootRules.NoForcedByte, rng, out item, out var created)
                || !created)
            {
                return false;
            }
        }
        else
            item = accessoryRoller.RollPotion(rng);

        item.IsUnidentified = true;
        return true;
    }

    private bool RollCorpseEquipment(
        byte itemLevel,
        ArenaRng rng,
        ClassDef? corpseClass,
        byte? corpseRawClass,
        bool isMonster,
        out InventoryItem item)
    {
        item = default;

        for (var remaining = CorpseEquipmentMaxTries; remaining > 0; remaining--)
        {
            if (rng.Range(0, 2) == 0)
            {
                if (!isMonster && corpseClass is { MinArmorKind: >= 3 })
                    continue;

                if (!equipmentRoller.TryGenerateLootArmor(
                    itemLevel, LevelLootRules.NoForcedByte, LevelLootRules.NoForcedByte, rng, out item))
                {
                    return false;
                }
            }
            else if (!equipmentRoller.TryGenerateLootWeapon(itemLevel, LevelLootRules.NoForcedByte, rng, out item))
                return false;

            if (!equipmentRoller.ScaleLootCondition(ref item, rng))
                return false;

            if (CanCorpseClassEquip(corpseClass, corpseRawClass, item) || remaining == 1)
                return true;
        }

        return false;
    }

    private bool RollCorpseMagicEquipment(
        ArenaRng rng, ClassDef? corpseClass, byte? corpseRawClass, out InventoryItem item)
    {
        item = default;

        for (var attempt = 0; attempt < CorpseEquipmentMaxTries; attempt++)
        {
            if (rng.Range(0, 2) != 0)
            {
                if (!equipmentRoller.TryGenerateLootMagicWeapon(
                    LevelLootRules.PileEquipmentLevel, LevelLootRules.NoForcedWord, rng, out item))
                {
                    return false;
                }
            }
            else if (!equipmentRoller.TryGenerateLootMagicArmor(
                LevelLootRules.PileEquipmentLevel, LevelLootRules.NoForcedWord, rng, out item))
            {
                return false;
            }

            item.IsUnidentified = true;

            if (CanCorpseClassEquip(corpseClass, corpseRawClass, item))
                return true;
        }

        return false;
    }

    private byte? ResolveMonsterCorpseRawClass(int creatureTypeId) =>
        content.IsLoaded ? ArenaCreatureRules.GetMonsterClassOverride(content.Catalog.Tables, creatureTypeId) : null;

    private ClassDef? TryGetPlayableClass(byte rawClass)
    {
        if (!content.IsLoaded)
            return null;

        var classes = content.Catalog.Characters.Classes;
        return rawClass < classes.Count ? classes[rawClass] : null;
    }

    private byte[]? GetDataSpellsOverlay()
    {
        if (!triedLoadDataSpellsOverlay)
        {
            triedLoadDataSpellsOverlay = true;

            if (content.IsLoaded && content.Archive.TryReadAllBytes("SPELLSG.65", out var bytes))
                cachedDataSpellsOverlay = bytes;
        }

        return cachedDataSpellsOverlay;
    }

    private bool CanCorpseClassEquip(ClassDef? corpseClass, byte? corpseRawClass, InventoryItem item)
    {
        if (corpseClass != null)
            return ItemQueryRules.CanClassEquip(item, corpseClass.Value, false, out _);

        if (corpseRawClass is not { } rawClass || !content.IsLoaded)
            return true;

        if (!item.IsOccupied || item.RawType >= 0x8D || item.Durability.Condition == 0
            || item.DosCategory == InventoryItem.DosCategoryStack)
        {
            return false;
        }

        var equip = content.Catalog.Tables.Domains.LevelSim.Loot.MonsterEquip;
        var spellsOverlay = GetDataSpellsOverlay();
        var baseType = item.ResolveBaseType();

        if (item.DosCategory == InventoryItem.DosCategoryWeapon)
        {
            var listOff = rawClass < equip.WeaponListOffsets.Length ? equip.WeaponListOffsets[rawClass] : (ushort)0;
            return listOff == 0 || LevelLootRules.ByteInDataList(equip.DataSegmentBytes, spellsOverlay, listOff, (byte)(baseType & 0xFF));
        }

        if (item.DosCategory == InventoryItem.DosCategoryArmor)
        {
            if (baseType is >= 7 and <= 10)
            {
                var listOff = rawClass < equip.ShieldListOffsets.Length ? equip.ShieldListOffsets[rawClass] : (ushort)0;
                return LevelLootRules.ByteInDataList(equip.DataSegmentBytes, spellsOverlay, listOff, (byte)(baseType & 0xFF));
            }

            var minKind = rawClass < equip.MinArmorKinds.Length ? equip.MinArmorKinds[rawClass] : (byte)0;
            return item.ArmorKind >= minKind;
        }

        return true;
    }

    private void GetCorpseLootChances(int creatureId, Span<byte> dst4)
    {
        var offset = creatureId << 2;
        var extended = content.Catalog.Tables.Domains.LevelSim.Loot.CorpseLootChancesExtended;

        if (offset >= 0 && offset + 4 <= extended.Length)
        {
            extended.AsSpan(offset, 4).CopyTo(dst4);
            return;
        }

        var tbl = content.Catalog.Tables.Encounters.CorpseLootChances;

        if (offset >= 0 && offset + 4 <= tbl.Length)
        {
            tbl.AsSpan(offset, 4).CopyTo(dst4);
            return;
        }

        var def = ArenaCreatureCatalog.GetCreature(creatureId);
        dst4[0] = (byte)Math.Clamp(def.Loot.GoldPct, 0, 100);
        dst4[1] = (byte)Math.Clamp(def.Loot.TrinketPct, 0, 100);
        dst4[2] = (byte)Math.Clamp(def.Loot.EquipPct, 0, 100);
        dst4[3] = (byte)Math.Clamp(def.Loot.MagicPct, 0, 100);
    }
}
