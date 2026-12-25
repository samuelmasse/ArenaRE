namespace ArenaRE;

/// <summary>Generates random potions and magical accessories (Kinds 0, 1, and 2) from executable shop tables.</summary>
[Level]
public class LevelLootAccessoryRoller(AppArenaContent content, WorldSession session)
{
    private const byte PotionStackFlags = 0b0100_1101;

    /// <summary>Generates a random potion stack from the loaded executable tables.</summary>
    public InventoryItem RollPotion(ArenaRng rng)
    {
        var potionType = (byte)rng.Range(0, LevelLootRules.PotionTypeCount);
        var tables = content.Catalog.Tables;

        return new()
        {
            RawType = potionType,
            DosFlags = PotionStackFlags,
            Value = tables.Items.PotionPrices[potionType],
            Enchant = new()
            {
                Payload = tables.Magic.PotionSpellIds[potionType],
                TargetAttr = InventoryItem.EnchantAttrNone,
            },
        };
    }

    /// <summary>Rolls a Kind-0, Kind-1, or Kind-2 magic accessory eligible for <paramref name="level"/>.</summary>
    public bool TryRollMagicItem(byte level, byte forcedSubKind, ArenaRng rng, out InventoryItem item, out bool created)
    {
        session.State.Carryover.RestRegenKind = forcedSubKind;
        item = default;
        created = false;
        var kind = rng.RollExclusive(3);
        DosMagicTemplate tmpl = default;

        if (kind == 0)
        {
            if (!TryRollMagicKind0(ref tmpl, level, forcedSubKind, rng))
                return false;

            created = true;
        }
        else if (kind == 1)
        {
            if (!TryRollMagicKind1(ref tmpl, level, forcedSubKind, rng, out created))
                return false;
        }
        else
        {
            if (!TryRollMagicKind2(ref tmpl, rng))
                return false;

            created = true;
        }

        if (created)
            item = BuildMagicItemRecord(tmpl);

        return true;
    }

    private bool TryRollMagicKind0(ref DosMagicTemplate tmpl, byte level, byte forcedSubKind, ArenaRng rng)
    {
        tmpl.Kind = 0;
        var sh = content.Catalog.Tables.Shops;
        int subKind;

        if (forcedSubKind != LevelLootRules.NoForcedByte)
            subKind = forcedSubKind;
        else
        {
            subKind = LevelLootRules.FindStrictThresholdIndex(sh.TrinketSubKindSteps, (byte)(rng.Next() % 100u));

            if (subKind < 0)
                return false;
        }

        tmpl.SubKind = (byte)subKind;
        var variant = rng.RollExclusive(3);
        tmpl.Variant = (byte)variant;

        var minLevels = variant == 0
            ? sh.TrinketVar0MinLevels
            : variant == 1 ? sh.TrinketVar1MinLevels : sh.TrinketVar2MinLevels;
        var spells = variant == 0
            ? sh.TrinketVar0Spells
            : variant == 1 ? sh.TrinketVar1Spells : sh.TrinketVar2Spells;
        var unitPrices = variant == 0
            ? sh.TrinketVar0UnitPrices
            : variant == 1 ? sh.TrinketVar1UnitPrices : sh.TrinketVar2UnitPrices;

        if (!LevelLootRules.TryRollAllowedIndex(minLevels, minLevels.Length, level, rng, out var itemType))
            return false;

        tmpl.ItemType = (byte)itemType;
        tmpl.Spell2Value = spells[itemType];
        tmpl.Spell1Attr = InventoryItem.EnchantAttrNone;

        var clampedSub = Math.Clamp(subKind, 0, 3);
        var charges = rng.Range(sh.TrinketValueRanges[clampedSub * 2], sh.TrinketValueRanges[clampedSub * 2 + 1]);
        tmpl.RolledValue = (byte)charges;
        tmpl.Price = (uint)sh.TrinketBasePrices[clampedSub] + (ushort)(charges * unitPrices[itemType]);
        return true;
    }

