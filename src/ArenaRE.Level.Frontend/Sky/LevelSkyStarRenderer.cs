namespace ArenaRE;

/// <summary>Builds and renders the deterministic 40-entry celestial starfield and procedural star clusters.</summary>
[Level]
public class LevelSkyStarRenderer(
    LevelSkyState state,
    LevelSkyEffectState effects,
    LevelSkyProjection projection,
    LevelSkyPaletteController palette)
{
    /// <summary>Projects all 40 starfield entries and draws clusters and star sprites over dark sky pixels.</summary>
    public bool DrawStarField(ClassicFramebuffer fb, int horizonY)
    {
        if (!state.Celestials.StarFieldBuilt)
            BuildStarField(state.Geo.AreaStarSeed);

        var horizonU16 = (ushort)horizonY;
        var starField = effects.Stars.StarField;

        for (var idx = 0; idx < LevelSkyConstants.StarFieldCount; idx++)
        {
            ref readonly var entry = ref starField[idx];

            if (!projection.TryProjectSkyPoint(entry.X, entry.Y, entry.Z, out var proj))
                return false;

            var baseX = (ushort)(proj.PosX + state.Clip.ViewCenterX);
            var baseY = (ushort)(proj.PosY + horizonU16);

            if (entry.ClusterCount != 0)
                DrawStarCluster(fb, in entry, baseX, baseY, horizonY);
            else if (IsPointInSky(baseX, baseY, horizonY))
                DrawStarImageIfDark(fb, baseX, baseY, entry.ClusterOrImageIndex, horizonY);
        }

        return true;
    }

    /// <summary>Deterministically generates all 40 starfield entries from <paramref name="areaStarSeed"/>.</summary>
    public void BuildStarField(uint areaStarSeed)
    {
        var rng = effects.Stars.StarRng;
        rng.Seed = areaStarSeed;
        byte used5 = 0;
        byte used6 = 0;
        byte used7 = 0;
        var poolIndex = 0;
        var starField = effects.Stars.StarField;

        for (var idx = 0; idx < LevelSkyConstants.StarFieldCount; idx++)
        {
            var x = LevelSkyMath.RollStarCoordinate(rng, 2);
            var y = LevelSkyMath.RollStarCoordinate(rng, 2);
            var z = LevelSkyMath.RollStarCoordinate(rng, 2);

            if ((rng.Next() & 3u) == 0u)
            {
                if (!TryRollUniqueStarImage(rng, ref used5, ref used6, ref used7, out var starImage))
                {
                    starField[idx] = new() { X = x, Y = y, Z = z, ClusterCount = 0, ClusterOrImageIndex = 0 };
                    break;
                }

                starField[idx] = new() { X = x, Y = y, Z = z, ClusterCount = 0, ClusterOrImageIndex = starImage };
            }
            else if (!TryBuildClusterEntry(rng, x, y, z, idx, ref poolIndex))
            {
                break;
            }
        }

        state.Celestials.StarFieldBuilt = true;
    }

    private void DrawStarCluster(ClassicFramebuffer fb, in StarEntry entry, ushort baseX, ushort baseY, int horizonY)
    {
        var start = entry.ClusterOrImageIndex;
        var end = Math.Min(start + entry.ClusterCount, LevelSkyConstants.StarClusterPoolCapacity);
        var clusters = effects.Stars.StarClusters;

        for (var pt = start; pt < end; pt++)
        {
            ref readonly var point = ref clusters[pt];
            var px = (ushort)(baseX + point.DeltaX);
            var py = (ushort)(baseY + point.DeltaY);

            if (IsPointInSky(px, py, horizonY) && palette.IsSkyPixelDark(fb, px, py, out var fbOff))
                fb.Pixels[fbOff] = (byte)(point.Color & 0xFF);
        }
    }

    private bool IsPointInSky(ushort posX, ushort posY, int horizonY)
    {
        var px = (short)posX;
        var py = (short)posY;
        return px > state.Clip.ClipLeft && px < state.Clip.ClipRight && py > state.Clip.ClipTop && py < horizonY;
    }

    private void DrawStarImageIfDark(ClassicFramebuffer fb, ushort posX, ushort posY, int starImageIndex, int horizonY)
    {
        if (!palette.IsSkyPixelDark(fb, posX, posY, out _))
            return;

        var starImages = state.Celestials.StarImages;

        if ((uint)starImageIndex >= (uint)starImages.Length)
            return;

        var img = starImages[starImageIndex];

        if (img == null)
            return;

        LevelSkyMath.BlitClippedTransparent(
            fb,
            (short)posX,
            (short)posY,
            img.Size.X,
            img.Size.Y,
            img.Pixels,
            state.Clip.ClipLeft,
            state.Clip.ClipTop,
            state.Clip.ClipRight,
            horizonY,
            null,
            -1);
    }

    private bool TryBuildClusterEntry(ArenaRng rng, ushort x, ushort y, ushort z, int idx, ref int poolIndex)
    {
        if (poolIndex >= LevelSkyConstants.StarClusterPoolCapacity)
            return false;

        var pointCount = (ushort)((rng.Next() & 3u) + 2u);
        effects.Stars.StarField[idx] = new()
        {
            X = x,
            Y = y,
            Z = z,
            ClusterCount = pointCount,
            ClusterOrImageIndex = poolIndex,
        };
        var clusters = effects.Stars.StarClusters;

        for (var pt = 0; pt < pointCount; pt++)
        {
            var deltaX = (ushort)((short)rng.Next() >> 9);
            var deltaY = (ushort)((short)rng.Next() >> 9);
            var color = (ushort)((rng.Next() % LevelSkyConstants.StarClusterColorCount) + LevelSkyConstants.StarClusterColorBase);
            clusters[poolIndex] = new() { DeltaX = deltaX, DeltaY = deltaY, Color = color };
            poolIndex++;

            if (poolIndex >= LevelSkyConstants.StarClusterPoolCapacity)
                return false;
        }

        return true;
    }

    private static bool TryRollUniqueStarImage(ArenaRng rng, ref byte used5, ref byte used6, ref byte used7, out ushort starImage)
    {
        var tortoiseSeed = rng.Seed;
        var power = 1u;
        var lam = 0u;

        while (true)
        {
            starImage = (ushort)(rng.Next() & 7u);

            if (starImage < 5)
                return true;

            if (starImage == 5 && used5 == 0)
            {
                used5++;
                return true;
            }

            if (starImage == 6 && used6 == 0)
            {
                used6++;
                return true;
            }

            if (starImage == 7 && used7 == 0)
            {
                used7++;
                return true;
            }

            lam++;

            if (rng.Seed == tortoiseSeed)
                return false;

            if (lam == power)
            {
                tortoiseSeed = rng.Seed;
                power <<= 1;
                lam = 0;
            }
        }
    }
}
