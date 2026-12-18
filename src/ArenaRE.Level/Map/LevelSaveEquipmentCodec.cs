namespace ArenaRE;

/// <summary>Serializes and extracts humanoid equipment and carried items for DOS 0x041E creature records.</summary>
internal static class LevelSaveEquipmentCodec
{
    private const int InventoryOffset = 0x006E;
    private const int InventorySlots = 40;

    /// <summary>Extracts equipped humanoid outfit stats and all carried items from a 0x041E-byte DOS creature record.</summary>
    public static void ReadCreatureEquipment(
        ReadOnlySpan<byte> rec,
        ExeDataCatalog catalog,
        out ActorEquipment equip,
        out int armorRating,
        out int damageBonus,
        out List<InventoryItem> items)
    {
        equip = new() { ArmorQuality = 2, ShieldType = 0xFF };
        armorRating = 0;
        damageBonus = 0;
        items = [];
        var armorSum = 0;

        for (var i = 0; i < InventorySlots; i++)
        {
            var slot = rec.Slice(InventoryOffset + i * InventoryItem.DosRecordBytes, InventoryItem.DosRecordBytes);
            var item = WorldInventoryItemCodec.FromDosBytes(slot);

            if (!item.IsOccupied)
                continue;

            items.Add(item);

            if (!item.IsEquipped)
                continue;

            AccumulateEquippedItem(item, catalog, ref equip, ref armorSum, ref damageBonus);
        }

        armorRating = Math.Max(0, armorSum / 4) + equip.ShieldRating;
    }

    /// <summary>Writes corpse loot items or synthesized equipped humanoid gear into the creature inventory array.</summary>
    public static void WriteRecordInventory(EntMutIdx ent, LootPileData? corpsePile, bool isMonster, Span<byte> dst)
    {
        var slotIdx = 0;

        if (corpsePile != null)
        {
            for (var i = 0; i < corpsePile.Items.Count && slotIdx < InventorySlots; i++)
            {
                var item = corpsePile.Items[i];

                if (!item.IsOccupied)
                    continue;

                var slice = dst.Slice(InventoryOffset + slotIdx * InventoryItem.DosRecordBytes, InventoryItem.DosRecordBytes);
                WorldInventoryItemCodec.WriteDosBytes(item, slice);
                slotIdx++;
            }
        }

        if (isMonster || slotIdx > 0 || !ent.HasActorEquipment)
            return;

        WriteSynthesizedEquipment(ent.ActorEquipment, dst, ref slotIdx);
    }

    private static void WriteSynthesizedEquipment(ActorEquipment eq, Span<byte> dst, ref int slotIdx)
    {
        if (eq.WeaponType < ArenaCatalogs.Weapons.Count)
        {
            var weapon = ItemFactory.CreatePlainWeapon(eq.WeaponType, true);
            WriteSlot(weapon, dst, ref slotIdx);
        }

        if (eq.ArmorPieceMask != 0)
        {
            for (byte piece = 0; piece < 7 && slotIdx < InventorySlots; piece++)
            {
                if ((eq.ArmorPieceMask & (1 << piece)) == 0)
                    continue;

                WriteSlot(ItemFactory.CreatePlainArmor(piece, eq.ArmorQuality, true), dst, ref slotIdx);
            }
        }

        if (eq.ShieldType is >= 7 and <= 10 && slotIdx < InventorySlots)
            WriteSlot(ItemFactory.CreatePlainArmor(eq.ShieldType, 0, true), dst, ref slotIdx);
    }

    private static void WriteSlot(InventoryItem item, Span<byte> dst, ref int slotIdx)
    {
        var slice = dst.Slice(InventoryOffset + slotIdx * InventoryItem.DosRecordBytes, InventoryItem.DosRecordBytes);
        WorldInventoryItemCodec.WriteDosBytes(item, slice);
        slotIdx++;
    }

    private static void AccumulateEquippedItem(
        InventoryItem item,
        ExeDataCatalog catalog,
        ref ActorEquipment equip,
        ref int armorSum,
        ref int damageBonus)
    {
        var baseType = item.ResolveBaseType();
        var material = item.Enchant.Material;
        var hasMaterial = material < ArenaCatalogs.Materials.Count;

        if (item.DosCategory == InventoryItem.DosCategoryWeapon && baseType < ArenaCatalogs.Weapons.Count)
        {
            var wdef = ArenaCatalogs.Weapons[baseType];
            equip.WeaponType = (byte)baseType;
            equip.WeaponMinDmg = (byte)wdef.Damage.Min;
            equip.WeaponMaxDmg = (byte)wdef.Damage.Max;
            damageBonus = hasMaterial ? ArenaCatalogs.GetMaterial(material).WeaponDmgBonus : 0;
            return;
        }

        if (item.DosCategory != InventoryItem.DosCategoryArmor)
            return;

        if (baseType is >= 7 and <= 10)
        {
            equip.ShieldType = (byte)baseType;
            equip.ShieldRating = catalog.Tables.Items.ShieldRatings[baseType - 7];
            return;
        }

        if (baseType < 7)
        {
            equip.ArmorQuality = (byte)Math.Clamp((int)item.ArmorKind, 0, 2);
            equip.ArmorPieceMask |= (byte)(1 << baseType);
            equip.ArmorPieceRating = (byte)(equip.ArmorQuality == 0 ? 45 : equip.ArmorQuality == 1 ? 30 : 15);
            var matBonus = hasMaterial ? ArenaCatalogs.GetMaterial(material).AcBonus : 0;
            armorSum += (equip.ArmorQuality == 0 ? 15 : equip.ArmorQuality == 1 ? 10 : 5) + matBonus;
        }
    }
}
