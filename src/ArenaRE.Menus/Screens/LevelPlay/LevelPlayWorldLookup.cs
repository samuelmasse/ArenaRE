namespace ArenaRE;

/// <summary>Pure lookup, formatting, distance, pagination, and framebuffer strip helpers for gameplay.</summary>
public static class LevelPlayWorldLookup
{
    private const int Row146Start = (LevelClassicHudRenderer.HudTopY - 1) * ClassicFramebuffer.Width;

    /// <summary>Clears viewport bottom row 146 on <paramref name="target"/> before normal shaken presentation.</summary>
    public static void ClearRow146(ClassicFramebuffer target) =>
        target.Pixels.Slice(Row146Start, ClassicFramebuffer.Width).Clear();

    /// <summary>Clears viewport bottom row 146 inside a raw 320x200 pixel buffer.</summary>
    public static void ClearRow146(byte[] pixels) =>
        pixels.AsSpan(Row146Start, ClassicFramebuffer.Width).Clear();

    /// <summary>Computes classic octagonal distance (<c>(min >> 2) + max</c>).</summary>
    public static int ComputeOctagonalDistance(int dx, int dy)
    {
        var adx = Math.Abs(dx);
        var ady = Math.Abs(dy);
        var minD = Math.Min(adx, ady);
        var maxD = Math.Max(adx, ady);
        return (minD >> 2) + maxD;
    }

    /// <summary>Resolves the display name of a creature type from unpacked executable tables or fallback catalog.</summary>
    public static string ResolveCreatureDisplayName(AppArenaContent content, int creatureTypeId)
    {
        if (content.IsLoaded)
        {
            var exeDef = ArenaCreatureCatalog.GetCreatureFromExe(content.Catalog.Tables, creatureTypeId);

            if (!string.IsNullOrWhiteSpace(exeDef.Name))
                return exeDef.Name;
        }

        var fallback = ArenaCreatureCatalog.GetCreature(creatureTypeId);
        return !string.IsNullOrWhiteSpace(fallback.Name) ? fallback.Name : "creature";
    }

    /// <summary>Describes a creature entity's wound tier and paralysis/silence flags for viewport inspection.</summary>
    public static string DescribeCreatureHealthState(EntMutIdx ent)
    {
        if ((ent.Flags & LevelEntFlags.Dead) != 0 || ent.Hp <= 0)
            return "dead";

        var maxHp = Math.Max(1, ent.MaxHp);
        string health;

        if (ent.Hp * 4 >= maxHp * 3)
            health = "uninjured";
        else if (ent.Hp * 2 >= maxHp)
            health = "lightly wounded";
        else if (ent.Hp * 4 >= maxHp)
            health = "wounded";
        else health = "badly wounded";

        if ((ent.Flags & LevelEntFlags.Paralyzed) != 0)
            return $"{health}, paralyzed";

        if ((ent.Flags & LevelEntFlags.Silenced) != 0)
            return $"{health}, silenced";

        return health;
    }

    /// <summary>Returns whether <paramref name="text"/> begins with an English vowel.</summary>
    public static bool StartsWithVowel(string text) =>
        !string.IsNullOrEmpty(text) && char.ToLowerInvariant(text[0]) is 'a' or 'e' or 'i' or 'o' or 'u';

    /// <summary>Formats the classic F2 debug tile coordinate banner.</summary>
    public static string FormatDebugCoordsMessage(AppArenaContent content, int col, int row)
    {
        var fmt = content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud.DebugCoordsFormat;

        if (!string.IsNullOrEmpty(fmt))
        {
            var first = fmt.IndexOf("%d", StringComparison.Ordinal);

            if (first >= 0)
            {
                var afterFirst = $"{fmt[..first]}{col}{fmt[(first + 2)..]}";
                var second = afterFirst.IndexOf("%d", StringComparison.Ordinal);

                if (second >= 0)
                    return $"{afterFirst[..second]}{row}{afterFirst[(second + 2)..]}";
            }
        }

        return $"X:{col} Y:{row}";
    }

