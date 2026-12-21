namespace ArenaRE;

/// <summary>Handles *MENU building entry, break-in lockpicking, palace/tavern/dungeon transit, and outdoor save state.</summary>
[Level]
public class LevelBuildingTransit(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelDoorState doorState,
    LevelLockService locks)
{
    private InteriorSongCatalog InteriorSongs => content.Catalog.Tables.Domains.Media.Audio.InteriorSongs;

    /// <summary>Formats the 3D building interior .MIF filename from catalog prefix and format tables.</summary>
    public string FormatInteriorFilename(int buildingKind, int variantIndex) => content.IsLoaded
        ? LevelDoorRules.FormatInteriorFilename(
            buildingKind,
            variantIndex,
            session.Geography.Location.LocationKind,
            content.Catalog.Tables.Domains.LevelSim.Doors)
        : string.Empty;

    /// <summary>Returns whether building <paramref name="buildingKind"/> is closed due to type, holiday, or time of day.</summary>
    public bool IsBuildingClosed(int buildingKind)
    {
        var holidayIdx = content.IsLoaded ? session.Clock.GetHolidayIndex(content.Catalog.Calendar) : -1;
        var holidayData = content.IsLoaded ? content.Catalog.Tables.World.HolidayShopData : [];
        return LevelDoorRules.IsBuildingClosed(buildingKind, session.Clock.SkyTime, holidayIdx, holidayData);
    }

    /// <summary>Attempts to enter a building of <paramref name="buildingKind"/> and <paramref name="variantIndex"/>.</summary>
    public BuildingEntryOutcome TryEnterBuilding(int buildingKind, int variantIndex, string musicTrack, Vec2i triggerTile)
    {
        session.Geography.Place.IsBrokenIn = false;
        var interiorMif = FormatInteriorFilename(buildingKind, variantIndex);
        var buildingIndex = grid.Meta.AreaKind == ArenaAreaKind.City
            ? FindMatchingCityBuildingIndex(buildingKind, triggerTile)
            : -1;

        if (!IsBuildingClosed(buildingKind))
        {
            EnterInterior(interiorMif, buildingKind, buildingIndex, musicTrack, false, triggerTile);
            return BuildingEntryOutcome.Entered;
        }

        if (buildingKind == WorldGeography.BuildingKindPalace)
        {
            var closedMsg = content.IsLoaded ? content.Catalog.Tables.Domains.LevelSim.Doors.LockMessages.PalaceClosed : string.Empty;

            if (closedMsg.Length > 0)
                motor.ShowMessage(closedMsg, 60);

            return BuildingEntryOutcome.PalaceClosedMessage;
        }

        if ((session.State.Flags.PendingFlags & LevelDoorRules.PendingBrokenInFlag) != 0 || locks.TryOpenSpell(buildingKind))
        {
            BreakInAndEnter(interiorMif, buildingKind, buildingIndex, musicTrack, triggerTile);
            return BuildingEntryOutcome.BrokenIn;
        }

        return TryBreakIntoClosedBuilding(interiorMif, buildingKind, buildingIndex, musicTrack, triggerTile);
    }

    /// <summary>Enters a prompted shop/tavern/temple/guild/palace building and records its welcome box text ID.</summary>
    public void EnterPromptedBuilding(int buildingKind, int variantIndex, int boxTextId, string musicTrack, Vec2i triggerTile)
    {
        var outcome = TryEnterBuilding(buildingKind, variantIndex, musicTrack.ToUpperInvariant(), triggerTile);
        session.State.Flags.PendingEntryBoxTextId = outcome == BuildingEntryOutcome.Entered ? boxTextId : -1;
    }

    /// <summary>Handles tavern entry, purging expired rented rooms and rolling 50/50 SQUARE/TAVERN music.</summary>
    public void TriggerTavern(int variantIndex, Vec2i triggerTile)
    {
        PurgeExpiredTavernRooms();
        var roll = session.Rng.Next();
        var music = (short)roll < 0 ? InteriorSongs.Square : InteriorSongs.Tavern;
        EnterPromptedBuilding(WorldGeography.BuildingKindTavern, variantIndex, 2, music, triggerTile);
    }

    /// <summary>Handles regional palace doorways and Imperial City quest-stage palace audiences.</summary>
    public void TriggerPalace(Vec2i triggerTile)
    {
        if (session.Geography.Location.ProvinceIndex != LevelDoorRules.ImperialProvinceId)
        {
            var variant = session.Geography.Place.CitySeedWord % 3;
            EnterPromptedBuilding(WorldGeography.BuildingKindPalace, variant, 0, InteriorSongs.Palace, triggerTile);
            return;
        }

        var questStage = session.Quests.GameCompleted ? LevelDoorRules.QuestStageArtifactAudience : session.Quests.StaffPiecesCollected;

        if (questStage == LevelDoorRules.QuestStageEmperorAudience)
        {
            doorState.PendingTransition = new(
                LevelTransitionKind.EnterImperialPalace,
                LevelDoorRules.ImperialPalaceMif,
                WorldGeography.BuildingKindPalace,
                -1,
                string.Empty,
                false,
                ArenaShopKind.None,
                triggerTile);
            return;
        }

        if (questStage == LevelDoorRules.QuestStageArtifactAudience)
        {
            EnterInterior(
                LevelDoorRules.ImperialPalaceMif,
                WorldGeography.BuildingKindPalace,
                -1,
                InteriorSongs.Palace.ToUpperInvariant(),
                false,
                triggerTile);
            return;
        }

        var busyMsg = content.Catalog.Tables.Domains.LevelSim.Doors.LockMessages.EmperorBusy;

        if (busyMsg.Length > 0)
            motor.ShowMessage(busyMsg, 75);
    }

    /// <summary>Saves wilderness pose and requests entry into a procedural wilderness dungeon.</summary>
    public void TriggerEnterDungeon(Vec2i triggerTile)
    {
        var geo = session.Geography;
        geo.Outdoor.Position = motor.Position;
        geo.Outdoor.Heading = motor.Heading;
        geo.Outdoor.AreaKind = ArenaAreaKind.Wilderness;
        geo.Outdoor.MifName = geo.Location.ActiveMifName;
        session.State.Flags.GameFlags |= LevelDoorRules.GameFlagWildDungeon;
        session.State.Save.Meta.SavedLevelFlags = (ushort)(session.State.Save.Meta.SavedLevelFlags & ~LevelDoorRules.LevelFlagWilderness);
        doorState.PendingTransition = LevelTransitionRequest.Simple(LevelTransitionKind.EnterWildDungeon, triggerTile);
    }

    /// <summary>Requests exiting the active 3D interior back to saved outdoor coordinates.</summary>
    public void ExitInteriorToOutside(Vec2i triggerTile) =>
        doorState.PendingTransition = LevelTransitionRequest.Simple(LevelTransitionKind.ExitBuilding, triggerTile);

    /// <summary>Saves outdoor pose and requests entry into a 3D building interior.</summary>
    public void EnterInterior(
        string interiorMif,
        int buildingKind,
        int buildingIndex,
        string musicTrack,
        bool isBreakIn,
        Vec2i triggerTile)
    {
        session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~LevelDoorRules.PendingBrokenInFlag);
        var geo = session.Geography;
        geo.Outdoor.Position = motor.Position;
        geo.Outdoor.Heading = motor.Heading;
        geo.Outdoor.AreaKind = grid.Meta.AreaKind;
        geo.Outdoor.MifName = geo.Location.ActiveMifName;
        geo.Place.IsBrokenIn = isBreakIn;
        session.State.Flags.UiFlags = isBreakIn
            ? (ushort)(session.State.Flags.UiFlags | LevelDoorRules.UiFlagBreakIn)
            : (ushort)(session.State.Flags.UiFlags & ~LevelDoorRules.UiFlagBreakIn);

        if (grid.Meta.AreaKind == ArenaAreaKind.Wilderness)
            session.State.Flags.GameFlags |= LevelDoorRules.GameFlagReturnToWild;

        doorState.PendingTransition = new(
            LevelTransitionKind.EnterBuilding,
            interiorMif,
            buildingKind,
            buildingIndex,
            musicTrack,
            isBreakIn,
            LevelDoorRules.BuildingKindToShopKind(buildingKind),
            triggerTile);
    }

    private BuildingEntryOutcome TryBreakIntoClosedBuilding(
        string interiorMif,
        int buildingKind,
        int buildingIndex,
        string musicTrack,
        Vec2i triggerTile)
    {
        var lockLevel = locks.RollLockLevel(LevelDoorRules.PackSquare(triggerTile.X, triggerTile.Y)) ?? 1;

        if (!locks.IsPilferingArmed)
        {
            sounds.EnqueueSpatial("LOCK.VOC", LevelDoorRules.TileCenter(triggerTile.X, triggerTile.Y), 0.85f);
            locks.ShowLockedDoorMessage(lockLevel);
            return BuildingEntryOutcome.LockedMessageShown;
        }

        locks.DisarmLockpick();
        var chance = LevelDoorRules.RepeatFailedLockpickChance;

        if (!session.Player.Pack.HasPickFailedAt(triggerTile))
        {
            var roll = locks.RollLockpick(lockLevel);

            if (roll.Succeeded)
            {
                BreakInAndEnter(interiorMif, buildingKind, buildingIndex, musicTrack, triggerTile);
                return BuildingEntryOutcome.BrokenIn;
            }

            session.Player.Pack.RecordPickFailedSquare(triggerTile);
            chance = roll.Chance;
        }

        if (locks.WasCrimeSeen(chance))
        {
            locks.TriggerGuardAlarm(triggerTile);
            return BuildingEntryOutcome.GuardsCalled;
        }

        sounds.EnqueueSpatial("LOCK.VOC", LevelDoorRules.TileCenter(triggerTile.X, triggerTile.Y), 0.85f);
        locks.ShowActionFailMessage(35);
        return BuildingEntryOutcome.LockpickFailed;
    }

    private void BreakInAndEnter(string interiorMif, int buildingKind, int buildingIndex, string musicTrack, Vec2i triggerTile)
    {
        sounds.EnqueueSpatial("LOCK.VOC", LevelDoorRules.TileCenter(triggerTile.X, triggerTile.Y), 0.90f);
        locks.ShowActionSuccessMessage(30);
        EnterInterior(interiorMif, buildingKind, buildingIndex, musicTrack, true, triggerTile);
    }

    private void PurgeExpiredTavernRooms()
    {
        var rooms = session.Player.Pack.RentedRooms;
        var now = session.Clock.TotalMinutes;

        for (var i = rooms.Count - 1; i >= 0; i--)
        {
            if (rooms[i].ExpiresAtMinute <= now)
                rooms.RemoveAt(i);
        }
    }

    private int FindMatchingCityBuildingIndex(int buildingKind, Vec2i triggerTile)
    {
        var buildings = session.Geography.CityBuildings;
        var bestIdx = -1;
        var bestDist = int.MaxValue;

        for (var i = 0; i < buildings.Count; i++)
        {
            if (buildings[i].BuildingKind != buildingKind)
                continue;

            var dist = Math.Abs(buildings[i].Tile.X - triggerTile.X) + Math.Abs(buildings[i].Tile.Y - triggerTile.Y);

            if (dist < bestDist)
            {
                bestDist = dist;
                bestIdx = i;
            }
        }

        return bestIdx;
    }
}
