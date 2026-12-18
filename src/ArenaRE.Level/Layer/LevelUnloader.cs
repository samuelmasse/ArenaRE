namespace ArenaRE;

/// <summary>Tears down <see cref="LevelScope"/> cleanly by recording exit position and disposing <see cref="LevelEntArena"/>.</summary>
[LevelLoader]
public class LevelUnloader(Log log, WorldFloorHistory floorHistory, LevelEntArena arena, LevelPlayerMotor motor)
{
    /// <summary>Records the player's exit tile and releases all ECS Ents and indexed context buffers.</summary>
    public void Run()
    {
        floorHistory.RecordExitTile(new(motor.TileX, motor.TileY));
        arena.Dispose();
        log.Info("ArenaRE level scope unloaded.");
    }
}
