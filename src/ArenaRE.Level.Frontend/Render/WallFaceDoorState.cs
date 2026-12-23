namespace ArenaRE;

/// <summary>Door animation style, open progress, and active-tick state for a rendered wall face.</summary>
/// <param name="IsDoor">Whether the face represents a door.</param>
/// <param name="Style">Door animation style (0 swing, 1 slide, 2 raise, 3 split).</param>
/// <param name="Progress">Door open progress step (0..8).</param>
/// <param name="IsActive">Whether the door is actively animating on this frame, including the final closing tick.</param>
public readonly record struct WallFaceDoorState(bool IsDoor, int Style, int Progress, bool IsActive);
