namespace ArenaRE;

/// <summary>Multi-frame billboard or first-person sprite asset loaded from .IMG, .DFA, or .CFA.</summary>
public class LevelSpriteAsset(
    IReadOnlyList<LevelSpriteFrame> frames,
    Vec2i offset,
    int bitsPerPixel,
    bool isPackedDfa)
{
    /// <summary>Gets all animation frames in this sprite.</summary>
    public IReadOnlyList<LevelSpriteFrame> Frames => frames;

    /// <summary>Gets whether this sprite came from a packed <c>.DFA</c> delta animation.</summary>
    public bool IsPackedDfa => isPackedDfa;

    /// <summary>Gets the embedded screen-space header origin from the source graphic.</summary>
    public Vec2i Offset => offset;

    /// <summary>Gets the source packed bits-per-pixel depth (1..8).</summary>
    public int BitsPerPixel => bitsPerPixel;

    /// <summary>Creates a sprite asset with zero offset and 8-bit depth.</summary>
    public LevelSpriteAsset(IReadOnlyList<LevelSpriteFrame> frames)
        : this(frames, default, 8, false)
    {
    }

    /// <summary>Creates a sprite asset with explicit header offset and 8-bit depth.</summary>
    public LevelSpriteAsset(IReadOnlyList<LevelSpriteFrame> frames, Vec2i offset)
        : this(frames, offset, 8, false)
    {
    }

    /// <summary>Creates a sprite asset with explicit header offset and bits-per-pixel depth.</summary>
    public LevelSpriteAsset(IReadOnlyList<LevelSpriteFrame> frames, Vec2i offset, int bitsPerPixel)
        : this(frames, offset, bitsPerPixel, false)
    {
    }

    /// <summary>Gets frame <paramref name="index"/> wrapped modulo frame count.</summary>
    public LevelSpriteFrame GetFrame(int index) => frames[((index % frames.Count) + frames.Count) % frames.Count];
}
