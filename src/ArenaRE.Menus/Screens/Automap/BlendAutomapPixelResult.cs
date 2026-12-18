namespace ArenaRE;

/// <summary>Result of blending an automap square pixel with an adjacent screen pixel.</summary>
public readonly record struct BlendAutomapPixelResult(byte OutputColor, bool Blended);
