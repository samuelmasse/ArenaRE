namespace ArenaRE;

/// <summary>Applies pure world geography, quest, and flag mutations for area and interior transitions.</summary>
[World]
public class WorldAreaTransitions(AppArenaContent content, WorldSession session)
{
    private const ushort PendingLockpickArmedFlag = 0x0001;
    private const ushort UiFlagBreakIn = 0x0080;
    private const ushort GameFlagWildDungeon = 0x0080;
    private const ushort GameFlagReturnToWild = 0x4000;
    private const ushort LevelFlagWilderness = 0x0200;
    private const ushort LevelFlagWildReturn = 0x2000;
    private const ushort MapFlagIndoorClearMask = 0x7FFB;
    private const string ImperialPalaceMif = "IMPPAL.MIF";
    private const string DefaultWildDungeonMif = "RANDOM1.MIF";

    /// <summary>Updates world state when escaping the starting dungeon into the player's home settlement.</summary>
    public void PrepareHomeCityExit()
    {
        var player = session.Player;
        var geo = session.Geography;
        var provinceIdx = Math.Clamp(player.Identity.RaceIndex, 0, 7);
        var locId = player.Identity.HomeLocationId;
        var localIdx = locId & 0x1F;

        session.Quests.EscapedStartDungeon = true;
        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~(GameFlagWildDungeon | GameFlagReturnToWild));
        session.State.Save.Meta.SavedLevelFlags = (ushort)(
            session.State.Save.Meta.SavedLevelFlags & ~(LevelFlagWilderness | LevelFlagWildReturn));

        geo.Location.AreaKind = ArenaAreaKind.City;
        geo.Location.ProvinceIndex = provinceIdx;
        geo.Location.LocationId = locId;
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Place.IsBrokenIn = false;
        geo.Outdoor.Position = default;
        geo.Outdoor.MifName = string.Empty;
        geo.Location.LocationKind = localIdx < 8
            ? WorldGeography.LocationKindCity
            : localIdx < 16
                ? WorldGeography.LocationKindTown
                : WorldGeography.LocationKindVillage;

