namespace ArenaRE;

/// <summary>Decodes and encodes DOS static defaults, 23 actor slots, and raw quest tables inside SAVEENGN game state.</summary>
internal static class DosGameStateRuntimeCodec
{
    private const int GsStaticFlag438 = 0x438;
    private const int GsWildLastX = 0x45C;
    private const int GsWildLastY = 0x45E;
    private const int GsCreatureMarks = 0x47E;
    private const int CreatureMarksBytes = 48;
    private const int GsFailedQuests = 0x8DA;
    private const int FailedQuestsBytes = 48;
    private const int FailedAndResetBytes = 53;
    private const int GsActorSlots = 0x90F;
    private const int GsDetailReach = 0xB93;
    private const int GsMusicVolume = 0xB96;
    private const int GsSoundVolume = 0xB97;
    private const int GsControlDefaults = 0xB9B;
    private const int GsWeaponClass = 0xBA5;
    private const int GsCurrentSongOffset = 0xBB2;
    private const int GsClimateBand = 0xC04;
    private const int GsUnstickOffsets = 0xC06;
    private const int GsTavernErrands = 0xC26;
    private const int TavernErrandsBytes = 164;
    private const int GsPalaceQuests = 0xCCA;
    private const int PalaceQuestsBytes = 208;
    private const int GsActiveQuestPtr = 0xDCE;
    private const int GsMainQuest = 0xDD2;
    private const int MainQuestBytes = 11;
    private const int GsActiveFaces = 0xE30;
    private const int ActiveFacesBytes = 9;
    private const int GsArtifactQuest = 0xE39;
    private const int ArtifactQuestBytes = 19;
    private const int GsBuildingSongOffset = 0xE4C;
    private const int GsLevelPileCount = 0xE4E;

    private static ReadOnlySpan<byte> ClassicUnstickOffsets =>
        [0xFE, 0xFE, 0x00, 0xFF, 0x02, 0xFF, 0xFE, 0xFF, 0x00, 0x00, 0x02, 0x00, 0xFE, 0x00, 0x00, 0x01, 0x02, 0x01];

