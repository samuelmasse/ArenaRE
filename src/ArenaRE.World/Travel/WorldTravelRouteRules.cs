namespace ArenaRE;

/// <summary>Pure overland fast-travel route tracing, duration, Ranger reduction, and pre-flight guard rules.</summary>
public static class WorldTravelRouteRules
{
    /// <summary>Raw player class byte receiving Ranger fast-travel duration reduction.</summary>
    public const byte RangerClassByte = 0x0E;
    /// <summary>Minimum clamped overland travel duration in days.</summary>
    public const int TravelMinDays = 1;
    /// <summary>Maximum clamped overland travel duration in days.</summary>
    public const int TravelMaxDays = 2000;
    /// <summary>Distance scale in kilometers per global map pixel unit.</summary>
    public const int TravelDistanceScaleKm = 20;
    /// <summary>Threshold above which random travel jitter (-5..+4 days) is rolled.</summary>
    public const int TravelJitterThresholdDays = 20;
    /// <summary>Numerator divided by effective terrain speed to obtain hundredths of a day per pixel.</summary>
    public const int TravelSpeedNumerator = 2000;
    /// <summary>Hundredths of a day per 30-day Tamriel month.</summary>
    public const uint TravelHundredthsPerMonth = 3000u;
    /// <summary>Header byte length of <c>TERRAIN.IMG</c>.</summary>
    public const int TerrainImgHeaderBytes = 12;
    /// <summary>Status flag bitmask tested before departure for Diseased / Poisoned / Cursed warning.</summary>
    public const ushort PlayerUnwellMask =
        WorldPlayer.StatusFlagDiseased | WorldPlayer.StatusFlagPoisoned | WorldPlayer.StatusFlagCursed;
    /// <summary>Number of cycling frames in <c>HORSE.DFA</c> travel animation.</summary>
    public const int TravelAnimFrameCount = 11;

    private const ushort MapFlagOutdoors = 0x0004;

    /// <summary>Maps province-local map coordinates into 320x200 Tamriel world-map coordinates.</summary>
    public static Vec2i CityLocalToGlobal(int localX, int localY, Box2i provinceBounds)
    {
        var provW = (uint)Math.Max(0, provinceBounds.Max.X - provinceBounds.Min.X);
        var provH = (uint)Math.Max(0, provinceBounds.Max.Y - provinceBounds.Min.Y);
        var scaleX = (ushort)((provW * 100u) / WorldTravelTerrainSampler.TerrainMapWidth);
        var scaleY = (ushort)((provH * 100u) / WorldTravelTerrainSampler.TerrainMapHeight);
        var gx = (ushort)(((uint)(ushort)localX * scaleX) / 100u + (uint)provinceBounds.Min.X);
        var gy = (ushort)(((uint)(ushort)localY * scaleY) / 100u + (uint)provinceBounds.Min.Y);
        return new(gx, gy);
    }

    /// <summary>Computes octagonal overland distance in kilometers.</summary>
    public static ushort ComputeTravelDistanceKm(int fromX, int fromY, int toX, int toY)
    {
        var absX = WorldTravelLocationRules.AbsDiff16((ushort)fromX, (ushort)toX);
        var absY = WorldTravelLocationRules.AbsDiff16((ushort)fromY, (ushort)toY);
        var minor = absX < absY ? absX : absY;
        var major = absX < absY ? absY : absX;
        var approx = (ushort)((minor >> 2) + major);
        return (ushort)(approx * TravelDistanceScaleKm);
    }

    /// <summary>Computes the 0..511 compass heading from origin to destination.</summary>
    public static ushort ComputeTravelHeading(int fromX, int fromY, int toX, int toY)
    {
        var negX = (short)toX < (short)fromX;
        var absX = (ushort)(toX - fromX);

        if (negX)
            absX = (ushort)(0u - absX);

        var negY = (short)toY < (short)fromY;
        var absY = (ushort)(toY - fromY);

        if (negY)
            absY = (ushort)(0u - absY);

        ushort angle;

        if (absX > absY)
        {
            var denom = absX == 0 ? 1u : absX;
            var quot = (ushort)(((uint)absY * 64u) / denom);
            angle = (ushort)(0x007Fu - quot);
        }
        else
        {
            var denom = absY == 0 ? 1u : absY;
            angle = (ushort)(((uint)absX * 64u) / denom);
        }

        if (negY)
            angle = (ushort)(0x00FFu - angle);

        if (negX)
            angle = (ushort)(0x01FFu - angle);

        return angle;
    }

