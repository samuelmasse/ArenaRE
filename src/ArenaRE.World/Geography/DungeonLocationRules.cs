namespace ArenaRE;

/// <summary>Pure dungeon location seeding, Main Quest MIF resolution, splash lookup, and filename helpers.</summary>
public static class DungeonLocationRules
{
    /// <summary>Game flag bit selecting wilderness seed mixing and 2x2 grid.</summary>
    public const ushort GameFlagWildSeed = 0b0000_0000_1000_0000;
    /// <summary>Game flag bit selecting 2x2 (64x64) procedural dungeon grid.</summary>
    public const ushort GameFlagLargeGrid = 0b0100_0000_0000_0000;
    /// <summary>Bitmask cleared on map flags when entering a dungeon.</summary>
    public const ushort MapFlagDungeonClearMask = 0b0111_1111_1111_1011;
    /// <summary>Level flag preserving player position across level loads.</summary>
    public const ushort LevelFlagKeepPos = 0b0000_0010_0000_0000;
    /// <summary>Level flag marking active procedural dungeon state.</summary>
    public const ushort LevelFlagDungeon = 0b0000_1000_0000_0000;
    /// <summary>Location kind byte for dungeons (3).</summary>
    public const byte LocationKindDungeon = 3;
    /// <summary>Sentinel value for an unassigned quest dungeon local ID (0xFF).</summary>
    public const byte QuestLocalUnset = 0xFF;
    /// <summary>Number of fixed Main Quest dungeon slots per province (Staff + Clue).</summary>
    public const ushort FixedDungeonEntryCount = 2;

    private const int DungeonTextScanLimit = 0x4E20;

    /// <summary>Retrieves province record <paramref name="province"/> from <paramref name="cityData"/>.</summary>
    public static bool TryLoadProvince(CityDataTable? cityData, byte province, out ProvinceRecord record)
    {
        if (cityData != null && province < cityData.Provinces.Count)
        {
            record = cityData.Provinces[province];
            return true;
        }

        record = default;
        return false;
    }

    /// <summary>Converts province-local coordinates into the global map row, returning false on 16-bit overflow.</summary>
    public static bool TryComputeCityMapRow(
        ushort provinceBoundsY,
        ushort provinceBoundsW,
        ushort provinceBoundsH,
        ushort localX,
        ushort localY,
        out ushort mapRow,
        out ushort scaleX,
        out ushort scaleY)
    {
        var scaleX32 = ((uint)provinceBoundsW * 100u) / 320u;
        var scaleY32 = ((uint)provinceBoundsH * 100u) / 200u;

        if (scaleX32 > 0xFFFFu || scaleY32 > 0xFFFFu)
        {
            mapRow = 0;
            scaleX = 0;
            scaleY = 0;
            return false;
        }

        scaleX = (ushort)scaleX32;
        scaleY = (ushort)scaleY32;
        var scaledY32 = ((uint)localY * scaleY) / 100u;
        var scaledX32 = ((uint)localX * scaleX) / 100u;

        if (scaledY32 > 0xFFFFu || scaledX32 > 0xFFFFu)
        {
            mapRow = 0;
            return false;
        }

        var globalY = (ushort)((ushort)scaledY32 + provinceBoundsY);
        var shiftedY = (ushort)(globalY - 100u);
        var negatedY = (ushort)(0u - shiftedY);
        mapRow = (ushort)((ushort)(negatedY + 0x0200u) & 0x01FFu);
        return true;
    }

    /// <summary>Computes the 32-bit dungeon location seed from destination coordinates and province index.</summary>
    public static uint ComputeDungeonLocationSeed(ushort destX, ushort destY, byte province)
    {
        var packedXy = ((uint)destY << 16) | destX;
        var mixedLow = (byte)((packedXy & 0xFFu) + province);
        var mixedXy = (packedXy & 0xFFFF_FF00u) | mixedLow;
        return ~BitOperations.RotateLeft(mixedXy, 5);
    }

