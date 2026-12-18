namespace ArenaRE;

/// <summary>Level-scoped townsfolk climate dress selection and clothing/skin palette remap service.</summary>
[Level]
public class LevelTownsfolkSpriteBank(
    AppArenaContent content,
    WorldSession session,
    LevelSpriteLoader sprites)
{
    private const int PersonBandCopyBytes = 10;
    private const int ClimateTintCount = 10;

    /// <summary>Selects the climate and weather townsfolk <c>.CFA</c> template.</summary>
    public string GetTownsfolkTemplate(bool isFemale, byte terrainClimateCode, byte weatherCode)
    {
        var townsfolk = content.Catalog.Tables.Domains.Media.Textures.Townsfolk;
        var dressClimate = LevelActorViewMath.ResolveClimateDressGroup(terrainClimateCode);

        if (!isFemale)
        {
            var men = townsfolk.MenTemplates;
            return men.Length > 0 ? men[Math.Clamp(dressClimate >> 2, 0, men.Length - 1)] : string.Empty;
        }

        if (dressClimate == 4)
            return townsfolk.WomenDesertTemplate;

        return (weatherCode & 0x7F) == 2 ? townsfolk.WomenSnowTemplate : townsfolk.WomenDefaultTemplate;
    }

    /// <summary>Resolves the directional townsfolk sprite frame for the active or overridden climate and weather.</summary>
    public bool GetTownsfolkSprite(
        bool isFemale,
        int relativeOctant,
        int animFrame,
        byte? terrainClimateCode,
        byte? weatherCode,
        out LevelSpriteFrame frame,
        out bool flipX)
    {
        frame = default;
        flipX = false;

        if (!content.IsLoaded)
            return false;

        var climateCode = terrainClimateCode ?? session.Geography.Weather.ClimateCode;
        var weather = weatherCode ?? session.Geography.Weather.ActiveWeatherCode;
        var template = GetTownsfolkTemplate(isFemale, climateCode, weather);

        if (string.IsNullOrEmpty(template))
            return false;

        var viewIdx = LevelActorViewMath.ComputeActorViewOctant(relativeOctant, out flipX);
        var asset = sprites.TryLoadCachedSprite(LevelActorViewMath.ExpandViewTemplate(template, viewIdx + 1))
            ?? sprites.TryLoadCachedSprite(LevelActorViewMath.ExpandViewTemplate(template, 1));

        if (asset == null || asset.Frames.Count == 0)
            return false;

        var maxCount = viewIdx == 0 ? asset.Frames.Count : Math.Min(6, asset.Frames.Count);
        frame = asset.Frames[((animFrame % maxCount) + maxCount) % maxCount];
        return true;
    }

    /// <summary>Builds a 256-byte townsfolk clothing and province skin-tone palette remap LUT.</summary>
    public void BuildPersonPaletteRemap(
        ReadOnlySpan<byte> baseShadeRow, ushort colorMask, int provinceId, Span<byte> destination256)
    {
        if (destination256.Length < 256)
            throw new ArgumentException("Destination remap buffer must be at least 256 bytes.", nameof(destination256));

        Span<byte> sourceSnapshot = stackalloc byte[256];

        if (baseShadeRow.Length >= 256)
        {
            baseShadeRow[..256].CopyTo(destination256);
            baseShadeRow[..256].CopyTo(sourceSnapshot);
        }
        else
        {
            for (var i = 0; i < 256; i++)
            {
                destination256[i] = (byte)i;
                sourceSnapshot[i] = (byte)i;
            }
        }

        var townsfolk = content.Catalog.Tables.Domains.Media.Textures.Townsfolk;
        var bands = townsfolk.PersonBandTable;

        if (bands.Length >= 16)
            ApplyClothingBands(sourceSnapshot, bands, colorMask, destination256);

        ApplyClimatePersonTint(sourceSnapshot, townsfolk.ClimateTintDestTable, provinceId, destination256);
    }

    private static void ApplyClothingBands(
        ReadOnlySpan<byte> sourceSnapshot, ReadOnlySpan<byte> bands, ushort colorMask, Span<byte> destination256)
    {
        var rotated = (ushort)(colorMask & 0x7FFF);

        for (var bitIdx = 0; bitIdx < 16; bitIdx++)
        {
            rotated = (ushort)((rotated << 1) | (rotated >> 15));

            if ((rotated & 1) == 0)
                continue;

            var dstBand = bands[bitIdx];
            var srcSlot = rotated & 0x0F;

            if (dstBand == 0x80 && srcSlot == 0x0B)
                continue;

            var srcBand = bands[srcSlot];

            for (var k = 0; k < PersonBandCopyBytes; k++)
                destination256[(dstBand + k) & 0xFF] = sourceSnapshot[(srcBand + k) & 0xFF];
        }
    }

    private static void ApplyClimatePersonTint(
        ReadOnlySpan<byte> sourceSnapshot, ReadOnlySpan<byte> destIndices, int provinceId, Span<byte> destination256)
    {
        if (provinceId is 0 or 2 or 5 or 6 || destIndices.Length < ClimateTintCount)
            return;

        byte srcLow = provinceId switch
        {
            7 => 0x74,
            3 => 0x34,
            4 => 0xC0,
            _ => 0x94,
        };

        for (var idx = 0; idx < ClimateTintCount; idx++)
            destination256[destIndices[idx]] = sourceSnapshot[(byte)(srcLow + idx)];
    }
}
