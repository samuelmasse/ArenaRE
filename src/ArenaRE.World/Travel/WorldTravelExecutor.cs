namespace ArenaRE;

/// <summary>Executes overland fast-travel time progression, weather rolls, quest ticks, and destination world state updates.</summary>
[World]
public class WorldTravelExecutor(
    Log log,
    AppArenaContent content,
    WorldSession session,
    WorldTravelTextFormatter formatter)
{
    private const ushort LevelFlagWilderness = 0x0200;
    private const ushort GameFlagWildDungeon = 0x0080;
    private const ushort GameFlagShowArrivalWelcome = 0x0800;
    private const ushort GameFlagReturnToWild = 0x4000;
    private const ushort UiFlagHolidayShown = 0x0100;

    /// <summary>Runs the overland travel days, arrival hour roll, and geography update for <paramref name="request"/>.</summary>
    public TravelArrivalResult ExecuteJourney(in TravelDestinationRequest request, ushort baseRouteDays)
    {
        var totalDays = 0;
        var animFrame = 0;
        var expiryNotices = new List<TravelExpiryNotice>();

        if (!request.HereClicked)
        {
            var jitter = baseRouteDays > WorldTravelRouteRules.TravelJitterThresholdDays
                ? session.Rng.RollExclusive(10) - 5
                : 0;
            var jittered = (ushort)(baseRouteDays + jitter);
            var finalDays = WorldTravelRouteRules.AdjustClassTravelDays(
                baseRouteDays,
                jittered,
                session.Player.Identity.ClassByte,
                (byte)session.Player.Identity.Level);
            finalDays = WorldTravelRouteRules.ClampTravelDays(finalDays);
            totalDays = finalDays;

            for (var i = 0; i < finalDays; i++)
            {
                var displayFrame = i > 0 ? (i - 1) % WorldTravelRouteRules.TravelAnimFrameCount : -1;
                AdvanceTravelMinutes(WorldClock.MinutesPerDay, displayFrame, expiryNotices);
                animFrame = i % WorldTravelRouteRules.TravelAnimFrameCount;
            }

            var arrivalHours = session.Rng.RollExclusive(23) + 1;
            AdvanceTravelMinutes((uint)(arrivalHours * WorldClock.MinutesPerHour), animFrame, expiryNotices);
        }

        return ApplyArrival(in request, totalDays, animFrame, expiryNotices);
    }

    private TravelArrivalResult ApplyArrival(
        in TravelDestinationRequest request,
        int totalDays,
        int animFrame,
        IReadOnlyList<TravelExpiryNotice> expiryNotices)
    {
        var geo = session.Geography;
        var destProv = Math.Clamp(request.DestProvince, 0, WorldTravelLocationRules.ImperialProvinceIndex);
        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~(GameFlagWildDungeon | GameFlagReturnToWild));
        session.State.Save.Meta.SavedLevelFlags = (ushort)(session.State.Save.Meta.SavedLevelFlags & ~LevelFlagWilderness);
        session.Quests.EscapedStartDungeon = true;
        session.Quests.Slots.LastQuestPlaceDay = ushort.MaxValue;
        session.State.Carryover.Motor.ClearHudMessage();
        var renderCarry = session.State.Carryover.Render;
        renderCarry.WaterBackdropCached = false;
        renderCarry.WaterFrame0OverflowOverlay = null;
        renderCarry.CachedWaterShadeRow = 0;

        geo.Location.ProvinceIndex = destProv;
        geo.Location.LocationKind = request.DestKind;
        geo.Location.LocationName = request.DestName;
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Place.IsBrokenIn = false;
        geo.Outdoor.Position = default;
        geo.Outdoor.Heading = 0;
        geo.Outdoor.AreaKind = ArenaAreaKind.City;
        geo.Outdoor.MifName = string.Empty;
        geo.Location.RegionQuadrant = WorldGeography.ComputeRegionQuadrant(request.DestLocalPos.X, request.DestLocalPos.Y, destProv) & 3;
        geo.Weather.ClimateCode = request.DestinationClimate;

        if (request.DestKind != WorldGeography.LocationKindDungeon)
        {
            ApplyCityArrival(in request, destProv, totalDays);
            return new(totalDays, animFrame, false, string.Empty, [], expiryNotices);
        }

        return ApplyDungeonArrival(in request, destProv, totalDays, animFrame, expiryNotices);
    }

    private void ApplyCityArrival(in TravelDestinationRequest request, int destProv, int totalDays)
    {
        var geo = session.Geography;
        var cityData = session.ActiveCityData;
        var destIdx = request.DestLocationIdx;
        var packedId = destProv == WorldTravelLocationRules.ImperialProvinceIndex
            ? WorldTravelLocationRules.ImperialCityLocationId
            : (destProv << 5) | (destIdx & 0x1F);
        var worldRects = content.Catalog.Tables.Domains.UiScreens.TravelMap.Icons.WorldWindowRects.AsSpan();
        var destGlobal = WorldTravelRouteRules.CityLocalToGlobal(
            request.DestLocalPos.X,
            request.DestLocalPos.Y,
            WorldTravelLocationRules.GetProvinceBounds(cityData, destProv, worldRects));
        var locFlags = cityData != null
            && (uint)destProv < (uint)cityData.Provinces.Count
            && (uint)destIdx < (uint)cityData.Provinces[destProv].Locations.Count
            ? cityData.Provinces[destProv].Locations[destIdx].Flags
            : (byte)0;
        var shiftNibble = (ushort)(locFlags >> 4);
        var worldX = (ushort)destGlobal.X;
        var worldY = (ushort)destGlobal.Y;

        if (shiftNibble != 0)
        {
            var shiftBits = shiftNibble << 1;
            worldX = shiftBits >= 16 ? (ushort)0 : (ushort)(worldX << shiftBits);
            worldY = shiftBits >= 16 ? (ushort)0 : (ushort)(worldY << shiftBits);
        }

        var scaledProvY = (ushort)((ushort)destGlobal.Y * (ushort)destProv);
        var scaledProvXLow = (ushort)(((ushort)destGlobal.X & 0xFFu) * (ushort)destProv);
        geo.Location.LocationId = packedId;
        geo.Location.LocationSeed = ((uint)scaledProvXLow << 16) | scaledProvY;
        geo.Place.CitySeedWord = (ushort)((worldX >> 8) | ((worldY & 0xFF) << 8));
        geo.Place.LocationNameSeed = ((uint)worldY << 16) | worldX;
        geo.Location.ActiveMifName = WorldCityTemplates.SelectTemplateMif(content, destProv, (byte)(packedId & 0xFF));

        if (!request.HereClicked)
        {
            session.State.Flags.GameFlags |= GameFlagShowArrivalWelcome;
            session.State.Flags.PendingTownWelcomeText =
                formatter.BuildArrivalWelcomeText(destProv, destIdx, request.DestName, Math.Max(1, totalDays));
            log.Info(
                $"Traveled {totalDays} days to '{request.DestName}' "
                + $"(prov={destProv}, id={packedId}, template={geo.Location.ActiveMifName}).");
        }

        geo.Location.AreaKind = ArenaAreaKind.City;
    }

    private TravelArrivalResult ApplyDungeonArrival(
        in TravelDestinationRequest request,
        int destProv,
        int totalDays,
        int animFrame,
        IReadOnlyList<TravelExpiryNotice> expiryNotices)
    {
        var geo = session.Geography;
        var localDungeonId = (byte)(request.DestLocationIdx & 0xFF);
        geo.Location.AreaKind = ArenaAreaKind.Dungeon;
        geo.Location.LocationId = localDungeonId;
        var dungeonAssets = content.Catalog.Tables.Domains.LevelSim.WorldGen.DungeonAssets;

        if (DungeonLocationRules.TryBuildDungeonLocation(
            session.ActiveCityData,
            request.DestName,
            (ushort)request.DestLocalPos.X,
            (ushort)request.DestLocalPos.Y,
            (byte)destProv,
            localDungeonId,
            request.DestinationClimate,
            dungeonAssets,
            out var dungeonRec))
        {
            geo.Location.LocationSeed = dungeonRec.Seed;
            geo.Location.ActiveMifName = content.IsLoaded && content.Archive.Contains(dungeonRec.TemplateMifName)
                ? dungeonRec.TemplateMifName
                : DungeonLocationRules.GetRandomMifFileName(dungeonAssets);
        }
        else
        {
            geo.Location.LocationSeed = DungeonLocationRules.ComputeDungeonLocationSeed(
                (ushort)request.DestLocalPos.X, (ushort)request.DestLocalPos.Y, (byte)destProv);
            geo.Location.ActiveMifName = DungeonLocationRules.GetRandomMifFileName(dungeonAssets);
        }

        log.Info(
            $"Traveled {totalDays} days to dungeon '{request.DestName}' "
            + $"(prov={destProv}, id={localDungeonId}, mif={geo.Location.ActiveMifName}).");

        if (localDungeonId < 0x21
            && content.IsLoaded
            && DungeonLocationRules.TryGetDungeonSplash(destProv, content.Archive, dungeonAssets, out var splashImg, out var lines))
            return new(totalDays, animFrame, true, splashImg, lines, expiryNotices);

        return new(totalDays, animFrame, false, string.Empty, [], expiryNotices);
    }

    private void AdvanceTravelMinutes(uint minutes, int animFrame, List<TravelExpiryNotice> expiryNotices)
    {
        var classDef = ResolvePlayerClassDef();
        var player = session.Player;
        var deadlines = content.IsLoaded ? new WorldQuestDeadlines(content, session.Rng, session.Quests) : null;

        for (uint m = 0; m < minutes; m++)
        {
            if (player.IsDead)
                break;

            var prevDay = session.Clock.Day;
            var prevHour = session.Clock.Hour;
            session.Clock.AdvanceMinutes(1);

            if (session.Clock.Day != prevDay)
            {
                CollectExpiredTravelErrandNotices(deadlines, animFrame, expiryNotices);
                session.State.Flags.UiFlags = (ushort)(session.State.Flags.UiFlags & ~UiFlagHolidayShown);
                session.Geography.RollDailyWeather(session.Rng, session.Clock.Month);
            }

            if (session.Clock.Hour != prevHour)
            {
                if (deadlines != null)
                {
                    var hourlyEvents = deadlines.CheckHourlyPalaceQuests(
                        session.Clock.TotalMinutes,
                        session.ActiveCityData,
                        out var updatedCityData);

                    if (updatedCityData != null && !ReferenceEquals(updatedCityData, session.ActiveCityData))
                        session.SetActiveCityData(updatedCityData);

                    if (hourlyEvents.Count == 0)
                        session.Quests.AdvanceHours(1);
                }
                else session.Quests.AdvanceHours(1);
            }

            WorldActiveEffectRules.StepTravelMinute(player, classDef);
        }
    }

    private void CollectExpiredTravelErrandNotices(
        WorldQuestDeadlines? deadlines,
        int animFrame,
        List<TravelExpiryNotice> expiryNotices)
    {
        if (deadlines == null)
            return;

        var errands = session.Quests.Slots.TavernErrands;
        var snapshots = new TavernErrandRecord[QuestRules.QuestSlotCount];
        errands.CopyTo(snapshots, 0);
        var events = deadlines.CheckDailyTavernErrands(session.Clock.TotalMinutes, false, false);

        if (events.Count == 0)
            return;

        if (content.IsLoaded && !session.TextEngine.IsLoaded)
            session.TextEngine.Load();

        var fallbackSlot = session.Quests.Slots.LastFallbackErrandSlot;

        for (var i = 0; i < events.Count; i++)
        {
            var ev = events[i];

            if (ev.Kind != QuestDeadlineEventKind.TavernErrandExpired
                || ev.TextId is not { } textId
                || (uint)ev.SlotIndex >= (uint)snapshots.Length)
                continue;

            var textSlot = (uint)fallbackSlot < (uint)snapshots.Length ? fallbackSlot : ev.SlotIndex;
            var textRecord = snapshots[textSlot];

            if (textSlot < ev.SlotIndex && errands[textSlot].Header.Flags == 0)
                textRecord.Header.Flags = 0;

            var ctx = BuildExpiredErrandTextContext(in textRecord);
            var expanded = session.TextEngine.IsLoaded
                ? session.TextEngine.GetRandomExpandedText(textId, session.Rng, ctx)
                : string.Empty;

            if (!string.IsNullOrWhiteSpace(expanded))
            {
                var cleaned = TextFormattingRules.CollapseTextSpaces(TextFormattingRules.ReplaceNewlinesWithSpaces(expanded));
                var wrapped = TextFormattingRules.WrapDosText(cleaned, TextFormattingRules.DefaultWrapWidth);
                expiryNotices.Add(new(animFrame, wrapped));
            }
        }
    }

    private TextExpansionContext BuildExpiredErrandTextContext(in TavernErrandRecord rec)
    {
        var ctx = new TextExpansionContext();
        ctx.ResetForDialogue(session.Player.Identity.IsFemale);
        ctx.World.ClockTotalMinutes = session.Clock.TotalMinutes;
        ctx.Quest.Actors.RecordMode = 0;
        ctx.Quest.Header.RecordWord0 = rec.Header.Word0;
        ctx.Quest.Header.Flags = rec.Header.Flags;
        ctx.Quest.Header.SubValue = rec.Header.SubValue;
        ctx.Quest.Header.StartMinutes = rec.Header.StartMinutes;
        ctx.Quest.Header.DeadlineMinutes = rec.Header.DeadlineMinutes;
        ctx.Quest.Payload.GoalTile = new(rec.Endpoints.GoalX, rec.Endpoints.GoalY);
        ctx.Quest.Payload.GoalWords = rec.Endpoints.GoalWords;
        ctx.Quest.Header.RewardGold = rec.Endpoints.RewardGold;
        ctx.Quest.Header.BonusGold = rec.Endpoints.BonusGold;
        ctx.Quest.Payload.Seed = rec.Header.QuestSeed == 0u ? 1u : rec.Header.QuestSeed;
        ctx.Quest.Payload.PlaceKind = rec.Endpoints.PlaceKind;
        ctx.Quest.Payload.TargetLocationId = rec.Endpoints.TargetLocationId;
        ctx.Quest.Payload.GiverLocationId = rec.Endpoints.GiverLocationId;
        ctx.Quest.Actors.Word26 = rec.Word26;
        ctx.Quest.Actors.RelationIndex = rec.RelationIndex;
        ctx.Quest.Actors.PersonSex = rec.PersonSex;
        return ctx;
    }

    private ClassDef? ResolvePlayerClassDef()
    {
        if (!content.IsLoaded)
            return null;

        var classes = content.Catalog.Characters.Classes;
        var idx = session.Player.Identity.ClassIndex;
        return (uint)idx < (uint)classes.Count ? classes[idx] : null;
    }
}
