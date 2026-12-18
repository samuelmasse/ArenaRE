namespace ArenaRE;

/// <summary>Pure directional actor view octant, layer alignment, template expansion, and palette remap helpers.</summary>
public static class LevelActorViewMath
{
    private const int ExplicitDosViewFlag = 0b0010_0000;
    private const int ExplicitDosMirrorFlag = 0b0001_0000;

    /// <summary>Maps a normalized 0..7 relative octant (or encoded view) into a 0..4 view index and mirror flag.</summary>
    public static int ComputeActorViewOctant(int relativeOctant, out bool flipX)
    {
        if ((relativeOctant & ExplicitDosViewFlag) != 0)
        {
            flipX = (relativeOctant & ExplicitDosMirrorFlag) != 0;
            return relativeOctant & 7;
        }

        var oct = relativeOctant & 7;

        if (oct <= 4)
        {
            flipX = false;
            return oct;
        }

        flipX = true;
        return 8 - oct;
    }

    /// <summary>Computes the 0..4 directional sprite view index and horizontal mirror bit from headings.</summary>
    public static int ComputeDosActorView(int actorHeading, int headingToPlayer, out bool flipX)
    {
        var toPlayerSector = ((headingToPlayer & 0x1FF) + 0x20) >> 6;
        var facingSector = ((actorHeading & 0x1FF) + 0x20) >> 6;
        var diff = toPlayerSector - facingSector;

        if (diff == 0)
        {
            flipX = false;
            return 0;
        }

        if (diff < 0)
        {
            var absDiff = -diff;

            if (absDiff > 4)
            {
                flipX = false;
                return 8 - absDiff;
            }

            flipX = true;
            return absDiff;
        }

        if (diff <= 4)
        {
            flipX = false;
            return diff;
        }

        flipX = true;
        return 8 - diff;
    }

    /// <summary>Encodes an explicit <c>(viewIdx, flipX)</c> pair for <see cref="ComputeActorViewOctant"/>.</summary>
    public static int EncodeDosActorView(int viewIdx, bool flipX) =>
        ExplicitDosViewFlag | (flipX ? ExplicitDosMirrorFlag : 0) | (viewIdx & 7);

    /// <summary>Computes the 0..7 relative viewing octant from two 0..511 Arena headings.</summary>
    public static int ComputeRelativeOctant(int actorHeading, int headingToPlayer)
    {
        var toPlayerSector = ((headingToPlayer + 0x20) & 0x1FF) >> 6;
        var facingSector = ((actorHeading + 0x20) & 0x1FF) >> 6;
        return (toPlayerSector - facingSector) & 7;
    }

    /// <summary>Converts a terrain climate byte into the outdoor dress climate group (0=Winter, 4=Desert, 8=Temperate).</summary>
    public static int ResolveClimateDressGroup(byte terrainClimateCode) =>
        terrainClimateCode is 1 or 4 ? 0 : terrainClimateCode is 3 or 5 ? 4 : 8;

    /// <summary>Applies a 256-byte palette remap LUT to <paramref name="source"/>, preserving transparent index 0.</summary>
    public static LevelSpriteFrame ApplyPaletteRemap(LevelSpriteFrame source, ReadOnlySpan<byte> remap256)
    {
        var src = source.Pixels;
        var dst = new byte[src.Length];

        for (var i = 0; i < src.Length; i++)
        {
            var px = src[i];
            dst[i] = px == 0 ? (byte)0 : remap256[px];
        }

        return new(source.Size, dst);
    }

    /// <summary>Computes layer-2 overlay vertical and lateral offsets relative to a base humanoid attack frame.</summary>
    public static (int HeightOffset, int LateralShift) ComputeLayerOffsets(
        LevelSpriteAsset baseAsset,
        LevelSpriteFrame baseFrame,
        LevelSpriteAsset overlayAsset,
        LevelSpriteFrame overlayFrame,
        bool flipX)
    {
        var rawHeight = (baseAsset.Offset.Y - overlayAsset.Offset.Y) + (baseFrame.Size.Y - overlayFrame.Size.Y);
        var heightOffset = -rawHeight + 0x0E;
        var lateralShift = (overlayAsset.Offset.X - baseAsset.Offset.X) + 4;

        if (flipX)
            lateralShift = -lateralShift;

        return (heightOffset, lateralShift);
    }

    /// <summary>Replaces the <c>@</c> view placeholder in a sprite template filename with <paramref name="viewDigit"/>.</summary>
    public static string ExpandViewTemplate(string template, int viewDigit) =>
        template.Replace("@", viewDigit.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
}