    /// <summary>Computes the wilderness dungeon seed adjustment from block origin coordinates.</summary>
    public static uint ComputeWildDungeonSeed(uint locationSeed, ushort wildOriginX, ushort wildOriginY)
    {
        var shiftedB = (ushort)(wildOriginY << 6);
        var extra16 = (ushort)(shiftedB + wildOriginX);
        return locationSeed + extra16;
    }

    /// <summary>Formats a dungeon location seed into its template MIF filename using the default ".MIF" extension.</summary>
    public static string FormatDungeonMifName(uint seed) => FormatDungeonMifName(seed, ".MIF");

    /// <summary>Formats a dungeon location seed into its template filename (up to 8 decimal digits + extension).</summary>
    public static string FormatDungeonMifName(uint seed, string extension)
    {
        var digits = seed.ToString(CultureInfo.InvariantCulture);
        var prefix = digits.Length > 8 ? digits[..8] : digits;
        return string.Concat(prefix, extension);
    }

    /// <summary>Builds a <see cref="DungeonLocationRecord"/> from travel destination coordinates and province bounds.</summary>
    public static bool TryBuildDungeonLocation(
        CityDataTable? cityData,
        string destName,
        ushort destX,
        ushort destY,
        byte province,
        byte localId,
        byte climate,
        DungeonAssetCatalog dungeonAssets,
        out DungeonLocationRecord record)
    {
        record = default;

        if (!TryLoadProvince(cityData, province, out var prov))
            return false;

        var boundsW = (ushort)Math.Max(0, prov.MapBounds.Max.X - prov.MapBounds.Min.X);
        var boundsH = (ushort)Math.Max(0, prov.MapBounds.Max.Y - prov.MapBounds.Min.Y);

        if (!TryComputeCityMapRow((ushort)prov.MapBounds.Min.Y, boundsW, boundsH, destX, destY, out var mapRow, out _, out _))
            return false;

        var seed = ComputeDungeonLocationSeed(destX, destY, province);
        var templateMif = FormatDungeonMifName(seed, dungeonAssets.MifExtension.ToUpperInvariant());
        record = new(destName, templateMif, new(destX, destY), mapRow, seed, province, localId, climate);
        return true;
    }

    /// <summary>Returns whether <paramref name="locationId"/> refers to a province's Staff or Clue dungeon.</summary>
    public static bool IsMainQuestDungeonId(int locationId) => (locationId & 0x1F) < FixedDungeonEntryCount;

    /// <summary>Returns whether <paramref name="locationId"/> refers to a province's Staff Piece dungeon.</summary>
    public static bool IsStaffPieceDungeonId(int locationId) => (locationId & 0x1F) == 0;

    /// <summary>Resolves the hand-crafted Main Quest Staff or Clue dungeon .MIF filename from <paramref name="cityData"/>.</summary>
    public static bool TryResolveMainQuestDungeonMif(
        CityDataTable? cityData,
        int provinceIndex,
        int locationId,
        DungeonAssetCatalog dungeonAssets,
        out string mifName,
        out uint seed)
    {
        mifName = string.Empty;
        seed = 0;

        if ((uint)provinceIndex >= 8u || !IsMainQuestDungeonId(locationId))
            return false;

        if (!TryLoadProvince(cityData, (byte)provinceIndex, out var province))
            return false;

        var slotIdx = 32 + (locationId & 0x1F);

        if ((uint)slotIdx >= (uint)province.Locations.Count)
            return false;

        var entry = province.Locations[slotIdx];
        seed = ComputeDungeonLocationSeed((ushort)entry.Position.X, (ushort)entry.Position.Y, (byte)provinceIndex);
        mifName = FormatDungeonMifName(seed, dungeonAssets.MifExtension.ToUpperInvariant());
        return true;
    }

    /// <summary>Resolves the Main Quest Staff dungeon splash image filename for <paramref name="provinceIndex"/>.</summary>
    public static string? GetDungeonSplashImageName(int provinceIndex, DungeonAssetCatalog dungeonAssets)
    {
        if ((uint)provinceIndex >= (uint)dungeonAssets.SplashPicIndices.Length)
            return null;

        var picIndex = dungeonAssets.SplashPicIndices[provinceIndex];
        var name = picIndex < dungeonAssets.SplashPicNames.Length ? dungeonAssets.SplashPicNames[picIndex] : string.Empty;
        return string.IsNullOrEmpty(name) ? null : name.ToUpperInvariant();
    }

