namespace ArenaRE;

/// <summary>Runtime boolean flags for <see cref="LevelMagicState"/>.</summary>
[Flags]
public enum MagicRuntimeFlags : byte
{
    /// <summary>No runtime flags set.</summary>
    None = 0,

    /// <summary>Scheduled city guard encounter timer has expired and is awaiting consumption.</summary>
    GuardAlertPending = 0b0000_0001,

    /// <summary>Player's weapon was drawn before lowering hands for spell targeting.</summary>
    SavedWeaponDrawn = 0b0000_0010,

    /// <summary>Player's weapon hands are temporarily lowered while targeting a spell.</summary>
    HandsLowered = 0b0000_0100,

    /// <summary>Active effect stepper is currently running Phase B attribute restoration.</summary>
    RestoringPhaseB = 0b0000_1000,

    /// <summary>An item dropped at the player's current square would be lost.</summary>
    DropLostAtCurrentTile = 0b0001_0000,
}
