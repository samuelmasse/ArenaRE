namespace ArenaRE;

/// <summary>Rasterizes near perspective-correct vertical wall spans by projecting texture column boundaries in 3D.</summary>
[Level]
public class LevelNearWallSpanRasterizer(LevelRasterState state, LevelWallColumnRasterizer columns)
{
    /// <summary>Rasterizes a near perspective-correct wall span in 3D camera space with dithered lighting.</summary>
    public void DrawNearWallSpan(
        ClassicFramebuffer fb,
        ReadOnlySpan<byte> colMajorTexture,
        in WallSpanEndpoints span,
        in CameraView3D camera,
        LightTable? lightTable,
        bool fullDaylight)
    {
        var texSteps = span.Texture.TexUSpan >> 6;

        if (texSteps <= 0)
            return;

        if (!BuildNearColumnTable(in span, in camera, texSteps, out var nearStartX, out var spanWidth, out var endCamZ))
            return;

        if (!TryComputeNearVerticalSteps(
                in span, in camera, spanWidth, endCamZ, out var top0, out var bot0, out var topStep, out var botStep))
            return;

        DrawNearColumns(fb, colMajorTexture, in span, lightTable, fullDaylight, nearStartX, spanWidth, top0, bot0, topStep, botStep);
    }

    private bool BuildNearColumnTable(
        in WallSpanEndpoints span, in CameraView3D camera, int texSteps,
        out int nearStartX, out int spanWidth, out short endCamZ)
    {
        nearStartX = span.Screen.ScreenX0;
        spanWidth = 0;
        endCamZ = 0;
        var table = state.Spans.NearTexColTable;
        table.AsSpan().Fill(-1);
        var camDeltaX = (short)(span.Camera.CamX1 - span.Camera.CamX0);
        var camDeltaZ = (short)(span.Camera.CamZ1 - span.Camera.CamZ0);

        if (!LevelRasterMath.TrySignedDiv16(camDeltaX << 12, (short)texSteps, out var stepCamX16)
            || !LevelRasterMath.TrySignedDiv16(camDeltaZ << 12, (short)texSteps, out var stepCamZ16))
            return false;

        int stepCamX = stepCamX16;
        int stepCamZ = stepCamZ16;
        var curCamX = span.Camera.CamX0 << 12;
        var curCamZ = (short)(span.Camera.CamZ0 + LevelRasterConstants.EyeSpaceZBias) << 12;
        ushort texColOff = span.Texture.FlipU ? (ushort)LevelRasterConstants.TexturePixelCount : (ushort)span.Texture.TexUStart;
        ushort texStep = span.Texture.FlipU ? LevelRasterConstants.NegTextureDim : (ushort)LevelRasterConstants.TextureDim;
        var firstVis = true;
        var passedRight = false;

        for (var iter = 0; iter <= texSteps; iter++)
        {
            var curX = (short)(curCamX >> 12);
            var curZ = (short)(curCamZ >> 12);

            if (!LevelRasterMath.TrySignedDiv16(curX * camera.ProjScaleX, curZ, out var projQ))
                return false;

            var projX = (short)(projQ + camera.ViewCenterX);

            if (TryRecordNearSample(table, projX, curZ, texColOff, ref firstVis, ref nearStartX, ref spanWidth))
            {
                passedRight = true;
                break;
            }

            curCamX += stepCamX;
            curCamZ += stepCamZ;
            texColOff = (ushort)(texColOff + texStep);
        }

        FinishNearColumnTable(table, span.Screen.ScreenX1, passedRight, texColOff, texStep, ref nearStartX, ref spanWidth);
        endCamZ = (short)((uint)curCamZ >> 12);
        return spanWidth > 0;
    }

    private bool TryRecordNearSample(
        int[] table, short projX, short curZ, ushort texColOff, ref bool firstVis, ref int nearStartX, ref int spanWidth)
    {
        if (projX < state.Viewport.ClipLeft)
            return false;

        if (projX > state.Viewport.ClipRight)
            return true;

        if (firstVis)
        {
            nearStartX = nearStartX < state.Viewport.ClipLeft ? state.Viewport.ClipLeft : projX;
            state.Spans.NearFirstDepth = curZ;
            firstVis = false;
        }

        if (projX >= nearStartX)
        {
            spanWidth = projX - nearStartX;
            BackfillTexCol(table, spanWidth, texColOff);
        }

        return false;
    }

    private void FinishNearColumnTable(
        int[] table,
        short screenX1,
        bool passedRight,
        ushort texColOff,
        ushort texStep,
        ref int nearStartX,
        ref int spanWidth)
    {
        if (passedRight)
        {
            if (state.Viewport.ClipRight > nearStartX)
            {
                spanWidth = state.Viewport.ClipRight - nearStartX + 2;
                BackfillTexCol(table, spanWidth, texColOff);
            }

            return;
        }

        if (nearStartX < state.Viewport.ClipLeft)
            nearStartX = state.Viewport.ClipLeft;

        if (screenX1 > nearStartX)
        {
            spanWidth = screenX1 - nearStartX;
            texColOff = (ushort)(texColOff - texStep);
            BackfillTexCol(table, spanWidth, texColOff);
        }
    }

