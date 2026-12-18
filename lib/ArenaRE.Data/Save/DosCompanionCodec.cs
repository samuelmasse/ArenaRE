namespace ArenaRE;

/// <summary>Binary reader/writer for DOS Arena companion files (CITYDATA, SPELLS, SPELLSG, STATES, IN*, RE*).</summary>
public static class DosCompanionCodec
{
    /// <summary>Serializes a <see cref="CityDataTable"/> into an exact 11,052-byte CITYDATA.0x buffer.</summary>
    public static byte[] SerializeCityData(CityDataTable table)
    {
        var output = new byte[DosSaveCodec.CityDataFileBytes];
        var provinceCount = Math.Min(CityDataTable.ProvinceCount, table.Provinces.Count);

        for (var p = 0; p < provinceCount; p++)
        {
            var province = table.Provinces[p];
            var block = output.AsSpan(p * CityDataTable.ProvinceBlockBytes, CityDataTable.ProvinceBlockBytes);
            WriteAsciiPadded(province.Name, block.Slice(0, 20));
            BinaryPrimitives.WriteUInt16LittleEndian(block.Slice(20, 2), (ushort)Math.Clamp(province.MapBounds.Min.X, 0, ushort.MaxValue));
            BinaryPrimitives.WriteUInt16LittleEndian(block.Slice(22, 2), (ushort)Math.Clamp(province.MapBounds.Min.Y, 0, ushort.MaxValue));
            var width = Math.Max(0, province.MapBounds.Max.X - province.MapBounds.Min.X);
            var height = Math.Max(0, province.MapBounds.Max.Y - province.MapBounds.Min.Y);
            BinaryPrimitives.WriteUInt16LittleEndian(block.Slice(24, 2), (ushort)Math.Clamp(width, 0, ushort.MaxValue));
            BinaryPrimitives.WriteUInt16LittleEndian(block.Slice(26, 2), (ushort)Math.Clamp(height, 0, ushort.MaxValue));
            WriteProvinceLocations(province.Locations, block);
        }

        return output;
    }

    /// <summary>Parses a SPELLS.0x or SPELLSG.0x spell table buffer into 85-byte <see cref="SpellDefinition"/> records.</summary>
    public static List<SpellDefinition> ParseSpells(ReadOnlySpan<byte> data) => SpellListDat.Parse(data);

    /// <summary>Serializes a spell list into an exact <paramref name="slotCount"/> x 0x55-byte SPELLS/SPELLSG buffer.</summary>
    public static byte[] SerializeSpells(IReadOnlyList<SpellDefinition> spells, int slotCount)
    {
        var output = new byte[Math.Max(0, slotCount) * SpellListDat.RecordBytes];
        var count = Math.Min(slotCount, spells.Count);

        for (var i = 0; i < count; i++)
        {
            var spell = spells[i];
            var rec = output.AsSpan(i * SpellListDat.RecordBytes, SpellListDat.RecordBytes);
            WriteU16Triple(spell.BaseMin, rec.Slice(0x00, 6));
            WriteU16Triple(spell.BaseMax, rec.Slice(0x06, 6));
            WriteU16Triple(spell.PerLevelMin, rec.Slice(0x0C, 6));
            WriteU16Triple(spell.PerLevelMax, rec.Slice(0x12, 6));
            WriteU16Triple(spell.Divisors, rec.Slice(0x18, 6));
            WriteU16Triple(spell.Durations, rec.Slice(0x1E, 6));
            BinaryPrimitives.WriteUInt16LittleEndian(rec.Slice(0x24, 2), spell.TargetType);
            rec[0x26] = spell.Element;
            BinaryPrimitives.WriteUInt16LittleEndian(rec.Slice(0x27, 2), spell.Flags);
            WriteU8Triple(spell.EffectKinds, rec.Slice(0x29, 3));
            WriteU8Triple(spell.EffectSubKinds, rec.Slice(0x2C, 3));
            WriteU8Triple(spell.EffectParams, rec.Slice(0x2F, 3));
            BinaryPrimitives.WriteUInt16LittleEndian(rec.Slice(0x32, 2), spell.Cost);
            WriteAsciiPadded(spell.Name, rec.Slice(0x34, SpellListDat.RecordBytes - 0x34));
        }

        return output;
    }

