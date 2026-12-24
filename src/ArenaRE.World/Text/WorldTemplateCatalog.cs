namespace ArenaRE;

/// <summary>TEMPLATE.DAT repository, seasonal template suffix selection, holiday/date formatting, and city/building lookup.</summary>
[World]
public class WorldTemplateCatalog(AppArenaContent content, WorldClock clock, WorldGeography geography)
{
    private const int ImperialProvinceIndex = 8;
    private const uint MinutesPerDay = 0x05A0u;
    private const uint MinutesPerYear = 0x0007_E900u;
    private const uint DaytimeStartMinute = 0x0168u;
    private const uint DaytimeEndMinute = 0x0438u;
    private const ushort MaxHolidayDay = 0x0158;

    private TemplateDat? templates;
    private uint templeSeedOverride = TextExpansionContext.NoTempleSeedOverride;

    /// <summary>Gets whether TEMPLATE.DAT has been loaded.</summary>
    public bool IsLoaded => templates != null;

    /// <summary>Gets or sets the persistent one-shot temple seed override written by <c>%ds</c> and consumed by <c>%tem</c>.</summary>
    public uint TempleSeedOverride
    {
        get => templeSeedOverride;
        set => templeSeedOverride = value;
    }

    /// <summary>Loads TEMPLATE.DAT from the active archive.</summary>
    public void Load()
    {
        if (!content.IsLoaded)
            return;

        if (content.Archive.TryReadAllBytes("TEMPLATE.DAT", out var raw))
            templates = TemplateDat.Parse(raw);
    }

    /// <summary>Selects the template suffix letter from the active clock, weather, and building state.</summary>
    public char SelectTemplateLetter()
    {
        var totalMinutes = GetCurrentClockMinutes(null);
        var month = GetCalendarMonth(totalMinutes);
        return SelectTemplateLetter(month, totalMinutes, geography.Weather.ActiveWeatherCode, geography.Place.BuildingKind);
    }

    /// <summary>Selects the daytime/nighttime/weather/season template suffix letter.</summary>
    public char SelectTemplateLetter(int monthIndex, uint totalMinutes, byte weatherCode, int buildingKind)
    {
        var isDaytime = buildingKind == WorldGeography.BuildingKindPalace;

        if (!isDaytime)
        {
            var minuteOfDay = totalMinutes % MinutesPerDay;
            isDaytime = minuteOfDay is >= DaytimeStartMinute and <= DaytimeEndMinute;
        }

        var regionIdx = LookupSeasonRegionIndex(monthIndex);

        if (regionIdx < 0)
            return '\0';

        if (!content.IsLoaded)
            return isDaytime ? (char)('a' + regionIdx * 3) : "mopq"[Math.Clamp(regionIdx, 0, 3)];

        var textTables = content.Catalog.Tables.Text;

        if (!isDaytime)
        {
            return (uint)regionIdx < (uint)textTables.NightTemplateLetters.Length
                ? char.ToLowerInvariant((char)textTables.NightTemplateLetters[regionIdx])
                : '\0';
        }

        var weatherIdx = (weatherCode & 0x7F) | ((weatherCode & 0x80) >> 5);
        var entryIdx = (regionIdx << 3) + weatherIdx;

        if ((uint)entryIdx >= (uint)textTables.DaytimeTemplateLetters.Length)
            return '\0';

        var letter = (char)textTables.DaytimeTemplateLetters[entryIdx];
        return char.IsAsciiLetter(letter) ? char.ToLowerInvariant(letter) : '\0';
    }

    /// <summary>Maps Tamriel calendar month (0..11) to its seasonal region index.</summary>
    public int LookupSeasonRegionIndex(int monthIndex)
    {
        var monthByte = (byte)(monthIndex & 0xFF);
        var monthOrder = content.Catalog.Tables.Text.MonthOrderTable;
        var seasonRegion = content.Catalog.Tables.Text.SeasonRegionTable;
        var orderIdx = -1;

        for (var i = 0; i < monthOrder.Length; i++)
        {
            if (monthOrder[i] == monthByte)
            {
                orderIdx = i;
                break;
            }
        }

        if (orderIdx < 0)
            return -1;

        var seasonGroup = (byte)(orderIdx / 3);

        for (var i = 0; i < seasonRegion.Length; i++)
        {
            if (seasonRegion[i] == seasonGroup)
                return i;
        }

        return -1;
    }

