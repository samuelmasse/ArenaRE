namespace ArenaRE;

/// <summary>Mutable custom spell working record backed by an exact 85-byte Arena spell buffer.</summary>
public class SpellmakerDraft
{
    /// <summary>Maximum number of simultaneous effects per custom spell (3).</summary>
    public const int MaxEffectSlots = SpellListDat.EffectSlots;

    /// <summary>Maximum ASCII length of a custom spell name (32).</summary>
    public const int MaxSpellNameLength = 32;

    /// <summary>Sentinel value denoting an empty effect, kind, or sub-kind slot.</summary>
    public const byte EmptySlot = 0xFF;

    private readonly byte[] workSpell = new byte[SpellListDat.RecordBytes];
    private readonly ushort[] effectCosts = new ushort[MaxEffectSlots];
    private readonly ushort[] lowestTargets = new ushort[MaxEffectSlots];
    private readonly int[] slotFormIndices = [-1, -1, -1];
    private readonly byte[] slotFormBytes = new byte[MaxEffectSlots];
    private int activeSlot;

    /// <summary>Gets the raw 85-byte spell record backing this draft.</summary>
    public Span<byte> RawRecord => workSpell;

    /// <summary>Gets the raw 16-bit computed effect cost for each of the 3 slots.</summary>
    public ushort[] EffectCosts => effectCosts;

    /// <summary>Gets the resolved lowest target word for each of the 3 slots.</summary>
    public ushort[] LowestTargets => lowestTargets;

    /// <summary>Gets the resolved 0..16 visual form index for each of the 3 slots (-1 when empty).</summary>
    public int[] SlotFormIndices => slotFormIndices;

    /// <summary>Gets the raw form byte resolved for each of the 3 slots.</summary>
    public byte[] SlotFormBytes => slotFormBytes;

    /// <summary>Gets whether at least one of the 3 effect slots is currently empty.</summary>
    public bool HasFreeSlot => FindFreeEffectSlot() >= 0;

    /// <summary>Gets the count of occupied effect slots (0..3).</summary>
    public int ActiveEffectCount
    {
        get
        {
            var count = 0;

            for (var s = 0; s < MaxEffectSlots; s++)
            {
                if (GetEffectId(s) != EmptySlot)
                    count++;
            }

            return count;
        }
    }

    /// <summary>Gets or sets the selected <see cref="SpellmakerTargetType"/>.</summary>
    public SpellmakerTargetType TargetType
    {
        get => (SpellmakerTargetType)workSpell[0x24];
        set
        {
            workSpell[0x24] = (byte)value;
            workSpell[0x25] = 0;
        }
    }

    /// <summary>Gets or sets the selected <see cref="SpellmakerElement"/>.</summary>
    public SpellmakerElement Element
    {
        get => (SpellmakerElement)workSpell[0x26];
        set => workSpell[0x26] = (byte)value;
    }

    /// <summary>Gets or sets the 16-bit spell flags word.</summary>
    public ushort Flags
    {
        get => BinaryPrimitives.ReadUInt16LittleEndian(workSpell.AsSpan(0x27, 2));
        set => BinaryPrimitives.WriteUInt16LittleEndian(workSpell.AsSpan(0x27, 2), value);
    }

    /// <summary>Gets or sets the stored 16-bit spell cost word.</summary>
    public ushort Cost
    {
        get => BinaryPrimitives.ReadUInt16LittleEndian(workSpell.AsSpan(0x32, 2));
        set => BinaryPrimitives.WriteUInt16LittleEndian(workSpell.AsSpan(0x32, 2), value);
    }

    /// <summary>Gets or sets the custom spell name (up to 32 ASCII characters).</summary>
    public string Name
    {
        get
        {
            var slice = workSpell.AsSpan(0x34, SpellListDat.RecordBytes - 0x34);
            var nul = slice.IndexOf((byte)0);
            return Encoding.ASCII.GetString(nul >= 0 ? slice[..nul] : slice);
        }
        set
        {
            var dst = workSpell.AsSpan(0x34, SpellListDat.RecordBytes - 0x34);
            dst.Clear();

            if (string.IsNullOrEmpty(value))
                return;

            var maxLen = Math.Min(MaxSpellNameLength, dst.Length - 1);
            var trimmed = value.Length > maxLen ? value[..maxLen] : value;
            Encoding.ASCII.GetBytes(trimmed, dst);
        }
    }

