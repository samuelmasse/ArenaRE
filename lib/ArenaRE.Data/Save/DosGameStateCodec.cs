namespace ArenaRE;

/// <summary>Decodes and encodes the decrypted 0x0E4F-byte DOS SAVEENGN game-state block.</summary>
public static class DosGameStateCodec
{
    private const int SideQuestSlotsPerTable = 4;
    private const int ErrandRecordBytes = 0x29;
    private const int PalaceQuestRecordBytes = 0x34;
    private const int WeatherProvinceSlots = 36;
    private const byte StartDungeonBit = 0x01;

    private const int GsGameFlags = 0x424;
    private const int GsPendingFlags = 0x426;
    private const int GsTotalMinutes = 0x428;
    private const int GsCalendarYear = 0x42C;
    private const int GsCalendarMonth = 0x42E;
    private const int GsCalendarDay = 0x430;
    private const int GsCalendarHour = 0x432;
    private const int GsCalendarMinute = 0x434;
    private const int GsAutomapNextSlot = 0x436;
    private const int GsUiFlags = 0x43C;
    private const int GsStartDungeonFlags = 0x440;
    private const int GsAreaKind = 0x442;
    private const int GsWildOriginX = 0x464;
    private const int GsWildOriginY = 0x466;
    private const int GsWildSavedX = 0x46C;
    private const int GsWildSavedY = 0x46E;
    private const int GsWildSavedHeading = 0x470;
    private const int GsWildSeed = 0x472;
    private const int GsWeekByte = 0x87C;
    private const int GsLocationName = 0x87E;
    private const int GsLocationTemplate = 0x892;
    private const int GsLocationGridDim = 0x89F;
    private const int GsLocationStartX = 0x8A0;
    private const int GsLocationStartY = 0x8A1;
    private const int GsProvinceIndex = 0x8A2;
    private const int GsLocationKind = 0x8A3;
    private const int GsLocationLocalX = 0x8A4;
    private const int GsLocationLocalY = 0x8A6;
    private const int GsLocationId = 0x8A8;
    private const int GsLocationMapRowY = 0x8AA;
    private const int GsClimateCode = 0x8AC;
    private const int GsRegionQuadrant = 0x8AD;
    private const int GsLocationWorldX = 0x8AE;
    private const int GsLocationWorldY = 0x8B0;
    private const int GsLocationSeed = 0x8B2;
    private const int GsWeatherByRegion = 0x8B6;
    private const int GsBuildingKind = 0xBA4;
    private const int GsErrandRecords = 0xC26;
    private const int GsPalaceQuestRecords = 0xCCA;
    private const int GsStaffActive = 0xDD2;
    private const int GsStaffPieces = 0xDD3;
    private const int GsStaffClueUnlocked = 0xDD4;
    private const int GsOutdoorFog = 0xDDD;
    private const int GsOutdoorFogWanted = 0xDDE;
    private const byte OutdoorFogVolumetricFlags = 0x03;
    private const int GsOutsideX = 0xE2A;
    private const int GsOutsideY = 0xE2C;

    /// <summary>Decodes the decrypted 0x0E4F-byte game-state buffer into structured save data.</summary>
    public static DosSaveGameStateData Read(ReadOnlySpan<byte> gs)
    {
        var player = DosPlayerSaveCodec.Read(gs);
        var clockFlags = ReadClockFlags(gs);
        var (geo, geoExtra, locExtra) = ReadGeography(gs);
        var quests = ReadQuests(gs);
        var rawQuests = DosGameStateRuntimeCodec.ReadRawQuests(gs);
        var runtimeMeta = DosGameStateRuntimeCodec.ReadRuntimeMeta(gs);
        return new(player, clockFlags, geo, geoExtra, quests, locExtra, rawQuests, runtimeMeta);
    }

    /// <summary>Encodes structured save data into a classic-compatible 0x0E4F-byte decrypted DOS game-state buffer.</summary>
    public static byte[] Write(DosSaveGameStateData data)
    {
        var gs = new byte[DosSaveCodec.EncryptedGameStateBytes];
        DosGameStateRuntimeCodec.WriteStaticDefaults(gs);
        DosPlayerSaveCodec.Write(gs, data.Player);
        WriteClockFlags(gs, data.ClockFlags);
        WriteGeography(gs, data.Geography, data.GeographyExtra, data.LocationExtra);
        WriteQuests(gs, data.Quests, data.RawQuests);
        DosGameStateRuntimeCodec.WriteRuntimeMeta(gs, data.RuntimeMeta);
        return gs;
    }

    internal static string ReadNullAscii(ReadOnlySpan<byte> slice)
    {
        var nul = slice.IndexOf((byte)0);
        return Encoding.ASCII.GetString(nul >= 0 ? slice[..nul] : slice);
    }

    internal static void WriteNullAscii(string text, Span<byte> dst)
    {
        dst.Clear();

        if (string.IsNullOrEmpty(text))
            return;

        var bytes = Encoding.ASCII.GetBytes(text);
        bytes.AsSpan(0, Math.Min(bytes.Length, Math.Max(0, dst.Length - 1))).CopyTo(dst);
    }