        ResolveHomeSettlement(geo, provinceIdx, localIdx, out var locName, out var locPos, out var worldX, out var worldY);
        geo.Location.LocationName = locName;
        geo.Location.RegionQuadrant = WorldGeography.ComputeRegionQuadrant(locPos.X, locPos.Y, provinceIdx) & 3;
        geo.Location.LocationSeed = (uint)((locPos.X << 16) | (locPos.Y & 0xFFFF));
        geo.Place.CitySeedWord = (ushort)((worldX & 0xFF00) | (worldY & 0x00FF));
        geo.Location.ActiveMifName = WorldCityTemplates.SelectTemplateMif(content, provinceIdx, (byte)locId);
    }

    /// <summary>Configures geography and UI flags for entering a 3D building interior or the Imperial Palace.</summary>
    /// <param name="interiorMif">Interior <c>.MIF</c> filename.</param>
    /// <param name="buildingKind">Building kind code.</param>
    /// <param name="buildingIndex">Matched index into city buildings, or -1.</param>
    /// <param name="isBreakIn">Whether entry was via breaking in.</param>
    public void PrepareBuildingInterior(string interiorMif, int buildingKind, int buildingIndex, bool isBreakIn)
    {
        var geo = session.Geography;
        var isImperialPalace = interiorMif.Equals(ImperialPalaceMif, StringComparison.OrdinalIgnoreCase);

        geo.Location.AreaKind = isImperialPalace ? ArenaAreaKind.Dungeon : ArenaAreaKind.Interior;
        geo.Location.ActiveMifName = interiorMif;
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = buildingKind;
        geo.Place.ActiveBuildingIndex = buildingIndex;
        geo.Place.IsBrokenIn = isBreakIn;
        session.State.Save.Meta.SavedMapFlags = (ushort)(session.State.Save.Meta.SavedMapFlags & MapFlagIndoorClearMask);
        session.State.Save.Meta.SavedLevelFlags = (ushort)(
            session.State.Save.Meta.SavedLevelFlags & ~(LevelFlagWilderness | LevelFlagWildReturn));
        session.State.Flags.UiFlags = isBreakIn
            ? (ushort)(session.State.Flags.UiFlags | UiFlagBreakIn)
            : (ushort)(session.State.Flags.UiFlags & ~UiFlagBreakIn);
    }

    /// <summary>Restores outdoor geography and flags when leaving a building interior or wilderness dungeon.</summary>
    /// <param name="interiorHeading">Player heading inside the interior when exiting.</param>
    /// <param name="hasInteriorHeading">Whether <paramref name="interiorHeading"/> should overwrite saved outdoor heading.</param>
    /// <param name="savedPos">Outputs saved outdoor world coordinates.</param>
    /// <param name="returnHeading">Outputs clamped outdoor return heading.</param>
    public void PrepareExitInterior(int interiorHeading, bool hasInteriorHeading, out Vec3i savedPos, out int returnHeading)
    {
        var geo = session.Geography;
        session.Quests.OnLeaveMainQuestCity();
        var returnToWild = (session.State.Flags.GameFlags & (GameFlagWildDungeon | GameFlagReturnToWild)) != 0
            || geo.Outdoor.AreaKind == ArenaAreaKind.Wilderness;

        if (hasInteriorHeading && !returnToWild)
            geo.Outdoor.Heading = interiorHeading & 0x1FF;

        savedPos = geo.Outdoor.Position;
        returnHeading = geo.Outdoor.Heading & 0x1FF;
        var returnMif = !string.IsNullOrWhiteSpace(geo.Outdoor.MifName)
            ? geo.Outdoor.MifName
            : WorldCityTemplates.SelectTemplateMif(content, geo.Location.ProvinceIndex, (byte)geo.Location.LocationId);

        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~(GameFlagWildDungeon | GameFlagReturnToWild));
        session.State.Flags.UiFlags = (ushort)(session.State.Flags.UiFlags & ~UiFlagBreakIn);
        session.State.Save.Meta.SavedLevelFlags = returnToWild
            ? (ushort)(session.State.Save.Meta.SavedLevelFlags | LevelFlagWilderness | LevelFlagWildReturn)
            : (ushort)(session.State.Save.Meta.SavedLevelFlags & ~(LevelFlagWilderness | LevelFlagWildReturn));

        geo.Location.AreaKind = returnToWild ? ArenaAreaKind.Wilderness : ArenaAreaKind.City;
        geo.Location.ActiveMifName = returnMif;
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Place.IsBrokenIn = false;
    }

    /// <summary>Configures geography for exiting a city through a city gate into wilderness.</summary>
    /// <param name="cityPos">Player world position inside the city.</param>
    /// <param name="heading">Player heading when activating the city gate.</param>
    /// <param name="gateTile">Activated city gate tile coordinate.</param>
    public void PrepareWildernessFromCity(Vec3i cityPos, int heading, Vec2i gateTile)
    {
        var geo = session.Geography;
        geo.Location.AreaKind = ArenaAreaKind.Wilderness;
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Place.IsBrokenIn = false;
        geo.Outdoor.Position = cityPos;
        geo.Outdoor.Heading = heading;
        geo.Outdoor.GateTile = gateTile;
        geo.Outdoor.HasGateNudge = true;
        session.State.Save.Meta.SavedLevelFlags = (ushort)(
            (session.State.Save.Meta.SavedLevelFlags & ~LevelFlagWildReturn) | LevelFlagWilderness);
        session.State.Carryover.Render.ExitedCityThroughGate = true;
    }

    /// <summary>Configures geography for re-entering the active city from wilderness.</summary>
    public void PrepareCityFromWilderness()
    {
        var geo = session.Geography;
        geo.Location.AreaKind = ArenaAreaKind.City;
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Place.IsBrokenIn = false;
        geo.Outdoor.Position = default;
        geo.Location.ActiveMifName = WorldCityTemplates.SelectTemplateMif(
            content, geo.Location.ProvinceIndex, (byte)geo.Location.LocationId);
        session.State.Save.Meta.SavedLevelFlags = (ushort)(
            session.State.Save.Meta.SavedLevelFlags & ~(LevelFlagWilderness | LevelFlagWildReturn));
    }

    /// <summary>Configures geography and flags for entering a procedural wilderness dungeon.</summary>
    public void PrepareWildernessDungeon()
    {
        var geo = session.Geography;
        var dungeonMif = content.IsLoaded && content.Archive.Contains(DefaultWildDungeonMif)
            ? DefaultWildDungeonMif
            : WorldGeography.StartDungeonMif;

        session.State.Flags.GameFlags |= GameFlagWildDungeon;
        session.State.Save.Meta.SavedLevelFlags = (ushort)(
            session.State.Save.Meta.SavedLevelFlags & ~(LevelFlagWilderness | LevelFlagWildReturn));
        geo.Location.AreaKind = ArenaAreaKind.Dungeon;
        geo.Location.ActiveMifName = dungeonMif;
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Place.IsBrokenIn = false;
    }

    /// <summary>Clears per-area failed-lockpick tracking when entering a fresh area outside save loading.</summary>
    public void ClearAreaLockpickStateIfFresh()
    {
        if (session.State.Save.Buffers.PendingLoadedSave != null)
            return;

        session.Player.Pack.PickFailedSquares.Clear();
        session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~PendingLockpickArmedFlag);
    }

    /// <summary>Marks the main quest complete and returns the player to the Imperial City after the victory finale.</summary>
    public void ApplyVictoryEndingCompletion()
    {
        var mq = session.Quests.MainQuest;
        mq.Stage = WorldQuests.GameCompletedStageSentinel;
        mq.Active = false;
        session.Quests.MainQuest = mq;
        session.Quests.GameCompleted = true;
        session.State.Save.Meta.SavedMapFlags |= 0x0080;
        session.State.Save.Meta.SavedLevelFlags = (ushort)(
            session.State.Save.Meta.SavedLevelFlags & ~(LevelFlagWilderness | LevelFlagWildReturn));
        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~GameFlagWildDungeon);
        session.Clock.SetPitTicks(0, 0);
        WorldLogbookJournal.AppendEntryIfMissing(session, WorldLogbookJournal.BuildVictorySummary(session));

        var geo = session.Geography;
        geo.Location.ProvinceIndex = 8;
        geo.Location.LocationName = "Imperial City";
        geo.Location.LocationKind = WorldGeography.LocationKindCity;
        geo.Location.AreaKind = ArenaAreaKind.City;
        geo.Location.ActiveMifName = "IMPERIAL.MIF";
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Place.IsBrokenIn = false;
        geo.Outdoor.Position = default;
    }

    /// <summary>Transitions the world into the Imperial Palace dungeon after Jagar Tharn's final audience reveal.</summary>
    public void ApplyEmperorAudienceCompletion()
    {
        session.Clock.SetPitTicks(0, 0);
        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~GameFlagWildDungeon);
        session.State.Save.Meta.SavedLevelFlags = (ushort)(
            session.State.Save.Meta.SavedLevelFlags & ~(LevelFlagWilderness | LevelFlagWildReturn));
        session.State.Save.Meta.SavedMapFlags = (ushort)((session.State.Save.Meta.SavedMapFlags & ~0x0004) | 0x0080);

        var geo = session.Geography;
        geo.Location.AreaKind = ArenaAreaKind.StartDungeon;
        geo.Location.ActiveMifName = ImperialPalaceMif;
        geo.Place.CurrentFloorLevel = 0;
        geo.Place.BuildingKind = 0;
        geo.Place.ActiveBuildingIndex = -1;
        geo.Place.IsBrokenIn = false;
    }

    /// <summary>Initializes starting game clock, starting dungeon geography, and initial daily weather after the intro vision.</summary>
    public void ApplyIntroVisionCompletion()
    {
        session.Geography.EnterStartDungeon();

        if (!session.State.Flags.GameSetupWeatherRolled)
        {
            session.Clock.SetTotalMinutes(WorldClock.StartingTotalMinutes);
            session.Geography.RollDailyWeather(session.Rng, session.Clock.Month);
            session.State.Flags.GameSetupWeatherRolled = true;
        }
    }

    private void ResolveHomeSettlement(
        WorldGeography geo,
        int provinceIdx,
        int localIdx,
        out string locName,
        out Vec2i locPos,
        out int worldX,
        out int worldY)
    {
        locName = geo.GetProvinceName(provinceIdx);
        locPos = new(160, 100);
        worldX = 160;
        worldY = 100;
        var cityData = session.ActiveCityData;

        if (cityData == null || (uint)provinceIdx >= (uint)cityData.Provinces.Count)
            return;

        var prov = cityData.Provinces[provinceIdx];

        if ((uint)localIdx >= (uint)prov.Locations.Count)
            return;

        var loc = prov.Locations[localIdx];

        if (!string.IsNullOrWhiteSpace(loc.Name))
            locName = loc.Name;

        locPos = loc.Position;
        worldX = prov.MapBounds.Min.X + ((locPos.X * Math.Max(1, prov.MapBounds.Max.X - prov.MapBounds.Min.X)) / 320);
        worldY = prov.MapBounds.Min.Y + ((locPos.Y * Math.Max(1, prov.MapBounds.Max.Y - prov.MapBounds.Min.Y)) / 200);
    }
}
