namespace ArenaRE;

/// <summary>Groups the active level's core simulation systems for gameplay orchestration controllers.</summary>
[Level]
public class LevelPlaySimulationHub(
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelDoorSystem doors,
    LevelCombatSystem combat,
    LevelMagicSystem magic,
    LevelAiSystem ai,
    LevelClockAndRestSystem clockAndRest,
    LevelSimulation simulation)
{
    /// <summary>Gets the active level voxel grid.</summary>
    public LevelVoxelGrid Grid => grid;

    /// <summary>Gets the player motor and movement physics controller.</summary>
    public LevelPlayerMotor Motor => motor;

    /// <summary>Gets the door, trigger, riddle, and transition system.</summary>
    public LevelDoorSystem Doors => doors;

    /// <summary>Gets the melee combat and weapon frame system.</summary>
    public LevelCombatSystem Combat => combat;

    /// <summary>Gets the spellcasting, active effects, and usable-item system.</summary>
    public LevelMagicSystem Magic => magic;

    /// <summary>Gets the creature, townsfolk, and guard AI system.</summary>
    public LevelAiSystem Ai => ai;

    /// <summary>Gets the world clock, camping, resting, and level-up system.</summary>
    public LevelClockAndRestSystem ClockAndRest => clockAndRest;

    /// <summary>Gets the master per-tick level simulation stepper.</summary>
    public LevelSimulation Simulation => simulation;
}