    /// <summary>Gets a writable reference to the currently focused effect slot (0..2).</summary>
    public ref int ActiveSlot => ref activeSlot;

    /// <summary>Initializes a blank Spellmaker draft.</summary>
    public SpellmakerDraft() => Clear();

    /// <summary>Returns the first empty effect slot index (0..2), or -1 if all 3 slots are occupied.</summary>
    public int FindFreeEffectSlot()
    {
        for (var s = 0; s < MaxEffectSlots; s++)
        {
            if (GetEffectId(s) == EmptySlot)
                return s;
        }

        return -1;
    }

    /// <summary>Resets the entire 85-byte work spell and slot state.</summary>
    public void Clear()
    {
        workSpell.AsSpan().Clear();
        effectCosts.AsSpan().Clear();
        lowestTargets.AsSpan().Clear();
        slotFormBytes.AsSpan().Clear();
        activeSlot = 0;

        for (var s = 0; s < MaxEffectSlots; s++)
        {
            workSpell[0x29 + s] = EmptySlot;
            workSpell[0x2C + s] = 0;
            workSpell[0x2F + s] = 0;
            slotFormIndices[s] = -1;
        }

        workSpell[0x26] = (byte)SpellmakerElement.None;
    }

    /// <summary>Gets the 0..24 effect ID stored in <paramref name="slot"/> (or <see cref="EmptySlot"/>).</summary>
    public byte GetEffectId(int slot) => workSpell[0x29 + slot];

    /// <summary>Sets the 0..24 effect ID stored in <paramref name="slot"/>.</summary>
    public void SetEffectId(int slot, byte effectId) => workSpell[0x29 + slot] = effectId;

    /// <summary>Gets the kind index stored in <paramref name="slot"/>.</summary>
    public byte GetEffectKind(int slot) => workSpell[0x2C + slot];

    /// <summary>Sets the kind index stored in <paramref name="slot"/>.</summary>
    public void SetEffectKind(int slot, byte kind) => workSpell[0x2C + slot] = kind;

    /// <summary>Gets the packed sub-kind/attribute parameter byte stored in <paramref name="slot"/>.</summary>
    public byte GetEffectSubKind(int slot) => workSpell[0x2F + slot];

    /// <summary>Sets the packed sub-kind/attribute parameter byte stored in <paramref name="slot"/>.</summary>
    public void SetEffectSubKind(int slot, byte packedSubKind) => workSpell[0x2F + slot] = packedSubKind;

    /// <summary>Gets the base-minimum parameter word for <paramref name="slot"/>.</summary>
    public ushort GetBaseMin(int slot) => ReadSlotWord(slot, 0x00);

    /// <summary>Sets the base-minimum parameter word for <paramref name="slot"/>.</summary>
    public void SetBaseMin(int slot, ushort value) => WriteSlotWord(slot, 0x00, value);

    /// <summary>Gets the base-maximum parameter word for <paramref name="slot"/>.</summary>
    public ushort GetBaseMax(int slot) => ReadSlotWord(slot, 0x06);

    /// <summary>Sets the base-maximum parameter word for <paramref name="slot"/>.</summary>
    public void SetBaseMax(int slot, ushort value) => WriteSlotWord(slot, 0x06, value);

    /// <summary>Gets the per-level-minimum parameter word for <paramref name="slot"/>.</summary>
    public ushort GetPerLevelMin(int slot) => ReadSlotWord(slot, 0x0C);

    /// <summary>Sets the per-level-minimum parameter word for <paramref name="slot"/>.</summary>
    public void SetPerLevelMin(int slot, ushort value) => WriteSlotWord(slot, 0x0C, value);

    /// <summary>Gets the per-level-maximum parameter word for <paramref name="slot"/>.</summary>
    public ushort GetPerLevelMax(int slot) => ReadSlotWord(slot, 0x12);

    /// <summary>Sets the per-level-maximum parameter word for <paramref name="slot"/>.</summary>
    public void SetPerLevelMax(int slot, ushort value) => WriteSlotWord(slot, 0x12, value);

    /// <summary>Gets the level-divisor / chance / interval parameter word for <paramref name="slot"/>.</summary>
    public ushort GetDivisor(int slot) => ReadSlotWord(slot, 0x18);

    /// <summary>Sets the level-divisor / chance / interval parameter word for <paramref name="slot"/>.</summary>
    public void SetDivisor(int slot, ushort value) => WriteSlotWord(slot, 0x18, value);

