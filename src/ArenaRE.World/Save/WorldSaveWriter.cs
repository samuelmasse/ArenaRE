namespace ArenaRE;

/// <summary>Builds a complete classic-compatible save snapshot from the active playthrough world and level state.</summary>
[World]
public class WorldSaveWriter(
    WorldClock clock,
    WorldPlayer player,
    WorldGeography geography,
    WorldQuests quests,
    WorldSessionState state,
    WorldCompanionWriter companionWriter)
{
    private const ushort GameFlagThunder = 0b0000_0000_0000_0001;
    private const ushort GameFlagSpellsLoaded = 0b0010_0000_0000_0000;
    private const ushort GameFlagReturnToWild = 0b0100_0000_0000_0000;
    private const ushort GameFlagTransientClearMask = 0b1111_1001_1111_1011;
    private const ushort PendingFlagClassicMask = 0b0010_0000_0000_0000;
    private const ushort UiFlagBreakIn = 0b0000_0000_1000_0000;
    private const ushort UiFlagScreenKept = 0b0000_0010_0000_0000;
    private const ushort MapFlagOutdoors = 0b0000_0000_0000_0100;
    private const ushort MapFlagFullDaylight = 0b1000_0000_0000_0000;
    private const ushort LevelFlagFogActive = 0b0000_0000_0010_0000;
    private const ushort LevelFlagWilderness = 0b0000_0010_0000_0000;
    private const byte StaffPiecesCompletedSentinel = 9;

    /// <summary>Builds a save snapshot using default session extras and companion bundle.</summary>
    public DosSaveSnapshot BuildSave(
        int slotIndex,
        string slotLabel,
        ReadOnlySpan<byte> screenshotPixels,
        ReadOnlySpan<byte> paletteRgb6,
        WorldSaveLevelInput level) =>
        BuildSave(slotIndex, slotLabel, screenshotPixels, paletteRgb6, level, default);

    /// <summary>Builds a complete save snapshot from current session, level, and extra metadata.</summary>
    public DosSaveSnapshot BuildSave(
        int slotIndex,
        string slotLabel,
        ReadOnlySpan<byte> screenshotPixels,
        ReadOnlySpan<byte> paletteRgb6,
        WorldSaveLevelInput level,
        WorldSaveExtras extras)
    {
        var gs = WriteGameState(extras);
        var eng = WriteEngineState(level, extras);
        var buffers = state.Save.Buffers;

        var pixelsOut = CopyFixedBuffer(
            screenshotPixels.IsEmpty && buffers.PendingSaveScreenshot != null ? buffers.PendingSaveScreenshot : screenshotPixels,
            DosSaveCodec.ScreenshotBytes);
        var paletteOut = CopyFixedBuffer(
            paletteRgb6.IsEmpty && buffers.PendingSavePalette != null ? buffers.PendingSavePalette : paletteRgb6,
            DosSaveCodec.PaletteBytes);
        var creaturesOut = CopyFixedBuffer(
            extras.CreatureRecords ?? buffers.LoadedCreatureRecords,
            DosSaveCodec.CreatureBlockBytes);
        var pilesOut = CopyFixedBuffer(
            extras.FloorPiles ?? buffers.LoadedFloorPiles,
            DosSaveCodec.FloorPileBlockBytes);
        var timersOut = CopyFixedBuffer(
            extras.SpellTimers ?? buffers.LoadedSpellTimers,
            DosSaveCodec.SpellTimerBlockBytes);
        var companions = extras.Companions ?? companionWriter.Build();

        return new(
            slotIndex,
            slotLabel,
            new(pixelsOut, paletteOut),
            new([.. level.WallPlane], [.. level.FloorPlane], [.. level.CeilingPlane]),
            new(eng, gs, creaturesOut, pilesOut, timersOut),
            companions);
    }

    private byte[] WriteGameState(WorldSaveExtras extras)
    {
        var activeCityData = state.Save.Meta.SavedCityData ?? geography.CityData;
        var locExtra = WorldSaveLocationMapper.BuildLocationExtra(geography, activeCityData);
        var rawQuests = WorldSaveQuestMapper.BuildRawQuests(quests, player, state.Save.Extras.SavedActiveQuestPtr);
        var gameData = new DosSaveGameStateData(
            WorldSavePlayerMapper.BuildPlayerSaveData(player),
            BuildClockFlagsSaveData(),
            BuildGeographySaveData(),
            BuildGeographyExtraSaveData(locExtra),
            BuildQuestSummaryData(),
            locExtra,
            rawQuests,
            BuildRuntimeMeta(extras));
        return DosGameStateCodec.Write(gameData);
    }

    private byte[] WriteEngineState(WorldSaveLevelInput level, WorldSaveExtras extras)
    {
        var meta = state.Save.Meta;
        var savedExtras = state.Save.Extras;
        var mapFlags = ResolveSavedMapFlags(level.MapFlags ?? meta.SavedMapFlags);
        var levelFlags = ResolveSavedLevelFlags(extras.LevelFlags ?? meta.SavedLevelFlags);
        var pose = new DosSaveEnginePose(
            level.PlayerPos,
            (ushort)(level.Heading & 0x1FF),
            level.MapSize ?? meta.SavedMapSize,
            mapFlags,
            levelFlags);
        var view = ResolveEngineViewData(extras, savedExtras);
        var engData = new DosSaveEngineLevelData(
            geography.Weather.ActiveWeatherCode,
            (byte)geography.Place.CurrentFloorLevel,
            level.InfName ?? meta.SavedInfName,
            pose,
            [.. (extras.Locks ?? meta.SavedLocks)],
            [.. (extras.Triggers ?? meta.SavedTriggers)],
            view);
        return DosEngineStateCodec.Write(engData);
    }

    private DosSaveEngineViewData ResolveEngineViewData(WorldSaveExtras extras, WorldSavedLevelExtras savedExtras)
    {
        if (extras.Extended is { } ext)
            return ext.EngineView;

        var walkSpeed = (ushort)Math.Clamp(20 + player.Vitals.Derived.Combat.SpeedMod, 20, 64);
        var turnSpeed = (ushort)(walkSpeed >= 30 ? 19 : 17);
        var playerRadius = savedExtras.SavedPlayerLightRadius > 0
            ? savedExtras.SavedPlayerLightRadius
            : DosSaveEngineLimits.Default.PlayerLightRadius;
        var limits = new DosSaveEngineLimits(walkSpeed, turnSpeed, 10, 0x0800, playerRadius);
        var levelFile = WorldSaveLocationMapper.ResolveEngineLevelFile(geography, savedExtras.SavedLevelFile);
        var levelName = !string.IsNullOrWhiteSpace(savedExtras.SavedLevelName)
            ? savedExtras.SavedLevelName
            : $"level{geography.Place.CurrentFloorLevel + 1}";
        var mifHeader = savedExtras.SavedMifHeader ?? BuildDefaultMifHeader();
        return new(
            levelName,
            levelFile,
            mifHeader,
            limits,
            [.. savedExtras.SavedLights],
            [.. savedExtras.SavedTargets]);
    }

    private byte[] BuildDefaultMifHeader()
    {
        var hdr = new byte[DosSaveEngineViewData.MifHeaderBytes];
        var area = geography.Location.AreaKind;

        if (area is ArenaAreaKind.StartDungeon or ArenaAreaKind.Dungeon or ArenaAreaKind.Interior)
            hdr[0x13] = (byte)Math.Max(1, geography.Place.CurrentFloorLevel + 1);

        return hdr;
    }

    private DosSaveRuntimeMeta BuildRuntimeMeta(WorldSaveExtras extras)
    {
        if (extras.Extended is { } ext)
            return ext.RuntimeMeta;

        var weaponClass = WorldSaveLocationMapper.ComputeWeaponClass(player);
        var climateBand = WorldSaveLocationMapper.ComputeClimateBand(geography.Weather.ClimateCode);
        var songOffset = WorldSaveLocationMapper.ResolveBuildingSongOffset(
            geography.Location.AreaKind,
            geography.Place.BuildingKind,
            state.Save.Extras.SavedBuildingSongOffset);
        var actors = state.Save.Extras.LoadedActorSlots ?? DosSaveRuntimeMeta.CreateInactiveActorSlots();
        return new(
            DosSaveRuntimeMeta.DefaultDetailReach,
            DosSaveRuntimeMeta.DefaultVolume,
            DosSaveRuntimeMeta.DefaultVolume,
            weaponClass,
            climateBand,
            songOffset,
            0,
            actors);
    }

    private ushort ResolveSavedMapFlags(ushort rawFlags)
    {
        var area = geography.Location.AreaKind;

        if (area is ArenaAreaKind.City or ArenaAreaKind.Wilderness)
        {
            var flags = (ushort)(rawFlags | MapFlagOutdoors);
            var isDay = clock.SkyTime is >= 0x0100 and <= 0x0300;
            return isDay && !geography.Weather.IsOutdoorFog
                ? (ushort)(flags | MapFlagFullDaylight)
                : (ushort)(flags & ~MapFlagFullDaylight);
        }

        return (ushort)(rawFlags & ~(MapFlagOutdoors | MapFlagFullDaylight));
    }

    private ushort ResolveSavedLevelFlags(ushort rawFlags)
    {
        var flags = geography.Location.AreaKind == ArenaAreaKind.Wilderness
            ? (ushort)(rawFlags | LevelFlagWilderness)
            : (ushort)(rawFlags & ~LevelFlagWilderness);
        var isOutdoorFog = geography.Location.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness
            && geography.Weather.IsOutdoorFog
            && clock.SkyTime is >= 0x0100 and <= 0x0300;
        return isOutdoorFog ? (ushort)(flags | LevelFlagFogActive) : (ushort)(flags & ~LevelFlagFogActive);
    }

    private DosSaveClockFlagsData BuildClockFlagsSaveData()
    {
        var flags = state.Flags;
        var gameFlags = (ushort)((flags.GameFlags & GameFlagTransientClearMask) | GameFlagSpellsLoaded);

        if (geography.Weather.HasThunder)
            gameFlags |= GameFlagThunder;
        else gameFlags = (ushort)(gameFlags & ~GameFlagThunder);

        if (geography.Outdoor.AreaKind == ArenaAreaKind.Wilderness)
            gameFlags |= GameFlagReturnToWild;
        else gameFlags = (ushort)(gameFlags & ~GameFlagReturnToWild);

        var uiFlags = (ushort)((flags.UiFlags & ~UiFlagBreakIn) | UiFlagScreenKept);

        if (geography.Place.IsBrokenIn)
            uiFlags |= UiFlagBreakIn;

        var pendingFlags = (ushort)(flags.PendingFlags | PendingFlagClassicMask);
        var cal = new DosSaveCalendarData(
            clock.TotalMinutes,
            (ushort)clock.Year,
            (ushort)clock.Month,
            (ushort)clock.Day,
            (ushort)clock.Hour,
            (ushort)clock.Minute);
        return new(
            gameFlags,
            pendingFlags,
            uiFlags,
            (byte)(flags.AutomapNextSlot & 0x0F),
            flags.WildSeed,
            (byte)(clock.TotalMinutes / WorldClock.MinutesPerWeek),
            cal);
    }

    private DosSaveGeographyData BuildGeographySaveData() => new(
        WorldSaveLocationMapper.ResolveDosAreaKind(geography.Location.AreaKind, geography.Location.ActiveMifName),
        geography.Location.LocationName,
        WorldSaveLocationMapper.ResolveTemplateMif(geography),
        (byte)geography.Location.ProvinceIndex,
        (byte)geography.Location.LocationKind,
        (ushort)Math.Clamp(geography.Location.LocationId, 0, ushort.MaxValue),
        geography.Weather.ClimateCode,
        (byte)geography.Location.ActiveRegionSlot);

    private DosSaveGeographyExtraData BuildGeographyExtraSaveData(DosSaveLocationExtra locExtra)
    {
        var wildX = geography.Outdoor.AreaKind == ArenaAreaKind.Wilderness ? geography.Outdoor.Position.X : 0;
        var wildY = geography.Outdoor.AreaKind == ArenaAreaKind.Wilderness ? geography.Outdoor.Position.Y : 0;
        var outside = new DosSaveOutsideCoords(
            (ushort)geography.Outdoor.WildBlockOrigin.X,
            (ushort)geography.Outdoor.WildBlockOrigin.Y,
            (ushort)wildX,
            (ushort)wildY,
            (ushort)(geography.Outdoor.Heading & 0x1FF),
            (ushort)geography.Outdoor.Position.X,
            (ushort)geography.Outdoor.Position.Y);
        var packedWorld = ((uint)locExtra.WorldY << 16) | locExtra.WorldX;
        return new(
            packedWorld != 0 ? packedWorld : geography.Place.LocationNameSeed,
            locExtra.MapRowY != 0 ? locExtra.MapRowY : geography.Place.CitySeedWord,
            geography.Location.LocationSeed,
            [.. geography.Weather.WeatherByRegion],
            (byte)geography.Place.BuildingKind,
            geography.Weather.IsOutdoorFog,
            outside);
    }

    private DosSaveQuestData BuildQuestSummaryData() => new(
        !quests.EscapedStartDungeon && geography.Location.AreaKind == ArenaAreaKind.StartDungeon,
        quests.MainQuest.Active,
        quests.GameCompleted
            ? StaffPiecesCompletedSentinel
            : (byte)Math.Clamp(quests.StaffPiecesCollected, 0, WorldQuests.TotalStaffPieces),
        quests.MainQuest.ClueDungeonUnlocked ? (byte)1 : (byte)0,
        []);

    private static byte[] CopyFixedBuffer(ReadOnlySpan<byte> source, int exactLength)
    {
        var output = new byte[exactLength];

        if (!source.IsEmpty)
            source[..Math.Min(exactLength, source.Length)].CopyTo(output);

        return output;
    }
}
