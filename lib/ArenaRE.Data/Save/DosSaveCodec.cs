namespace ArenaRE;

/// <summary>Exact binary reader/writer for DOS Arena NAMES.DAT, SAVEGAME.00..09, and SAVEENGN.00..09.</summary>
public static class DosSaveCodec
{
    /// <summary>Total number of save slots (0..9).</summary>
    public const int SlotCount = 10;
    /// <summary>Byte stride of each slot label record in NAMES.DAT.</summary>
    public const int NameRecordBytes = 48;
    /// <summary>Maximum editable ASCII characters in a slot label.</summary>
    public const int MaxSlotNameLength = 47;
    /// <summary>Exact byte length of NAMES.DAT (10 x 48 = 480 bytes).</summary>
    public const int NamesFileBytes = SlotCount * NameRecordBytes;
    /// <summary>Classic VGA screenshot width in pixels (320).</summary>
    public const int ScreenshotWidth = 320;
    /// <summary>Classic VGA screenshot height in pixels (200).</summary>
    public const int ScreenshotHeight = 200;
    /// <summary>Exact byte length of the 320x200 indexed screenshot in SAVEGAME.0x (64,000 bytes).</summary>
    public const int ScreenshotBytes = ScreenshotWidth * ScreenshotHeight;
    /// <summary>Exact byte length of the 256-color 6-bit RGB palette in SAVEGAME.0x (768 bytes).</summary>
    public const int PaletteBytes = 768;
    /// <summary>Exact byte length of SAVEGAME.00..09 (166,631 bytes).</summary>
    public const int SaveGameBytes = 166631;
    /// <summary>Exact byte length of SAVEENGN.00..09 (17,983 bytes).</summary>
    public const int SaveEngnBytes = 17983;
    /// <summary>Exact byte length of the rotr16-XORed game-state block inside SAVEENGN.0x (0x0E4F = 3,663 bytes).</summary>
    public const int EncryptedGameStateBytes = 0x0E4F;
    /// <summary>Exact byte length of the engine level-state block inside SAVEGAME.0x (0x0DE7 = 3,559 bytes).</summary>
    public const int EngineLevelStateBytes = 0x0DE7;
    /// <summary>Cell count in a single 128x128 voxel plane (16,384 cells).</summary>
    public const int PlaneCellCount = 128 * 128;
    /// <summary>Byte length of a single 128x128 16-bit voxel plane (32,768 bytes).</summary>
    public const int PlaneBytes = PlaneCellCount * 2;
    /// <summary>Exact byte length of the creature records block inside SAVEENGN.0x (0x20F0 = 8,432 bytes).</summary>
    public const int CreatureBlockBytes = 0x20F0;
    /// <summary>Exact byte length of the floor loot piles block inside SAVEENGN.0x (0x15E0 = 5,600 bytes).</summary>
    public const int FloorPileBlockBytes = 0x15E0;
    /// <summary>Exact byte length of the active spell timers block inside SAVEENGN.0x (0x0120 = 288 bytes).</summary>
    public const int SpellTimerBlockBytes = 0x0120;
    /// <summary>Maximum persisted automap archive slots in AUTOMAP.0x (16).</summary>
    public const int AutomapSlotCount = 16;
    /// <summary>Byte length of an unpacked 128x128 automap visibility grid (16,384 bytes).</summary>
    public const int AutomapBufferBytes = 0x4000;
    /// <summary>Byte length of a 2-bit packed automap visibility grid (4,096 bytes).</summary>
    public const int AutomapPackedBytes = 0x1000;
    /// <summary>Byte length of the 32-bit location key header at the start of an automap record (4 bytes).</summary>
    public const int AutomapRecordHeaderBytes = 4;
    /// <summary>Maximum map note entries stored per automap slot (64).</summary>
    public const int AutomapMaxNotesPerRecord = 64;
    /// <summary>Byte stride of a single automap note record (64 bytes).</summary>
    public const int AutomapNoteRecordBytes = 0x40;
    /// <summary>Byte length of the NUL-terminated text buffer inside each automap note (60 bytes).</summary>
    public const int AutomapNoteTextBytes = 0x3C;
    /// <summary>Total bytes occupied by the 64 note records in an automap slot (4,096 bytes).</summary>
    public const int AutomapNotesBytes = AutomapMaxNotesPerRecord * AutomapNoteRecordBytes;
    /// <summary>Byte offset within an automap slot where the 2-bit packed visibility grid begins (0x1004).</summary>
    public const int AutomapPackedOffsetInRecord = 0x1004;
    /// <summary>Exact byte length of a single AUTOMAP.0x record (8,196 bytes).</summary>
    public const int AutomapRecordBytes = 0x2004;
    /// <summary>Exact byte length of a full AUTOMAP.0x file (131,136 bytes).</summary>
    public const int AutomapFileBytes = AutomapSlotCount * AutomapRecordBytes;
    /// <summary>Fixed 32-bit automap archive key for the Imperial Dungeons start dungeon.</summary>
    public const uint AutomapStartDungeonKey = 0xC0000000u;
    /// <summary>Unpacked visibility byte written for fully revealed squares (0x15).</summary>
    public const byte AutomapFullRevealValue = 0x15;
    /// <summary>Bit 0x8000 on an automap note's RawX field denoting screen-relative placement.</summary>
    public const ushort AutomapNoteScreenBit = 0x8000;
    /// <summary>Maximum byte capacity of the LOG.0x / LOGBOOK.0x FIFO journal buffer (2,000 bytes).</summary>
    public const int MaxLogbookBytes = 2000;
    /// <summary>Exact byte length of CITYDATA.0x (11,052 bytes).</summary>
    public const int CityDataFileBytes = CityDataTable.ProvinceCount * CityDataTable.ProvinceBlockBytes;
    /// <summary>Location flags bit 0x02 marking a discovered/entered dungeon in CITYDATA.0x.</summary>
    public const byte CityDataDungeonUsedBit = 0b0000_0010;
    /// <summary>Total custom player spell slots stored in SPELLS.0x (32).</summary>
    public const int CustomSpellSlotCount = 32;
    /// <summary>Total standard spell slots stored in SPELLSG.0x (128).</summary>
    public const int StandardSpellSlotCount = 128;
    /// <summary>Exact byte length of SPELLS.0x (2,720 bytes).</summary>
    public const int CustomSpellsFileBytes = CustomSpellSlotCount * SpellListDat.RecordBytes;
    /// <summary>Exact byte length of SPELLSG.0x (10,880 bytes).</summary>
    public const int StandardSpellsFileBytes = StandardSpellSlotCount * SpellListDat.RecordBytes;
    /// <summary>Total dungeon floor state records stored in STATES.0x (64 records).</summary>
    public const int StatesRecordCount = 64;
    /// <summary>Exact byte length of a single STATES.0x dungeon floor state record (450 bytes).</summary>
    public const int StatesRecordBytes = 0x01C2;
    /// <summary>Maximum persisted floor triggers in a STATES.0x record (64).</summary>
    public const int StatesMaxTriggers = 64;
    /// <summary>Byte length of the triggers array inside a STATES.0x record (256 bytes).</summary>
    public const int StatesTriggersBytes = 0x0100;
    /// <summary>Maximum persisted door locks in a STATES.0x record (64).</summary>
    public const int StatesMaxLocks = 64;
    /// <summary>Byte length of the locks array inside a STATES.0x record (192 bytes).</summary>
    public const int StatesLocksBytes = 0x00C0;
    /// <summary>Exact byte length of STATES.0x (28,800 bytes).</summary>
    public const int StatesFileBytes = StatesRecordCount * StatesRecordBytes;
    /// <summary>Exact byte length of a tavern rented room file IN*.0x (6 bytes).</summary>
    public const int TavernRoomFileBytes = 6;
    /// <summary>Maximum concurrent repair slots in an equipment store RE*.0x file (5).</summary>
    public const int RepairSlotCount = 5;
    /// <summary>Exact byte stride of a single repair slot in RE*.0x (24 bytes).</summary>
    public const int RepairSlotBytes = 0x18;
    /// <summary>Exact byte length of an equipment store RE*.0x repair file (120 bytes).</summary>
    public const int RepairFileBytes = RepairSlotCount * RepairSlotBytes;
    /// <summary>Number of exported 64x64 city wilderness quadrant blocks (WILD001..004).</summary>
    public const int WildBlockCount = 4;

