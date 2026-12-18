namespace ArenaRE;

/// <summary>Reads and writes the player record fields inside the decrypted 0x0E4F-byte DOS SAVEENGN game-state block.</summary>
public static class DosPlayerSaveCodec
{
    private const int AttributeCount = 8;
    private const int InventorySlotCount = 40;
    private const int InventoryRecordBytes = 19;
    private const int KeySlotCount = 12;
    private const int ActiveEffectSlotCount = 16;
    private const int ActiveEffectSlotBytes = 0x3C;
    private const int PickFailedCount = 32;
    private const int MaxKnownSpells = 160;
    private const ushort StatusFlagPlayerLike = 0x4000;

    private const int GsRace = 0x004;
    private const int GsClass = 0x005;
    private const int GsLevel = 0x006;
    private const int GsSex = 0x007;
    private const int GsHomeLocation = 0x008;
    private const int GsName = 0x009;
    private const int GsAttrs = 0x029;
    private const int GsBaseAttrs = 0x031;
    private const int GsDamageMod = 0x039;
    private const int GsMaxWeight = 0x03B;
    private const int GsMaxSpAlt = 0x03D;
    private const int GsIntMod = 0x03F;
    private const int GsMagicDef = 0x043;
    private const int GsWilModHalf = 0x045;
    private const int GsDefenceMod = 0x047;
    private const int GsAttackMod = 0x049;
    private const int GsAgilityMod = 0x04B;
    private const int GsSpeedMod = 0x04D;
    private const int GsHpMod = 0x04F;
    private const int GsEnduranceX2 = 0x051;
    private const int GsHealMod = 0x053;
    private const int GsPersonalityMod = 0x055;
    private const int GsLuckMod = 0x057;
    private const int GsHp = 0x059;
    private const int GsMaxHp = 0x05B;
    private const int GsFatigue = 0x05D;
    private const int GsAttrSumWilEnd = 0x05F;
    private const int GsTierA1 = 0x060;
    private const int GsTierA2 = 0x061;
    private const int GsTierB = 0x062;
    private const int GsTierA3 = 0x063;
    private const int GsTierC = 0x064;
    private const int GsSp = 0x066;
    private const int GsMaxSp = 0x068;
    private const int GsAttrSumStrInt = 0x06A;
    private const int GsFaceIndex = 0x06B;
    private const int GsInventory = 0x06E;
    private const int GsKnownSpellCount = 0x366;
    private const int GsKnownSpellIds = 0x367;
    private const int GsXp = 0x409;
    private const int GsStatusFlags = 0x40D;
    private const int GsEncumbrance = 0x419;
    private const int GsTimedSpellFlags = 0x41A;
    private const int GsBreathOrShield = 0x41C;
    private const int GsGold = 0x41E;
    private const int GsBlessingBonus = 0x422;
    private const int GsHeldKeys = 0x4AE;
    private const int GsActiveEffects = 0x4BC;
    private const int GsPickFailedTable = 0xDE4;

