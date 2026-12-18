namespace ArenaRE;

/// <summary>Serializes <see cref="WorldPlayer"/> identity, stats, modifiers, inventory, spells, and effects into DOS save data.</summary>
internal static class WorldSavePlayerMapper
{
    private const int MaxKnownSpells = 160;

    /// <summary>Builds a <see cref="DosSavePlayerData"/> snapshot from <paramref name="player"/>.</summary>
    public static DosSavePlayerData BuildPlayerSaveData(WorldPlayer player)
    {
        var d = player.Vitals.Derived;
        var id = new DosSavePlayerIdentity(
            (byte)player.Identity.RaceIndex,
            player.Identity.ClassByte,
            (byte)player.Identity.Level,
            player.Identity.IsFemale,
            player.Identity.HomeLocationId,
            player.Identity.Name,
            (byte)player.Identity.FaceIndex,
            [.. player.Pack.HeldKeys]);
        var vitals = new DosSavePlayerVitals(
            [.. player.Attributes.Attrs256],
            [.. player.Attributes.BaseAttrs256],
            (short)Math.Clamp(player.Vitals.Hp, short.MinValue, short.MaxValue),
            (ushort)Math.Clamp(player.Vitals.MaxHp, 1, ushort.MaxValue),
            (ushort)Math.Clamp(player.Vitals.Fatigue, 0, ushort.MaxValue),
            (ushort)Math.Clamp(player.Vitals.Sp, 0, ushort.MaxValue),
            (ushort)Math.Clamp(player.Vitals.MaxSp, 0, ushort.MaxValue),
            player.Status.Xp);
        var mods = new DosSavePlayerModifiers(
            (short)d.Combat.DamageMod,
            (ushort)Math.Clamp(d.Vitals.MaxWeight, 0, ushort.MaxValue),
            (short)d.Vitals.IntMod,
            (short)d.Vitals.MagicDef,
            (ushort)d.Vitals.WilModHalf,
            (short)d.Combat.DefenceMod,
            (short)d.Combat.AttackMod,
            (short)d.Combat.AgilityMod);
        var modsExtra = new DosSavePlayerModifiersExtra(
            (short)d.Combat.SpeedMod,
            (short)d.Vitals.HpMod,
            (ushort)Math.Clamp(d.Vitals.EnduranceX2, 0, ushort.MaxValue),
            (short)d.Vitals.HealMod,
            (short)d.Vitals.PersonalityMod,
            (ushort)Math.Clamp(d.Combat.LuckMod, 0, ushort.MaxValue),
            d.Tiers.AttrSumWilEnd,
            d.Tiers.AttrSumStrInt);
        var tiers = new DosSavePlayerTiers(
            d.Tiers.TierA1,
            d.Tiers.TierA2,
            d.Tiers.TierA3,
            d.Tiers.TierB,
            d.Tiers.TierC,
            player.Status.EncumbranceByte,
            player.Status.StatusFlags,
            player.Status.TimedSpellFlags);
        return new(id, vitals, mods, modsExtra, tiers, BuildPlayerResources(player));
    }

    private static DosSavePlayerResources BuildPlayerResources(WorldPlayer player)
    {
        var rawInv = new byte[WorldPlayer.InventorySlotCount][];

        for (var i = 0; i < rawInv.Length; i++)
        {
            rawInv[i] = new byte[InventoryItem.DosRecordBytes];
            WorldInventoryItemCodec.WriteDosBytes(player.Pack.Inventory[i], rawInv[i]);
        }

        var knownCount = Math.Min(MaxKnownSpells, player.Pack.KnownSpellIds.Count);
        var knownIds = new byte[knownCount];

        for (var i = 0; i < knownCount; i++)
            knownIds[i] = (byte)player.Pack.KnownSpellIds[i];

        var rawEffects = new byte[ActiveEffectSlot.SlotCount][];

        for (var i = 0; i < rawEffects.Length; i++)
        {
            rawEffects[i] = new byte[ActiveEffectSlot.SerializedSlotBytes];
            WorldEffectSlotCodec.WriteToBytes(player.Attributes.ActiveEffects[i], rawEffects[i]);
        }

        var pickFailed = new ushort[WorldPlayer.MaxPickFailedSquares];

        for (var i = 0; i < pickFailed.Length; i++)
        {
            if (i < player.Pack.PickFailedSquares.Count)
            {
                var sq = player.Pack.PickFailedSquares[i];
                pickFailed[i] = (ushort)(((sq.Y & 0x7F) << 8) | ((sq.X & 0x7F) << 1));
            }
            else pickFailed[i] = 0xFFFF;
        }

        var breathOrShield = player.Vitals.MagicShield > 0
            ? player.Vitals.MagicShield
            : player.Vitals.Breath != WorldPlayer.DefaultBreath ? player.Vitals.Breath : 0;
        return new(
            (ushort)Math.Clamp(breathOrShield, 0, ushort.MaxValue),
            player.Status.Gold,
            (ushort)Math.Clamp(player.Status.BlessingBonus, 0, ushort.MaxValue),
            rawInv,
            knownIds,
            rawEffects,
            pickFailed);
    }
}