    /// <summary>Applies the symmetric rotr16 XOR cipher in place over SAVEENGN's 0x0E4F-byte game state.</summary>
    public static void CryptSaveEngnState(Span<byte> buffer)
    {
        var count = buffer.Length;

        for (var i = 0; i < count; i++)
        {
            var rem = (ushort)(count - i);
            var rot = rem & 0x0F;
            var key = (byte)((ushort)((rem >> rot) | (rem << (16 - rot))) & 0xFF);
            buffer[i] ^= key;
        }
    }

    /// <summary>Encodes a 0..99 slot index into a 2-ASCII-byte little-endian digit word.</summary>
    public static ushort EncodeSlotDigits(int slotIndex)
    {
        var clamped = Math.Clamp(slotIndex, 0, 99);
        var tens = clamped / 10;
        var ones = clamped % 10;
        return (ushort)(((ones << 8) | tens) + 0x3030);
    }

    /// <summary>Formats a 0..99 slot index as a 2-digit DOS filename extension (e.g. "00".."09").</summary>
    public static string FormatSlotExtension(int slotIndex) => $"{Math.Clamp(slotIndex, 0, 99):D2}";

    /// <summary>Parses NAMES.DAT into 10 trimmed save slot labels.</summary>
    public static string[] ParseNames(ReadOnlySpan<byte> data)
    {
        var names = new string[SlotCount];

        for (var i = 0; i < SlotCount; i++)
        {
            var start = i * NameRecordBytes;

            if (start + NameRecordBytes > data.Length)
            {
                names[i] = "EMPTY";
                continue;
            }

            var rec = data.Slice(start, NameRecordBytes);
            var nul = rec.IndexOf((byte)0);
            names[i] = Encoding.ASCII.GetString(nul >= 0 ? rec[..nul] : rec);
        }

        return names;
    }

