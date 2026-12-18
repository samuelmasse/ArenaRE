namespace ArenaRE;

/// <summary>Binary reader/writer and key computation for DOS Arena AUTOMAP.00..09 archives.</summary>
public static class DosAutomapCodec
{
    private static readonly byte[] AutomapDecodeTable = [0x00, 0x07, 0x0E, 0x15];

    /// <summary>Computes the 32-bit DOS automap archive key for an area without wilderness coordinates.</summary>
    public static uint ComputeAutomapKey(
        bool isStartDungeon,
        int areaKind,
        bool isOutdoors,
        int locationKind,
        int provinceIndex,
        int locationId,
        int floorLevel) =>
        ComputeAutomapKey(isStartDungeon, areaKind, isOutdoors, locationKind, provinceIndex, locationId, floorLevel, false, 0, 0, 0, 0);

    /// <summary>Computes the 32-bit DOS automap archive key including optional wilderness block and fine offsets.</summary>
    public static uint ComputeAutomapKey(
        bool isStartDungeon,
        int areaKind,
        bool isOutdoors,
        int locationKind,
        int provinceIndex,
        int locationId,
        int floorLevel,
        bool wildEntered,
        int wildBlockX,
        int wildBlockY,
        int wildFineX,
        int wildFineY)
    {
        if (isStartDungeon)
            return DosSaveCodec.AutomapStartDungeonKey;

        var wildX = (byte)wildBlockX;
        var wildY = (byte)wildBlockY;

        if ((ushort)wildFineX >= 0x2000)
            wildX++;

        if ((ushort)wildFineY >= 0x2000)
            wildY++;

        var locType = !isOutdoors && areaKind == 3 ? 3 : locationKind;
        var packedMeta = (byte)((((byte)(((byte)locType << 3) + (byte)provinceIndex)) << 3) | (byte)floorLevel);
        var key = ((uint)packedMeta << 24) | ((uint)(byte)locationId << 16);

        if (wildEntered)
            key |= ((uint)wildY << 8) | wildX;

        return key;
    }

    /// <summary>Packs a 16,384-byte (128x128) automap visibility grid into 4,096 2-bit bytes.</summary>
    public static void PackAutomap(ReadOnlySpan<byte> unpacked16384, Span<byte> packed4096)
    {
        if (unpacked16384.Length < DosSaveCodec.AutomapBufferBytes)
        {
            throw new ArgumentException(
                $"Expected at least {DosSaveCodec.AutomapBufferBytes} unpacked automap bytes.",
                nameof(unpacked16384));
        }

        if (packed4096.Length < DosSaveCodec.AutomapPackedBytes)
            throw new ArgumentException($"Expected at least {DosSaveCodec.AutomapPackedBytes} packed automap bytes.", nameof(packed4096));

        var src = 0;

        for (var group = 0; group < DosSaveCodec.AutomapPackedBytes; group++)
        {
            byte packed = 0;

            for (var sub = 0; sub < 4; sub++)
            {
                var sq = unpacked16384[src++];
                byte code = sq switch
                {
                    0x00 => 0,
                    0x07 => 1,
                    0x0E => 2,
                    _ => 3,
                };
                packed = (byte)((packed << 2) | code);
            }

            packed4096[group] = packed;
        }
    }

    /// <summary>Unpacks a 4,096-byte 2-bit automap grid into 16,384 visibility bytes using classic bit order.</summary>
    public static void UnpackAutomap(ReadOnlySpan<byte> packed4096, Span<byte> unpacked16384) =>
        UnpackAutomap(packed4096, unpacked16384, false);

    /// <summary>Unpacks a 4,096-byte 2-bit automap grid into 16,384 visibility bytes.</summary>
    public static void UnpackAutomap(ReadOnlySpan<byte> packed4096, Span<byte> unpacked16384, bool fixOrder)
    {
        if (packed4096.Length < DosSaveCodec.AutomapPackedBytes)
            throw new ArgumentException($"Expected at least {DosSaveCodec.AutomapPackedBytes} packed automap bytes.", nameof(packed4096));

        if (unpacked16384.Length < DosSaveCodec.AutomapBufferBytes)
        {
            throw new ArgumentException(
                $"Expected at least {DosSaveCodec.AutomapBufferBytes} unpacked automap bytes.",
                nameof(unpacked16384));
        }

        var dst = 0;

        for (var group = 0; group < DosSaveCodec.AutomapPackedBytes; group++)
        {
            var packed = packed4096[group];

            if (fixOrder)
                packed = (byte)((packed >> 6) | ((packed >> 2) & 0x0C) | ((packed << 2) & 0x30) | (packed << 6));

            for (var sub = 0; sub < 4; sub++)
            {
                unpacked16384[dst++] = AutomapDecodeTable[packed & 0x03];
                packed >>= 2;
            }
        }
    }

