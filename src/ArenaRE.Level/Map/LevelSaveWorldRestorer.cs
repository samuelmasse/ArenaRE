namespace ArenaRE;

/// <summary>Coordinates city/wilderness reconstruction, floor history, floor loot, and actor restoration for loaded saves.</summary>
[Level]
public class LevelSaveWorldRestorer(
    WorldFloorHistory floorHistory,
    LevelDescriptor descriptor,
    LevelPlayerMotor motor,
    CityWildGenerator cityWild,
    LevelSaveLootRestorer lootRestorer,
    LevelSaveActorRestorer actorRestorer)
{
    /// <summary>Rebuilds City or Wilderness structural context without consuming session RNG.</summary>
    public void RestoreAreaContext(InfDescriptor? inf, Vec2i mapSize)
    {
        if (descriptor.AreaKind == ArenaAreaKind.City)
            cityWild.RestoreSavedCityContext(inf, mapSize);
        else if (descriptor.AreaKind == ArenaAreaKind.Wilderness)
            cityWild.RestoreSavedWildernessContext(motor.Position);
    }

    /// <summary>Restores persisted floor loot piles from SAVEENGN prior to map flat Ent spawning.</summary>
    public void RestoreFloorPiles(DosSaveSnapshot snap) => lootRestorer.RestoreFloorPiles(snap.Blocks.FloorPiles);

    /// <summary>Records floor history and restores live actors, corpses, and active spell timers.</summary>
    public void FinalizeRestoredEnts(DosSaveSnapshot snap, string candidateMif) =>
        FinalizeRestoredEnts(snap, candidateMif, new(LevelVoxelGrid.GridDim, LevelVoxelGrid.GridDim));

    /// <summary>Records floor history, restores live actors/timers, and respawns daytime outdoor townsfolk on in-game load.</summary>
    public void FinalizeRestoredEnts(DosSaveSnapshot snap, string candidateMif, Vec2i mapSize)
    {
        floorHistory.RecordLoadedFloor(
            descriptor.AreaKind,
            candidateMif,
            descriptor.ProvinceIndex,
            descriptor.LocationId,
            descriptor.Seed,
            descriptor.FloorIndex);
        var respawnDaytimeTownsfolk = actorRestorer.ShouldRespawnDaytimeOutdoorTownsfolk(descriptor.AreaKind);
        actorRestorer.RestoreActorsAndTimers(snap, respawnDaytimeTownsfolk);

        if (respawnDaytimeTownsfolk)
            cityWild.RespawnSavedOutdoorTownsfolk(mapSize);
    }
}