    private bool TryRollMagicKind1(
        ref DosMagicTemplate tmpl, byte level, byte forcedSubKind, ArenaRng rng, out bool created)
    {
        created = false;

        if (level < LevelLootRules.MinMagicShopLevel)
            return true;

        tmpl.Kind = 1;
        var sh = content.Catalog.Tables.Shops;
        int subKind;

        if (forcedSubKind != LevelLootRules.NoForcedByte)
            subKind = forcedSubKind;
        else
        {
            subKind = LevelLootRules.FindStrictThresholdIndex(sh.Kind1SubKindSteps, (byte)(rng.Next() % 100u));

            if (subKind < 0)
                return false;
        }

        tmpl.SubKind = (byte)subKind;

        if (!LevelLootRules.TryRollAllowedIndex(sh.Kind1MinLevels, 8, level, rng, out var itemType))
            return false;

        tmpl.ItemType = (byte)itemType;
        var spell = sh.Kind1Spells[itemType];

        if (spell == LevelLootRules.NoForcedByte)
            tmpl.Spell1Attr = (byte)itemType;
        else
        {
            tmpl.Spell2Value = spell;
            tmpl.Spell1Attr = InventoryItem.EnchantAttrNone;
        }

        tmpl.Price += (uint)sh.Kind1TypePrices[itemType] + sh.Kind1SubKindPrices[Math.Clamp(subKind, 0, 3)];
        created = true;
        return true;
    }

    private bool TryRollMagicKind2(ref DosMagicTemplate tmpl, ArenaRng rng)
    {
        tmpl.Kind = 2;
        tmpl.SubKind = (byte)rng.Range(0, 4);

        var sh = content.Catalog.Tables.Shops;
        var gradeRoll = (byte)rng.Range(0x4C, 0x64);
        var grade = LevelLootRules.FindStrictThresholdIndex(sh.Kind2GradeSteps, gradeRoll);

        if (grade < 0)
            return false;

        tmpl.RolledValue = (byte)grade;
        tmpl.ItemType = InventoryItem.EnchantNone;
        tmpl.Price = (ushort)(sh.Kind2GradePrices[grade] * 50u);
        return true;
    }

    private InventoryItem BuildMagicItemRecord(in DosMagicTemplate tmpl)
    {
        var flags = (byte)(InventoryItem.FlagOccupied
            | InventoryItem.FlagEnchanted
            | (InventoryItem.DosCategoryAccessory << InventoryItem.FlagCategoryShift));
        var item = new InventoryItem
        {
            RawType = tmpl.SubKind,
            Value = (tmpl.Price >> 2) * 3u,
            Durability = new() { Condition = 1, MaxCondition = 1 },
            Enchant = new() { TargetAttr = tmpl.Spell1Attr, Payload = tmpl.Spell2Value },
        };

        if (tmpl.Kind == 0)
        {
            item.Enchant.Material = tmpl.Variant;
            item.Metrics.HandsOrCharges = tmpl.RolledValue;
            item.Durability.Condition = tmpl.RolledValue;
            item.Enchant.Suffix = tmpl.ItemType;
        }
        else if (tmpl.Kind == 2)
        {
            flags |= InventoryItem.AccessoryKindArmor << InventoryItem.FlagKindShift;
            item.Enchant.Material = tmpl.RolledValue;
            item.Metrics.RatingOrMinDmg = LevelLootRules.GetMaterialBonusByte(
                (byte)(tmpl.RolledValue + 3),
                content.Catalog.Tables.Items);
            item.Enchant.Suffix = InventoryItem.EnchantNone;
        }
        else
        {
            flags |= InventoryItem.AccessoryKindAttribute << InventoryItem.FlagKindShift;
            item.Enchant.Suffix = tmpl.ItemType;
        }

        item.DosFlags = flags;
        return item;
    }
}