    /// <summary>Serializes 10 save slot labels into a 480-byte NAMES.DAT buffer.</summary>
    public static byte[] SerializeNames(IReadOnlyList<string> names)
    {
        var output = new byte[NamesFileBytes];

        for (var i = 0; i < SlotCount; i++)
        {
            var label = i < names.Count && !string.IsNullOrEmpty(names[i]) ? names[i] : "EMPTY";
            var bytes = Encoding.ASCII.GetBytes(label);
            var len = Math.Min(bytes.Length, MaxSlotNameLength);
            bytes.AsSpan(0, len).CopyTo(output.AsSpan(i * NameRecordBytes, len));
        }

        return output;
    }

    /// <summary>Reads a DOS save slot pair (SAVEGAME.xx and SAVEENGN.xx) without companion files.</summary>
    public static DosSaveSnapshot ReadSlot(int slotIndex, string slotName, ReadOnlySpan<byte> saveGame, ReadOnlySpan<byte> saveEngn) =>
        ReadSlot(slotIndex, slotName, saveGame, saveEngn, null);

    /// <summary>Reads a DOS save slot pair (SAVEGAME.xx and SAVEENGN.xx) and optional companion files.</summary>
    public static DosSaveSnapshot ReadSlot(
        int slotIndex,
        string slotName,
        ReadOnlySpan<byte> saveGame,
        ReadOnlySpan<byte> saveEngn,
        DosCompanionFiles? companions)
    {
        if (saveGame.Length < SaveGameBytes)
            throw new InvalidDataException($"Truncated SAVEGAME.{slotIndex:D2} ({saveGame.Length} bytes).");

        if (saveEngn.Length < SaveEngnBytes)
            throw new InvalidDataException($"Truncated SAVEENGN.{slotIndex:D2} ({saveEngn.Length} bytes).");

        var screen = new DosSaveScreenData(
            saveGame.Slice(0, ScreenshotBytes).ToArray(),
            saveGame.Slice(ScreenshotBytes, PaletteBytes).ToArray());
        var planes = new DosSaveLevelPlanes(
            ReadU16Plane(saveGame.Slice(0x10AE7, PlaneBytes)),
            ReadU16Plane(saveGame.Slice(0x18AE7, PlaneBytes)),
            ReadU16Plane(saveGame.Slice(0x20AE7, PlaneBytes)));

        var gameState = saveEngn.Slice(0, EncryptedGameStateBytes).ToArray();
        CryptSaveEngnState(gameState);
        var blocks = new DosSaveRuntimeBlocks(
            saveGame.Slice(ScreenshotBytes + PaletteBytes, EngineLevelStateBytes).ToArray(),
            gameState,
            saveEngn.Slice(EncryptedGameStateBytes, CreatureBlockBytes).ToArray(),
            saveEngn.Slice(EncryptedGameStateBytes + CreatureBlockBytes, FloorPileBlockBytes).ToArray(),
            saveEngn.Slice(EncryptedGameStateBytes + CreatureBlockBytes + FloorPileBlockBytes, SpellTimerBlockBytes).ToArray());
        return new(slotIndex, slotName, screen, planes, blocks, companions);
    }

