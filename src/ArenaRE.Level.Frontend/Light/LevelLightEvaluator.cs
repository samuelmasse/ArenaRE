namespace ArenaRE;

/// <summary>Evaluates point lights, behind-wall occlusion, wall face lighting, and 9-point tile/scanline light samples.</summary>
[Level]
public class LevelLightEvaluator(LevelVoxelGrid grid, LevelLightState state, LevelLightSourcePool sources)
{
    private const int MaxFalloffRow13 = 13;

    private bool IsOutdoor => grid.Meta.IsOutdoorSky || grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;
    private int BehindWallPenalty =>
        IsOutdoor ? LevelLightConstants.OutdoorBehindWallPenalty : LevelLightConstants.IndoorBehindWallPenalty;

    /// <summary>Resets shading row cutoff limits back to standard defaults (limit=14, dark=13, far=14).</summary>
    public void ResetLightRowLimits()
    {
        ref var range = ref state.Range;
        range.LightRowLimit = LevelLightConstants.DefaultLightRowLimit;
        range.LightRowDark = LevelLightConstants.DefaultLightRowDark;
        range.LightRowFar = LevelLightConstants.DefaultLightRowFar;
    }

    /// <summary>Computes the shading row for <paramref name="distance"/> from a light of <paramref name="radius"/>.</summary>
    public LightFalloffResult ComputeLightFalloff(int distance, int radius)
    {
        ref var range = ref state.Range;
        var uDist = (ushort)Math.Clamp(distance, 0, ushort.MaxValue);
        var uRadius = (ushort)Math.Clamp(radius, 0, ushort.MaxValue);

        if (uDist > uRadius)
            return new(range.LightRowFar, true);

        var halfRadius = uRadius >> 1;

        if (uDist < halfRadius)
            return new(0, false);

        var step = halfRadius / 13;

        if (step <= 0)
            step = 1;

        var row = ((uDist - halfRadius) / step) + 1;

        if (row >= range.LightRowLimit)
            return new(range.LightRowFar, true);

        return new(row, false);
    }

    /// <summary>Evaluates a list of point lights at <c>(pointX, pointY)</c> applying per-light behind-wall occlusion.</summary>
    public int EvaluateLightList(
        int pointX,
        int pointY,
        ReadOnlySpan<PointLightSource> lights,
        ReadOnlySpan<byte> behindWallFlags,
        int startFlagIndex,
        ref int bestRow)
    {
        var penalty = BehindWallPenalty;
        var rowLimit = state.Range.LightRowLimit;
        var rowDark = state.Range.LightRowDark;

        for (var i = 0; i < lights.Length; i++)
        {
            var light = lights[i];
            var dist = LevelLightMath.ApproxLightDistance(pointX, pointY, light.X, light.Y);
            var row = ComputeLightFalloff(dist, light.Radius).Row;
            var flagIdx = startFlagIndex + i;

            if ((uint)flagIdx < (uint)behindWallFlags.Length && behindWallFlags[flagIdx] != 0)
            {
                row += penalty;

                if (row >= rowLimit)
                    row = rowDark;
            }

            if (row < bestRow)
                bestRow = row;
        }

        return bestRow >= rowLimit ? rowDark : bestRow;
    }

    /// <summary>Computes final shading row at <c>(pointX, pointY)</c> across near and packed dynamic moving lights.</summary>
    public LightRowResult ComputeLightRow(int pointX, int pointY)
    {
        ref var lists = ref state.Lists;
        var bestRow = state.Range.LightRowLimit;
        var nearSpan = lists.NearLights.AsSpan(0, lists.NearLightCount);
        var nearRow = EvaluateLightList(pointX, pointY, nearSpan, lists.BehindFlags, 0, ref bestRow);

        if (lists.PackedMovingLightCount == 0)
            return new(nearRow, false);

        var movingSpan = lists.PackedMovingLights.AsSpan(0, lists.PackedMovingLightCount);
        var movingRow = EvaluateLightList(pointX, pointY, movingSpan, lists.BehindFlags, lists.NearLightCount, ref bestRow);

        if (nearRow > movingRow)
            return new(movingRow, false);

        return new(nearRow, nearRow < movingRow);
    }

    /// <summary>Evaluates lighting at world position <c>(worldX, worldY)</c>, returning an integer shade row in 0..14.</summary>
    public int EvaluateLightAt(int worldX, int worldY, int distance, bool useBehindWallFlags)
    {
        if (state.DayCycle.IsFullDaylight)
            return 0;

        sources.SyncPlayerLightSlot();

        if (!useBehindWallFlags)
            state.Lists.BehindFlags.AsSpan(0, state.Lists.NearLightCount).Clear();

        var row = ComputeLightRow(worldX, worldY).Row;
        var playerRadius = state.Range.PlayerLightRadius;

        if (distance >= 0 && playerRadius > 0)
        {
            var distRow = ComputeLightFalloff(distance, playerRadius).Row;

            if (distRow < row)
                row = distRow;
        }

        return Math.Clamp(row, 0, LevelLightConstants.MaxShadeRow);
    }

