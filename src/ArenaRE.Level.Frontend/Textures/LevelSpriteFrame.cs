namespace ArenaRE;

/// <summary>Decoded indexed sprite frame used for flats, creatures, weapons, and spell effects.</summary>
public readonly record struct LevelSpriteFrame(Vec2i Size, byte[] Pixels, byte[]? PackedScratchTierSlice, bool IsPackedBpp)
{
    /// <summary>Creates a decoded 8-bit sprite frame without an oversized packed scratch slice.</summary>
    public LevelSpriteFrame(Vec2i size, byte[] pixels)
        : this(size, pixels, null, false)
    {
    }

    /// <summary>Creates a decoded sprite frame with an optional packed scratch slice and 8-bit depth.</summary>
    public LevelSpriteFrame(Vec2i size, byte[] pixels, byte[]? packedScratchTierSlice)
        : this(size, pixels, packedScratchTierSlice, false)
    {
    }
}
