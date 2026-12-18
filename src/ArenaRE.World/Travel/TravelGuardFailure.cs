namespace ArenaRE;

/// <summary>Pre-flight fast-travel guard failure classification.</summary>
public enum TravelGuardFailure
{
    /// <summary>Fast travel is permitted.</summary>
    None = 0,
    /// <summary>Blocked because the player character is dead.</summary>
    PlayerDead = 1,
    /// <summary>Blocked because the player is inside the Start Dungeon, a Dungeon, or a building Interior.</summary>
    CannotTravelFromHere = 2,
    /// <summary>Blocked because the player is aboard a boat in water.</summary>
    CannotTravelFromBoat = 3,
    /// <summary>Blocked because hostile creatures are nearby.</summary>
    EnemiesNearby = 4,
    /// <summary>Blocked because the destination is invalid or unchosen.</summary>
    InvalidDestination = 5,
    /// <summary>Blocked because the player is already at the selected destination.</summary>
    AlreadyAtDestination = 6,
}