    /// <summary>Returns whether dungeon lock/trigger state is persisted to STATES.0x.</summary>
    public static bool IsStatesKept(int locationKind, int locationId) => locationKind == 3 && (locationId & 0x1F) < 2;

    /// <summary>Computes the 0-based record index into STATES.0x.</summary>
    public static int ComputeStatesRecordIndex(int provinceIndex, int locationId, int floorLevel)
    {
        var combined = (byte)((byte)(provinceIndex + provinceIndex) + (byte)(locationId & 0x1F));
        return (byte)((byte)(combined << 2) + (byte)floorLevel);
    }

    /// <summary>Reads a single 450-byte trigger/lock record from a STATES.0x buffer.</summary>
    public static DosDungeonLevelState ReadStatesRecord(ReadOnlySpan<byte> statesFile, int recordIndex)
    {
        var triggers = new List<MifTrigger>();
        var locks = new List<MifLock>();
        var offset = recordIndex * DosSaveCodec.StatesRecordBytes;

        if (recordIndex < 0 || offset + DosSaveCodec.StatesRecordBytes > statesFile.Length)
            return new(triggers, locks);

        var rec = statesFile.Slice(offset, DosSaveCodec.StatesRecordBytes);
        var triggerCount = Math.Min((int)rec[0], DosSaveCodec.StatesMaxTriggers);

        for (var i = 0; i < triggerCount; i++)
        {
            var t = rec.Slice(1 + i * 4, 4);
            triggers.Add(new(t[0], t[1], (sbyte)t[2], (sbyte)t[3]));
        }

        var lockCountOffset = 1 + DosSaveCodec.StatesTriggersBytes;
        var lockCount = Math.Min((int)rec[lockCountOffset], DosSaveCodec.StatesMaxLocks);

        for (var i = 0; i < lockCount; i++)
        {
            var l = rec.Slice(lockCountOffset + 1 + i * 3, 3);
            locks.Add(new(l[0], l[1], l[2]));
        }

        return new(triggers, locks);
    }

    /// <summary>Writes a single 450-byte trigger/lock record into a STATES.0x buffer.</summary>
    public static void WriteStatesRecord(
        Span<byte> statesFile,
        int recordIndex,
        IReadOnlyList<MifTrigger> triggers,
        IReadOnlyList<MifLock> locks)
    {
        var offset = recordIndex * DosSaveCodec.StatesRecordBytes;

        if (recordIndex < 0 || offset + DosSaveCodec.StatesRecordBytes > statesFile.Length)
            return;

        var rec = statesFile.Slice(offset, DosSaveCodec.StatesRecordBytes);
        rec.Clear();
        var triggerCount = Math.Min(triggers.Count, DosSaveCodec.StatesMaxTriggers);
        rec[0] = (byte)triggerCount;

        for (var i = 0; i < triggerCount; i++)
        {
            var t = triggers[i];
            var dst = rec.Slice(1 + i * 4, 4);
            dst[0] = (byte)t.X;
            dst[1] = (byte)t.Y;
            dst[2] = (byte)t.TextIndex;
            dst[3] = (byte)t.SoundIndex;
        }

        var lockCountOffset = 1 + DosSaveCodec.StatesTriggersBytes;
        var lockCount = Math.Min(locks.Count, DosSaveCodec.StatesMaxLocks);
        rec[lockCountOffset] = (byte)lockCount;

        for (var i = 0; i < lockCount; i++)
        {
            var l = locks[i];
            var dst = rec.Slice(lockCountOffset + 1 + i * 3, 3);
            dst[0] = (byte)l.X;
            dst[1] = (byte)l.Y;
            dst[2] = (byte)l.LockLevel;
        }
    }