    /// <summary>Resolves both the splash image filename and narrative lines for a Main Quest Staff dungeon.</summary>
    public static bool TryGetDungeonSplash(
        int provinceIndex,
        ArenaArchive archive,
        DungeonAssetCatalog dungeonAssets,
        out string imageName,
        out string[] lines)
    {
        imageName = string.Empty;
        lines = [];

        if ((uint)provinceIndex >= (uint)dungeonAssets.SplashPicIndices.Length)
            return false;

        var picIndex = dungeonAssets.SplashPicIndices[provinceIndex];
        var resolvedName = picIndex < dungeonAssets.SplashPicNames.Length ? dungeonAssets.SplashPicNames[picIndex] : string.Empty;

        if (string.IsNullOrEmpty(resolvedName))
            return false;

        imageName = resolvedName.ToUpperInvariant();
        var textFileName = dungeonAssets.DungeonTextName.ToUpperInvariant();

        if (!archive.TryReadAllBytes(textFileName, out var rawText))
            return true;

        lines = ParseDungeonSplashLines(rawText, picIndex);
        return true;
    }

    /// <summary>Resolves the default dungeon .INF filename from <paramref name="dungeonAssets"/>.</summary>
    public static string GetDungeonInfoFileName(DungeonAssetCatalog dungeonAssets) =>
        dungeonAssets.InfoFileName.ToUpperInvariant();

    /// <summary>Resolves the dungeon .INF filename, preferring <paramref name="mifLevel"/>'s info name if present.</summary>
    public static string GetDungeonInfoFileName(DungeonAssetCatalog dungeonAssets, MifLevel mifLevel) =>
        !string.IsNullOrWhiteSpace(mifLevel.InfoFileName)
            ? mifLevel.InfoFileName.ToUpperInvariant()
            : dungeonAssets.InfoFileName.ToUpperInvariant();

    /// <summary>Returns the procedural dungeon chunk template filename.</summary>
    public static string GetRandomMifFileName(DungeonAssetCatalog dungeonAssets) =>
        dungeonAssets.RandomMifName.ToUpperInvariant();

    /// <summary>Returns the blank dungeon plane template filename.</summary>
    public static string GetBlankMifFileName(DungeonAssetCatalog dungeonAssets) =>
        dungeonAssets.BlankMifName.ToUpperInvariant();

    /// <summary>Returns whether <paramref name="mifName"/> is a procedural dungeon marker.</summary>
    public static bool IsProceduralDungeonMarker(string? mifName) =>
        string.IsNullOrWhiteSpace(mifName)
        || mifName.Equals("#", StringComparison.Ordinal)
        || mifName.Equals("RANDOM1.MIF", StringComparison.OrdinalIgnoreCase)
        || mifName.Equals("BLANK.MIF", StringComparison.OrdinalIgnoreCase)
        || mifName.Equals(WorldGeography.StartDungeonMif, StringComparison.OrdinalIgnoreCase);

    private static string[] ParseDungeonSplashLines(ReadOnlySpan<byte> rawText, byte picIndex)
    {
        var budget = Math.Min(DungeonTextScanLimit, rawText.Length);
        var cursor = 0;

        if (picIndex != 0)
        {
            for (var i = 0; i < picIndex; i++)
                ScanPastHash(rawText, ref cursor, ref budget);

            cursor = Math.Min(cursor + 2, rawText.Length);
        }

        var start = cursor;
        ScanPastHash(rawText, ref cursor, ref budget);
        var end = Math.Max(start, cursor - 3);
        var body = Encoding.ASCII.GetString(rawText[start..end]);
        return body.Split("\r\n", StringSplitOptions.None);
    }

    private static void ScanPastHash(ReadOnlySpan<byte> rawText, ref int cursor, ref int budget)
    {
        while (budget > 0 && cursor < rawText.Length)
        {
            budget--;

            if (rawText[cursor++] == (byte)'#')
                break;
        }
    }
}
