namespace ArenaRE;

/// <summary>Resolved shade row and beyond-radius flag returned by light falloff evaluation.</summary>
public readonly record struct LightFalloffResult(int Row, bool BeyondRadius);
