namespace ArenaRE;

/// <summary>Bounding box (origin in Min, pixel size in Max) paired with an MSB-first 1-bit pixel hit mask.</summary>
/// <param name="Rect">Region origin in Min and pixel dimensions in Max.</param>
/// <param name="MaskBits">MSB-first 1-bit hit mask bytes extracted from the .MNU asset.</param>
public readonly record struct RegionMaskEntry(Box2i Rect, byte[] MaskBits);
