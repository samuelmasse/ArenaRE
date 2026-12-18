namespace ArenaRE;

/// <summary>Factory functions constructing magical accessories (Kinds 0..2) and the 16 unique quest artifacts.</summary>
public static class ItemMagicFactory
{
    /// <summary>Creates a Kind-0 spell-casting magic trinket (Mark, Crystal, Bracers, or Ring).</summary>
    public static InventoryItem CreateMagicTrinketKind0(
        byte subKind,
        byte variant,
        byte spellTableIndex,
        byte charges,
        ExeGameTables tables)
    {
        var sub = (byte)(subKind & 0x03);
        var varId = (byte)Math.Clamp((int)variant, 0, 2);
        var sh = tables.Shops;
        var spells = varId switch
        {
            0 => sh.TrinketVar0Spells,
            1 => sh.TrinketVar1Spells,
            _ => sh.TrinketVar2Spells,
        };
        var units = varId switch
        {
            0 => sh.TrinketVar0UnitPrices,
            1 => sh.TrinketVar1UnitPrices,
            _ => sh.TrinketVar2UnitPrices,
        };

        uint tmplPrice = sh.TrinketBasePrices[sub];
        var spellId = spellTableIndex < spells.Length ? spells[spellTableIndex] : (byte)0;

        if (spellTableIndex < units.Length)
            tmplPrice += (ushort)(charges * units[spellTableIndex]);

        return new()
        {
            RawType = sub,
            DosFlags = ItemFactory.BuildFlags(InventoryItem.DosCategoryAccessory, InventoryItem.AccessoryKindSpell, true, false, false),
            Value = (tmplPrice >> 2) * 3u,
            Metrics = new() { HandsOrCharges = charges },
            Durability = new() { Condition = charges, MaxCondition = 1 },
            Enchant = new()
            {
                Suffix = spellTableIndex,
                Material = varId,
                Payload = spellId,
                TargetAttr = InventoryItem.EnchantAttrNone,
            },
        };
    }

    /// <summary>Creates a Kind-1 attribute-enhancing magic accessory (Bracelet, Belt, Torc, or Amulet).</summary>
    public static InventoryItem CreateMagicAccessoryKind1(byte subKind, byte attrOrTypeIndex, ExeGameTables tables)
    {
        var sub = (byte)(subKind & 0x03);
        var typeIdx = (byte)(attrOrTypeIndex & 0x07);
        var sh = tables.Shops;

        var enchAttr = typeIdx;
        byte enchValue = 0;
        var spell = sh.Kind1Spells[typeIdx];

        if (spell != InventoryItem.EnchantNone)
        {
            enchValue = spell;
            enchAttr = InventoryItem.EnchantAttrNone;
        }

        var tmplPrice = (uint)sh.Kind1TypePrices[typeIdx] + sh.Kind1SubKindPrices[sub];

        return new()
        {
            RawType = sub,
            DosFlags = ItemFactory.BuildFlags(
                InventoryItem.DosCategoryAccessory,
                InventoryItem.AccessoryKindAttribute,
                true,
                false,
                false),
            Value = (tmplPrice >> 2) * 3u,
            Durability = new() { Condition = 1, MaxCondition = 1 },
            Enchant = new()
            {
                Suffix = typeIdx,
                Material = 0,
                Payload = enchValue,
                TargetAttr = enchAttr,
            },
        };
    }

    /// <summary>Creates a Kind-2 armor-enhancing magic accessory (Elven..Ebony Bracelet, Belt, Torc, or Amulet).</summary>
    public static InventoryItem CreateMagicArmorAccessoryKind2(byte subKind, byte grade, ExeGameTables tables)
    {
        var sub = (byte)(subKind & 0x03);
        var clampedGrade = (byte)Math.Clamp((int)grade, 0, 4);
        var rating = (byte)ItemPricingRules.GetMaterialBonus((byte)(clampedGrade + 3), tables.Items);
        uint tmplPrice = (ushort)(tables.Shops.Kind2GradePrices[clampedGrade] * 50u);

        return new()
        {
            RawType = sub,
            DosFlags = ItemFactory.BuildFlags(
                InventoryItem.DosCategoryAccessory,
                InventoryItem.AccessoryKindArmor,
                true,
                false,
                false),
            Value = (tmplPrice >> 2) * 3u,
            Metrics = new() { RatingOrMinDmg = rating },
            Durability = new() { Condition = 1, MaxCondition = 1 },
            Enchant = new()
            {
                Suffix = InventoryItem.EnchantNone,
                Material = clampedGrade,
                Payload = 0,
                TargetAttr = 0,
            },
        };
    }