    /// <summary>Looks up the current or next Tamriel holiday for <paramref name="totalMinutes"/>.</summary>
    public (int HolidayIndex, bool IsToday, ushort HolidayDay) LookupHolidayByMinutes(uint totalMinutes)
    {
        var day = (ushort)((totalMinutes % MinutesPerYear) / MinutesPerDay);

        if (!content.IsLoaded)
            return (0, false, 0);

        var holidayDays = content.Catalog.Calendar.HolidayDaysOfYear;

        if (holidayDays.Length == 0)
            return (0, false, 0);

        if (day > MaxHolidayDay)
            return (0, false, (ushort)holidayDays[0]);

        for (var i = 0; i < holidayDays.Length; i++)
        {
            var entry = holidayDays[i];

            if (entry == (short)day)
                return (i, true, day);

            if (entry > (short)day)
                return (i, false, (ushort)entry);
        }

        return (0, false, (ushort)holidayDays[0]);
    }

    /// <summary>Formats a Tamriel timestamp in total minutes with year included.</summary>
    public string FormatOrdinalDate(uint totalMinutes) => FormatOrdinalDate(totalMinutes, true);

    /// <summary>Formats a Tamriel timestamp in total minutes using ordinal day suffixes.</summary>
    public string FormatOrdinalDate(uint totalMinutes, bool includeYear)
    {
        var year = (ushort)((totalMinutes / MinutesPerYear) + WorldClock.BaseCalendarYear);
        var remYear = totalMinutes % MinutesPerYear;
        var monthIdx = Math.Min(11, (int)(remYear / WorldClock.MinutesPerMonth));
        var remMonth = remYear - (uint)(monthIdx * WorldClock.MinutesPerMonth);
        var day = (ushort)((remMonth / MinutesPerDay) + 1u);
        var weekdayIdx = day % 7;

        var cal = content.Catalog.Calendar;
        var weekdayName = cal.WeekdayNames[Math.Clamp(weekdayIdx, 0, cal.WeekdayNames.Count - 1)];
        var monthName = cal.MonthNames[Math.Clamp(monthIdx, 0, cal.MonthNames.Count - 1)];
        var ordinal = GetOrdinalSuffix(day, cal.Ordinals);

        var full = $"{weekdayName}, {ArenaSprintfFormatter.FormatUInt16Decimal(day)}{ordinal} of {monthName} "
            + $"in the year 3E {ArenaSprintfFormatter.FormatUInt16Decimal(year)}";
        return includeYear ? full : TextFormattingRules.TruncateDateBeforeYear(full);
    }

    /// <summary>Computes the 8-way compass direction name for vector (<paramref name="dx"/>, <paramref name="dy"/>).</summary>
    public string FormatCompassDirection(int dx, int dy)
    {
        var heading = ArenaSprintfFormatter.ComputeTravelHeading(0, 0, (ushort)(short)dx, (ushort)(short)dy);
        var idx = ((heading + 0x20) >> 6) & 7;
        return content.Catalog.Tables.Domains.WorldDomain.TextMacros.Pronouns.CompassDirections[idx];
    }

    /// <summary>Resolves the raw variant text for <paramref name="templateId"/> from TEMPLATE.DAT.</summary>
    public string ResolveTemplateVariantRaw(
        int templateId,
        TextExpansionContext ctx,
        ArenaRng? rng,
        char? explicitSuffix)
    {
        if (templates == null)
            return string.Empty;

        IReadOnlyList<string> variants;

        if (explicitSuffix.HasValue)
        {
            if (!templates.TryGet(templateId, explicitSuffix.Value, out variants) && !templates.TryGet(templateId, out variants))
                return string.Empty;
        }
        else if (NeedsWeatherSeasonSuffix(templateId))
        {
            if (!TryGetWeatherSeasonVariants(templateId, ctx, out variants))
                return string.Empty;
        }
        else if (!templates.TryGet(templateId, out variants))
            return string.Empty;

        if (variants.Count == 0)
            return string.Empty;

        return rng != null ? TextFormattingRules.SelectTemplateVariant(variants, rng) : variants[0];
    }