    private static DosSaveClockFlagsData ReadClockFlags(ReadOnlySpan<byte> gs)
    {
        var cal = new DosSaveCalendarData(
            BinaryPrimitives.ReadUInt32LittleEndian(gs.Slice(GsTotalMinutes, 4)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsCalendarYear, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsCalendarMonth, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsCalendarDay, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsCalendarHour, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsCalendarMinute, 2)));
        return new(
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsGameFlags, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsPendingFlags, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsUiFlags, 2)),
            (byte)(gs[GsAutomapNextSlot] & 0x0F),
            BinaryPrimitives.ReadUInt32LittleEndian(gs.Slice(GsWildSeed, 4)),
            gs[GsWeekByte],
            cal);
    }

    private static void WriteClockFlags(Span<byte> gs, DosSaveClockFlagsData cf)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsGameFlags, 2), cf.GameFlags);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsPendingFlags, 2), cf.PendingFlags);
        BinaryPrimitives.WriteUInt32LittleEndian(gs.Slice(GsTotalMinutes, 4), cf.Calendar.TotalMinutes);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsCalendarYear, 2), cf.Calendar.Year);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsCalendarMonth, 2), cf.Calendar.Month);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsCalendarDay, 2), cf.Calendar.Day);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsCalendarHour, 2), cf.Calendar.Hour);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsCalendarMinute, 2), cf.Calendar.Minute);
        gs[GsAutomapNextSlot] = (byte)(cf.AutomapNextSlot & 0x0F);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsUiFlags, 2), cf.UiFlags);
        BinaryPrimitives.WriteUInt32LittleEndian(gs.Slice(GsWildSeed, 4), cf.WildSeed);
        gs[GsWeekByte] = cf.WeekByte;
    }

    private static (DosSaveGeographyData Geo, DosSaveGeographyExtraData Extra, DosSaveLocationExtra LocExtra) ReadGeography(
        ReadOnlySpan<byte> gs)
    {
        var locationId = BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsLocationId, 2));
        var geo = new DosSaveGeographyData(
            gs[GsAreaKind],
            ReadNullAscii(gs.Slice(GsLocationName, 20)),
            ReadNullAscii(gs.Slice(GsLocationTemplate, 13)),
            gs[GsProvinceIndex],
            gs[GsLocationKind],
            locationId,
            gs[GsClimateCode],
            gs[GsRegionQuadrant]);
        var outside = new DosSaveOutsideCoords(
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsWildOriginX, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsWildOriginY, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsWildSavedX, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsWildSavedY, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsWildSavedHeading, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsOutsideX, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsOutsideY, 2)));
        var worldX = BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsLocationWorldX, 2));
        var worldY = BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsLocationWorldY, 2));
        var mapRowY = BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsLocationMapRowY, 2));
        var extra = new DosSaveGeographyExtraData(
            ((uint)worldY << 16) | worldX,
            mapRowY,
            BinaryPrimitives.ReadUInt32LittleEndian(gs.Slice(GsLocationSeed, 4)),
            gs.Slice(GsWeatherByRegion, WeatherProvinceSlots).ToArray(),
            gs[GsBuildingKind],
            (gs[GsOutdoorFog] & 0x7F) != 0,
            outside);
        var locExtra = new DosSaveLocationExtra(
            gs[GsLocationGridDim],
            gs[GsLocationStartX],
            gs[GsLocationStartY],
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsLocationLocalX, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(gs.Slice(GsLocationLocalY, 2)),
            mapRowY,
            worldX,
            worldY);
        return (geo, extra, locExtra);
    }

    private static void WriteGeography(
        Span<byte> gs,
        DosSaveGeographyData geo,
        DosSaveGeographyExtraData extra,
        DosSaveLocationExtra loc)
    {
        gs[GsAreaKind] = geo.AreaKind;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsWildOriginX, 2), extra.OutsideCoords.WildOriginX);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsWildOriginY, 2), extra.OutsideCoords.WildOriginY);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsWildSavedX, 2), extra.OutsideCoords.WildSavedX);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsWildSavedY, 2), extra.OutsideCoords.WildSavedY);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsWildSavedHeading, 2), extra.OutsideCoords.WildSavedHeading);
        WriteNullAscii(geo.LocationName, gs.Slice(GsLocationName, 20));
        WriteNullAscii(geo.MifName, gs.Slice(GsLocationTemplate, 13));
        gs[GsLocationGridDim] = loc.GridDimension;
        gs[GsLocationStartX] = loc.StartX;
        gs[GsLocationStartY] = loc.StartY;
        gs[GsProvinceIndex] = geo.ProvinceIndex;
        gs[GsLocationKind] = geo.LocationKind;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsLocationLocalX, 2), loc.LocalX);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsLocationLocalY, 2), loc.LocalY);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsLocationId, 2), geo.LocationId);
        var mapRowY = loc.MapRowY != 0 ? loc.MapRowY : extra.CitySeedWord;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsLocationMapRowY, 2), mapRowY);
        gs[GsClimateCode] = geo.ClimateCode;
        gs[GsRegionQuadrant] = geo.RegionQuadrantByte;

        var worldX = loc.WorldX != 0 ? loc.WorldX : (ushort)(extra.LocationNameSeed & 0xFFFFu);
        var worldY = loc.WorldY != 0 ? loc.WorldY : (ushort)(extra.LocationNameSeed >> 16);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsLocationWorldX, 2), worldX);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsLocationWorldY, 2), worldY);
        BinaryPrimitives.WriteUInt32LittleEndian(gs.Slice(GsLocationSeed, 4), extra.LocationSeed);
        extra.WeatherByRegion.AsSpan(0, Math.Min(WeatherProvinceSlots, extra.WeatherByRegion.Length))
            .CopyTo(gs.Slice(GsWeatherByRegion, WeatherProvinceSlots));
        gs[GsBuildingKind] = extra.BuildingKind;
        var fogFlags = extra.IsOutdoorFog ? OutdoorFogVolumetricFlags : (byte)0;
        gs[GsOutdoorFog] = fogFlags;
        gs[GsOutdoorFogWanted] = fogFlags;
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsOutsideX, 2), extra.OutsideCoords.OutsideX);
        BinaryPrimitives.WriteUInt16LittleEndian(gs.Slice(GsOutsideY, 2), extra.OutsideCoords.OutsideY);
    }

    private static DosSaveQuestData ReadQuests(ReadOnlySpan<byte> gs)
    {
        var sideQuests = new List<DosSaveSideQuestEntry>();
        ReadSideQuestTable(gs, GsPalaceQuestRecords, PalaceQuestRecordBytes, false, sideQuests);
        ReadSideQuestTable(gs, GsErrandRecords, ErrandRecordBytes, true, sideQuests);
        return new(
            (gs[GsStartDungeonFlags] & StartDungeonBit) != 0,
            gs[GsStaffActive] != 0,
            gs[GsStaffPieces],
            gs[GsStaffClueUnlocked],
            sideQuests);
    }

    private static void ReadSideQuestTable(
        ReadOnlySpan<byte> gs,
        int tableOffset,
        int recordBytes,
        bool isErrand,
        List<DosSaveSideQuestEntry> output)
    {
        for (var i = 0; i < SideQuestSlotsPerTable; i++)
        {
            var rec = gs.Slice(tableOffset + i * recordBytes, recordBytes);
            var seed = BinaryPrimitives.ReadUInt32LittleEndian(rec.Slice(0x00, 4));
            var flags = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(0x04, 2));
            var startMin = BinaryPrimitives.ReadUInt32LittleEndian(rec.Slice(0x08, 4));
            var deadline = BinaryPrimitives.ReadUInt32LittleEndian(rec.Slice(0x0C, 4));
            var reward = BinaryPrimitives.ReadUInt32LittleEndian(rec.Slice(0x18, 4));

            if (flags == 0 || (seed == 0 && reward == 0 && deadline == 0))
                continue;

            output.Add(new(isErrand, i, seed, flags, startMin, deadline, reward, new(rec[0x24], rec[0x25])));
        }
    }

    private static void WriteQuests(Span<byte> gs, DosSaveQuestData q, DosSaveRawQuests raw)
    {
        gs[GsStartDungeonFlags] = q.StartDungeonActive ? StartDungeonBit : (byte)0;

        if (raw.MainQuest11 is { Length: > 0 })
        {
            DosGameStateRuntimeCodec.WriteRawQuests(gs, raw);
            return;
        }

        gs[GsStaffActive] = q.StaffActive ? (byte)1 : (byte)0;
        gs[GsStaffPieces] = q.StaffPieces;
        gs[GsStaffClueUnlocked] = q.StaffPieceMask;
        DosGameStateRuntimeCodec.WriteRawQuests(gs, raw);
        WriteFallbackSideQuests(gs, q.SideQuests);
    }

    private static void WriteFallbackSideQuests(Span<byte> gs, List<DosSaveSideQuestEntry> sideQuests)
    {
        for (var i = 0; i < sideQuests.Count; i++)
        {
            var entry = sideQuests[i];

            if ((uint)entry.LocalSlot >= SideQuestSlotsPerTable)
                continue;

            var stride = entry.IsErrand ? ErrandRecordBytes : PalaceQuestRecordBytes;
            var baseOff = (entry.IsErrand ? GsErrandRecords : GsPalaceQuestRecords) + entry.LocalSlot * stride;
            var rec = gs.Slice(baseOff, stride);
            rec.Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(rec.Slice(0x00, 4), entry.Seed);
            BinaryPrimitives.WriteUInt16LittleEndian(rec.Slice(0x04, 2), entry.Flags);
            BinaryPrimitives.WriteUInt32LittleEndian(rec.Slice(0x08, 4), entry.StartMinutes);
            BinaryPrimitives.WriteUInt32LittleEndian(rec.Slice(0x0C, 4), entry.DeadlineMinutes);
            BinaryPrimitives.WriteUInt32LittleEndian(rec.Slice(0x18, 4), entry.RewardGold);
            rec[0x24] = (byte)entry.TargetLocationAndProvince.X;
            rec[0x25] = (byte)entry.TargetLocationAndProvince.Y;
        }
    }
}
