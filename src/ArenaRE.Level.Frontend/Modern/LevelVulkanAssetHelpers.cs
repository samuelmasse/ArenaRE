namespace ArenaRE;

/// <summary>Stateless conversion helpers for GPU light-table blocks, point-light arrays, and fog-noise textures.</summary>
public static class LevelVulkanAssetHelpers
{
    /// <summary>Copies a Classic 16-row light table into <paramref name="dst"/>, falling back to an identity ramp.</summary>
    public static void CopyLightTableBlock(LightTable? table, Span<byte> dst)
    {
        if (table is { } active)
        {
            var src = active.EmsEntries;
            src[..Math.Min(src.Length, dst.Length)].CopyTo(dst);
            return;
        }

        for (var r = 0; r < 15; r++)
            for (var c = 0; c < 256; c++)
                dst[r * 256 + c] = (byte)c;
    }

    /// <summary>Appends active Classic point lights from <paramref name="src"/> into <paramref name="dst"/>.</summary>
    public static void AppendLights(
        Span<GpuPointLight> dst, ReadOnlySpan<PointLightSource> src, int startIndex, int maxLights, ref int count)
    {
        for (var i = startIndex; i < src.Length && count < maxLights; i++)
        {
            var l = src[i];

            if (l.Radius > 0)
                dst[count++] = new() { X = l.X, Z = l.Y, Radius = l.Radius };
        }
    }

    /// <summary>Normalizes the 16-bit outdoor volumetric fog noise heightmap into 8-bit grayscale texels.</summary>
    public static void NormalizeFogNoise(ReadOnlySpan<ushort> noiseMap, Span<byte> dst, int count)
    {
        var min = ushort.MaxValue;
        var max = ushort.MinValue;

        for (var i = 0; i < count; i++)
        {
            var v = noiseMap[i];

            if (v < min)
                min = v;

            if (v > max)
                max = v;
        }

        var span = Math.Max(1, max - min);

        for (var i = 0; i < count; i++)
            dst[i] = (byte)(((noiseMap[i] - min) * 255) / span);
    }
}
