namespace ArenaRE;

/// <summary>Maps World geography, location record coordinates, DOS area codes, weapon class, and building songs.</summary>
public static class WorldSaveLocationMapper
{
    private const int ImperialProvinceIndex = 8;
    private const ushort ImperialCityLocationId = 0x0100;
    private const ushort SongOffsetPalace = 0x87B3;
    private const ushort SongOffsetMagesGuild = 0x87C9;
    private const ushort SongOffsetTavern = 0x87FA;

    /// <summary>Maps an ArenaRE <see cref="ArenaAreaKind"/> and active MIF to DOS's AreaKind byte (0..4).</summary>
    public static byte ResolveDosAreaKind(ArenaAreaKind areaKind, string activeMifName)
    {
        if (areaKind == ArenaAreaKind.Dungeon && !IsProceduralMifName(activeMifName))
            return (byte)ArenaAreaKind.StartDungeon;

        return (byte)areaKind;
    }

    /// <summary>Maps a DOS AreaKind byte, start-dungeon flag, and engine level file back to <see cref="ArenaAreaKind"/>.</summary>
    public static ArenaAreaKind ResolveArenaAreaKind(byte rawAreaKind, bool startDungeonActive, string levelFile, string templateMif)
    {
        var area = (ArenaAreaKind)Math.Clamp((int)rawAreaKind, 0, 4);

        if (area != ArenaAreaKind.StartDungeon || startDungeonActive)
            return area;

        var mif = !string.IsNullOrWhiteSpace(levelFile) ? levelFile : templateMif;

        if (mif.Equals(WorldGeography.StartDungeonMif, StringComparison.OrdinalIgnoreCase)
            || mif.Equals("IMPPAL.MIF", StringComparison.OrdinalIgnoreCase))
        {
            return ArenaAreaKind.StartDungeon;
        }

        return ArenaAreaKind.Dungeon;
    }

    /// <summary>Resolves the 13-byte LocationRecord template MIF (always the city template while inside Interiors or Wilderness).</summary>
    public static string ResolveTemplateMif(WorldGeography geography)
    {
        var area = geography.Location.AreaKind;

        if (area is ArenaAreaKind.Interior or ArenaAreaKind.Wilderness && !string.IsNullOrWhiteSpace(geography.Outdoor.MifName))
            return geography.Outdoor.MifName;

        return geography.Location.ActiveMifName;
    }

    /// <summary>Resolves the 13-byte EngineState level file name expected by DOS.</summary>
    public static string ResolveEngineLevelFile(WorldGeography geography, string savedLevelFile)
    {
        var area = geography.Location.AreaKind;

        if (area == ArenaAreaKind.City)
            return "#";

        if (area == ArenaAreaKind.Wilderness)
            return "wild.mif";

        if (!string.IsNullOrWhiteSpace(geography.Location.ActiveMifName))
        {
            var mif = geography.Location.ActiveMifName;
            return IsProceduralMifName(mif) ? "#" : mif.ToLowerInvariant();
        }

        return !string.IsNullOrWhiteSpace(savedLevelFile) ? savedLevelFile : "#";
    }

    /// <summary>Computes the 56-byte LocationRecord auxiliary coordinates and city dimensions.</summary>
    public static DosSaveLocationExtra BuildLocationExtra(WorldGeography geography, CityDataTable? cityData)
    {
        var loc = geography.Location;
        var provIdx = Math.Clamp(loc.ProvinceIndex, 0, CityDataTable.ProvinceCount - 1);
        var isImperial = provIdx == ImperialProvinceIndex || loc.LocationId == ImperialCityLocationId;
        var localIdx = isImperial ? 0 : (loc.LocationId & 0x1F);
        var localX = (ushort)160;
        var localY = (ushort)100;
        var worldX = (ushort)(geography.Place.LocationNameSeed & 0xFFFFu);
        var worldY = (ushort)(geography.Place.LocationNameSeed >> 16);

        if (cityData != null && (uint)provIdx < (uint)cityData.Provinces.Count)
        {
            var prov = cityData.Provinces[provIdx];

            if ((uint)localIdx < (uint)prov.Locations.Count)
            {
                var pos = prov.Locations[localIdx].Position;
                localX = (ushort)Math.Clamp(pos.X, 0, ushort.MaxValue);
                localY = (ushort)Math.Clamp(pos.Y, 0, ushort.MaxValue);
                var bounds = prov.MapBounds;
                var scaleX = (ushort)((uint)Math.Max(0, bounds.Max.X - bounds.Min.X) * 100u / 320u);
                var scaleY = (ushort)((uint)Math.Max(0, bounds.Max.Y - bounds.Min.Y) * 100u / 200u);
                worldX = (ushort)((uint)localX * scaleX / 100u + (ushort)bounds.Min.X);
                worldY = (ushort)((uint)localY * scaleY / 100u + (ushort)bounds.Min.Y);
            }
        }

        var shiftedY = (ushort)(worldY - 0x0064u);
        var mapRowY = (ushort)(((ushort)(0u - shiftedY) + 0x0200u) & 0x01FFu);
        var gridDim = loc.LocationKind == WorldGeography.LocationKindDungeon
            ? (byte)0
            : (byte)Math.Clamp(6 - loc.LocationKind, 4, 6);
        return new(gridDim, 6, 4, localX, localY, mapRowY, worldX, worldY);
    }

    /// <summary>Computes DOS outdoor climate band word (0 = snow, 4 = desert, 8 = temperate).</summary>
    public static ushort ComputeClimateBand(byte climateCode) =>
        climateCode is 1 or 4 ? (ushort)0 : climateCode is 3 or 5 ? (ushort)4 : (ushort)8;

    /// <summary>Computes DOS weapon class byte at DGROUP:0x0D49 from the player's equipped weapon.</summary>
    public static byte ComputeWeaponClass(WorldPlayer player)
    {
        var weapon = player.Pack.GetEquippedWeapon();

        if (!weapon.IsOccupied)
            return DosSaveRuntimeMeta.UnarmedWeaponClass;

        var baseType = weapon.ResolveBaseType();

        if (baseType == 0)
            return 0;

        if (baseType < 0x0B)
            return 1;

        if (baseType > 0x0F)
            return 6;

        return baseType == 0x0F ? (byte)5 : (byte)(baseType - 0x0B + 2);
    }

    /// <summary>Resolves the DOS DGROUP interior building song offset for <paramref name="buildingKind"/>.</summary>
    public static ushort ResolveBuildingSongOffset(ArenaAreaKind areaKind, int buildingKind, ushort savedOffset)
    {
        if (savedOffset != 0)
            return savedOffset;

        if (areaKind != ArenaAreaKind.Interior)
            return 0;

        return buildingKind switch
        {
            WorldGeography.BuildingKindPalace => SongOffsetPalace,
            WorldGeography.BuildingKindMagesGuild => SongOffsetMagesGuild,
            WorldGeography.BuildingKindTavern => SongOffsetTavern,
            _ => DosSaveRuntimeMeta.NoSongOffset,
        };
    }

    /// <summary>Returns whether <paramref name="mifName"/> denotes a procedural dungeon marker.</summary>
    public static bool IsProceduralMifName(string mifName) =>
        string.IsNullOrWhiteSpace(mifName)
        || mifName.Equals("#", StringComparison.Ordinal)
        || mifName.Equals("RANDOM1.MIF", StringComparison.OrdinalIgnoreCase);
}