    /// <summary>Reads a 6-byte tavern room rental file (IN*.0x).</summary>
    public static DosTavernRoomRecord ReadTavernRoom(ReadOnlySpan<byte> data)
    {
        if (data.Length < DosSaveCodec.TavernRoomFileBytes)
            return default;

        var hoursLeft = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(0, 2));
        var timeLimit = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(2, 4));
        return new(hoursLeft, timeLimit);
    }

    /// <summary>Writes a 6-byte tavern room rental file (IN*.0x).</summary>
    public static byte[] WriteTavernRoom(DosTavernRoomRecord room)
    {
        var output = new byte[DosSaveCodec.TavernRoomFileBytes];
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(0, 2), room.HoursLeft);
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(2, 4), room.TimeLimitMinutes);
        return output;
    }

    /// <summary>Reads all 5 repair queue slots from a 120-byte equipment store RE*.0x file.</summary>
    public static DosRepairSlotRecord[] ReadRepairJobs(ReadOnlySpan<byte> data)
    {
        var slots = new DosRepairSlotRecord[DosSaveCodec.RepairSlotCount];

        for (var i = 0; i < DosSaveCodec.RepairSlotCount; i++)
        {
            var start = i * DosSaveCodec.RepairSlotBytes;

            if (start + DosSaveCodec.RepairSlotBytes > data.Length)
            {
                slots[i] = new(false, 0, new byte[19]);
                continue;
            }

            var rec = data.Slice(start, DosSaveCodec.RepairSlotBytes);
            var occupied = rec[0] != 0;
            var readyTime = BinaryPrimitives.ReadUInt32LittleEndian(rec.Slice(1, 4));
            var rawItem = rec.Slice(5, 19).ToArray();
            slots[i] = new(occupied, readyTime, rawItem);
        }

        return slots;
    }

    /// <summary>Serializes up to 5 repair queue slots into an exact 120-byte RE*.0x buffer.</summary>
    public static byte[] WriteRepairJobs(IReadOnlyList<DosRepairSlotRecord> slots)
    {
        var output = new byte[DosSaveCodec.RepairFileBytes];
        var count = Math.Min(DosSaveCodec.RepairSlotCount, slots.Count);

        for (var i = 0; i < count; i++)
        {
            var slot = slots[i];
            var rec = output.AsSpan(i * DosSaveCodec.RepairSlotBytes, DosSaveCodec.RepairSlotBytes);
            rec[0] = slot.IsOccupied ? (byte)1 : (byte)0;
            BinaryPrimitives.WriteUInt32LittleEndian(rec.Slice(1, 4), slot.ReadyTimeMinutes);

            if (slot.RawItem19 != null)
                slot.RawItem19.AsSpan(0, Math.Min(19, slot.RawItem19.Length)).CopyTo(rec.Slice(5, 19));
        }

        return output;
    }

    private static void WriteProvinceLocations(IReadOnlyList<CityLocationRecord> locations, Span<byte> block)
    {
        var locCount = Math.Min(CityDataTable.LocationsPerProvince, locations.Count);

        for (var i = 0; i < locCount; i++)
        {
            var loc = locations[i];
            var entry = block.Slice(28 + i * CityDataTable.LocationEntryBytes, CityDataTable.LocationEntryBytes);
            WriteAsciiPadded(loc.Name, entry.Slice(0, 20));
            BinaryPrimitives.WriteUInt16LittleEndian(entry.Slice(20, 2), (ushort)Math.Clamp(loc.Position.X, 0, ushort.MaxValue));
            BinaryPrimitives.WriteUInt16LittleEndian(entry.Slice(22, 2), (ushort)Math.Clamp(loc.Position.Y, 0, ushort.MaxValue));
            entry[24] = loc.Flags;
        }
    }

    private static void WriteU16Triple(ushort[]? values, Span<byte> dst)
    {
        if (values == null)
            return;

        var count = Math.Min(SpellListDat.EffectSlots, values.Length);

        for (var i = 0; i < count; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(i * 2, 2), values[i]);
    }

    private static void WriteU8Triple(byte[]? values, Span<byte> dst)
    {
        if (values == null)
            return;

        var count = Math.Min(SpellListDat.EffectSlots, values.Length);

        for (var i = 0; i < count; i++)
            dst[i] = values[i];
    }

    private static void WriteAsciiPadded(string? text, Span<byte> dst)
    {
        dst.Clear();

        if (string.IsNullOrEmpty(text))
            return;

        var bytes = Encoding.ASCII.GetBytes(text);
        var len = Math.Min(bytes.Length, Math.Max(0, dst.Length - 1));
        bytes.AsSpan(0, len).CopyTo(dst[..len]);
    }
}