    /// <summary>Decodes the raw DOS quest blocks, failed history, active faces, and active quest pointer.</summary>
    public static DosSaveRawQuests ReadRawQuests(ReadOnlySpan<byte> gs) => new(
        gs.Slice(GsMainQuest, MainQuestBytes).ToArray(),
        gs.Slice(GsArtifactQuest, ArtifactQuestBytes).ToArray(),
        gs.Slice(GsTavernErrands, TavernErrandsBytes).ToArray(),
        gs.Slice(GsPalaceQuests, PalaceQuestsBytes).ToArray(),
        gs.Slice(GsFailedQuests, FailedQuestsBytes).ToArray(),
        gs.Slice(GsActiveFaces, ActiveFacesBytes).ToArray(),
        BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsActiveQuestPtr, 2)));

    /// <summary>Decodes engine detail/volume settings, weapon class, climate band, interior song, pile count, and 23 actor slots.</summary>
    public static DosSaveRuntimeMeta ReadRuntimeMeta(ReadOnlySpan<byte> gs)
    {
        var slots = new DosActorSlotRecord[DosActorSlotRecord.TotalSlotCount];

        for (var i = 0; i < slots.Length; i++)
        {
            var slotSpan = gs.Slice(GsActorSlots + i * DosActorSlotRecord.DosRecordBytes, DosActorSlotRecord.DosRecordBytes);
            slots[i] = DosActorSlotRecord.Read(slotSpan);
        }

        return new(
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsDetailReach, 2)),
            gs[GsMusicVolume],
            gs[GsSoundVolume],
            gs[GsWeaponClass],
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsClimateBand, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsBuildingSongOffset, 2)),
            gs[GsLevelPileCount],
            slots);
    }

    /// <summary>Writes classic DOS DGROUP defaults that ACD.EXE expects to stay populated across save/load.</summary>
    public static void WriteStaticDefaults(Span<byte> gs)
    {
        gs[GsStaticFlag438] = 0x01;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsWildLastX, 2), 0xFFFF);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsWildLastY, 2), 0xFFFF);
        gs.Slice(GsCreatureMarks, CreatureMarksBytes).Fill(0xFF);
        gs.Slice(GsFailedQuests, FailedAndResetBytes).Fill(0xFF);
        gs[GsControlDefaults] = 0x01;
        gs[GsControlDefaults + 1] = 0x01;
        gs[GsControlDefaults + 2] = 0x01;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsCurrentSongOffset, 2), DosSaveRuntimeMeta.NoSongOffset);
        ClassicUnstickOffsets.CopyTo(gs.Slice(GsUnstickOffsets, ClassicUnstickOffsets.Length));
        gs.Slice(GsActiveFaces, ActiveFacesBytes).Fill(0xFF);
        gs[GsArtifactQuest] = 0xFF;
        gs[GsArtifactQuest + 5] = 0xFF;
        gs[GsArtifactQuest + 6] = 0xFF;
        gs[GsArtifactQuest + 7] = 0xFF;
        gs[GsArtifactQuest + 8] = 0xFF;
    }

    /// <summary>Writes raw DOS quest blocks, failed history, active faces, and active quest pointer.</summary>
    public static void WriteRawQuests(Span<byte> gs, DosSaveRawQuests raw)
    {
        CopyBounded(raw.MainQuest11, gs.Slice(GsMainQuest, MainQuestBytes));
        CopyBounded(raw.ArtifactQuest19, gs.Slice(GsArtifactQuest, ArtifactQuestBytes));
        CopyBounded(raw.TavernErrands164, gs.Slice(GsTavernErrands, TavernErrandsBytes));
        CopyBounded(raw.PalaceQuests208, gs.Slice(GsPalaceQuests, PalaceQuestsBytes));
        CopyBounded(raw.FailedQuests48, gs.Slice(GsFailedQuests, FailedQuestsBytes));
        CopyBounded(raw.ActiveFaces9, gs.Slice(GsActiveFaces, ActiveFacesBytes));
        var ptr = raw.ActiveQuestPtr != 0 ? raw.ActiveQuestPtr : DosSaveRawQuests.DefaultActiveQuestPtr;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsActiveQuestPtr, 2), ptr);
    }

    /// <summary>Writes runtime engine settings, weapon class, climate band, interior song, pile count, and 23 actor slots.</summary>
    public static void WriteRuntimeMeta(Span<byte> gs, DosSaveRuntimeMeta meta)
    {
        var detailReach = meta.DetailReach > 0 ? meta.DetailReach : DosSaveRuntimeMeta.DefaultDetailReach;
        var musicVol = meta.MusicVolume > 0 ? meta.MusicVolume : DosSaveRuntimeMeta.DefaultVolume;
        var soundVol = meta.SoundVolume > 0 ? meta.SoundVolume : DosSaveRuntimeMeta.DefaultVolume;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsDetailReach, 2), detailReach);
        gs[GsMusicVolume] = musicVol;
        gs[GsSoundVolume] = soundVol;
        gs[GsWeaponClass] = meta.WeaponClass;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsClimateBand, 2), meta.ClimateBand);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsBuildingSongOffset, 2), meta.BuildingSongOffset);
        gs[GsLevelPileCount] = meta.LevelPileCount;

        for (var i = 0; i < DosActorSlotRecord.TotalSlotCount; i++)
        {
            var slot = meta.ActorSlots != null && i < meta.ActorSlots.Length
                ? meta.ActorSlots[i]
                : DosActorSlotRecord.CreateInactive(i >= DosActorSlotRecord.TownsfolkSlotCount);
            slot.Write(gs.Slice(GsActorSlots + i * DosActorSlotRecord.DosRecordBytes, DosActorSlotRecord.DosRecordBytes));
        }
    }

    private static void CopyBounded(byte[]? src, Span<byte> dst)
    {
        if (src == null || src.Length == 0)
            return;

        src.AsSpan(0, Math.Min(src.Length, dst.Length)).CopyTo(dst);
    }
}
