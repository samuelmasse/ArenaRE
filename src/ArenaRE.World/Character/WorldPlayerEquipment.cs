namespace ArenaRE;

/// <summary>Player equipment toggling, passive enchantment application, drain snapshot rebasing, and carry-weight checks.</summary>
[World]
public class WorldPlayerEquipment(AppArenaContent content, WorldPlayer player)
{
    /// <summary>Checks carry weight with <paramref name="weightWord"/>, updating encumbrance; returns true if too heavy.</summary>
    public bool CheckCarryWeight(ushort weightWord, out byte newEncumbrance)
    {
        var effectiveWord = weightWord is 0x0080 or 0x0040 ? (ushort)0 : weightWord;
        var itemWeight = (ushort)((effectiveWord >> 8) | (effectiveWord << 8));
        var carried = ItemPricingRules.ComputeCarriedWeight(player.Pack.Inventory);

        var strPct = (ushort)ArenaRng.Scale256ToPercentSigned(player.Attributes.Attrs256[0]);
        var limit150 = (ushort)(strPct + (strPct >> 1));
        var newTotal = (ushort)(carried + itemWeight);

        if (newTotal <= limit150)
        {
            newEncumbrance = 0;
            player.Status.EncumbranceByte = 0;
            return false;
        }

        var limit200 = (ushort)(limit150 + (strPct >> 1));

        if (newTotal > limit200)
        {
            newEncumbrance = player.Status.EncumbranceByte;
            return true;
        }

        var denom = (ushort)(limit150 >> 1);

        if (denom == 0)
        {
            newEncumbrance = player.Status.EncumbranceByte;
            return true;
        }

        var excess = (ushort)(newTotal - limit150);
        var pctQ = (ushort)((ushort)(excess << 8) / denom);
        var enc = (byte)(ArenaRng.ScalePercentTo256Signed((short)pctQ) & 0xFF);
        newEncumbrance = enc;
        player.Status.EncumbranceByte = enc;
        return false;
    }

    /// <summary>Toggles the equipped state of <paramref name="slotIndex"/> with clash and enchantment handling.</summary>
    public void ToggleEquipped(int slotIndex, ref ushort combatFlags, ref byte specialWorn)
    {
        var inv = player.Pack.Inventory;

        if ((uint)slotIndex >= (uint)inv.Length || !inv[slotIndex].IsOccupied)
            return;

        if (inv[slotIndex].IsArtifact && inv[slotIndex].RawType <= InventoryItem.SpecialTypeUnusableEffect)
            inv[slotIndex].DosFlags &= 0b1100_1111;

        if (inv[slotIndex].IsEquipped)
            UnequipEnchantment(inv[slotIndex], ref combatFlags);
        else
        {
            UnequipClashes(slotIndex, ref combatFlags);
            EquipEnchantment(ref inv[slotIndex], ref combatFlags, ref specialWorn);
            player.RecomputeDerivedStats();
        }

        inv[slotIndex].IsEquipped = !inv[slotIndex].IsEquipped;
    }

    /// <summary>Unequips enchantments and decrements or removes <paramref name="slotIndex"/> from the player's inventory.</summary>
    public void RemovePlayerItem(int slotIndex, ref ushort combatFlags)
    {
        var inv = player.Pack.Inventory;

        if ((uint)slotIndex >= (uint)inv.Length)
            return;

        UnequipEnchantment(inv[slotIndex], ref combatFlags);
        ItemQueryRules.RemoveItem(inv, slotIndex);
    }

    /// <summary>Unequips any conflicting armor, weapon, shield, or two-hander before equipping <paramref name="slotIndex"/>.</summary>
    public void UnequipClashes(int slotIndex, ref ushort combatFlags)
    {
        var inv = player.Pack.Inventory;

        if ((uint)slotIndex >= (uint)inv.Length)
            return;

        var items = content.Catalog.Tables.Items;
        var candidate = inv[slotIndex];
        var occupied = ItemQueryRules.CountOccupiedSlots(inv);

        if (candidate.DosCategory == InventoryItem.DosCategoryArmor)
        {
            UnequipArmorClashes(inv, occupied, candidate.ResolveBaseType(items), items, ref combatFlags);
            return;
        }

        if (candidate.DosCategory == InventoryItem.DosCategoryWeapon)
        {
            var wornWeapon = ItemQueryRules.FindWornWeapon(inv, occupied);

            if (wornWeapon >= 0)
                TakeOffSlot(inv, wornWeapon, ref combatFlags);

            if (candidate.Metrics.HandsOrCharges != 1)
            {
                var wornShieldOr2H = ItemQueryRules.FindWornShieldOrTwoHander(inv, occupied, items);

                if (wornShieldOr2H >= 0)
                    TakeOffSlot(inv, wornShieldOr2H, ref combatFlags);
            }
        }
    }

    /// <summary>Applies <paramref name="item"/>'s passive attribute enchantment or special combat flag to the player.</summary>
    public void EquipEnchantment(ref InventoryItem item, ref ushort combatFlags, ref byte specialWorn)
    {
        if (item.IsArtifact)
        {
            specialWorn = item.RawType;
            return;
        }

        if (!item.IsEnchanted || item.Enchant.Suffix == InventoryItem.EnchantNone)
            return;

        if (item.Enchant.TargetAttr == InventoryItem.EnchantAttrNone)
        {
            if (item.Enchant.Payload == InventoryItem.EnchantValueSpecialC1)
                combatFlags |= InventoryItem.CombatFlagSpecialC1;

            return;
        }

        var attrIndex = (int)item.Enchant.TargetAttr;

        if ((uint)attrIndex >= WorldPlayer.AttributeCount)
            return;

        ApplyAttributeEnchantGain(ref item, attrIndex);
    }

