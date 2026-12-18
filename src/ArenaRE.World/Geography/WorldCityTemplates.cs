namespace ArenaRE;

/// <summary>Pure helpers resolving classic Arena city templates, wilderness gate spawn nudges, and level descriptors.</summary>
public static class WorldCityTemplates
{
    private const int ImperialProvinceIndex = 8;
    private const int WildGateNudgeStep = 0x012C;
    private const string ImperialMif = "IMPERIAL.MIF";
    private const string DefaultCityMif = "CITY1.MIF";

    /// <summary>Resolves the base <c>.MIF</c> template filename for a city, town, or village destination.</summary>
    /// <param name="content">Loaded Arena content supplying executable tables and archive lookups.</param>
    /// <param name="provinceIndex">Tamriel province index (0..8).</param>
    /// <param name="locationIdLow">Packed low location identifier byte.</param>
    public static string SelectTemplateMif(AppArenaContent content, int provinceIndex, byte locationIdLow)
    {
        if (provinceIndex == ImperialProvinceIndex)
            return ImperialMif;

        if (!content.IsLoaded)
            return DefaultCityMif;

        var worldTables = content.Catalog.Tables.World;
        var isPlain = IsPlainCityTemplate(worldTables.PlainCityTemplateIds, locationIdLow);
        ResolveTemplateFormat(locationIdLow & 0x1F, isPlain, out var fmtIndex, out var variantCount);

        if ((uint)fmtIndex < (uint)worldTables.CityTemplateFormats.Length)
        {
            var variant = (locationIdLow % variantCount) + 1;
            var candidate = worldTables.CityTemplateFormats[fmtIndex]
                .Replace("%d", variant.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .ToUpperInvariant();

            if (content.Archive.Contains(candidate))
                return candidate;
        }

        return DefaultCityMif;
    }

    /// <summary>Computes the wilderness spawn nudge away from an activated city gate tile.</summary>
    /// <param name="cityPos">Player world position inside the city immediately before leaving.</param>
    /// <param name="gateTile">Activated city gate tile coordinate.</param>
    public static Vec3i ComputeWildernessGateNudge(Vec3i cityPos, Vec2i gateTile)
    {
        var playerSq = (ushort)((((cityPos.Y >> 7) & 0x7F) << 8) | (((cityPos.X >> 7) & 0x7F) << 1));
        var gateSq = (ushort)(((gateTile.Y & 0x7F) << 8) | ((gateTile.X & 0x7F) << 1));
        var step = WildGateNudgeStep;
        var diff = (ushort)(playerSq - gateSq);

        if ((short)diff < 0)
        {
            step = -step;
            diff = (ushort)(0 - diff);
        }

        var nx = cityPos.X;
        var ny = cityPos.Y;

        if (diff > 0x0100)
        {
            nx -= step;
            ny -= step;
        }
        else if (diff == 0x0100)
            ny -= step;
        else if (diff > 0x0080)
        {
            nx += step;
            ny -= step;
        }
        else nx -= step;

        return new(nx, ny, cityPos.Z);
    }

    private static bool IsPlainCityTemplate(ReadOnlySpan<byte> plainIds, byte locationIdLow)
    {
        for (var i = 0; i < plainIds.Length; i++)
        {
            if (plainIds[i] == locationIdLow)
                return true;
        }

        return false;
    }

    private static void ResolveTemplateFormat(int localId, bool isPlain, out int fmtIndex, out int variantCount)
    {
        if (localId < 8)
        {
            fmtIndex = isPlain ? 5 : 4;
            variantCount = isPlain ? 3 : 5;
        }
        else if (localId < 16)
        {
            fmtIndex = isPlain ? 1 : 0;
            variantCount = isPlain ? 2 : 5;
        }
        else
        {
            fmtIndex = isPlain ? 3 : 2;
            variantCount = isPlain ? 2 : 5;
        }
    }
}