    /// <summary>Evaluates the 9-point lighting grid of map tile <c>(tileX, tileY)</c> into 8.8 fixed-point shade levels.</summary>
    public void ComputeTileLight(int tileX, int tileY, Span<int> ninePointShadeRows88)
    {
        if (ninePointShadeRows88.Length < 9)
            throw new ArgumentException("Output span must hold at least 9 lighting samples.", nameof(ninePointShadeRows88));

        if (state.DayCycle.IsFullDaylight)
        {
            ninePointShadeRows88[..9].Clear();
            return;
        }

        sources.SyncPlayerLightSlot();
        var baseX = tileX * LevelVoxelGrid.TileUnits;
        var baseY = tileY * LevelVoxelGrid.TileUnits;
        var idx = 0;

        for (var sy = 0; sy < 3; sy++)
        {
            var wy = baseY + sy * LevelVoxelGrid.TileHalfUnits;

            for (var sx = 0; sx < 3; sx++)
            {
                var wx = baseX + sx * LevelVoxelGrid.TileHalfUnits;
                ninePointShadeRows88[idx++] = EvaluatePointLight(wx, wy) << 8;
            }
        }
    }

    /// <summary>Sets the active 3D camera eye coordinates used for near-light slot 0 and culling.</summary>
    public void SetCameraLightPosition(int camX, int camY)
    {
        ref var camera = ref state.Camera;
        camera.HasCameraLightPosOverride = true;
        camera.CameraLightX = (ushort)camX;
        camera.CameraLightY = (ushort)camY;
        sources.SyncPlayerLightSlot();
    }

    /// <summary>Computes 9 scanline light samples using exact 16-bit wrapping row-table coordinates.</summary>
    public void ComputeRowLightsDos(
        int camX, int camY, short rawLeftU, short rawLeftV, short rawRightU, short rawRightV, Span<int> outNine88)
    {
        if (outNine88.Length < 9)
            throw new ArgumentException("Output span must hold at least 9 lighting samples.", nameof(outNine88));

        if (state.DayCycle.IsFullDaylight)
        {
            outNine88[..9].Clear();
            return;
        }

        sources.SyncPlayerLightSlot();
        var px = (ushort)camX;
        var py = (ushort)camY;
        var leftU = (ushort)(rawLeftU + rawLeftU);
        var leftV = (ushort)(rawLeftV + rawLeftV);
        var deltaU = (short)(ushort)((ushort)(rawRightU + rawRightU) - leftU);
        var deltaV = (short)(ushort)((ushort)(rawRightV + rawRightV) - leftV);
        var stepU = (uint)(int)deltaU;
        var stepV = (uint)(int)deltaV;
        uint accumU = 0;
        uint accumV = 0;
        outNine88[0] = EvaluatePointLight((ushort)(px + leftU), (ushort)(py + leftV)) << 8;

        for (var seg = 0; seg < 8; seg++)
        {
            accumU += stepU;
            accumV += stepV;
            var fracU = (ushort)(accumU >> 3);
            var fracV = (ushort)(accumV >> 3);
            outNine88[seg + 1] = EvaluatePointLight((ushort)(px + leftU + fracU), (ushort)(py + leftV + fracV)) << 8;
        }
    }

    /// <summary>Computes the left-edge scanline light sample in 8.8 fixed point.</summary>
    public int ComputeRowStartLightDos(int camX, int camY, short rawLeftU, short rawLeftV)
    {
        if (state.DayCycle.IsFullDaylight)
            return 0;

        sources.SyncPlayerLightSlot();
        var px = (ushort)camX;
        var py = (ushort)camY;
        var leftU = (ushort)(rawLeftU + rawLeftU);
        var leftV = (ushort)(rawLeftV + rawLeftV);
        return EvaluatePointLight((ushort)(px + leftU), (ushort)(py + leftV)) << 8;
    }

