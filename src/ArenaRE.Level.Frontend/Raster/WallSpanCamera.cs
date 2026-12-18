namespace ArenaRE;

/// <summary>Camera-space horizontal endpoints and relative world vertical bounds of a wall span.</summary>
/// <param name="CamX0">Start endpoint camera-space X.</param>
/// <param name="CamZ0">Start endpoint camera-space Z depth.</param>
/// <param name="CamX1">End endpoint camera-space X.</param>
/// <param name="CamZ1">End endpoint camera-space Z depth.</param>
/// <param name="WorldTopY">Face top world elevation relative to eye height.</param>
/// <param name="WorldBotY">Face bottom world elevation relative to eye height.</param>
public readonly record struct WallSpanCamera(
    short CamX0,
    short CamZ0,
    short CamX1,
    short CamZ1,
    short WorldTopY,
    short WorldBotY);
