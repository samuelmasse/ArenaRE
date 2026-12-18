namespace ArenaRE;

/// <summary>Loads .MIF + .INF assets into <see cref="LevelVoxelGrid"/>, dispatches procedural areas, and restores saves.</summary>
[Level]
public class MifLevelLoader(
    Log log,
    AppArenaContent content,
    WorldSession session,
    LevelDescriptor descriptor,
    LevelVoxelGrid grid,
    CityWildGenerator cityWild,
    LevelSaveRestorer saveRestorer,
    LevelFloorReload floorReload)
{
    /// <summary>Loads the active .MIF level, procedural city/wilderness/dungeon, or restores a pending save snapshot.</summary>
    public void Load()
    {
        if (!content.IsLoaded)
            return;

        if (session.State.Save.Buffers.PendingLoadedSave is { } pendingSave)
        {
            saveRestorer.RestorePendingSave(pendingSave);
            return;
        }

        session.Clock.SetPitTicks(0, 0);

        if (cityWild.TryGenerateSpecialArea())
        {
            floorReload.FinalizeSpecialArea();
            return;
        }

        var effectiveMifName = floorReload.ResolveEffectiveMifName(descriptor.MifName);

        if (descriptor.AreaKind == ArenaAreaKind.Dungeon
            && (DungeonLocationRules.IsProceduralDungeonMarker(effectiveMifName) || !content.Archive.Contains(effectiveMifName))
            && floorReload.TryLoadProceduralDungeon(effectiveMifName))
        {
            return;
        }

        if (floorReload.LoadHandCraftedMif(effectiveMifName, out var loadedName, out var floorIdx, out var infName))
        {
            if (!loadedName.Equals(effectiveMifName, StringComparison.OrdinalIgnoreCase))
                log.Warn($"Level MIF '{effectiveMifName}' not found; loaded '{loadedName}'.");

            var size = grid.Meta.MapSize;
            var flats = grid.Meta.Inf?.Flats.Count ?? 0;
            var locks = grid.Annotations.Locks.Count;
            log.Info($"Loaded level '{loadedName}' floor {floorIdx} ({size.X}x{size.Y}, INF='{infName}', flats={flats}, locks={locks}).");
        }
    }

    /// <summary>Reloads a hand-crafted or procedural dungeon floor in-place during stair transitions.</summary>
    public bool ReloadFloorInPlace(int targetFloor, out InfDescriptor? previousInf)
    {
        if (!floorReload.ReloadFloorInPlace(targetFloor, out previousInf, out var loadedName, out var infName))
            return false;

        if (!string.IsNullOrEmpty(infName))
        {
            log.Info(
                $"Changed floor in-place to '{loadedName}' floor {targetFloor} " +
                $"(INF='{infName}', locks={grid.Annotations.Locks.Count}).");
        }

        return true;
    }
}