    /// <summary>Computes 9 evenly spaced horizontal light samples along a floor or ceiling span in 8.8 fixed point.</summary>
    public void ComputeRowLights(int startWorldX, int startWorldY, int endWorldX, int endWorldY, Span<int> ninePointShadeRows88)
    {
        if (ninePointShadeRows88.Length < 9)
            throw new ArgumentException("Output span must hold at least 9 lighting samples.", nameof(ninePointShadeRows88));

        if (state.DayCycle.IsFullDaylight)
        {
            ninePointShadeRows88[..9].Clear();
            return;
        }

        sources.SyncPlayerLightSlot();
        var dx = endWorldX - startWorldX;
        var dy = endWorldY - startWorldY;
        ninePointShadeRows88[0] = EvaluatePointLight(startWorldX, startWorldY) << 8;

        for (var step = 1; step <= 8; step++)
        {
            var sampleX = startWorldX + ((dx * step) >> 3);
            var sampleY = startWorldY + ((dy * step) >> 3);
            ninePointShadeRows88[step] = EvaluatePointLight(sampleX, sampleY) << 8;
        }
    }

    /// <summary>Evaluates floor or ceiling point lighting across near and moving light lists.</summary>
    public int EvaluatePointLight(int pointX, int pointY)
    {
        if (state.DayCycle.IsFullDaylight)
            return 0;

        sources.SyncPlayerLightSlot();
        ref var lists = ref state.Lists;
        var bestRow = state.Camera.StartDungeonColdStartActive
            ? state.Range.LightRowDark
            : LevelLightConstants.DefaultLightRowDark;
        bestRow = EvaluatePointLightList(pointX, pointY, lists.NearLights.AsSpan(0, lists.NearLightCount), bestRow);

        if (lists.PackedMovingLightCount > 0)
            bestRow = EvaluatePointLightList(pointX, pointY, lists.PackedMovingLights.AsSpan(0, lists.PackedMovingLightCount), bestRow);

        return bestRow > state.Range.LightRowLimit ? state.Range.LightRowLimit : bestRow;
    }

    /// <summary>Marks per-light behind-wall occlusion flags for all active near and dynamic moving lights.</summary>
    public void MarkLightsBehindFace(int faceMidX, int faceMidY, int faceSide, bool isDiagonal)
    {
        sources.SyncPlayerLightSlot();
        ref var lists = ref state.Lists;

        for (var i = 0; i < lists.NearLightCount; i++)
        {
            var light = lists.NearLights[i];
            var behind = LevelLightMath.IsPointBehindFace(light.X, light.Y, faceMidX, faceMidY, faceSide, isDiagonal);
            lists.BehindFlags[i] = behind ? (byte)1 : (byte)0;
        }

        for (var i = 0; i < lists.PackedMovingLightCount; i++)
        {
            var light = lists.PackedMovingLights[i];
            var behind = LevelLightMath.IsPointBehindFace(light.X, light.Y, faceMidX, faceMidY, faceSide, isDiagonal);
            lists.BehindFlags[lists.NearLightCount + i] = behind ? (byte)1 : (byte)0;
        }
    }

    /// <summary>Computes endpoint shade rows and horizontal shade delta for a wall face.</summary>
    public FaceLightingResult ComputeFaceLighting(
        int worldX0,
        int worldZ0,
        int worldX1,
        int worldZ1,
        int faceSide,
        bool isDiagonal,
        int? tempWallShadeOverride)
    {
        if (tempWallShadeOverride.HasValue)
        {
            var ov = Math.Clamp(tempWallShadeOverride.Value, 0, LevelLightConstants.MaxShadeRow);
            return new(ov, ov, 0, false);
        }

        if (state.DayCycle.IsFullDaylight)
            return new(0, 0, 0, false);

        var midX = (ushort)((ushort)worldX0 + (ushort)worldX1) >> 1;
        var midY = (ushort)((ushort)worldZ0 + (ushort)worldZ1) >> 1;
        MarkLightsBehindFace(midX, midY, faceSide, isDiagonal);
        var r0 = ComputeLightRow(worldX0, worldZ0).Row;
        var r1 = ComputeLightRow(worldX1, worldZ1).Row;

        if (state.Range.LightRowLimit > 0 && r0 >= state.Range.LightRowLimit && r1 >= state.Range.LightRowLimit)
            return new(r0, r1, r0, true);

        return new(r0, r1, r1 - r0, false);
    }

    private static int EvaluatePointLightList(int pointX, int pointY, ReadOnlySpan<PointLightSource> lights, int bestRow)
    {
        for (var i = 0; i < lights.Length; i++)
        {
            var light = lights[i];
            var dist = LevelLightMath.ApproxLightDistance(pointX, pointY, light.X, light.Y);

            if (dist >= light.Radius)
                continue;

            var halfRadius = light.Radius >> 1;

            if (dist < halfRadius)
                return 0;

            if (halfRadius == 0)
                continue;

            var excess = dist - halfRadius;
            var rowIdx = (excess * MaxFalloffRow13) / halfRadius;

            if (rowIdx <= MaxFalloffRow13 && rowIdx < bestRow)
                bestRow = rowIdx;
        }

        return bestRow;
    }
}
