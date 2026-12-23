namespace ArenaRE;

/// <summary>Traces Bresenham overland route lines across <c>TERRAIN.IMG</c> and resolves destination climate classes.</summary>
public static class WorldTravelTerrainSampler
{
    public const int TerrainMapWidth = 320;
    public const int TerrainMapHeight = 200;

    /// <summary>Traces pixels between two global map coordinates, recording terrain class and weather zone per pixel.</summary>
    public static int TraceRoutePixels(
        Vec2i hereWorld, Vec2i destWorld, int fromProvince, ReadOnlySpan<byte> terrainImgRaw,
        ReadOnlySpan<byte> palette, CityDataTable? cityData, ReadOnlySpan<Box2i> worldRects,
        bool fixTravelHeader, Span<byte> lineClasses, Span<byte> lineZones)
    {
        if (!TryBuildRouteLine(hereWorld, destWorld, out var line))
            return 0;

        var loadedProv = Math.Clamp(fromProvince, 0, CityDataTable.ProvinceCount - 1);
        var mapOffset = line.StartOffset;
        var errorAcc = (ushort)(0u - line.Major);
        var sampleCount = 0;

        for (var step = 0; step < line.Major && sampleCount < lineClasses.Length; step++)
        {
            SampleRoutePixel(
                mapOffset, terrainImgRaw, palette, cityData, worldRects, ref loadedProv,
                fixTravelHeader, out lineClasses[sampleCount], out lineZones[sampleCount]);
            sampleCount++;
            mapOffset = (ushort)(mapOffset + line.MajorStep);
            errorAcc = (ushort)(errorAcc + line.Minor);

            if ((short)errorAcc >= 0)
            {
                errorAcc = (ushort)(errorAcc - line.Major);
                mapOffset = (ushort)(mapOffset + line.MinorStep);
            }
        }

        return sampleCount;
    }

    /// <summary>Resolves the nearest non-water destination climate class (0..5) around a global world coordinate.</summary>
    public static byte ResolveClimateAtWorldPoint(
        ReadOnlySpan<byte> terrainImgRaw,
        ReadOnlySpan<byte> palette,
        int worldX,
        int worldY)
    {
        if (terrainImgRaw.Length <= WorldTravelRouteRules.TerrainImgHeaderBytes)
            return 0;

        var center = SampleTerrainClimateAt(terrainImgRaw, palette, worldX, worldY);

        if (center < 6)
            return center;

        for (var r = 1; r <= 8; r++)
        {
            var found = SearchClimateRing(terrainImgRaw, palette, worldX, worldY, r);

            if (found < 6)
                return found;
        }

        return 0;
    }

    private static void SampleRoutePixel(
        ushort mapOffset,
        ReadOnlySpan<byte> terrainImgRaw,
        ReadOnlySpan<byte> palette,
        CityDataTable? cityData,
        ReadOnlySpan<Box2i> worldRects,
        ref int loadedProv,
        bool fixTravelHeader,
        out byte terrainClass,
        out byte weatherZone)
    {
        var sampleOff = fixTravelHeader ? (ushort)(mapOffset + WorldTravelRouteRules.TerrainImgHeaderBytes) : mapOffset;
        var pixel = sampleOff < terrainImgRaw.Length ? terrainImgRaw[sampleOff] : (byte)0;
        terrainClass = LookupTerrainClass(pixel, palette);
        var worldX = mapOffset % TerrainMapWidth;
        var worldY = mapOffset / TerrainMapWidth;
        var prov = FindProvinceAtPoint(cityData, worldRects, worldX, worldY, ref loadedProv);
        var bounds = WorldTravelLocationRules.GetProvinceBounds(cityData, prov >= 0 ? prov : loadedProv, worldRects);
        var midX = bounds.Min.X + ((bounds.Max.X - bounds.Min.X) >> 1);
        var midY = bounds.Min.Y + ((bounds.Max.Y - bounds.Min.Y) >> 1);
        var zone = (prov >= 0 ? prov : 0) << 2;

        if (worldX >= midX)
            zone += 1;

        if (worldY >= midY)
            zone += 2;

        weatherZone = (byte)Math.Clamp(zone, 0, WorldGeography.WeatherProvinceSlots - 1);
    }