    /// <summary>Creates one of the 16 unique quest artifacts matching unpacked <paramref name="tables"/>.</summary>
    public static InventoryItem CreateArtifactByIndex(byte artifactIndex, ExeGameTables tables)
    {
        var idx = (byte)(artifactIndex & 0x0F);
        var items = tables.Items;
        var rawBase = (sbyte)items.MagicBaseTypes[idx];
        var tag = (byte)(InventoryItem.SpecialTypeBit | idx);

        var item = tag switch
        {
            <= 0x83 => BuildArmorArtifact(items, idx, rawBase),
            <= 0x88 => BuildWeaponArtifact(items, idx, rawBase),
            <= 0x8C => BuildAccessoryArtifact(items, idx, tag, rawBase),
            _ => BuildSpecialArtifact(idx),
        };

        item.DosFlags |= InventoryItem.FlagEnchanted;
        item.Enchant.TargetAttr = InventoryItem.EnchantAttrNone;
        item.Enchant.Payload = items.ArtifactBonusTable[idx];
        item.RawType = tag;
        item.Value = InventoryItem.ArtifactGoldValue;

        if (idx != 0x0D)
        {
            item.Durability.Condition = InventoryItem.ArtifactDefaultCondition;
            item.Durability.MaxCondition = InventoryItem.ArtifactDefaultCondition;
        }

        return item;
    }

    private static InventoryItem BuildArmorArtifact(ItemTables items, byte idx, sbyte rawBase)
    {
        var armorSlot = (byte)Math.Clamp((int)rawBase, 0, 10);
        var item = ItemFactory.CreatePlainArmor(armorSlot, InventoryItem.ArmorKindPlate, false);
        item.Enchant.Material = items.ArtifactMaterials[idx];
        return item;
    }

    private static InventoryItem BuildWeaponArtifact(ItemTables items, byte idx, sbyte rawBase)
    {
        var weaponType = (byte)Math.Clamp((int)rawBase, 0, 17);
        var item = ItemFactory.CreatePlainWeapon(weaponType, false);
        item.Enchant.Material = items.ArtifactMaterials[idx];
        return item;
    }

    private static InventoryItem BuildAccessoryArtifact(ItemTables items, byte idx, byte tag, sbyte rawBase)
    {
        var subKind = tag == 0x8C ? (byte)3 : (byte)(rawBase & 0x03);
        var item = new InventoryItem
        {
            RawType = subKind,
            DosFlags = ItemFactory.BuildFlags(InventoryItem.DosCategoryAccessory, 0, false, false, false),
            Durability = new() { Condition = 1, MaxCondition = 1 },
            Enchant = new()
            {
                Suffix = 0,
                Material = InventoryItem.EnchantNone,
                Payload = 0,
                TargetAttr = InventoryItem.EnchantAttrNone,
            },
        };

        if (idx is >= 0x0A and <= 0x0C)
        {
            item.AccessoryKind = InventoryItem.AccessoryKindArmor;
            item.Metrics.RatingOrMinDmg = items.ArtifactAccessoryRatings[idx - 0x0A];
        }

        return item;
    }

    private static InventoryItem BuildSpecialArtifact(byte idx) => new()
    {
        RawType = 0,
        DosFlags = ItemFactory.BuildFlags(InventoryItem.DosCategoryAccessory, 0, false, false, false),
        Metrics = new() { WeightOrStack = idx == 0x0D ? (ushort)0xFFFF : (ushort)0x0040 },
        Durability = new() { Condition = idx == 0x0D ? InventoryItem.ArtifactCofferCondition : (ushort)0 },
    };
}
