namespace ArenaRE;

/// <summary>Brightest resolved shade row across near and moving light lists.</summary>
public readonly record struct LightRowResult(int Row, bool MovingDarker);
