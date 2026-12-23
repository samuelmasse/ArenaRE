namespace ArenaRE;

/// <summary>Key identifying a 256-byte townsfolk palette-remap LUT uploaded to the level GPU texel pool.</summary>
public readonly record struct PaletteRemapKey(ushort ColorMask, int ProvinceIndex);