    /// <summary>Derives the 0..11 Tamriel calendar month index from elapsed minutes.</summary>
    public static ushort ComputeTravelMonth(uint totalMinutes)
    {
        var month = (ushort)((totalMinutes % WorldClock.MinutesPerYear) / WorldClock.MinutesPerMonth);
        return (short)month > 12 ? (ushort)0 : month;
    }

    /// <summary>Clamps signed 16-bit travel duration into [1, 2000] days.</summary>
    public static ushort ClampTravelDays(int rawDays)
    {
        var signed = (short)rawDays;

        if (signed <= TravelMinDays)
            signed = TravelMinDays;

        if (signed >= TravelMaxDays)
            signed = TravelMaxDays;

        return (ushort)signed;
    }

    /// <summary>Applies Ranger travel duration reduction; non-Rangers retain unjittered <paramref name="baseTravelDays"/>.</summary>
    public static ushort AdjustClassTravelDays(
        ushort baseTravelDays,
        ushort candidateDays,
        byte playerClassByte,
        byte playerLevel)
    {
        if (playerClassByte != RangerClassByte)
            return baseTravelDays;

        var scaledLow = (ushort)(candidateDays * 6u);
        var perLevel = (ushort)(scaledLow >> 8);
        var levelFactor = (ushort)(playerLevel + 1u);
        var reduction = (ushort)(perLevel * levelFactor);
        var remaining = (ushort)(candidateDays - reduction);
        return (short)remaining <= 0 ? (ushort)TravelMinDays : remaining;
    }

    /// <summary>Evaluates pre-flight fast-travel guards (death, indoor restriction, boat on water, nearby enemies).</summary>
    public static TravelGuardFailure CheckPreFlightTravelGuard(
        ArenaAreaKind areaKind,
        ushort mapFlags,
        bool isPlayerDead,
        bool isInBoatOnWater,
        bool hasEnemiesNearby,
        bool allowIndoorOverride)
    {
        if (isPlayerDead)
            return TravelGuardFailure.PlayerDead;

        var isOutdoors = areaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness
            || (areaKind != ArenaAreaKind.StartDungeon
                && areaKind != ArenaAreaKind.Dungeon
                && areaKind != ArenaAreaKind.Interior
                && (mapFlags & MapFlagOutdoors) != 0);

        if (!isOutdoors && !allowIndoorOverride)
            return TravelGuardFailure.CannotTravelFromHere;

        if (isInBoatOnWater)
            return TravelGuardFailure.CannotTravelFromBoat;

        if (hasEnemiesNearby)
            return TravelGuardFailure.EnemiesNearby;

        return TravelGuardFailure.None;
    }