    private static int FindProvinceAtPoint(
        CityDataTable? cityData,
        ReadOnlySpan<Box2i> worldRects,
        int worldX,
        int worldY,
        ref int loadedProv)
    {
        if (PointInBoundsInclusive(WorldTravelLocationRules.GetProvinceBounds(cityData, loadedProv, worldRects), worldX, worldY))
            return loadedProv;

        for (var p = 0; p < CityDataTable.ProvinceCount; p++)
        {
            if (PointInBoundsInclusive(WorldTravelLocationRules.GetProvinceBounds(cityData, p, worldRects), worldX, worldY))
            {
                loadedProv = p;
                return p;
            }
        }

        return -1;
    }

    private static bool PointInBoundsInclusive(Box2i bounds, int x, int y) =>
        x >= bounds.Min.X && x <= bounds.Max.X && y >= bounds.Min.Y && y <= bounds.Max.Y;

    private static byte LookupTerrainClass(byte pixelValue, ReadOnlySpan<byte> palette)
    {
        var limit = Math.Min(7, palette.Length);

        for (var i = 0; i < limit; i++)
        {
            if (palette[i] == pixelValue)
                return (byte)i;
        }

        return 7;
    }

    private static byte SearchClimateRing(
        ReadOnlySpan<byte> terrainImgRaw,
        ReadOnlySpan<byte> palette,
        int worldX,
        int worldY,
        int r)
    {
        for (var dy = -r; dy <= r; dy++)
        {
            for (var dx = -r; dx <= r; dx++)
            {
                if (Math.Abs(dx) != r && Math.Abs(dy) != r)
                    continue;

                var candidate = SampleTerrainClimateAt(terrainImgRaw, palette, worldX + dx, worldY + dy);

                if (candidate < 6)
                    return candidate;
            }
        }

        return 7;
    }

    private static byte SampleTerrainClimateAt(ReadOnlySpan<byte> terrainImgRaw, ReadOnlySpan<byte> palette, int x, int y)
    {
        var cx = Math.Clamp(x, 0, TerrainMapWidth - 1);
        var cy = Math.Clamp(y, 0, TerrainMapHeight - 1);
        var off = WorldTravelRouteRules.TerrainImgHeaderBytes + cy * TerrainMapWidth + cx;
        return off < terrainImgRaw.Length ? LookupTerrainClass(terrainImgRaw[off], palette) : (byte)0;
    }

    private static bool TryBuildRouteLine(Vec2i hereWorld, Vec2i destWorld, out RouteLineStep line)
    {
        var startX = (ushort)hereWorld.X;
        var startY = (ushort)hereWorld.Y;
        var endX = (ushort)destWorld.X;
        var endY = (ushort)destWorld.Y;

        if (startY >= endY)
        {
            (startX, endX) = (endX, startX);
            (startY, endY) = (endY, startY);
        }

        var deltaY = (ushort)(endY - startY);
        var rawDeltaX = (ushort)(endX - startX);
        var absDeltaX = rawDeltaX;
        var stepX = (ushort)1;

        if ((short)rawDeltaX < 0)
        {
            absDeltaX = (ushort)(0u - rawDeltaX);
            stepX = 0xFFFF;
        }

        if (absDeltaX == 0 && deltaY == 0)
        {
            line = default;
            return false;
        }

        var startOffset = (ushort)(startY * TerrainMapWidth + startX);
        var xMajor = absDeltaX >= deltaY;
        line = new(
            startOffset,
            xMajor ? absDeltaX : deltaY,
            xMajor ? deltaY : absDeltaX,
            xMajor ? stepX : (ushort)TerrainMapWidth,
            xMajor ? (ushort)TerrainMapWidth : stepX);
        return true;
    }

    private readonly record struct RouteLineStep(
        ushort StartOffset, ushort Major, ushort Minor, ushort MajorStep, ushort MinorStep);
}
