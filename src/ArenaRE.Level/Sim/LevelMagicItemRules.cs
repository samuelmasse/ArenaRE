namespace ArenaRE;

/// <summary>Pure usable-item inspection, spell lookup, and charm outcome mapping rules.</summary>
public static class LevelMagicItemRules
{
    /// <summary>Returns whether <paramref name="item"/> has an active usable effect.</summary>
    public static bool ItemHasEffect(in InventoryItem item)
    {
        if (!item.IsOccupied)
            return false;

        if (item.DosCategory == InventoryItem.DosCategoryStack)
            return true;

        if (item.IsArtifact)
        {
            if (item.RawType == LevelMagicConstants.ArtifactVolendrung)
                return false;

            return item.RawType >= LevelMagicConstants.ArtifactGoldCharm || item.IsEquipped;
        }

        if (!item.IsEquipped || !item.IsEnchanted)
            return false;

        if (item.DosCategory == InventoryItem.DosCategoryAccessory)
            return item.AccessoryKind == InventoryItem.AccessoryKindSpell;

        return item.Enchant.TargetAttr == InventoryItem.EnchantAttrNone
            && item.Enchant.Payload != LevelMagicConstants.EnchantValueSpecialC1
            && item.Enchant.Suffix != 0;
    }

    /// <summary>Builds the CR-delimited inspection description for <paramref name="item"/>.</summary>
    public static string BuildItemDescription(in InventoryItem item, in ExeGameTables tables)
    {
        if (!item.IsOccupied)
            return string.Empty;

        var sb = new StringBuilder();
        sb.Append(ItemNamingRules.GetDisplayName(item, tables)).Append('\r');

        if (item.DosCategory == InventoryItem.DosCategoryStack)
        {
            if (item.IsUnidentified)
                sb.Append("Unidentified Potion\r");
            else sb.Append("1 use left    Weight: n/a\rCondition: Fragile\r");

            return sb.ToString();
        }

        if (item.DosCategory == InventoryItem.DosCategoryAccessory)
        {
            AppendAccessoryDescription(sb, item);
            return sb.ToString();
        }

        if (item.DosCategory == InventoryItem.DosCategoryWeapon)
            sb.Append(CultureInfo.InvariantCulture, $"Damage: {item.Metrics.RatingOrMinDmg} - {item.Metrics.MaxDmgOrSeedHi}  Weight: ");
        else
            sb.Append(CultureInfo.InvariantCulture, $"-{item.ArmorRating / 5} to AR   Weight: ");

        var kg = item.Metrics.WeightOrStack >= 0x0100
            ? $"{item.Metrics.WeightOrStack >> 8} kgs"
            : item.Metrics.WeightOrStack >= 0x00C0
                ? ".75 kgs"
                : item.Metrics.WeightOrStack >= 0x0080 ? ".5 kgs" : ".25 kgs";
        sb.Append(kg).Append('\r');
        sb.Append(CultureInfo.InvariantCulture, $"Condition: {ItemNamingRules.GetConditionLabel(item, tables.Items)}\r");
        LevelMagicRules.AppendEnchantmentDescription(sb, item);
        return sb.ToString();
    }

    /// <summary>Resolves the spell ID cast by drinking potion <paramref name="potionId"/>.</summary>
    public static byte ResolvePotionSpellId(in MagicTables magicTables, int potionId) =>
        (uint)potionId < (uint)magicTables.PotionSpellIds.Length
            ? magicTables.PotionSpellIds[potionId]
            : (byte)ArenaCatalogs.GetPotion(potionId).SpellId;

    /// <summary>Resolves the spell ID invoked by activating charged item or artifact <paramref name="item"/>.</summary>
    public static byte ResolveItemSpellId(in InventoryItem item, in ItemTables itemTables)
    {
        if (item.Enchant.Payload != 0)
            return item.Enchant.Payload;

        if (item.IsArtifact)
        {
            var artIdx = item.RawType & 0x0F;

            if (artIdx < itemTables.ArtifactBonusTable.Length)
                return itemTables.ArtifactBonusTable[artIdx];
        }

        return item.Enchant.Payload;
    }

    /// <summary>Resolves the casting level divisor for non-artifact accessory <paramref name="rawType"/>.</summary>
    public static byte GetAccessoryCastLevel(in ItemTables itemTables, byte rawType) =>
        itemTables.AccessoryCastLevels[Math.Clamp(rawType & 3, 0, itemTables.AccessoryCastLevels.Length - 1)];

    /// <summary>Maps a gold charm activation outcome to a <see cref="MagicUseItemOutcome"/>.</summary>
    public static MagicUseItemOutcome MapGoldCharmOutcome(MagicCharmOutcome charm) =>
        charm switch
        {
            MagicCharmOutcome.Activated => MagicUseItemOutcome.Used,
            MagicCharmOutcome.AlreadyUsed => MagicUseItemOutcome.AlreadyUsedToday,
            _ => MagicUseItemOutcome.Broke,
        };

    /// <summary>Distributes permanent Oghma Infinium bonus points across player attributes up to 100% each.</summary>
    public static void DistributeOghmaBonus(WorldPlayer player, IReadOnlyList<ClassDef> classes)
    {
        var remaining = LevelMagicConstants.OghmaBonusPoints;

        for (var round = 0; round < 100 && remaining > 0; round++)
        {
            var distributed = false;

            for (var attr = 0; attr < WorldPlayer.AttributeCount && remaining > 0; attr++)
            {
                var pct = ArenaRng.Attr256ToPercent(player.Attributes.BaseAttrs256[attr]);

                if (pct >= 100)
                    continue;

                var nextVal = ArenaRng.AttrPercentTo256(pct + 1);
                player.Attributes.BaseAttrs256[attr] = nextVal;

                if (player.Attributes.Attrs256[attr] < nextVal)
                    player.Attributes.Attrs256[attr] = nextVal;

                remaining--;
                distributed = true;
            }

            if (!distributed)
                break;
        }

        player.RecomputeDerivedStats();

        if ((uint)player.Identity.ClassIndex < (uint)classes.Count)
        {
            var intelPct = ArenaRng.Attr256ToPercent(player.Attributes.Attrs256[(int)PlayerAttribute.Intelligence]);
            player.Vitals.MaxSp = PlayerXpRules.ComputeMaxSpellPoints(classes[player.Identity.ClassIndex], intelPct);
        }
    }

    private static void AppendAccessoryDescription(StringBuilder sb, in InventoryItem item)
    {
        if (item.AccessoryKind == InventoryItem.AccessoryKindSpell)
        {
            if (!item.IsArtifact)
                sb.Append(CultureInfo.InvariantCulture, $"{item.Metrics.HandsOrCharges} charge(s) left\r");
        }
        else if (item.AccessoryKind == InventoryItem.AccessoryKindArmor)
            sb.Append(CultureInfo.InvariantCulture, $"-{item.ArmorRating / 5} to AR   Weight: n/a\r");
        else
            LevelMagicRules.AppendEnchantmentDescription(sb, item);
    }
}