    /// <summary>Serializes a <see cref="DosSaveSnapshot"/> back into exact SAVEGAME.xx and SAVEENGN.xx byte buffers.</summary>
    public static (byte[] SaveGame, byte[] SaveEngn) WriteSlot(DosSaveSnapshot snapshot)
    {
        var saveGame = new byte[SaveGameBytes];
        CopyBounded(snapshot.Screen.Pixels, saveGame.AsSpan(0, ScreenshotBytes));
        CopyBounded(snapshot.Screen.PaletteRgb6, saveGame.AsSpan(ScreenshotBytes, PaletteBytes));
        CopyBounded(snapshot.Blocks.EngineLevelState, saveGame.AsSpan(ScreenshotBytes + PaletteBytes, EngineLevelStateBytes));
        WriteU16Plane(snapshot.Planes.WallPlane, saveGame.AsSpan(0x10AE7, PlaneBytes));
        WriteU16Plane(snapshot.Planes.FloorPlane, saveGame.AsSpan(0x18AE7, PlaneBytes));
        WriteU16Plane(snapshot.Planes.CeilingPlane, saveGame.AsSpan(0x20AE7, PlaneBytes));

        var saveEngn = new byte[SaveEngnBytes];
        CopyBounded(snapshot.Blocks.DecryptedGameState, saveEngn.AsSpan(0, EncryptedGameStateBytes));
        CryptSaveEngnState(saveEngn.AsSpan(0, EncryptedGameStateBytes));
        CopyBounded(snapshot.Blocks.CreatureRecords, saveEngn.AsSpan(EncryptedGameStateBytes, CreatureBlockBytes));
        CopyBounded(snapshot.Blocks.FloorPiles, saveEngn.AsSpan(EncryptedGameStateBytes + CreatureBlockBytes, FloorPileBlockBytes));
        var timersOff = EncryptedGameStateBytes + CreatureBlockBytes + FloorPileBlockBytes;
        CopyBounded(snapshot.Blocks.SpellTimers, saveEngn.AsSpan(timersOff, SpellTimerBlockBytes));
        return (saveGame, saveEngn);
    }

    private static void CopyBounded(byte[] source, Span<byte> destination) =>
        source.AsSpan(0, Math.Min(destination.Length, source.Length)).CopyTo(destination);

    private static ushort[] ReadU16Plane(ReadOnlySpan<byte> raw)
    {
        var plane = new ushort[PlaneCellCount];

        for (var i = 0; i < PlaneCellCount; i++)
            plane[i] = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(i * 2, 2));

        return plane;
    }

    private static void WriteU16Plane(ReadOnlySpan<ushort> plane, Span<byte> destination)
    {
        var count = Math.Min(PlaneCellCount, plane.Length);

        for (var i = 0; i < count; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(i * 2, 2), plane[i]);
    }
}
