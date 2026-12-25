namespace ArenaRE;

/// <summary>Pure classic Arena music track selection and song filename normalization rules.</summary>
public static class AppAudioSelector
{
    /// <summary>Selects the Arena <c>.XMI</c> soundtrack filename for <paramref name="context"/>.</summary>
    public static string SelectAreaMusicTrack(ArenaMusicContext context, AudioCatalog audioCatalog)
    {
        var loc = context.Location;
        var flags = context.Flags;

        if (loc.AreaKind is AppAudio.AreaKindCity or AppAudio.AreaKindWilderness)
        {
            if (loc.AreaKind == AppAudio.AreaKindCity && flags.IsCityArrival)
                return SelectTownArrivalTrack(loc.LocationKind, flags.IsDesertClimate, audioCatalog);

            if (flags.IsSwimming)
                return NormalizeTrackKey(audioCatalog.OutdoorSongs.Water);

            if (flags.IsNight)
                return NormalizeTrackKey(audioCatalog.OutdoorSongs.Night);

            return SelectOutdoorWeatherTrack(loc.DosWeatherCode, audioCatalog);
        }

        if (flags.IsInCombat)
            return NormalizeTrackKey(audioCatalog.SequenceSongs.Combat);

        if (loc.AreaKind == AppAudio.AreaKindInterior)
        {
            if (!string.IsNullOrWhiteSpace(loc.InteriorOverrideTrack))
                return NormalizeTrackKey(loc.InteriorOverrideTrack);

            if (flags.IsBrokenIn)
                return NormalizeTrackKey(audioCatalog.InteriorSongs.Sneaking);

            return SelectInteriorMusicTrack(loc.BuildingKind, flags.IsBrokenIn, context.RandomRoll, audioCatalog);
        }

        if (loc.AreaKind == AppAudio.AreaKindStartDungeon && loc.DungeonFloor == 0)
            return NormalizeTrackKey(audioCatalog.SequenceSongs.DungeonBase);

        return SelectDungeonMusicTrack(context.RandomRoll, flags.IsFmBackend, audioCatalog);
    }

    /// <summary>Selects one of the 6 city, town, or village arrival jingles from <paramref name="audioCatalog"/>.</summary>
    public static string SelectTownArrivalTrack(int locationKind, bool isDesertClimate, AudioCatalog audioCatalog)
    {
        var baseIdx = Math.Clamp(locationKind, AppAudio.LocationKindCity, AppAudio.LocationKindVillage);
        var songIdx = isDesertClimate ? baseIdx + 3 : baseIdx;
        return NormalizeTrackKey(audioCatalog.OutdoorSongs.TownArrival[songIdx]);
    }

    /// <summary>Selects the outdoor daytime weather track from <paramref name="audioCatalog"/>.</summary>
    public static string SelectOutdoorWeatherTrack(byte dosWeatherCode, AudioCatalog audioCatalog)
    {
        var raw = dosWeatherCode switch
        {
            AppAudio.DosWeatherClear => audioCatalog.OutdoorSongs.Clear,
            AppAudio.DosWeatherOvercast => audioCatalog.OutdoorSongs.Overcast,
            AppAudio.DosWeatherRain => audioCatalog.OutdoorSongs.Rain,
            AppAudio.DosWeatherDrySnow => audioCatalog.OutdoorSongs.DrySnow,
            _ => audioCatalog.OutdoorSongs.HeavySnow,
        };
        return NormalizeTrackKey(raw);
    }

    /// <summary>Selects the building interior track from <paramref name="audioCatalog"/>.</summary>
    public static string SelectInteriorMusicTrack(
        int buildingKind,
        bool isBrokenIn,
        int tavernRoll,
        AudioCatalog audioCatalog)
    {
        var songs = audioCatalog.InteriorSongs;

        if (isBrokenIn || buildingKind is AppAudio.BuildingKindHouse or AppAudio.BuildingKindNobleHouse)
            return NormalizeTrackKey(songs.Sneaking);

        var raw = buildingKind switch
        {
            AppAudio.BuildingKindPalace => songs.Palace,
            AppAudio.BuildingKindTavern => (short)tavernRoll < 0 ? songs.Square : songs.Tavern,
            AppAudio.BuildingKindTemple => songs.Temple,
            AppAudio.BuildingKindEquipmentStore => songs.Equipment,
            AppAudio.BuildingKindMagesGuild => songs.Magic,
            AppAudio.BuildingKindCrypt or AppAudio.BuildingKindTower => songs.Dungeon,
            _ => songs.Square,
        };
        return NormalizeTrackKey(raw);
    }

    /// <summary>Selects a dungeon track (<c>DUNGEON1..5.XMI</c>) from <paramref name="audioCatalog"/>.</summary>
    public static string SelectDungeonMusicTrack(int randomRoll, bool isFmBackend, AudioCatalog audioCatalog)
    {
        var baseName = NormalizeTrackKey(audioCatalog.SequenceSongs.DungeonBase);

        if (isFmBackend)
            return baseName;

        var idx = (randomRoll & 0xFF) % 5;
        return string.Concat(baseName.AsSpan(0, 7), ((char)('1' + idx)).ToString(), baseName.AsSpan(8));
    }

    /// <summary>Resolves the archive song filename opened for <paramref name="xmiName"/> under <paramref name="backend"/>.</summary>
    public static string ResolveSongFileName(string xmiName, ArenaMusicBackend backend)
    {
        var key = NormalizeTrackKey(xmiName);

        if (backend == ArenaMusicBackend.Opl2 && key.EndsWith(".XMI", StringComparison.Ordinal))
            return string.Concat(key.AsSpan(0, key.Length - 4), ".XFM");

        return key;
    }

    /// <summary>Returns whether <paramref name="terrainCode"/> selects the desert climate track table.</summary>
    public static bool IsDesertClimateTerrain(byte terrainCode) => terrainCode is 3 or 5;

    /// <summary>Returns whether 0..1023 sky clock <paramref name="skyTime"/> plays night music.</summary>
    public static bool IsNightSkyTime(int skyTime) =>
        skyTime <= AppAudio.NightEndSkyTime || skyTime >= AppAudio.NightStartSkyTime;

    /// <summary>Returns whether <paramref name="songName"/> matches one of the settlement arrival jingles.</summary>
    public static bool IsTownArrivalTrack(string songName, AudioCatalog audioCatalog)
    {
        var tracks = audioCatalog.OutdoorSongs.TownArrival;

        for (var i = 0; i < tracks.Length; i++)
        {
            if (songName.Equals(NormalizeTrackKey(tracks[i]), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Normalizes a track filename to trimmed uppercase.</summary>
    public static string NormalizeTrackKey(string xmiName) => xmiName.Trim().ToUpperInvariant();
}