    /// <summary>Parses an AUTOMAP.0x archive using classic bit order.</summary>
    public static List<DosAutomapRecord> ParseAutomapFile(ReadOnlySpan<byte> data) => ParseAutomapFile(data, false);

    /// <summary>Parses an AUTOMAP.0x archive (up to 16 records of 0x2004 bytes) into decoded grids and notes.</summary>
    public static List<DosAutomapRecord> ParseAutomapFile(ReadOnlySpan<byte> data, bool fixOrder)
    {
        var records = new List<DosAutomapRecord>(DosSaveCodec.AutomapSlotCount);
        var slotCount = Math.Min(DosSaveCodec.AutomapSlotCount, data.Length / DosSaveCodec.AutomapRecordBytes);

        for (var slot = 0; slot < slotCount; slot++)
        {
            var rec = data.Slice(slot * DosSaveCodec.AutomapRecordBytes, DosSaveCodec.AutomapRecordBytes);
            var key = BinaryPrimitives.ReadUInt32LittleEndian(rec.Slice(0, DosSaveCodec.AutomapRecordHeaderBytes));

            if (key == 0)
                continue;

            var notes = ReadAutomapNotes(rec);
            var seen = new byte[DosSaveCodec.AutomapBufferBytes];
            UnpackAutomap(rec.Slice(DosSaveCodec.AutomapPackedOffsetInRecord, DosSaveCodec.AutomapPackedBytes), seen, fixOrder);
            records.Add(new(key, seen, notes));
        }

        return records;
    }

    /// <summary>Serializes up to 16 automap slot records into an exact 131,136-byte AUTOMAP.0x buffer.</summary>
    public static byte[] SerializeAutomapFile(IReadOnlyList<DosAutomapRecord> records)
    {
        var output = new byte[DosSaveCodec.AutomapFileBytes];
        var count = Math.Min(DosSaveCodec.AutomapSlotCount, records.Count);

        for (var slot = 0; slot < count; slot++)
        {
            var record = records[slot];
            var rec = output.AsSpan(slot * DosSaveCodec.AutomapRecordBytes, DosSaveCodec.AutomapRecordBytes);
            BinaryPrimitives.WriteUInt32LittleEndian(rec.Slice(0, DosSaveCodec.AutomapRecordHeaderBytes), record.LocationKey);
            WriteAutomapNotes(record.Notes, rec);

            if (record.Seen16384.Length >= DosSaveCodec.AutomapBufferBytes)
                PackAutomap(record.Seen16384, rec.Slice(DosSaveCodec.AutomapPackedOffsetInRecord, DosSaveCodec.AutomapPackedBytes));
        }

        return output;
    }

    private static List<DosAutomapNote> ReadAutomapNotes(ReadOnlySpan<byte> rec)
    {
        var notes = new List<DosAutomapNote>();

        for (var n = 0; n < DosSaveCodec.AutomapMaxNotesPerRecord; n++)
        {
            var off = DosSaveCodec.AutomapRecordHeaderBytes + n * DosSaveCodec.AutomapNoteRecordBytes;
            var noteSlice = rec.Slice(off, DosSaveCodec.AutomapNoteRecordBytes);
            var rawX = BinaryPrimitives.ReadUInt16LittleEndian(noteSlice.Slice(0, 2));

            if (rawX == 0)
                continue;

            var y = BinaryPrimitives.ReadUInt16LittleEndian(noteSlice.Slice(2, 2));
            var textSlice = noteSlice.Slice(4, DosSaveCodec.AutomapNoteTextBytes);
            var nul = textSlice.IndexOf((byte)0);
            var text = Encoding.ASCII.GetString(nul >= 0 ? textSlice[..nul] : textSlice);
            notes.Add(new(rawX, y, text));
        }

        return notes;
    }

    private static void WriteAutomapNotes(List<DosAutomapNote> notes, Span<byte> rec)
    {
        var noteWriteIdx = 0;

        for (var n = 0; n < notes.Count && noteWriteIdx < DosSaveCodec.AutomapMaxNotesPerRecord; n++)
        {
            var note = notes[n];

            if (!note.IsOccupied)
                continue;

            var off = DosSaveCodec.AutomapRecordHeaderBytes + noteWriteIdx * DosSaveCodec.AutomapNoteRecordBytes;
            var noteSlice = rec.Slice(off, DosSaveCodec.AutomapNoteRecordBytes);
            BinaryPrimitives.WriteUInt16LittleEndian(noteSlice.Slice(0, 2), note.RawX);
            BinaryPrimitives.WriteUInt16LittleEndian(noteSlice.Slice(2, 2), note.Y);
            var textBytes = Encoding.ASCII.GetBytes(note.Text ?? string.Empty);
            var textLen = Math.Min(textBytes.Length, DosSaveCodec.AutomapNoteTextBytes - 1);
            textBytes.AsSpan(0, textLen).CopyTo(noteSlice.Slice(4, textLen));
            noteWriteIdx++;
        }
    }
}
