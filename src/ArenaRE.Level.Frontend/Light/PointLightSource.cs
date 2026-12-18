namespace ArenaRE;

/// <summary>Point light source entry storing world coordinates and falloff radius.</summary>
public readonly record struct PointLightSource(ushort X, ushort Y, ushort Radius);
