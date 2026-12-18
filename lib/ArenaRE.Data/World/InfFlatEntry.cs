namespace ArenaRE;

/// <summary>Parsed flat sprite definition from the @FLATS section of an .INF file.</summary>
public readonly record struct InfFlatEntry(
    int Index,
    string AssetName,
    sbyte YOffset,
    byte HeightScale,
    byte NextOrFlag,
    byte Flags,
    byte LightRadius)
{
    /// <summary>Gets whether this flat blocks player and actor movement.</summary>
    public bool IsSolid => (Flags & 0b0000_0001) != 0;
    /// <summary>Gets whether this flat reflects in puddles.</summary>
    public bool IsReflectPuddle => (Flags & 0b0000_0010) != 0;
    /// <summary>Gets whether this flat renders at quarter depth / 4x scale.</summary>
    public bool IsQuarterDepth => (Flags & 0b0000_0100) != 0;
    /// <summary>Gets whether this flat renders fullbright / unshaded.</summary>
    public bool IsFullbright => (Flags & 0b0000_1000) != 0;
    /// <summary>Gets whether this flat renders translucent.</summary>
    public bool IsTranslucent => (Flags & 0b0001_0000) != 0;
    /// <summary>Gets whether this flat hangs from the ceiling.</summary>
    public bool IsHanging => (Flags & 0b0010_0000) != 0;
    /// <summary>Gets whether this flat renders at double scale.</summary>
    public bool IsDoubleScale => (Flags & 0b0100_0000) != 0;
    /// <summary>Gets whether this flat emits light.</summary>
    public bool EmitsLight => LightRadius > 0;
}