    /// <summary>Computes exact overland travel days, distance, heading, minutes, and destination climate.</summary>
    public static TravelRouteResult ComputeExactTravelDays(
        CityDataTable? cityData, ReadOnlySpan<byte> terrainImgRaw, ReadOnlySpan<byte> weatherByRegion,
        uint totalMinutes, int fromProvince, int fromLocalX, int fromLocalY, int toProvince,
        int toLocalX, int toLocalY, byte playerClassByte, byte playerLevel,
        ExeGameTables tables, bool fixTravelHeader, bool applyClassAdjustment)
    {
        var worldRects = tables.Domains.UiScreens.TravelMap.Icons.WorldWindowRects.AsSpan();
        var fromBounds = WorldTravelLocationRules.GetProvinceBounds(cityData, fromProvince, worldRects);
        var toBounds = WorldTravelLocationRules.GetProvinceBounds(cityData, toProvince, worldRects);
        var hereWorld = CityLocalToGlobal(fromLocalX, fromLocalY, fromBounds);
        var destWorld = CityLocalToGlobal(toLocalX, toLocalY, toBounds);
        var heading = ComputeTravelHeading(hereWorld.X, hereWorld.Y, destWorld.X, destWorld.Y);
        var distanceKm = ComputeTravelDistanceKm(hereWorld.X, hereWorld.Y, destWorld.X, destWorld.Y);
        var palette = tables.World.TerrainPaletteBytes.AsSpan();
        var destClimate = WorldTravelTerrainSampler.ResolveClimateAtWorldPoint(terrainImgRaw, palette, destWorld.X, destWorld.Y);

        if (terrainImgRaw.IsEmpty)
            return ComputeApproxRouteResult(distanceKm, heading, destClimate, playerClassByte, playerLevel, applyClassAdjustment);

        Span<byte> lineClasses = stackalloc byte[500];
        Span<byte> lineZones = stackalloc byte[500];
        var sampleCount = WorldTravelTerrainSampler.TraceRoutePixels(
            hereWorld, destWorld, fromProvince, terrainImgRaw, palette, cityData, worldRects, fixTravelHeader, lineClasses, lineZones);
        var speedBlock = tables.Domains.UiScreens.TravelMap.Icons.TerrainSpeedBlock.AsSpan();
        var totalHundredths = SumRouteHundredths(
            lineClasses[..sampleCount], lineZones[..sampleCount], weatherByRegion, speedBlock, totalMinutes);
        var rawDays = totalHundredths / 100u;
        var clampedDays = ClampTravelDays((int)Math.Min(rawDays, ushort.MaxValue));
        var finalDays = applyClassAdjustment
            ? AdjustClassTravelDays(clampedDays, clampedDays, playerClassByte, playerLevel)
            : clampedDays;
        return new(finalDays, distanceKm, heading, rawDays * WorldClock.MinutesPerDay, sampleCount, destClimate);
    }

    private static TravelRouteResult ComputeApproxRouteResult(
        ushort distanceKm, ushort heading, byte destClimate,
        byte playerClassByte, byte playerLevel, bool applyClassAdjustment)
    {
        var approxDays = ClampTravelDays(Math.Max(1, distanceKm / 42));

        if (applyClassAdjustment)
            approxDays = AdjustClassTravelDays(approxDays, approxDays, playerClassByte, playerLevel);

        return new(approxDays, distanceKm, heading, (uint)approxDays * WorldClock.MinutesPerDay, 0, destClimate);
    }

    private static uint SumRouteHundredths(
        ReadOnlySpan<byte> lineClasses,
        ReadOnlySpan<byte> lineZones,
        ReadOnlySpan<byte> weatherByRegion,
        ReadOnlySpan<byte> speedBlock,
        uint totalMinutes)
    {
        var totalHundredths = 0u;
        var baseMonth = ComputeTravelMonth(totalMinutes);

        for (var i = 0; i < lineClasses.Length; i++)
        {
            var elapsedMonths = (ushort)(totalHundredths / TravelHundredthsPerMonth);
            var curMonth = (ushort)(baseMonth + elapsedMonths);
            var carriedHigh = (ushort)(elapsedMonths & 0xFF00u);

            if ((short)curMonth >= 12)
            {
                carriedHigh = (ushort)((curMonth / 12u) & 0xFF00u);
                curMonth = (ushort)(curMonth % 12u);
            }

            var classWord = (ushort)(carriedHigh | lineClasses[i]);
            var baseOff = classWord * 12 + curMonth;
            var baseSpeed = (uint)baseOff < (uint)speedBlock.Length ? speedBlock[baseOff] : (byte)0x2B;
            var zone = lineZones[i];
            var weather = zone < weatherByRegion.Length ? weatherByRegion[zone] : (byte)0;
            var pctOff = 84 + classWord * 8 + weather;
            var weatherPct = (uint)pctOff < (uint)speedBlock.Length ? speedBlock[pctOff] : (byte)0;
            var effSpeed = (uint)baseSpeed;

            if (weatherPct != 0)
                effSpeed = (effSpeed * weatherPct) / 100u;

            totalHundredths += effSpeed == 0 ? 0u : (uint)(TravelSpeedNumerator / effSpeed);
        }

        return totalHundredths;
    }
}