    private bool TryComputeNearVerticalSteps(
        in WallSpanEndpoints span,
        in CameraView3D camera,
        int spanWidth,
        short endDepth,
        out short top0,
        out short bot0,
        out short topStep,
        out short botStep)
    {
        top0 = 0;
        bot0 = 0;
        topStep = 0;
        botStep = 0;
        var firstDepth = state.Spans.NearFirstDepth;

        if (!LevelRasterMath.TrySignedDiv16(span.Camera.WorldTopY * camera.ProjScaleX, firstDepth, out var startTopProj)
            || !LevelRasterMath.TrySignedDiv16(span.Camera.WorldBotY * camera.ProjScaleY, firstDepth, out var startBotProj))
            return false;

        top0 = (short)(startTopProj + camera.ViewCenterY);
        bot0 = (short)(startBotProj + camera.ViewCenterY);

        if (!LevelRasterMath.TrySignedDiv16(span.Camera.WorldTopY * camera.ProjScaleX, endDepth, out var endTopProj)
            || !LevelRasterMath.TrySignedDiv16(span.Camera.WorldBotY * camera.ProjScaleY, endDepth, out var endBotProj))
            return false;

        var deltaTop = (short)((short)(endTopProj + camera.ViewCenterY) - top0);
        var deltaBot = (short)((short)(endBotProj + camera.ViewCenterY) - bot0);
        var stepDivisor = (short)(spanWidth <= 1 ? 2 : spanWidth);
        return LevelRasterMath.TrySignedDiv16(deltaTop << 6, stepDivisor, out topStep)
            && LevelRasterMath.TrySignedDiv16(deltaBot << 6, stepDivisor, out botStep);
    }

    private void DrawNearColumns(
        ClassicFramebuffer fb, ReadOnlySpan<byte> colMajorTexture, in WallSpanEndpoints span,
        LightTable? lightTable, bool fullDaylight, int nearStartX, int spanWidth,
        short top0, short bot0, short topStep, short botStep)
    {
        var colsToDraw = spanWidth;
        short lightStep88 = 0;

        if (!fullDaylight && !LevelRasterMath.TrySignedDiv16(span.Lighting.LightDelta << 8, (short)(colsToDraw + 2), out lightStep88))
            return;

        var rightEnd = colsToDraw + nearStartX;

        if (rightEnd > state.Viewport.ClipRight)
            colsToDraw = colsToDraw - (rightEnd - state.Viewport.ClipRight) + 1;

        if (colsToDraw <= 0)
            return;

        var table = state.Spans.NearTexColTable;
        ushort topFrac = 0;
        ushort botFrac = 0;
        var curLight88 = (ushort)span.Lighting.StartLight88;
        var rowA = Math.Min(curLight88 >> 8, LevelRasterConstants.WallMaxShadeRow);
        var rowB = Math.Min((ushort)(curLight88 + LevelRasterConstants.DitherBias88) >> 8, LevelRasterConstants.WallMaxShadeRow);

        for (var i = 0; i < colsToDraw; i++)
        {
            topFrac = (ushort)(topFrac + (ushort)topStep);
            var topY = (short)(top0 + ((short)topFrac >> 6));
            botFrac = (ushort)(botFrac + (ushort)botStep);
            var botY = (short)(bot0 + ((short)botFrac >> 6));
            DrawNearColumn(fb, colMajorTexture, in span, lightTable, fullDaylight, table, i, nearStartX + i, topY, botY, rowA, rowB);

            if (!fullDaylight)
            {
                curLight88 = (ushort)(curLight88 + (ushort)lightStep88);
                rowA = Math.Min(curLight88 >> 8, LevelRasterConstants.WallMaxShadeRow);
                rowB = Math.Min((ushort)(curLight88 + LevelRasterConstants.DitherBias88) >> 8, LevelRasterConstants.WallMaxShadeRow);
            }
        }
    }

    private void DrawNearColumn(
        ClassicFramebuffer fb, ReadOnlySpan<byte> colMajorTexture, in WallSpanEndpoints span,
        LightTable? lightTable, bool fullDaylight, int[] table, int tableIdx,
        int screenX, short topY, short botY, int rowA, int rowB)
    {
        var texOff = (uint)tableIdx < (uint)table.Length ? table[tableIdx] : 0;

        if (texOff < 0 || texOff >= LevelRasterConstants.TexturePixelCount)
            texOff = LevelRasterConstants.TexturePixelCount - LevelRasterConstants.TextureDim;

        var texCol = (texOff >> 6) & (LevelRasterConstants.TextureDim - 1);
        var slice = new WallColumnTexSlice(
            texCol, span.Texture.TextureHeight, span.Texture.TextureStartRow,
            span.Texture.TopWallRepeats, span.Lighting.DissolveFrame);
        var shading = new WallColumnShading(
            fullDaylight ? PolyShadingMode.Unshaded : PolyShadingMode.Dithered,
            fullDaylight ? null : lightTable, rowA, rowB, span.Lighting.TransparentZero);
        var colParams = new WallColumnParams(screenX, topY, botY, slice, shading);
        columns.DrawWallColumn(fb, colMajorTexture, in colParams);
    }

    private static void BackfillTexCol(int[] table, int relX, int texVal)
    {
        if ((uint)relX >= (uint)table.Length)
            return;

        table[relX] = texVal;
        var cursor = relX - 1;

        while (cursor >= 0 && table[cursor] == -1)
        {
            table[cursor] = texVal;
            cursor--;
        }
    }
}