    /// <summary>Loads and filters a nested TEMPLATE.DAT entry without macro expansion.</summary>
    public string LoadNestedBsaTemplate(int templateId, ArenaRng? rng)
    {
        if (templates == null || !templates.TryGet(templateId, out var variants) || variants.Count == 0)
            return string.Empty;

        var raw = rng != null ? TextFormattingRules.SelectTemplateVariant(variants, rng) : variants[0];
        return TextFormattingRules.FilterTemplateText(raw);
    }

    /// <summary>Resolves a city display name from a packed (province:3 | localIndex:5) location ID byte.</summary>
    public string ResolveCityName(byte packedLocationId)
    {
        var cityData = geography.CityData;

        if (cityData == null)
            return geography.Location.LocationName;

        var provinceIdx = packedLocationId >> 5;
        var localIdx = packedLocationId & 0x1F;

        if ((uint)provinceIdx >= (uint)cityData.Provinces.Count)
            return geography.Location.LocationName;

        var locations = cityData.Provinces[provinceIdx].Locations;
        return (uint)localIdx < (uint)locations.Count ? locations[localIdx].Name : geography.Location.LocationName;
    }

    /// <summary>Returns whether <paramref name="locationId"/> is in the plain (unwalled) settlement list.</summary>
    public bool IsPlainLocation(int provinceIndex, byte locationId, int scanCount)
    {
        if (provinceIndex == ImperialProvinceIndex || !content.IsLoaded)
            return false;

        var plainIds = content.Catalog.Tables.World.PlainCityTemplateIds;
        var limit = Math.Min(scanCount, plainIds.Length);

        for (var i = 0; i < limit; i++)
        {
            if (plainIds[i] == locationId)
                return true;
        }

        return false;
    }

    /// <summary>Collects all scanned city buildings matching <paramref name="buildingKind"/>.</summary>
    public List<CityBuildingInfo> CollectBuildingsOfKind(int buildingKind)
    {
        var result = new List<CityBuildingInfo>();

        for (var i = 0; i < geography.CityBuildings.Count; i++)
        {
            if (geography.CityBuildings[i].BuildingKind == buildingKind)
                result.Add(geography.CityBuildings[i]);
        }

        return result;
    }

    /// <summary>Returns the effective total Tamriel minutes from context override or world clock.</summary>
    public uint GetCurrentClockMinutes(TextExpansionContext? ctx) =>
        ctx?.World.ClockTotalMinutes ?? clock.TotalMinutes;

    /// <summary>Computes the 0..11 Tamriel calendar month for <paramref name="totalMinutes"/>.</summary>
    public int GetCalendarMonth(uint totalMinutes)
    {
        if (totalMinutes == clock.TotalMinutes)
            return clock.Month;

        var remYear = (int)(totalMinutes % MinutesPerYear);
        return Math.Min(11, remYear / WorldClock.MinutesPerMonth);
    }

    private bool TryGetWeatherSeasonVariants(int templateId, TextExpansionContext ctx, out IReadOnlyList<string> variants)
    {
        var totalMinutes = GetCurrentClockMinutes(ctx);
        var month = GetCalendarMonth(totalMinutes);
        var suffix = SelectTemplateLetter(month, totalMinutes, geography.Weather.ActiveWeatherCode, geography.Place.BuildingKind);
        var sectionIndex = templateId <= 4
            ? (geography.Weather.ClimateCode is 1 or 4 ? 2 : geography.Weather.ClimateCode is 3 or 5 ? 1 : 0)
            : 0;

        if (suffix != '\0' && templates!.TryGet(templateId, suffix, sectionIndex, out variants))
            return true;

        return templates!.TryGet(templateId, out variants);
    }

    private static bool NeedsWeatherSeasonSuffix(int templateId) => templateId is (>= 0 and <= 4) or 0x0E;

    private static string GetOrdinalSuffix(int day, IReadOnlyList<string> ordinals)
    {
        var mod100 = day % 100;
        return mod100 is >= 11 and <= 13 ? ordinals[0] : ordinals[day % 10];
    }
}
