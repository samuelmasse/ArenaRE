namespace ArenaRE;

/// <summary>Binary DOS save codecs for Main Quest, Artifact Quest, Palace Quest, and Tavern Errand blocks.</summary>
public static class WorldQuestCodec
{
    /// <summary>Reads the 11-byte Main Quest state block.</summary>
    public static MainQuestState ReadMainQuest(ReadOnlySpan<byte> src) => new()
    {
        Active = src[0] != 0,
        Stage = src[1],
        ClueDungeonUnlocked = src[2] != 0,
        Accepted = src[3] != 0,
        DreamShown = src[4] != 0,
        Spoken = src[5] != 0,
        Ready = src[6] != 0,
        ClueRecovered = src[7] != 0,
        PiecePickedUp = src[8] != 0,
        ClueItemCarried = src[9] != 0,
        Reserved80 = src[10],
    };

    /// <summary>Writes the 11-byte Main Quest state block.</summary>
    public static void WriteMainQuest(in MainQuestState state, Span<byte> dst)
    {
        dst[0] = state.Active ? (byte)1 : (byte)0;
        dst[1] = state.Stage;
        dst[2] = state.ClueDungeonUnlocked ? (byte)1 : (byte)0;
        dst[3] = state.Accepted ? (byte)1 : (byte)0;
        dst[4] = state.DreamShown ? (byte)1 : (byte)0;
        dst[5] = state.Spoken ? (byte)1 : (byte)0;
        dst[6] = state.Ready ? (byte)1 : (byte)0;
        dst[7] = state.ClueRecovered ? (byte)1 : (byte)0;
        dst[8] = state.PiecePickedUp ? (byte)1 : (byte)0;
        dst[9] = state.ClueItemCarried ? (byte)1 : (byte)0;
        dst[10] = state.Reserved80;
    }

    /// <summary>Reads the 19-byte Artifact Quest state block.</summary>
    public static ArtifactQuestState ReadArtifactQuest(ReadOnlySpan<byte> src) => new()
    {
        Step = src[0x00],
        TavernSeed = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x01, 4)),
        Primary = new() { Local = src[0x05], Province = src[0x06] },
        Second = new() { Local = src[0x07], Province = src[0x08] },
        Flags = src[0x09],
        DoneMask = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x0A, 2)),
        Timing = new()
        {
            StartTime = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x0C, 4)),
            WaitDays = src[0x10],
        },
        TargetOrPrice = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x11, 2)),
    };

    /// <summary>Writes the 19-byte Artifact Quest state block.</summary>
    public static void WriteArtifactQuest(in ArtifactQuestState state, Span<byte> dst)
    {
        dst[0x00] = state.Step;
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x01, 4), state.TavernSeed);
        dst[0x05] = state.Primary.Local;
        dst[0x06] = state.Primary.Province;
        dst[0x07] = state.Second.Local;
        dst[0x08] = state.Second.Province;
        dst[0x09] = state.Flags;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x0A, 2), state.DoneMask);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x0C, 4), state.Timing.StartTime);
        dst[0x10] = state.Timing.WaitDays;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x11, 2), state.TargetOrPrice);
    }

    /// <summary>Reads a 52-byte Palace quest record.</summary>
    public static PalaceQuestRecord ReadPalaceQuest(ReadOnlySpan<byte> src) => new()
    {
        Header = ReadHeader(src),
        Endpoints = ReadEndpoints(src),
        Word26 = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x26, 2)),
        PersonSex = src[0x28],
        Detail = new()
        {
            NearFlag = src[0x29],
            Reserved2A = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x2A, 4)),
            TargetKind = src[0x2E],
            TargetClass = src[0x2F],
            MonsterType = src[0x30],
            AreaSubType = src[0x31],
            PersonVariant = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x32, 2)),
        },
    };

    /// <summary>Writes a 52-byte Palace quest record.</summary>
    public static void WritePalaceQuest(in PalaceQuestRecord rec, Span<byte> dst)
    {
        WriteHeader(in rec.Header, dst);
        WriteEndpoints(in rec.Endpoints, dst);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x26, 2), rec.Word26);
        dst[0x28] = rec.PersonSex;
        dst[0x29] = rec.Detail.NearFlag;
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x2A, 4), rec.Detail.Reserved2A);
        dst[0x2E] = rec.Detail.TargetKind;
        dst[0x2F] = rec.Detail.TargetClass;
        dst[0x30] = rec.Detail.MonsterType;
        dst[0x31] = rec.Detail.AreaSubType;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x32, 2), rec.Detail.PersonVariant);
    }

    /// <summary>Reads a 41-byte Tavern errand record.</summary>
    public static TavernErrandRecord ReadTavernErrand(ReadOnlySpan<byte> src) => new()
    {
        Header = ReadHeader(src),
        Endpoints = ReadEndpoints(src),
        Word26 = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x26, 2)),
        PersonSex = src[0x28],
    };

    /// <summary>Writes a 41-byte Tavern errand record.</summary>
    public static void WriteTavernErrand(in TavernErrandRecord rec, Span<byte> dst)
    {
        WriteHeader(in rec.Header, dst);
        WriteEndpoints(in rec.Endpoints, dst);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x26, 2), rec.Word26);
        dst[0x28] = rec.PersonSex;
    }

    private static QuestRecordHeader ReadHeader(ReadOnlySpan<byte> src) => new()
    {
        Word0 = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x00, 4)),
        Flags = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x04, 2)),
        SubValue = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x06, 2)),
        StartMinutes = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x08, 4)),
        DeadlineMinutes = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x0C, 4)),
        QuestSeed = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x1E, 4)),
    };

    private static void WriteHeader(in QuestRecordHeader header, Span<byte> dst)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x00, 4), header.Word0);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x04, 2), header.Flags);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x06, 2), header.SubValue);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x08, 4), header.StartMinutes);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x0C, 4), header.DeadlineMinutes);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x1E, 4), header.QuestSeed);
    }

    private static QuestRecordEndpoints ReadEndpoints(ReadOnlySpan<byte> src) => new()
    {
        Giver = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x10, 4)),
        Goal = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x14, 4)),
        RewardGold = BinaryPrimitives.ReadUInt32LittleEndian(src.Slice(0x18, 4)),
        BonusGold = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x1C, 2)),
        PlaceKind = BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x22, 2)),
        TargetLocationId = src[0x24],
        GiverLocationId = src[0x25],
    };

    private static void WriteEndpoints(in QuestRecordEndpoints ep, Span<byte> dst)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x10, 4), ep.Giver);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x14, 4), ep.Goal);
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(0x18, 4), ep.RewardGold);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x1C, 2), ep.BonusGold);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x22, 2), ep.PlaceKind);
        dst[0x24] = ep.TargetLocationId;
        dst[0x25] = ep.GiverLocationId;
    }
}
