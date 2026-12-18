namespace ArenaRE;

/// <summary>Formats travel guard refusal notices, journey summaries, and settlement arrival welcome scrolls.</summary>
[World]
public class WorldTravelTextFormatter(AppArenaContent content, WorldSession session)
{
    private const int ArrivalWrapWidth = 0x32;
    private const int ArrivalCityTextBase = 0x0258;
    private const int ArrivalTownTextId = 0x058E;
    private const int ArrivalVillageTextId = 0x058F;

    private TravelMapCatalog TravelCat => content.Catalog.Tables.Domains.UiScreens.TravelMap;

    /// <summary>Resolves the unpacked refusal message corresponding to <paramref name="failure"/>.</summary>
    public string ResolveGuardMessage(TravelGuardFailure failure) => failure switch
    {
        TravelGuardFailure.CannotTravelFromHere => TravelCat.GuardMessages.CannotTravelHere,
        TravelGuardFailure.CannotTravelFromBoat => TravelCat.GuardMessages.CannotTravelBoat,
        TravelGuardFailure.EnemiesNearby => TravelCat.GuardMessages.EnemiesNear,
        TravelGuardFailure.PlayerDead => TravelCat.GuardMessages.CannotTravelHere,
        _ => TravelCat.RouteFormats.SelectDestMessage,
    };

    /// <summary>Formats the "already at destination" province notice.</summary>
    public string FormatAlreadyHereText(string locationName) =>
        FormatDosPrintf(TravelCat.RouteFormats.AlreadyHereFormat, [locationName]);

    /// <summary>Formats the parchment Journey Summary dialog showing destination, dates, days, and distance.</summary>
    public string BuildJourneySummaryText(
        string provName,
        string destName,
        int destKind,
        int destProv,
        TravelRouteResult route)
    {
        var arr = TravelCat.ArrivalFormats;
        var rt = TravelCat.RouteFormats;
        var sb = new StringBuilder();

        if (destKind == WorldGeography.LocationKindDungeon)
            sb.Append(FormatDosPrintf(arr.DungeonTitleFormat, [destName, provName]));
        else if (destProv == WorldTravelLocationRules.ImperialProvinceIndex)
            sb.Append(FormatDosPrintf(arr.ImperialTitleFormat, [destName, provName]));
        else
        {
            var kindName = ReadPlaceKindName(destKind);
            sb.Append(FormatDosPrintf(arr.PlaceTitleFormat, [kindName, destName, provName]));
        }

        var nowDate = FormatWorldDate(session.Clock.TotalMinutes);
        var arrivalDate = FormatWorldDate(session.Clock.TotalMinutes + route.TravelMinutes);
        sb.Append(arr.ArrivalDatePrefix);
        sb.Append(nowDate);
        sb.Append('\r');
        sb.Append(arr.WeatherPrefix);
        sb.Append(FormatDosPrintf(arr.DaysFormat, [route.Days]));
        sb.Append(FormatDosPrintf(rt.DistanceFormat, [route.DistanceKm]));
        sb.Append(rt.ArrivalPrefixFormat);
        sb.Append(arrivalDate);
        return sb.ToString();
    }

    /// <summary>Formats the wrapped city/town/village arrival welcome scroll shown upon entering the destination.</summary>
    public string BuildArrivalWelcomeText(int provIdx, int localIdx, string destName, int travelDays)
    {
        var arr = TravelCat.ArrivalFormats;
        var sb = new StringBuilder();
        sb.Append(arr.ArrivalPrefix);

        if (provIdx == WorldTravelLocationRules.ImperialProvinceIndex)
            sb.Append(TravelCat.GuardMessages.ImperialCityPhrase);
        else
        {
            var kindSlot = Math.Clamp(localIdx >> 3, 0, 3);
            var kindStr = ReadPlaceKindName(kindSlot);
            var provName = session.Geography.GetProvinceName(provIdx);
            sb.Append(FormatDosPrintf(arr.PlaceTitleFormat, [kindStr, destName, provName]));
        }

        sb.Append(arr.ArrivalDatePrefix);
        sb.Append(FormatWorldDate(session.Clock.TotalMinutes));
        sb.Append('\r');
        sb.Append(FormatDosPrintf(arr.ArrivalDaysFormat, [travelDays]));
        AppendArrivalDescription(sb, provIdx, localIdx);
        var flat = sb.ToString().Replace('\n', ' ').Replace('\r', ' ');
        return TextFormattingRules.WrapDosText(flat, ArrivalWrapWidth);
    }

    /// <summary>Formats a classic printf template supporting <c>%s</c>, <c>%d</c>, <c>%u</c>, and <c>%%</c>.</summary>
    public static string FormatDosPrintf(string format, ReadOnlySpan<object> args)
    {
        var sb = new StringBuilder(format.Length + 32);
        var argIdx = 0;

        for (var i = 0; i < format.Length; i++)
        {
            if (format[i] == '%' && i + 1 < format.Length && argIdx < args.Length)
            {
                var spec = format[i + 1];

                if (spec is 's' or 'd' or 'u')
                {
                    sb.Append(Convert.ToString(args[argIdx++], CultureInfo.InvariantCulture));
                    i++;
                    continue;
                }

                if (spec == '%')
                {
                    sb.Append('%');
                    i++;
                    continue;
                }
            }

            sb.Append(format[i]);
        }

        return sb.ToString();
    }

    private void AppendArrivalDescription(StringBuilder sb, int provIdx, int localIdx)
    {
        var textId = localIdx < 8
            ? ArrivalCityTextBase + (provIdx << 3) + localIdx
            : localIdx < 16
                ? ArrivalTownTextId
                : ArrivalVillageTextId;
        var desc = session.TextEngine.GetRandomExpandedText(textId, session.Rng);

        if (string.IsNullOrEmpty(desc))
            return;

        sb.Append(desc);

        if (provIdx != WorldTravelLocationRules.ImperialProvinceIndex
            && localIdx < 8
            && !desc.EndsWith('\r')
            && !desc.EndsWith('\n')
            && !desc.EndsWith(' '))
            sb.Append('\r');
    }

    private string FormatWorldDate(uint totalMinutes) =>
        content.IsLoaded
            ? LogbookDocument.FormatLogDate(totalMinutes, content.Catalog.Calendar)
            : $"3E {session.Clock.Year}";

    private string ReadPlaceKindName(int index)
    {
        var names = TravelCat.GuardMessages.PlaceKindNames;
        return (uint)index < (uint)names.Length ? names[index] : names[^1];
    }
}