    /// <summary>Describes a door tile's open, unlocked, locked, or magically locked state.</summary>
    public static string DescribeDoorAt(LevelVoxelGrid grid, int tx, int ty, ushort wall)
    {
        if ((wall & LevelVoxelGrid.DoorStateMask) != 0)
            return "You see an open door.";

        if (grid.Annotations.Locks.TryGetValue(new(tx, ty), out var lockLevel) && lockLevel > 0)
            return lockLevel >= 20 ? "You see a magically locked door." : "You see a locked door.";

        return "You see an unlocked door.";
    }

    /// <summary>Attempts to describe an inspected static flat (interior keeper or boat).</summary>
    public static bool TryInspectStaticFlat(WorldSession session, LevelVoxelGrid grid, int flatId, out string description)
    {
        description = string.Empty;
        var inf = grid.Meta.Inf;

        if (inf == null)
            return false;

        if (grid.Meta.AreaKind == ArenaAreaKind.Interior
            && inf.ItemFlats.TryGetValue(15, out var keeperFlat)
            && flatId == keeperFlat)
        {
            description = session.Geography.Place.BuildingKind switch
            {
                WorldGeography.BuildingKindTavern => "You see the innkeeper.",
                WorldGeography.BuildingKindTemple => "You see a healer priest.",
                WorldGeography.BuildingKindEquipmentStore => "You see the shopkeeper.",
                WorldGeography.BuildingKindMagesGuild => "You see a mage of the Guild.",
                WorldGeography.BuildingKindPalace => "You see the ruler of the palace.",
                _ => "You see a keeper.",
            };
            return true;
        }

        if (inf.ItemFlats.TryGetValue(LevelPlayerMotor.BoatFlatItemId, out var boatFlat)
            && (flatId == boatFlat || flatId == ((boatFlat + 1) & 0xFF)))
        {
            description = "You see a small boat.";
            return true;
        }

        return false;
    }

    /// <summary>Evaluates pre-flight fast-travel guards (indoor, boat on water, or nearby enemies) during live play.</summary>
    public static TravelGuardFailure EvaluateActiveTravelGuard(WorldSession session, LevelPlaySimulationHub sim)
    {
        var isInBoatOnWater = sim.Motor.IsInBoat && sim.Motor.IsInWater;
        var enemiesNear = sim.Ai.HasHostileEnemiesNearby();
        return WorldTravelRouteRules.CheckPreFlightTravelGuard(
            session.Geography.Location.AreaKind,
            session.State.Save.Meta.SavedMapFlags,
            session.Player.IsDead,
            isInBoatOnWater,
            enemiesNear,
            allowIndoorOverride: false);
    }

    /// <summary>Resolves the unpacked executable refusal notice for a pre-flight fast-travel guard failure.</summary>
    public static string ResolveTravelGuardMessage(AppArenaContent content, TravelGuardFailure failure)
    {
        var guard = content.Catalog.Tables.Domains.UiScreens.TravelMap.GuardMessages;
        return failure switch
        {
            TravelGuardFailure.CannotTravelFromHere => guard.CannotTravelHere,
            TravelGuardFailure.CannotTravelFromBoat => guard.CannotTravelBoat,
            TravelGuardFailure.EnemiesNearby => guard.EnemiesNear,
            TravelGuardFailure.PlayerDead => guard.CannotTravelHere,
            _ => string.Empty,
        };
    }

    /// <summary>Splits wrapped main-quest audience text into fixed line-count pages.</summary>
    public static string[] SplitQuestPages(string wrappedText, int linesPerPage)
    {
        if (string.IsNullOrEmpty(wrappedText) || linesPerPage <= 0)
            return [wrappedText];

        var pages = new List<string>();
        var start = 0;
        var pageLines = 0;

        for (var i = 0; i < wrappedText.Length; i++)
        {
            var ch = wrappedText[i];

            if (ch == '\n' || ch == '\r')
            {
                pageLines++;

                if (pageLines == linesPerPage)
                {
                    pages.Add(wrappedText[start..i]);
                    start = i + 1;
                    pageLines = 0;
                }
            }
        }

        if (start <= wrappedText.Length)
            pages.Add(wrappedText[start..]);

        return [.. pages];
    }
}