    /// <summary>Removes <paramref name="item"/>'s passive attribute enchantment or special flag and refreshes derived stats.</summary>
    public void UnequipEnchantment(in InventoryItem item, ref ushort combatFlags)
    {
        if (item.IsEquipped)
        {
            if (item.IsEnchanted
                && item.Enchant.Suffix != InventoryItem.EnchantNone
                && item.Enchant.TargetAttr != InventoryItem.EnchantAttrNone
                && item.Enchant.TargetAttr < WorldPlayer.AttributeCount)
            {
                var attrIndex = (int)item.Enchant.TargetAttr;
                var pctVal = ArenaRng.Scale256ToPercentSigned(player.Attributes.Attrs256[attrIndex]);
                var reducedPct = (byte)((byte)(pctVal & 0xFF) - item.Enchant.Payload);
                var newPct = (ushort)((pctVal & 0xFF00) | reducedPct);
                var scaledBack = (ushort)ArenaRng.ScalePercentTo256Signed((short)newPct);
                player.Attributes.Attrs256[attrIndex] = (byte)Math.Min(scaledBack, (ushort)0x00FF);

                var delta256 = (ushort)ArenaRng.ScalePercentTo256Signed(item.Enchant.Payload);
                RebaseDrainSnapshots(Math.Min(delta256, (ushort)0x00FF), attrIndex);
            }

            if (item.Enchant.Payload == InventoryItem.EnchantValueSpecialC1)
                combatFlags = (ushort)(combatFlags & ~InventoryItem.CombatFlagSpecialC1);
        }

        player.RecomputeDerivedStats();
    }

    /// <summary>Rebases active attribute-drain snapshots when removing an enchanted attribute bonus.</summary>
    public void RebaseDrainSnapshots(ushort delta256, int attrIndex)
    {
        if ((player.Status.StatusFlags & WorldPlayer.StatusFlagFortified) == 0
            || (uint)attrIndex >= WorldPlayer.AttributeCount)
        {
            return;
        }

        var effects = player.Attributes.ActiveEffects;
        var baseVal = player.Attributes.BaseAttrs256[attrIndex];

        for (var i = 0; i < effects.Length; i++)
        {
            var slot = effects[i];

            if (slot.Identity.EffectKind == ActiveEffectSlot.DrainKind && slot.PhaseA.AttrDeltas[attrIndex] != 0)
            {
                var subtracted = slot.Snapshot.BaseAttrSnapshots[attrIndex] - (short)delta256;
                var clamped = subtracted < 0 ? (byte)0 : (byte)(subtracted & 0xFF);
                slot.Snapshot.BaseAttrSnapshots[attrIndex] = Math.Max(clamped, baseVal);
            }
        }
    }

    private void UnequipArmorClashes(
        Span<InventoryItem> inv,
        int occupied,
        int baseType,
        ItemTables items,
        ref ushort combatFlags)
    {
        if (InventoryItem.IsShieldBaseType(baseType))
        {
            var wornShieldOr2H = ItemQueryRules.FindWornShieldOrTwoHander(inv, occupied, items);

            if (wornShieldOr2H >= 0)
                TakeOffSlot(inv, wornShieldOr2H, ref combatFlags);

            return;
        }

        var wornArmor = ItemQueryRules.FindEquippedSlot(inv, 0, occupied, baseType, InventoryItem.DosCategoryArmor);

        if (wornArmor >= 0)
            TakeOffSlot(inv, wornArmor, ref combatFlags);
    }

    private void ApplyAttributeEnchantGain(ref InventoryItem item, int attrIndex)
    {
        var pct = (ushort)ArenaRng.Scale256ToPercentSigned(player.Attributes.Attrs256[attrIndex]);
        var isAttrAcc = item.DosCategory == InventoryItem.DosCategoryAccessory
            && item.AccessoryKind == InventoryItem.AccessoryKindAttribute;
        byte gain = 10;
        var combined = (ushort)(pct + 10);

        if (isAttrAcc)
        {
            var bonusTable = content.Catalog.Tables.Items.RingBonusTable;
            gain = bonusTable != null && item.RawType < bonusTable.Length ? bonusTable[item.RawType] : (byte)10;
            var sumLow = (byte)((pct & 0xFF) + gain);
            combined = (ushort)((pct & 0xFF00) | sumLow);
        }

        if (combined >= 100)
        {
            player.Attributes.Attrs256[attrIndex] = 0xFF;
            item.Enchant.Payload = (byte)(100 - pct);
            return;
        }

        item.Enchant.Payload = gain;
        var targetPct = (ushort)(pct + gain);
        player.Attributes.Attrs256[attrIndex] = (byte)(ArenaRng.ScalePercentTo256Signed((short)targetPct) & 0xFF);
    }

    private void TakeOffSlot(Span<InventoryItem> inv, int slotIndex, ref ushort combatFlags)
    {
        UnequipEnchantment(inv[slotIndex], ref combatFlags);
        inv[slotIndex].IsEquipped = false;
    }
}
