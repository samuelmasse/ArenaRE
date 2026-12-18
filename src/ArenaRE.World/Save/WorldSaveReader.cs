namespace ArenaRE;

/// <summary>Restores a parsed classic save snapshot into the active playthrough world state.</summary>
[World]
public class WorldSaveReader(
    WorldClock clock,
    WorldPlayer player,
    WorldGeography geography,
    WorldQuests quests,
    WorldSessionState state,
    WorldCompanionReader companionReader)
{
    private const int MaxKnownSpells = 160;
    private const int ImperialProvinceIndex = 8;
    private const ushort ImperialCityLocationId = 0x0100;
    private const ushort GameFlagThunder = 0b0000_0000_0000_0001;
    private const ushort GameFlagReturnToWild = 0b0100_0000_0000_0000;
    private const ushort GameFlagLoadClearMask = 0b1111_1001_1111_1111;
    private const ushort PendingFlagJustLoaded = 0b0100_0000_0000_0000;
    private const ushort UiFlagBreakIn = 0b0000_0000_1000_0000;

    /// <summary>Populates the world session from a parsed <see cref="DosSaveSnapshot"/>.</summary>
    public void ApplySave(DosSaveSnapshot snapshot)
    {
        var gameData = DosGameStateCodec.Read(snapshot.Blocks.DecryptedGameState);
        var engData = DosEngineStateCodec.Read(snapshot.Blocks.EngineLevelState);

        ApplyPlayerState(gameData.Player);
        ApplyFlagsAndClock(gameData.ClockFlags);
        companionReader.Apply(snapshot.Companions);
        ApplyGeographyState(gameData, engData);
        WorldSaveQuestMapper.ApplyQuests(
            gameData.Quests,
            gameData.RawQuests,
            quests,
            clock,
            state.Save.Meta.SavedCityData ?? geography.CityData,
            state.Save.Extras);
        ApplyEngineLevelState(engData, gameData.RuntimeMeta);
        StageLoadedBuffers(snapshot);

        state.Flags.PendingFlags = (ushort)(state.Flags.PendingFlags | PendingFlagJustLoaded);
        state.Save.Buffers.PendingLoadedSave = snapshot;
    }

    private void StageLoadedBuffers(DosSaveSnapshot snapshot)
    {
        var buffers = state.Save.Buffers;
        buffers.PendingLoadedScreenshot = snapshot.Screen.Pixels.Length >= DosSaveCodec.ScreenshotBytes
            ? [.. snapshot.Screen.Pixels[..DosSaveCodec.ScreenshotBytes]]
            : null;
        buffers.PendingLoadedPalette = snapshot.Screen.PaletteRgb6.Length >= DosSaveCodec.PaletteBytes
            ? [.. snapshot.Screen.PaletteRgb6[..DosSaveCodec.PaletteBytes]]
            : null;
        buffers.LoadedCreatureRecords = snapshot.Blocks.CreatureRecords.Length > 0
            ? [.. snapshot.Blocks.CreatureRecords]
            : null;
        buffers.LoadedFloorPiles = snapshot.Blocks.FloorPiles.Length > 0
            ? [.. snapshot.Blocks.FloorPiles]
            : null;
        buffers.LoadedSpellTimers = snapshot.Blocks.SpellTimers.Length > 0
            ? [.. snapshot.Blocks.SpellTimers]
            : null;
    }

    private void ApplyPlayerState(DosSavePlayerData data)
    {
        var id = data.Identity;
        var v = data.Vitals;
        var t = data.Tiers;
        var r = data.Resources;

        player.Reset();
        player.Identity.RaceIndex = id.RaceIndex;
        player.Identity.ClassByte = id.ClassByte;
        player.Identity.ClassIndex = id.ClassByte & 0x1F;
        player.Identity.Level = id.Level;
        player.Identity.IsFemale = id.IsFemale;
        player.Identity.HomeLocationId = id.HomeLocationId;
        player.Identity.Name = id.Name;
        v.Attrs256.AsSpan(0, WorldPlayer.AttributeCount).CopyTo(player.Attributes.Attrs256);
        v.BaseAttrs256.AsSpan(0, WorldPlayer.AttributeCount).CopyTo(player.Attributes.BaseAttrs256);
        player.RecomputeDerivedStats();
        player.Vitals.MaxHp = Math.Max(1, (int)v.MaxHp);
        player.Vitals.Hp = v.Hp;
        player.Vitals.Fatigue = v.Fatigue;
        player.Vitals.MaxSp = v.MaxSp;
        player.Vitals.Sp = v.Sp;
        player.Identity.FaceIndex = id.FaceIndex;
        player.Status.Xp = v.Xp;
        player.Status.StatusFlags = t.StatusFlags;
        player.Status.EncumbranceByte = t.EncumbranceByte;
        player.Status.TimedSpellFlags = t.TimedSpellFlags;
        player.Vitals.MagicShield = r.BreathOrShield;
        player.Vitals.Breath = r.BreathOrShield > 0 ? r.BreathOrShield : WorldPlayer.DefaultBreath;
        player.Status.Gold = r.Gold;
        player.Status.BlessingBonus = r.BlessingBonus;
        id.HeldKeys.AsSpan(0, WorldPlayer.KeySlotCount).CopyTo(player.Pack.HeldKeys);

        ApplyPlayerInventoryAndEffects(r);
    }

    private void ApplyPlayerInventoryAndEffects(DosSavePlayerResources r)
    {
        for (var i = 0; i < WorldPlayer.InventorySlotCount && i < r.RawInventorySlots.Length; i++)
            player.Pack.Inventory[i] = WorldInventoryItemCodec.FromDosBytes(r.RawInventorySlots[i]);

        for (var i = 0; i < r.KnownSpellIds.Length && i < MaxKnownSpells; i++)
            player.Pack.KnownSpellIds.Add(r.KnownSpellIds[i]);

        var activeDisease = -1;

        for (var i = 0; i < ActiveEffectSlot.SlotCount && i < r.RawActiveEffects.Length; i++)
        {
            var slotSpan = r.RawActiveEffects[i].AsSpan();
            var stateByte = slotSpan[0x3B];
            var targetSeg = BinaryPrimitives.ReadUInt16LittleEndian(slotSpan.Slice(0x2A, 2));

            if (stateByte == ActiveEffectSlot.FreeSentinel || (slotSpan[0x39] == 0 && targetSeg == 0))
            {
                player.Attributes.ActiveEffects[i].Clear();
                continue;
            }

            WorldEffectSlotCodec.ReadFromBytes(player.Attributes.ActiveEffects[i], slotSpan);

            if (activeDisease < 0
                && player.Attributes.ActiveEffects[i].Identity.IsActive
                && player.Attributes.ActiveEffects[i].Identity.DiseaseId >= 0)
            {
                activeDisease = player.Attributes.ActiveEffects[i].Identity.DiseaseId;
            }
        }

        player.Status.ActiveDiseaseId = activeDisease;
        player.Hud.DrinkCount = 0;
        player.Hud.DrinkTimer = 0;

        for (var i = 0; i < WorldPlayer.MaxPickFailedSquares && i < r.PickFailedPackedSquares.Length; i++)
        {
            var packedSquare = r.PickFailedPackedSquares[i];

            if (packedSquare is 0xFFFF or 0x0000)
                continue;

            player.Pack.RecordPickFailedSquare(new((packedSquare >> 1) & 0x7F, (packedSquare >> 8) & 0x7F));
        }
    }

    private void ApplyFlagsAndClock(DosSaveClockFlagsData cf)
    {
        var flags = state.Flags;
        flags.GameFlags = (ushort)(cf.GameFlags & GameFlagLoadClearMask);
        flags.PendingFlags = cf.PendingFlags;
        flags.AutomapNextSlot = (byte)(cf.AutomapNextSlot & 0x0F);
        flags.UiFlags = cf.UiFlags;
        flags.WildSeed = cf.WildSeed;

        var totalMins = cf.Calendar.TotalMinutes;

        if (totalMins == 0
            && (cf.Calendar.Month != 0 || cf.Calendar.Day != 0 || cf.Calendar.Hour != 0 || cf.Calendar.Minute != 0))
        {
            var dayOfYear = (uint)(Math.Clamp((int)cf.Calendar.Month, 0, 11) * 30 + Math.Clamp((int)cf.Calendar.Day, 0, 29));
            totalMins = dayOfYear * WorldClock.MinutesPerDay
                + (uint)Math.Clamp((int)cf.Calendar.Hour, 0, 23) * WorldClock.MinutesPerHour
                + (uint)Math.Clamp((int)cf.Calendar.Minute, 0, 59);
        }

        clock.SetTotalMinutes(totalMins);
    }

    private void ApplyGeographyState(DosSaveGameStateData gameData, DosSaveEngineLevelData eng)
    {
        var geo = gameData.Geography;
        var geoExtra = gameData.GeographyExtra;
        var areaKind = WorldSaveLocationMapper.ResolveArenaAreaKind(
            geo.AreaKind,
            gameData.Quests.StartDungeonActive,
            eng.View.LevelFile,
            geo.MifName);
        var locationId = geo.ProvinceIndex == ImperialProvinceIndex && geo.LocationId == 0
            ? ImperialCityLocationId
            : geo.LocationId;

        geography.Location.AreaKind = areaKind;
        geography.Location.LocationName = geo.LocationName;
        geography.Location.ActiveMifName = ResolveLoadedActiveMif(areaKind, geo.MifName, eng.View.LevelFile);
        geography.Location.ProvinceIndex = geo.ProvinceIndex;
        geography.Location.LocationKind = geo.LocationKind;
        geography.Location.LocationId = locationId;
        geography.Location.RegionQuadrant = geo.RegionQuadrantByte & 3;
        geography.Location.LocationSeed = geoExtra.LocationSeed;
        geography.Place.LocationNameSeed = geoExtra.LocationNameSeed;
        geography.Place.CitySeedWord = geoExtra.CitySeedWord;
        geography.Place.BuildingKind = geoExtra.BuildingKind;
        geography.Place.IsBrokenIn = (state.Flags.UiFlags & UiFlagBreakIn) != 0;
        geography.Place.CurrentFloorLevel = eng.CurrentFloor;
        geography.Weather.ClimateCode = geo.ClimateCode;
        geoExtra.WeatherByRegion.AsSpan(0, WorldGeography.WeatherProvinceSlots).CopyTo(geography.Weather.WeatherByRegion);
        geography.Weather.IsOutdoorFog = geoExtra.IsOutdoorFog;
        geography.Weather.HasThunder = (state.Flags.GameFlags & GameFlagThunder) != 0;
        geography.Weather.ActiveWeatherCode = eng.WeatherType;

        ApplyOutdoorReturnState(geo.MifName, geoExtra.OutsideCoords);
    }

    private void ApplyOutdoorReturnState(string templateMif, DosSaveOutsideCoords oc)
    {
        geography.Outdoor.MifName = templateMif;
        geography.Outdoor.WildBlockOrigin = new(oc.WildOriginX, oc.WildOriginY);
        geography.Outdoor.Heading = oc.WildSavedHeading & 0x1FF;
        geography.Outdoor.AreaKind = (state.Flags.GameFlags & GameFlagReturnToWild) != 0
            ? ArenaAreaKind.Wilderness
            : ArenaAreaKind.City;

        if (geography.Outdoor.AreaKind == ArenaAreaKind.Wilderness
            && oc.OutsideX == 0 && oc.OutsideY == 0
            && (oc.WildSavedX != 0 || oc.WildSavedY != 0))
        {
            geography.Outdoor.Position = new(oc.WildSavedX, oc.WildSavedY, 0);
        }
        else geography.Outdoor.Position = new(oc.OutsideX, oc.OutsideY, 0);
    }

    private static string ResolveLoadedActiveMif(ArenaAreaKind areaKind, string templateMif, string levelFile)
    {
        if (areaKind == ArenaAreaKind.Interior && !string.IsNullOrWhiteSpace(levelFile))
            return levelFile;

        if (areaKind == ArenaAreaKind.Dungeon
            && !string.IsNullOrWhiteSpace(levelFile)
            && !levelFile.Equals("#", StringComparison.Ordinal))
        {
            return levelFile;
        }

        return string.IsNullOrWhiteSpace(templateMif) ? WorldGeography.StartDungeonMif : templateMif;
    }

    private void ApplyEngineLevelState(DosSaveEngineLevelData eng, DosSaveRuntimeMeta runtimeMeta)
    {
        var meta = state.Save.Meta;
        meta.SavedInfName = eng.InfName;
        meta.SavedMapSize = eng.Pose.MapSize;
        meta.SavedMapFlags = eng.Pose.MapFlags;
        meta.SavedLevelFlags = eng.Pose.LevelFlags;
        meta.SavedLocks.Clear();
        meta.SavedLocks.AddRange(eng.Locks);
        meta.SavedTriggers.Clear();
        meta.SavedTriggers.AddRange(eng.Triggers);

        var extras = state.Save.Extras;
        extras.SavedLights.Clear();
        extras.SavedLights.AddRange(eng.View.LevelLights);
        extras.SavedTargets.Clear();
        extras.SavedTargets.AddRange(eng.View.Targets);
        extras.SavedLevelFile = eng.View.LevelFile;
        extras.SavedLevelName = eng.View.LevelName;
        extras.SavedMifHeader = eng.View.MifHeader is { Length: > 0 } hdr ? [.. hdr] : null;
        extras.SavedPlayerLightRadius = eng.View.Limits.PlayerLightRadius;
        extras.SavedBuildingSongOffset = runtimeMeta.BuildingSongOffset;
        extras.LoadedActorSlots = runtimeMeta.ActorSlots is { Length: > 0 } slots ? [.. slots] : null;
    }
}
