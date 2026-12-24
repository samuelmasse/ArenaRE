namespace ArenaRE;

/// <summary>Tavern, temple, holiday, oath, city status, and ruler macro resolvers.</summary>
[World]
public class WorldMacroBuildingResolvers(
    AppArenaContent content,
    WorldGeography geography,
    WorldNameGenerator names,
    WorldTemplateCatalog templates)
{
    private const int ImperialProvinceIndex = 8;
    private const uint MinutesPerDay = 0x05A0u;
    private const int PlainScanCountNt = 0x3B;

    /// <summary>Expands next holiday description (%hod).</summary>
    public string ExpandHod(TextExpansionContext ctx)
    {
        ctx.World.QuestFigureSeedHigh = 0;
        var (idx, isToday, _) = templates.LookupHolidayByMinutes(templates.GetCurrentClockMinutes(ctx));

        if (isToday)
            idx = (idx + 1) % WorldTables.HolidayCount;

        return TextFormattingRules.ReplaceNewlinesWithSpaces(templates.LoadNestedBsaTemplate(0x00A9 + idx, null));
    }

    /// <summary>Expands next holiday name (%nh).</summary>
    public string ExpandNh(TextExpansionContext ctx)
    {
        ctx.World.QuestFigureSeedHigh = 0;
        var (idx, isToday, _) = templates.LookupHolidayByMinutes(templates.GetCurrentClockMinutes(ctx));

        if (isToday)
            idx = (idx + 1) % WorldTables.HolidayCount;

        return TextFormattingRules.GetIndexed(content.IsLoaded ? content.Catalog.Tables.World.HolidayNames : null, idx);
    }

    /// <summary>Expands next holiday date truncated before year (%nhd).</summary>
    public string ExpandNhd(TextExpansionContext ctx)
    {
        ctx.World.QuestFigureSeedHigh = 0;
        var (_, _, holidayDay) = templates.LookupHolidayByMinutes(templates.GetCurrentClockMinutes(ctx) + MinutesPerDay);
        return templates.FormatOrdinalDate(holidayDay * MinutesPerDay, false);
    }

    /// <summary>Expands tavern or nearby place name (%nt).</summary>
    public string ExpandNt(TextExpansionContext ctx, ArenaRng rng)
    {
        if (!string.IsNullOrEmpty(ctx.Place.TavernName))
            return ctx.Place.TavernName;

        if (TryExpandNtDirect(ctx, rng, out var directName, out var wordPair, out var locationId, out var useWild, out var pos))
            return directName;

        if (useWild)
        {
            var wildSeed = ArenaSprintfFormatter.ComputeWildPlaceSeed(geography.Outdoor.WildBlockOrigin, (ushort)pos.X, (ushort)pos.Y);
            return names.GenerateTavernName((int)wildSeed, true);
        }

        if (wordPair.HasValue)
        {
            var isWalled = !templates.IsPlainLocation(geography.Location.ProvinceIndex, locationId, PlainScanCountNt);
            return names.FormatTavernName(wordPair.Value & 0xFF, wordPair.Value >> 8, isWalled);
        }

        var cityTaverns = templates.CollectBuildingsOfKind(WorldGeography.BuildingKindTavern);

        if (cityTaverns.Count > 0)
            return cityTaverns[0].GeneratedName;

        var fallbackWalled = !templates.IsPlainLocation(geography.Location.ProvinceIndex, locationId, PlainScanCountNt);
        return names.GenerateTavernName((int)(geography.Location.LocationSeed ^ 0x5441_564Eu), fallbackWalled);
    }

    /// <summary>Expands provincial oath nested template (%oth).</summary>
    public string ExpandOth(ArenaRng rng)
    {
        var oathIds = content.Catalog.Tables.Domains.WorldDomain.TextMacros.ProvinceOathTemplateIds;

        if (oathIds.Length == 0)
            return string.Empty;

        var prov = geography.Location.ProvinceIndex;

        if (prov == ImperialProvinceIndex)
            prov = rng.Range(0, Math.Min(8, oathIds.Length));

        return templates.LoadNestedBsaTemplate(oathIds[Math.Clamp(prov, 0, oathIds.Length - 1)], rng);
    }

    /// <summary>Expands random city name in current province (%rcn).</summary>
    public string ExpandRcn(ArenaRng rng)
    {
        var cityData = geography.CityData;

        if (cityData == null || (uint)geography.Location.ProvinceIndex >= (uint)cityData.Provinces.Count)
            return geography.Location.LocationName;

        var locations = cityData.Provinces[geography.Location.ProvinceIndex].Locations;
        return locations.Count == 0
            ? geography.Location.LocationName
            : locations[Math.Clamp(rng.Next() & 7, 0, locations.Count - 1)].Name;
    }

    /// <summary>Expands city ruler's first name (%rf).</summary>
    public string ExpandRf(TextExpansionContext ctx)
    {
        if (geography.Location.ProvinceIndex == ImperialProvinceIndex)
        {
            ctx.Npc.SubjectGender = SubjectGender.Male;
            return content.Catalog.Tables.Domains.WorldDomain.TextMacros.ImperialRulerName;
        }

        var seed = ResolveCityRulerSeed(ctx);
        ctx.World.QuestFigureSeedHigh = (ushort)(seed >> 16);
        var isFemale = ArenaSprintfFormatter.IsRulerFemale((byte)(seed & 0xFF));
        ctx.Npc.SubjectGender = isFemale ? SubjectGender.Female : SubjectGender.Male;
        return TextFormattingRules.ExtractFirstWord(names.GenerateNpcName(geography.Location.ProvinceIndex, isFemale, seed));
    }

    /// <summary>Expands city diplomatic status word (%st).</summary>
    public string ExpandSt()
    {
        var locSeed = geography.Location.LocationSeed;
        var lowByte = (byte)((byte)locSeed + geography.CurrentWeather) & 7;
        var statusSeed = (locSeed & 0xFFFF_FF00u) | (uint)lowByte;
        var idx = ArenaRng.FromSeed(statusSeed).Next() & 1;
        return TextFormattingRules.GetIndexed(content.Catalog.Tables.Domains.WorldDomain.TextMacros.Words.CityStatusWords, idx);
    }

    /// <summary>Expands current city ruler's title (%t).</summary>
    public string ExpandT(TextExpansionContext ctx)
    {
        var seed = ResolveCityRulerSeed(ctx);
        var localRng = ArenaRng.FromSeed(seed);
        var isFemale = ArenaSprintfFormatter.IsRulerFemale((byte)(seed & 0xFF));
        ctx.Npc.SubjectGender = isFemale ? SubjectGender.Female : SubjectGender.Male;
        return names.LookupRulerTitle(geography.Location.ProvinceIndex, geography.Location.LocationKind, isFemale, localRng);
    }

    /// <summary>Expands temple name (%tem).</summary>
    public string ExpandTem(TextExpansionContext ctx)
    {
        if (!string.IsNullOrEmpty(ctx.Place.TempleName))
            return ctx.Place.TempleName;

        var useWild = geography.Location.AreaKind == ArenaAreaKind.Wilderness;
        var pos = ctx.World.WildPos;

        if (!useWild
            && geography.Location.AreaKind == ArenaAreaKind.Interior
            && (ctx.World.UseDungeonWildSeed || geography.Outdoor.AreaKind == ArenaAreaKind.Wilderness))
        {
            pos = ctx.World.UseDungeonWildSeed
                ? ctx.World.DungeonPos
                : new((ushort)geography.Outdoor.Position.X, (ushort)geography.Outdoor.Position.Y);
            useWild = true;
        }

        if (useWild)
        {
            var wildSeed = ArenaSprintfFormatter.ComputeWildPlaceSeed(geography.Outdoor.WildBlockOrigin, (ushort)pos.X, (ushort)pos.Y);
            var wildRng = ArenaRng.FromSeed(wildSeed);
            return names.FormatTempleName(wildRng.Range(0, 3), wildRng.Range(0, 5));
        }

        if (geography.Location.AreaKind == ArenaAreaKind.Interior
            && geography.Place.BuildingKind == WorldGeography.BuildingKindTemple
            && (uint)geography.Place.ActiveBuildingIndex < (uint)geography.CityBuildings.Count
            && !string.IsNullOrEmpty(geography.CityBuildings[geography.Place.ActiveBuildingIndex].GeneratedName))
        {
            return geography.CityBuildings[geography.Place.ActiveBuildingIndex].GeneratedName;
        }

        return ResolveCityTempleName(ctx);
    }

    private bool TryExpandNtDirect(
        TextExpansionContext ctx,
        ArenaRng rng,
        out string directName,
        out ushort? wordPair,
        out byte locationId,
        out bool useWild,
        out Vec2i pos)
    {
        directName = string.Empty;
        wordPair = null;
        locationId = (byte)(geography.Location.LocationId & 0xFF);
        useWild = false;
        pos = ctx.World.WildPos;

        if (ctx.Place.PlaceSourceMode == 0)
            wordPair = ctx.World.DefaultPlaceWords;
        else if (geography.Location.AreaKind == ArenaAreaKind.Wilderness)
            useWild = true;
        else if (geography.Location.AreaKind == ArenaAreaKind.Interior)
            return TryExpandNtInterior(ctx, out directName, out useWild, out pos);
        else if (ctx.Quest.Actors.RecordMode == 1)
        {
            var taverns = templates.CollectBuildingsOfKind(WorldGeography.BuildingKindTavern);

            if (taverns.Count > 0)
            {
                directName = taverns[rng.Range(0, taverns.Count)].GeneratedName;
                return true;
            }
        }
        else if (ctx.Place.PlaceSourceMode == 0xFF)
        {
            locationId = ctx.Quest.Payload.TargetLocationId;
            wordPair = ctx.Quest.Payload.PlaceWordsAlt;
        }
        else if (ctx.World.DefaultPlaceWords != 0)
            wordPair = ctx.World.DefaultPlaceWords;

        return false;
    }

    private bool TryExpandNtInterior(TextExpansionContext ctx, out string directName, out bool useWild, out Vec2i pos)
    {
        directName = string.Empty;
        useWild = false;
        pos = ctx.World.WildPos;

        if (ctx.World.UseDungeonWildSeed || geography.Outdoor.AreaKind == ArenaAreaKind.Wilderness)
        {
            pos = ctx.World.UseDungeonWildSeed
                ? ctx.World.DungeonPos
                : new((ushort)geography.Outdoor.Position.X, (ushort)geography.Outdoor.Position.Y);
            useWild = true;
            return false;
        }

        if (geography.Place.BuildingKind == WorldGeography.BuildingKindTavern
            && (uint)geography.Place.ActiveBuildingIndex < (uint)geography.CityBuildings.Count
            && !string.IsNullOrEmpty(geography.CityBuildings[geography.Place.ActiveBuildingIndex].GeneratedName))
        {
            directName = geography.CityBuildings[geography.Place.ActiveBuildingIndex].GeneratedName;
            return true;
        }

        return false;
    }

    private string ResolveCityTempleName(TextExpansionContext ctx)
    {
        var rawTemSeed = ctx.Npc.ClickedActorSlotOffset != 0 ? ctx.Npc.ClickedActorSlotOffset : ctx.Npc.NpcSeed;
        var seed = (uint)(rawTemSeed & 0x7FFF);

        if (seed == 0)
            seed = templates.GetCurrentClockMinutes(ctx) >> 4;

        if (ctx.World.TempleSeedOverride != TextExpansionContext.NoTempleSeedOverride)
        {
            seed = ctx.World.TempleSeedOverride;
            ctx.World.TempleSeedOverride = TextExpansionContext.NoTempleSeedOverride;
            templates.TempleSeedOverride = TextExpansionContext.NoTempleSeedOverride;
        }
        else if (templates.TempleSeedOverride != TextExpansionContext.NoTempleSeedOverride)
        {
            seed = templates.TempleSeedOverride;
            templates.TempleSeedOverride = TextExpansionContext.NoTempleSeedOverride;
        }

        var temples = templates.CollectBuildingsOfKind(WorldGeography.BuildingKindTemple);

        if (temples.Count > 0)
            return temples[ArenaRng.FromSeed(seed).Range(0, temples.Count)].GeneratedName;

        return names.GenerateTempleName((int)seed);
    }

    private uint ResolveCityRulerSeed(TextExpansionContext ctx) =>
        ctx.World.CityRulerSeed
        ?? (geography.Place.LocationNameSeed != 0 ? geography.Place.LocationNameSeed : geography.Location.LocationSeed);
}