    /// <summary>Gets the duration parameter word for <paramref name="slot"/>.</summary>
    public ushort GetDuration(int slot) => ReadSlotWord(slot, 0x1E);

    /// <summary>Sets the duration parameter word for <paramref name="slot"/>.</summary>
    public void SetDuration(int slot, ushort value) => WriteSlotWord(slot, 0x1E, value);

    /// <summary>Reads a 16-bit little-endian word at <c>slot * 2 + fieldOffset</c>.</summary>
    public ushort ReadSlotWord(int slot, ushort fieldOffset)
    {
        var addr = slot * 2 + fieldOffset;
        return (uint)(addr + 1) >= (uint)workSpell.Length
            ? (ushort)0
            : BinaryPrimitives.ReadUInt16LittleEndian(workSpell.AsSpan(addr, 2));
    }

    /// <summary>Writes a 16-bit little-endian word at <c>slot * 2 + fieldOffset</c>.</summary>
    public void WriteSlotWord(int slot, ushort fieldOffset, ushort value)
    {
        var addr = slot * 2 + fieldOffset;

        if ((uint)(addr + 1) < (uint)workSpell.Length)
            BinaryPrimitives.WriteUInt16LittleEndian(workSpell.AsSpan(addr, 2), value);
    }

    /// <summary>Zeroes the 6 numeric parameter words for <paramref name="slot"/>.</summary>
    public void ZeroSlotParameters(int slot)
    {
        SetBaseMin(slot, 0);
        SetBaseMax(slot, 0);
        SetPerLevelMin(slot, 0);
        SetPerLevelMax(slot, 0);
        SetDivisor(slot, 0);
        SetDuration(slot, 0);
    }

    /// <summary>Constructs an immutable <see cref="SpellDefinition"/> from this draft's exact 85-byte layout.</summary>
    public SpellDefinition ToSpellDefinition(int slotIndex) => new(
        slotIndex,
        Name,
        Cost,
        BinaryPrimitives.ReadUInt16LittleEndian(workSpell.AsSpan(0x24, 2)),
        workSpell[0x26],
        Flags,
        workSpell.AsSpan(0x29, 3).ToArray(),
        workSpell.AsSpan(0x2C, 3).ToArray(),
        workSpell.AsSpan(0x2F, 3).ToArray(),
        [GetBaseMin(0), GetBaseMin(1), GetBaseMin(2)],
        [GetBaseMax(0), GetBaseMax(1), GetBaseMax(2)],
        [GetPerLevelMin(0), GetPerLevelMin(1), GetPerLevelMin(2)],
        [GetPerLevelMax(0), GetPerLevelMax(1), GetPerLevelMax(2)],
        [GetDivisor(0), GetDivisor(1), GetDivisor(2)],
        [GetDuration(0), GetDuration(1), GetDuration(2)]);

    /// <summary>Loads an existing <see cref="SpellDefinition"/> into this draft buffer for inspection or editing.</summary>
    public void LoadFromSpellDefinition(SpellDefinition spell)
    {
        Clear();
        Name = spell.Name;
        Cost = spell.Cost;
        BinaryPrimitives.WriteUInt16LittleEndian(workSpell.AsSpan(0x24, 2), spell.TargetType);
        workSpell[0x26] = spell.Element;
        Flags = spell.Flags;

        for (var s = 0; s < MaxEffectSlots; s++)
        {
            if (s < spell.EffectKinds.Length)
                workSpell[0x29 + s] = spell.EffectKinds[s];
            if (s < spell.EffectSubKinds.Length)
                workSpell[0x2C + s] = spell.EffectSubKinds[s];
            if (s < spell.EffectParams.Length)
                workSpell[0x2F + s] = spell.EffectParams[s];
            if (s < spell.BaseMin.Length)
                SetBaseMin(s, spell.BaseMin[s]);
            if (s < spell.BaseMax.Length)
                SetBaseMax(s, spell.BaseMax[s]);
            if (s < spell.PerLevelMin.Length)
                SetPerLevelMin(s, spell.PerLevelMin[s]);
            if (s < spell.PerLevelMax.Length)
                SetPerLevelMax(s, spell.PerLevelMax[s]);
            if (s < spell.Divisors.Length)
                SetDivisor(s, spell.Divisors[s]);
            if (s < spell.Durations.Length)
                SetDuration(s, spell.Durations[s]);
        }
    }
}
