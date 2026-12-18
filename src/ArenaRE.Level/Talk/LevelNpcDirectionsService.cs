namespace ArenaRE;

/// <summary>Resolves <c>Where is...</c> city building, gate, wilderness landmark, and Main Quest directions plus automap notes.</summary>
[Level]
public class LevelNpcDirectionsService(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelNpcMapScanner scanner,
    LevelNpcDialogueService dialogue)
{
    private const int TextWayFar = 0x0104;
    private const int TextWayNear = 0x0105;
    private const int TextMainQuestHintMiss = 0x0519;
    private const int TextMainQuestHintWrongTown = 0x051A;
    private const int TextMainQuestHintTownBase = 0x051B;
    private const int NearPlaceTileThreshold = 16;
    private const int MainQuestHintMaxPercent = 90;

    private NpcTalkCatalog TalkCat => content.Catalog.Tables.Domains.UiScreens.NpcTalk;

    /// <summary>Collects all city buildings matching <paramref name="buildingKind"/> in the active settlement.</summary>
    public List<CityBuildingInfo> CollectBuildingsOfKind(int buildingKind)
    {
        var all = session.Geography.CityBuildings;
        var result = new List<CityBuildingInfo>();

        for (var i = 0; i < all.Count; i++)
        {
            if (all[i].BuildingKind == buildingKind)
                result.Add(all[i]);
        }

        return result;
    }

    /// <summary>Resolves a <c>Where is...</c> category query and records an automap note when within 16 tiles.</summary>
    public NpcWhereIsResolution ResolveWhereIsCategory(in NpcTalkIdentity identity, NpcWhereIsCategory category)
    {
        dialogue.EnsureTextEngineLoaded();
        var isWild = dialogue.IsInWilderness();
        return category switch
        {
            NpcWhereIsCategory.MainQuestPlace => ResolveMainQuestWhereIs(in identity),
            NpcWhereIsCategory.SpecificInn => ResolveWildCheckedBuilding(in identity, WorldGeography.BuildingKindTavern),
            NpcWhereIsCategory.SpecificTemple => ResolveWildCheckedBuilding(in identity, WorldGeography.BuildingKindTemple),
            NpcWhereIsCategory.SpecificStore => ResolveWildCheckedBuilding(in identity, WorldGeography.BuildingKindEquipmentStore),
            NpcWhereIsCategory.MagesGuild => isWild
                ? MakeRefusal(TalkCat.Messages.WildCityOnly)
                : ResolveNearestBuildingKind(in identity, WorldGeography.BuildingKindMagesGuild),
            NpcWhereIsCategory.Palace => isWild
                ? MakeRefusal(TalkCat.Messages.WildCityOnly)
                : ResolveNearestBuildingKind(in identity, WorldGeography.BuildingKindPalace),
            NpcWhereIsCategory.CityGates => isWild
                ? MakeRefusal(TalkCat.Messages.WildCityOnly)
                : FindNearestCityGate(in identity),
            NpcWhereIsCategory.NearestInn => isWild
                ? TellWildWay(in identity, 1, LevelNpcTalkRules.GetStringAt(TalkCat.Menus.WhereIsWildLabels, 0))
                : ResolveNearestBuildingKind(in identity, WorldGeography.BuildingKindTavern),
            NpcWhereIsCategory.NearestTemple => isWild
                ? TellWildWay(in identity, 2, LevelNpcTalkRules.GetStringAt(TalkCat.Menus.WhereIsWildLabels, 1))
                : ResolveNearestBuildingKind(in identity, WorldGeography.BuildingKindTemple),
            NpcWhereIsCategory.NearestStoreOrDungeon => isWild
                ? TellWildWay(in identity, 0, LevelNpcTalkRules.GetStringAt(TalkCat.Menus.WhereIsWildLabels, 8))
                : ResolveNearestBuildingKind(in identity, WorldGeography.BuildingKindEquipmentStore),
            _ => MakeRefusal(TalkCat.Messages.WildNoIdea),
        };
    }

    /// <summary>Formats compass directions to <c>(wayX, wayY)</c> and auto-adds an automap note when under 16 tiles.</summary>
    public NpcWhereIsResolution TellWayToSquare(in NpcTalkIdentity identity, int wayX, int wayY, string placeName)
    {
        dialogue.EnsureTextEngineLoaded();

        if (grid.Meta.AreaKind == ArenaAreaKind.Interior || session.Geography.Location.AreaKind == ArenaAreaKind.Interior)
            return new(false, placeName, new(wayX, wayY), string.Empty, 0, 0, TalkCat.Messages.TalkNotSure, false);

        session.Geography.Place.LastWayTile = new((ushort)wayX, (ushort)wayY);
        var dist = LevelNpcTalkRules.SquaresBetweenTiles(motor.TileX, motor.TileY, wayX, wayY);
        var isNear = (short)dist < NearPlaceTileThreshold;
        var direction = session.TextEngine.FormatCompassDirection(motor.TileX - wayX, motor.TileY - wayY);
        var templateId = isNear ? TextWayNear : TextWayFar;
        var ctx = dialogue.BuildTextContext(in identity);
        ctx.Place.TargetPlace = new(wayX, wayY);
        ctx.Place.DirectionText = direction;
        var expanded = dialogue.ExpandTalkTemplate(templateId, ctx);
        var noteAdded = isNear && !string.IsNullOrWhiteSpace(placeName) && AddAutomapNoteIfMissing(new(wayX, wayY), placeName);
        return new(true, placeName, new(wayX, wayY), direction, dist, templateId, expanded, noteAdded);
    }

    private NpcWhereIsResolution ResolveWildCheckedBuilding(in NpcTalkIdentity identity, int buildingKind)
    {
        if (dialogue.CheckWildernessNoIdea(out var wildMsg))
            return MakeRefusal(wildMsg);

        return ResolveNearestBuildingKind(in identity, buildingKind);
    }

    private NpcWhereIsResolution ResolveNearestBuildingKind(in NpcTalkIdentity identity, int buildingKind)
    {
        var candidates = CollectBuildingsOfKind(buildingKind);

        if (candidates.Count == 0)
            return MakeRefusal(TalkCat.Messages.WildNoIdea);

        var idx = LevelNpcTalkRules.ScanNearestBuildingIndex(motor.TileX, motor.TileY, candidates);

        if ((uint)idx >= (uint)candidates.Count)
            return MakeRefusal(TalkCat.Messages.WildNoIdea);

        var winner = candidates[idx];
        return TellWayToSquare(in identity, winner.Tile.X, winner.Tile.Y, winner.GeneratedName);
    }

    private NpcWhereIsResolution FindNearestCityGate(in NpcTalkIdentity identity)
    {
        var gateTiles = scanner.CollectCityGateTiles();

        if (gateTiles.Count == 0)
            return MakeRefusal(TalkCat.Messages.WildNoIdea);

        var gateWorld = new Vec2i[gateTiles.Count];

        for (var i = 0; i < gateTiles.Count; i++)
        {
            gateWorld[i] = new(
                (gateTiles[i].X << 7) + LevelVoxelGrid.TileHalfUnits,
                (gateTiles[i].Y << 7) + LevelVoxelGrid.TileHalfUnits);
        }

        var winIdx = LevelNpcTalkRules.ScanNearestCityGateIndex(motor.Position.X, motor.Position.Y, gateWorld);

        if (winIdx < 0)
            return MakeRefusal(TalkCat.Messages.WildNoIdea);

        var gateTile = new Vec2i(gateWorld[winIdx].X >> 7, gateWorld[winIdx].Y >> 7);
        var gateLabel = LevelNpcTalkRules.GetStringAt(TalkCat.Menus.WhereIsCityLabels, 5);
        return TellWayToSquare(in identity, gateTile.X, gateTile.Y, gateLabel);
    }

    private NpcWhereIsResolution TellWildWay(in NpcTalkIdentity identity, int wildKind, string label)
    {
        var clampedKind = Math.Clamp(wildKind, 0, 2);

        if (scanner.TryFindNearestWildBlock(clampedKind, motor.Position, out var blockCoord))
        {
            var origin = scanner.GetWildernessBlockOrigin(motor.Position);
            var dir = session.TextEngine.FormatCompassDirection(origin.X - blockCoord.X, origin.Y - blockCoord.Y);
            var ctx = dialogue.BuildTextContext(in identity);
            ctx.Place.PlayerTile = origin;
            ctx.Place.TargetPlace = blockCoord;
            ctx.Place.DirectionText = dir;
            var text = dialogue.ExpandTalkTemplate(TextWayFar, ctx);
            return new(true, label, blockCoord, dir, 0, TextWayFar, text, false);
        }

        if (scanner.TryFindWildFallbackWallTile(clampedKind, out var wallTile))
        {
            var dir = session.TextEngine.FormatCompassDirection(motor.TileX - wallTile.X, motor.TileY - wallTile.Y);
            var ctx = dialogue.BuildTextContext(in identity);
            ctx.Place.TargetPlace = wallTile;
            ctx.Place.DirectionText = dir;
            var text = dialogue.ExpandTalkTemplate(TextWayFar, ctx);
            return new(true, label, wallTile, dir, 0, TextWayFar, text, false);
        }

        return MakeRefusal(TalkCat.Messages.WildNoClue);
    }

    private NpcWhereIsResolution ResolveMainQuestWhereIs(in NpcTalkIdentity identity)
    {
        var stage = Math.Clamp(session.Quests.GetNextMainQuestStage(), 0, WorldQuests.TotalStaffPieces - 1);
        var stageDef = MainQuestCatalog.StaffStages[stage];
        var inInterior = grid.Meta.AreaKind == ArenaAreaKind.Interior || session.Geography.Location.AreaKind == ArenaAreaKind.Interior;

        if (inInterior)
            return MakeRefusal(string.Empty);

        int templateId;

        if (session.Geography.Location.ProvinceIndex != stageDef.ProvinceIndex)
            templateId = TextMainQuestHintMiss;
        else if (!session.Geography.Location.LocationName.Equals(stageDef.TownName, StringComparison.OrdinalIgnoreCase))
            templateId = RollMainQuestHintChance() ? TextMainQuestHintWrongTown : TextMainQuestHintMiss;
        else templateId = RollMainQuestHintChance() ? TextMainQuestHintTownBase + stage : TextMainQuestHintMiss;

        var text = dialogue.ExpandTalkTemplate(templateId, dialogue.BuildTextContext(in identity));
        return new(true, stageDef.StaffDungeonName, default, string.Empty, 0, templateId, text, false);
    }

    private bool RollMainQuestHintChance()
    {
        var levelPlusOne = (byte)(session.Player.Identity.Level + 1);
        var limit = Math.Min(levelPlusOne * 10, MainQuestHintMaxPercent);
        return session.Rng.Range(1, 101) <= limit;
    }

    private bool AddAutomapNoteIfMissing(Vec2i tile, string label)
    {
        if (grid.Annotations.AutomapNotes.ContainsKey(tile)
            || grid.Annotations.AutomapNotes.Count >= LevelVoxelGrid.MaxAutomapNotes)
            return false;

        grid.Annotations.AutomapNotes[tile] = label.Trim();
        return true;
    }

    private static NpcWhereIsResolution MakeRefusal(string message) =>
        new(false, string.Empty, default, string.Empty, 0, 0, message, false);
}
