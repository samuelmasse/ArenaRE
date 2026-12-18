namespace ArenaRE;

/// <summary>Result of stepping an actor along a heading through sub-tile creature collision.</summary>
/// <param name="WorldX">Resolved world X coordinate.</param>
/// <param name="WorldY">Resolved world Y coordinate.</param>
/// <param name="CanStand">Whether the resolved coordinate passed actor standing checks.</param>
/// <param name="OpenedDoor">Whether the actor automatically opened an unlocked closed door during the step.</param>
public readonly record struct ActorMoveOutcome(int WorldX, int WorldY, bool CanStand, bool OpenedDoor);
