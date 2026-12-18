namespace ArenaRE;

/// <summary>Projected 2D screen offsets relative to the viewport center and horizon.</summary>
/// <param name="ScreenX">Signed 16-bit horizontal offset encoded as unsigned.</param>
/// <param name="ScreenY">Signed 16-bit vertical offset encoded as unsigned.</param>
public readonly record struct SkyScreenPoint(ushort ScreenX, ushort ScreenY);
