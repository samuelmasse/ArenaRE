namespace ArenaRE;

/// <summary>Location, dungeon, province, direction, store, and quest-target-location macro resolvers.</summary>
[World]
public class WorldMacroPlaceResolvers(
    AppArenaContent content,
    WorldGeography geography,
    WorldNameGenerator names,
    WorldTemplateCatalog templates)
{
    private const int PlainScanCountTl = 0x3A;

    /// <summary>Expands artifact dungeon (%adn) or map dungeon (%amn) procedural names.</summary>
    public string ExpandArtifactDungeon(TextExpansionContext ctx, bool isMapDungeon)
    {
        if (!string.IsNullOrEmpty(ctx.Quest.Text.QuestDungeonName))
            return ctx.Quest.Text.QuestDungeonName;

        var fde = ctx.Artifact.Informant.Seed;
        uint seed1;
        uint seed2;

        if (!isMapDungeon)
        {
            seed1 = BitOperations.RotateLeft(fde, 4);
            seed2 = BitOperations.RotateRight(fde, 4);
        }
        else
        {
            var combined = fde + templates.GetCurrentClockMinutes(ctx);
            seed1 = combined;
            seed2 = combined;
        }

        ctx.World.QuestFigureSeedHigh = (ushort)(seed2 >> 16);
        var roll = ArenaRng.FromSeed(seed1).Next() & 7;
        var altNames = content.IsLoaded ? content.Catalog.Tables.Text.PlaceKind6AltNames : null;
        var prefix = TextFormattingRules.GetIndexed(altNames, roll);
        var connector = content.Catalog.Tables.Domains.WorldDomain.TextMacros.Pronouns.DungeonConnector;
        return prefix + connector + names.GenerateNpcName(9, false, seed2);
    }

    /// <summary>Expands informant or sage name in artifact quests (%an).</summary>
    public string ExpandAn(TextExpansionContext ctx)
    {
        var seed = BitOperations.RotateLeft(ctx.Artifact.Informant.Seed, 3);
        ctx.World.QuestFigureSeedHigh = (ushort)(seed >> 16);
        return names.GenerateNpcName(geography.Location.ProvinceIndex, false, seed);
    }

    /// <summary>Expands quest dungeon/area type label (%at).</summary>
    public string ExpandAt(TextExpansionContext ctx)
    {
        var kindShift = (ctx.Quest.Header.Flags & 0xF000) >> 12;
        var idx = (byte)((byte)((kindShift - 7) << 1) + ctx.Quest.Actors.AreaSubType);
        return TextFormattingRules.GetIndexed(content.IsLoaded ? content.Catalog.Tables.Text.PlaceKind6AltNames : null, idx);
    }

    /// <summary>Expands main-quest stage contact province (%cp).</summary>
    public string ExpandCp(TextExpansionContext ctx)
    {
        if (!string.IsNullOrEmpty(ctx.Quest.Text.QuestProvinceName))
            return ctx.Quest.Text.QuestProvinceName;

        var provs = content.Catalog.Tables.Domains.WorldDomain.TextMacros.Quests.MainQuestProvinces;

        if (provs.Length == 0)
            return geography.GetProvinceName(geography.Location.ProvinceIndex);

        return geography.GetProvinceName(provs[Math.Clamp(ctx.Artifact.MainQuestStage, 0, provs.Length - 1)]);
    }

    /// <summary>Expands current city name or current province in wilderness/dungeons (%cn).</summary>
    public string ExpandCn()
    {
        var inCityOrInterior = geography.Location.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Interior;
        return inCityOrInterior && !string.IsNullOrEmpty(geography.Location.LocationName)
            ? geography.Location.LocationName
            : geography.GetProvinceName(geography.Location.ProvinceIndex);
    }

    /// <summary>Expands nearest settlement in current province and records its target coordinates (%cn2).</summary>
    public string ExpandCn2(TextExpansionContext ctx)
    {
        var cityData = geography.CityData;

        if (cityData == null || (uint)geography.Location.ProvinceIndex >= (uint)cityData.Provinces.Count)
            return geography.Location.LocationName;

        var province = cityData.Provinces[geography.Location.ProvinceIndex];
        var (startIdx, count) = geography.Location.LocationKind switch
        {
            WorldGeography.LocationKindCity => (0, 8),
            WorldGeography.LocationKindTown => (8, 8),
            _ => (16, 16),
        };

        var curIdx = geography.Location.LocationId & 0x1F;
        var curPos = (uint)curIdx < (uint)province.Locations.Count ? province.Locations[curIdx].Position : default;
        var bestDist = 0x2710;
        var bestIdx = -1;

        for (var offset = 0; offset < count; offset++)
        {
            var idx = startIdx + offset;

            if (idx >= province.Locations.Count)
                break;

            var loc = province.Locations[idx];
            var a = ArenaSprintfFormatter.AbsDiffU16((ushort)curPos.X, (ushort)loc.Position.X);
            var b = ArenaSprintfFormatter.AbsDiffU16((ushort)curPos.Y, (ushort)loc.Position.Y);
            var dist = (Math.Min(a, b) >> 2) + Math.Max(a, b);

            if (dist != 0 && dist < bestDist)
            {
                bestDist = dist;
                bestIdx = idx;
            }
        }

        if (bestIdx < 0)
            return geography.Location.LocationName;

        var nearest = province.Locations[bestIdx];
        ctx.Place.TargetPlace = nearest.Position;
        geography.Place.LastWayTile = nearest.Position;
        return nearest.Name;
    }

    /// <summary>Expands 8-way compass direction from target place to player tile (%di).</summary>
    public string ExpandDi(TextExpansionContext ctx)
    {
        if (!string.IsNullOrEmpty(ctx.Place.DirectionText))
            return ctx.Place.DirectionText;

        var heading = ArenaSprintfFormatter.ComputeTravelHeading(
            (ushort)ctx.Place.TargetPlace.X,
            (ushort)ctx.Place.TargetPlace.Y,
            (ushort)ctx.Place.PlayerTile.X,
            (ushort)ctx.Place.PlayerTile.Y);
        var idx = ((heading + 0x20) >> 6) & 7;
        return content.Catalog.Tables.Domains.WorldDomain.TextMacros.Pronouns.CompassDirections[idx];
    }

    /// <summary>Expands equipment store owner's first name (%ef).</summary>
    public string ExpandEf(TextExpansionContext ctx)
    {
        var hasExplicit = ctx.Place.TargetPlace.X != 0 || ctx.Place.TargetPlace.Y != 0;
        var wayX = hasExplicit ? (ushort)ctx.Place.TargetPlace.X : (ushort)geography.Place.LastWayTile.X;
        var wayY = hasExplicit ? (ushort)ctx.Place.TargetPlace.Y : (ushort)geography.Place.LastWayTile.Y;
        var seed = ((uint)wayY << 16) | wayX;
        ctx.World.QuestFigureSeedHigh = wayY;
        ctx.Npc.SubjectGender = SubjectGender.Male;
        return TextFormattingRules.ExtractFirstWord(names.GenerateNpcName(geography.Location.ProvinceIndex, false, seed));
    }

    /// <summary>Expands equipment store name (%en).</summary>
    public string ExpandEn(TextExpansionContext ctx)
    {
        if (!string.IsNullOrEmpty(ctx.Place.StoreName))
            return ctx.Place.StoreName;

        if (geography.Place.BuildingKind == WorldGeography.BuildingKindEquipmentStore
            && (uint)geography.Place.ActiveBuildingIndex < (uint)geography.CityBuildings.Count)
        {
            var bldg = geography.CityBuildings[geography.Place.ActiveBuildingIndex];
            return !string.IsNullOrEmpty(bldg.RawName) ? bldg.RawName : bldg.GeneratedName;
        }

        for (var i = 0; i < geography.CityBuildings.Count; i++)
        {
            var bldg = geography.CityBuildings[i];

            if (bldg.BuildingKind == WorldGeography.BuildingKindEquipmentStore)
                return !string.IsNullOrEmpty(bldg.RawName) ? bldg.RawName : bldg.GeneratedName;
        }

        if (ctx.World.DefaultPlaceWords != 0)
            return names.FormatRawStoreName(ctx.World.DefaultPlaceWords & 0xFF, ctx.World.DefaultPlaceWords >> 8);

        return string.Empty;
    }

    /// <summary>Expands a packed city location ID via <see cref="WorldTemplateCatalog.ResolveCityName"/>.</summary>
    public string ResolveCityName(byte packedLocationId) => templates.ResolveCityName(packedLocationId);

    /// <summary>Expands quest target location (%tl).</summary>
    public string ExpandTl(TextExpansionContext ctx)
    {
        ctx.Place.TargetPlace = ctx.Quest.Payload.GoalTile;
        geography.Place.LastWayTile = ctx.Quest.Payload.GoalTile;

        if (!string.IsNullOrEmpty(ctx.Quest.Text.QuestTownName)
            && ctx.Quest.Header.Flags == 0
            && ctx.Quest.Payload.GoalWords == 0)
        {
            return ctx.Quest.Text.QuestTownName;
        }

        var goalKind = (ctx.Quest.Header.Flags & 0xF000) >> 12;
        var firstIdx = ctx.Quest.Payload.GoalWords & 0xFF;
        var secondIdx = ctx.Quest.Payload.GoalWords >> 8;

        return goalKind switch
        {
            0 => names.FormatTavernName(
                firstIdx,
                secondIdx,
                !templates.IsPlainLocation(geography.Location.ProvinceIndex, ctx.Quest.Payload.TargetLocationId, PlainScanCountTl)),
            1 => names.FormatRawStoreName(firstIdx, secondIdx),
            2 => TextFormattingRules.GetIndexed(content.IsLoaded ? content.Catalog.Tables.Text.PlaceKindNames : null, 2),
            3 => names.FormatTempleName(firstIdx, secondIdx),
            6 => ResolvePlaceKind6(ctx.Quest.Header.Flags),
            7 => content.IsLoaded ? content.Catalog.Tables.Text.PlaceKind7Label : "%dnl ",
            _ => string.Empty,
        };
    }

    private string ResolvePlaceKind6(ushort questFlags)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var stageBits = (questFlags & 0x0E00) >> 9;
        return stageBits == 0
            ? content.Catalog.Tables.Text.PlaceKind6Default
            : TextFormattingRules.GetIndexed(content.Catalog.Tables.Text.PlaceKind6AltNames, 6);
    }
}
