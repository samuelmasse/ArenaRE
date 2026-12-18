namespace ArenaRE;

/// <summary>Rasterizes far linear-interpolated vertical wall spans across screen columns.</summary>
[Level]
public class LevelWallSpanRasterizer(LevelRasterState state, LevelWallColumnRasterizer columns)
{
    /// <summary>Rasterizes a far wall face strip across screen columns with linear endpoint interpolation.</summary>
    public void DrawFarWallSpan(
        ClassicFramebuffer fb,
        ReadOnlySpan<byte> colMajorTexture,
        in WallSpanEndpoints span,
        LightTable? lightTable,
        bool fullDaylight,
        byte fogFillColor)
    {
        state.Spans.LastScalerStackPackedBpp = true;
        var minX = Math.Min(span.Screen.ScreenX0, span.Screen.ScreenX1);
        var maxX = Math.Max(span.Screen.ScreenX0, span.Screen.ScreenX1);

        if (maxX < state.Viewport.ClipLeft || minX >= state.Viewport.ClipRight)
            return;

        var deltaX = (short)(span.Screen.ScreenX1 - span.Screen.ScreenX0);
        var deltaTop = (short)(span.Screen.TopY1 - span.Screen.TopY0);
        var deltaBot = (short)(span.Screen.BotY1 - span.Screen.BotY0);
        var absX = Math.Abs((int)deltaX);
        var absTop = Math.Abs((int)deltaTop);
        var alongX = absX >= absTop;
        var totalSteps = alongX ? absX : absTop;

        if (totalSteps <= 0)
            return;

        if (!LevelRasterMath.TrySignedDiv16(span.Lighting.LightDelta << 8, (short)totalSteps, out var lightStep88))
            return;

        StepFarWallColumns(fb, colMajorTexture, in span, lightTable, fullDaylight, fogFillColor,
            deltaX, deltaTop, deltaBot, alongX, totalSteps, lightStep88);
    }

    private void StepFarWallColumns(
        ClassicFramebuffer fb,
        ReadOnlySpan<byte> colMajorTexture,
        in WallSpanEndpoints span,
        LightTable? lightTable,
        bool fullDaylight,
        byte fogFillColor,
        short deltaX,
        short deltaTop,
        short deltaBot,
        bool alongX,
        int totalSteps,
        short lightStep88)
    {
        var curLight88 = (ushort)span.Lighting.StartLight88;
        var lastScreenX = int.MinValue;
        var texCols = (ushort)(span.Texture.TexUSpan >> 6);
        var texUStart = (ushort)span.Texture.TexUStart;

        for (var stepIdx = 0; stepIdx <= totalSteps; stepIdx++)
        {
            var signedT = (short)((uint)((int)(short)stepIdx << 12) / (uint)totalSteps);
            var xDelta = alongX ? (deltaX < 0 ? -stepIdx : stepIdx) : (short)((uint)(signedT * deltaX) >> 12);
            var screenX = (short)(span.Screen.ScreenX0 + xDelta);

            if (screenX == lastScreenX)
                continue;

            lastScreenX = screenX;

            if (screenX < state.Viewport.ClipLeft || screenX > state.Viewport.ClipRight)
            {
                curLight88 = (ushort)(curLight88 + (ushort)lightStep88);
                continue;
            }

            var texCol = ComputeFarTexCol(stepIdx, totalSteps, texCols, texUStart, span.Texture.FlipU);
            var topDelta = alongX ? (short)((uint)(signedT * deltaTop) >> 12) : (deltaTop < 0 ? -stepIdx : stepIdx);
            var botDelta = (short)((uint)(signedT * deltaBot) >> 12);
            var topY = (short)(span.Screen.TopY0 + topDelta);
            var botY = (short)(span.Screen.BotY0 + botDelta);
            DrawFarColumn(fb, colMajorTexture, in span, lightTable, fullDaylight, fogFillColor,
                screenX, topY, botY, texCol, lightStep88, ref curLight88);
        }
    }

    private void DrawFarColumn(
        ClassicFramebuffer fb,
        ReadOnlySpan<byte> colMajorTexture,
        in WallSpanEndpoints span,
        LightTable? lightTable,
        bool fullDaylight,
        byte fogFillColor,
        short screenX,
        short topY,
        short botY,
        int texCol,
        short lightStep88,
        ref ushort curLight88)
    {
        var slice = new WallColumnTexSlice(
            texCol,
            span.Texture.TextureHeight,
            span.Texture.TextureStartRow,
            span.Texture.TopWallRepeats,
            span.Lighting.DissolveFrame);

        if (fullDaylight)
        {
            var unshaded = new WallColumnParams(
                screenX,
                topY,
                botY,
                slice,
                new(PolyShadingMode.Unshaded, null, 0, 0, span.Lighting.TransparentZero));
            columns.DrawWallColumn(fb, colMajorTexture, in unshaded);
            return;
        }

        curLight88 = (ushort)(curLight88 + (ushort)lightStep88);
        var shadeRow = curLight88 >> 8;

        if (shadeRow >= LevelRasterConstants.InvisibleShadeRow)
            return;

        if (shadeRow >= LevelRasterConstants.DarkFillShadeRow && !span.Lighting.TransparentZero && span.Lighting.DissolveFrame < 0)
        {
            columns.FillDarkColumn(fb, screenX, topY, botY, fogFillColor);
            return;
        }

        var rowA = Math.Clamp(shadeRow, 0, LevelRasterConstants.WallMaxShadeRow);
        var shaded = new WallColumnParams(
            screenX,
            topY,
            botY,
            slice,
            new(PolyShadingMode.Shaded, lightTable, rowA, rowA, span.Lighting.TransparentZero));
        columns.DrawWallColumn(fb, colMajorTexture, in shaded);
    }

    private static int ComputeFarTexCol(int stepIdx, int totalSteps, ushort texCols, ushort texUStart, bool flipU)
    {
        var texQ = (ushort)((ushort)(stepIdx << 6) / (ushort)totalSteps);
        var texColOff = (ushort)(((ushort)(texQ * texCols) & 0x0FC0) + texUStart);

        if (texColOff >= LevelRasterConstants.TexturePixelCount)
            texColOff = LevelRasterConstants.TexturePixelCount - LevelRasterConstants.TextureDim;

        var texCol = (texColOff >> 6) & (LevelRasterConstants.TextureDim - 1);
        return flipU ? (LevelRasterConstants.TextureDim - 1) - texCol : texCol;
    }
}