    /// <summary>Decodes all player fields from a decrypted 0x0E4F-byte game-state buffer.</summary>
    public static DosSavePlayerData Read(ReadOnlySpan<byte> gs)
    {
        var identity = new DosSavePlayerIdentity(
            gs[GsRace],
            gs[GsClass],
            gs[GsLevel],
            gs[GsSex] != 0,
            gs[GsHomeLocation],
            DosGameStateCodec.ReadNullAscii(gs.Slice(GsName, 32)),
            gs[GsFaceIndex],
            gs.Slice(GsHeldKeys, KeySlotCount).ToArray());

        var vitals = new DosSavePlayerVitals(
            gs.Slice(GsAttrs, AttributeCount).ToArray(),
            gs.Slice(GsBaseAttrs, AttributeCount).ToArray(),
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsHp, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsMaxHp, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsFatigue, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsSp, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsMaxSp, 2)),
            BinaryPrimitives.ReadUInt32LittleEndian(gs.Slice(GsXp, 4)));

        var (modifiers, modifiersExtra) = ReadModifiers(gs);
        var tiers = new DosSavePlayerTiers(
            gs[GsTierA1],
            gs[GsTierA2],
            gs[GsTierA3],
            gs[GsTierB],
            gs[GsTierC],
            gs[GsEncumbrance],
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsStatusFlags, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsTimedSpellFlags, 2)));

        return new(identity, vitals, modifiers, modifiersExtra, tiers, ReadResources(gs));
    }

    private static (DosSavePlayerModifiers Modifiers, DosSavePlayerModifiersExtra Extra) ReadModifiers(ReadOnlySpan<byte> gs)
    {
        var modifiers = new DosSavePlayerModifiers(
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsDamageMod, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsMaxWeight, 2)),
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsIntMod, 2)),
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsMagicDef, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsWilModHalf, 2)),
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsDefenceMod, 2)),
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsAttackMod, 2)),
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsAgilityMod, 2)));

        var extra = new DosSavePlayerModifiersExtra(
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsSpeedMod, 2)),
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsHpMod, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsEnduranceX2, 2)),
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsHealMod, 2)),
            BinaryPrimitives.ReadInt16LittleEndian(gs.Slice(GsPersonalityMod, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsLuckMod, 2)),
            gs[GsAttrSumWilEnd],
            gs[GsAttrSumStrInt]);

        return (modifiers, extra);
    }

    /// <summary>Encodes all player fields into a decrypted 0x0E4F-byte game-state buffer.</summary>
    public static void Write(Span<byte> gs, DosSavePlayerData data)
    {
        WriteIdentityAndVitals(gs, data.Identity, data.Vitals);
        WriteModifiersAndTiers(gs, data.Modifiers, data.ModifiersExtra, data.Tiers, data.Vitals.MaxSp);
        WriteResources(gs, data.Resources);
    }

    private static DosSavePlayerResources ReadResources(ReadOnlySpan<byte> gs)
    {
        var inv = new byte[InventorySlotCount][];

        for (var i = 0; i < InventorySlotCount; i++)
            inv[i] = gs.Slice(GsInventory + i * InventoryRecordBytes, InventoryRecordBytes).ToArray();

        var knownCount = Math.Min((int)gs[GsKnownSpellCount], Math.Min(MaxKnownSpells, gs.Length - GsKnownSpellIds));
        var knownSpells = gs.Slice(GsKnownSpellIds, Math.Max(0, knownCount)).ToArray();

        var effects = new byte[ActiveEffectSlotCount][];

        for (var i = 0; i < ActiveEffectSlotCount; i++)
            effects[i] = gs.Slice(GsActiveEffects + i * ActiveEffectSlotBytes, ActiveEffectSlotBytes).ToArray();

        var pickFailed = new ushort[PickFailedCount];

        for (var i = 0; i < PickFailedCount; i++)
            pickFailed[i] = BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsPickFailedTable + i * 2, 2));

        return new(
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsBreathOrShield, 2)),
            BinaryPrimitives.ReadUInt32LittleEndian(gs.Slice(GsGold, 4)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsBlessingBonus, 2)),
            inv,
            knownSpells,
            effects,
            pickFailed);
    }

    private static void WriteIdentityAndVitals(Span<byte> gs, DosSavePlayerIdentity id, DosSavePlayerVitals v)
    {
        gs[GsRace] = id.RaceIndex;
        gs[GsClass] = id.ClassByte;
        gs[GsLevel] = id.Level;
        gs[GsSex] = id.IsFemale ? (byte)1 : (byte)0;
        gs[GsHomeLocation] = id.HomeLocationId;
        DosGameStateCodec.WriteNullAscii(id.Name, gs.Slice(GsName, 32));
        gs[GsFaceIndex] = id.FaceIndex;
        id.HeldKeys.AsSpan(0, Math.Min(KeySlotCount, id.HeldKeys.Length)).CopyTo(gs.Slice(GsHeldKeys, KeySlotCount));
        v.Attrs256.AsSpan(0, Math.Min(AttributeCount, v.Attrs256.Length)).CopyTo(gs.Slice(GsAttrs, AttributeCount));
        v.BaseAttrs256.AsSpan(0, Math.Min(AttributeCount, v.BaseAttrs256.Length)).CopyTo(gs.Slice(GsBaseAttrs, AttributeCount));
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsHp, 2), v.Hp);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsMaxHp, 2), v.MaxHp);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsFatigue, 2), v.Fatigue);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsSp, 2), v.Sp);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsMaxSp, 2), v.MaxSp);
        BinaryPrimitives.WriteUInt32LittleEndian(gs.Slice(GsXp, 4), v.Xp);
    }

    private static void WriteModifiersAndTiers(
        Span<byte> gs,
        DosSavePlayerModifiers m,
        DosSavePlayerModifiersExtra m2,
        DosSavePlayerTiers t,
        ushort maxSp)
    {
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsDamageMod, 2), m.DamageMod);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsMaxWeight, 2), m.MaxWeight);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsMaxSpAlt, 2), maxSp);
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsIntMod, 2), m.IntMod);
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsMagicDef, 2), m.MagicDef);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsWilModHalf, 2), m.WilModHalf);
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsDefenceMod, 2), m.DefenceMod);
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsAttackMod, 2), m.AttackMod);
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsAgilityMod, 2), m.AgilityMod);
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsSpeedMod, 2), m2.SpeedMod);
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsHpMod, 2), m2.HpMod);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsEnduranceX2, 2), m2.EnduranceX2);
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsHealMod, 2), m2.HealMod);
        BinaryPrimitives.WriteInt16LittleEndian(gs.Slice(GsPersonalityMod, 2), m2.PersonalityMod);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsLuckMod, 2), m2.LuckMod);
        gs[GsAttrSumWilEnd] = m2.AttrSumWilEnd;
        gs[GsAttrSumStrInt] = m2.AttrSumStrInt;
        gs[GsTierA1] = t.TierA1;
        gs[GsTierA2] = t.TierA2;
        gs[GsTierB] = t.TierB;
        gs[GsTierA3] = t.TierA3;
        gs[GsTierC] = t.TierC;
        gs[GsEncumbrance] = t.EncumbranceByte;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsStatusFlags, 2), (ushort)(t.StatusFlags | StatusFlagPlayerLike));
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsTimedSpellFlags, 2), t.TimedSpellFlags);
    }

    private static void WriteResources(Span<byte> gs, DosSavePlayerResources r)
    {
        for (var i = 0; i < InventorySlotCount && i < r.RawInventorySlots.Length; i++)
        {
            var src = r.RawInventorySlots[i];
            src.AsSpan(0, Math.Min(InventoryRecordBytes, src.Length))
                .CopyTo(gs.Slice(GsInventory + i * InventoryRecordBytes, InventoryRecordBytes));
        }

        var knownCount = Math.Min(MaxKnownSpells, r.KnownSpellIds.Length);
        gs[GsKnownSpellCount] = (byte)knownCount;
        r.KnownSpellIds.AsSpan(0, knownCount).CopyTo(gs.Slice(GsKnownSpellIds, knownCount));

        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsBreathOrShield, 2), r.BreathOrShield);
        BinaryPrimitives.WriteUInt32LittleEndian(gs.Slice(GsGold, 4), r.Gold);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsBlessingBonus, 2), r.BlessingBonus);

        for (var i = 0; i < ActiveEffectSlotCount && i < r.RawActiveEffects.Length; i++)
        {
            var src = r.RawActiveEffects[i];
            src.AsSpan(0, Math.Min(ActiveEffectSlotBytes, src.Length))
                .CopyTo(gs.Slice(GsActiveEffects + i * ActiveEffectSlotBytes, ActiveEffectSlotBytes));
        }

        for (var i = 0; i < PickFailedCount; i++)
        {
            var packed = i < r.PickFailedPackedSquares.Length ? r.PickFailedPackedSquares[i] : (ushort)0xFFFF;
            BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsPickFailedTable + i * 2, 2), packed);
        }
    }
}
