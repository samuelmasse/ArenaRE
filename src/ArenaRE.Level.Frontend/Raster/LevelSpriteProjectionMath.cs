namespace ArenaRE;

/// <summary>Pure billboard sprite screen projection for raw flats and framed animated sprites.</summary>
public static class LevelSpriteProjectionMath
{
    /// <summary>Computes screen-space position and scaled dimensions for a raw or packed flat billboard sprite.</summary>
    public static bool ComputeFlatProjection(
        in SpriteProjectionInput input,
        in CameraView3D camera,
        bool isQuarterDepth,
        bool isDoubleScale,
        int heightScale,
        bool isPackedDfa,
        out ProjectedSpriteRect rect) =>
        ComputeFlatProjection(
            in input,
            in camera,
            isQuarterDepth,
            isDoubleScale,
            heightScale,
            isPackedDfa,
            LevelRasterConstants.ViewportHeight - 1,
            out rect);

    /// <summary>Computes screen-space position and scaled dimensions for a flat sprite with an explicit bottom clip row.</summary>
    public static bool ComputeFlatProjection(
        in SpriteProjectionInput input,
        in CameraView3D camera,
        bool isQuarterDepth,
        bool isDoubleScale,
        int heightScale,
        bool isPackedDfa,
        int clipBottom,
        out ProjectedSpriteRect rect)
    {
        rect = default;

        if (input.CamZ <= LevelRasterConstants.SpriteMinDepth || input.SrcWidth <= 0 || input.SrcHeight <= 0)
            return false;

        var centerX = camera.ViewCenterX + ((input.CamX * camera.ProjScaleX) / input.CamZ);
        var baseY = camera.ViewCenterY + ((input.WorldBaseY * camera.ProjScaleY) / input.CamZ);
        const int clipRight = LevelRasterConstants.ViewportWidth - 1;

        if (isPackedDfa && centerX >= clipRight)
            return false;

        var sizeDepth = isQuarterDepth ? input.CamZ >> 2 : input.CamZ;

        if (sizeDepth <= 0)
            return false;

        var effectiveScale = heightScale > 0 ? heightScale : (isDoubleScale ? 0x0200 : 0);
        var scaledW = effectiveScale > 0 ? (input.SrcWidth * effectiveScale) >> 8 : input.SrcWidth;
        var scaledH = effectiveScale > 0 ? (input.SrcHeight * effectiveScale) >> 8 : input.SrcHeight;
        var dstWidth = (scaledW * camera.ProjScaleX) / sizeDepth;
        var dstHeight = (scaledH * camera.ProjScaleY) / sizeDepth;

        if (dstWidth <= 0 || dstHeight <= 0)
            return false;

        var screenX = centerX - (dstWidth >> 1);
        var screenY = baseY - dstHeight;

        if (screenX + dstWidth <= 0 || screenY >= clipBottom || screenY + dstHeight <= 0)
            return false;

        if (!isPackedDfa && screenX - dstWidth >= clipRight)
            return false;

        rect = new(screenX, screenY, dstWidth, dstHeight);
        return true;
    }

    /// <summary>Computes screen-space position and scaled dimensions for a framed animated creature, effect, or actor sprite.</summary>
    public static bool ComputeFramedSpriteProjection(
        in SpriteProjectionInput input,
        in CameraView3D camera,
        bool isQuarterDepth,
        int scaleMod,
        bool applyActorHeightScale,
        int actorHeightScale,
        out ProjectedSpriteRect rect)
    {
        rect = default;

        if (input.CamZ <= LevelRasterConstants.SpriteMinDepth || input.SrcWidth <= 0 || input.SrcHeight <= 0)
            return false;

        var scaledH = scaleMod > 0 ? (input.SrcHeight * scaleMod) >> 8 : input.SrcHeight;

        if (applyActorHeightScale && actorHeightScale > 0)
            scaledH = (scaledH * actorHeightScale) >> 8;

        var scaledW = scaleMod > 0 ? (input.SrcWidth * scaleMod) >> 8 : input.SrcWidth;
        var relTopY = input.WorldBaseY - scaledH;
        var topX = camera.ViewCenterX + ((input.CamX * camera.ProjScaleX) / input.CamZ);
        var topY = camera.ViewCenterY + ((relTopY * camera.ProjScaleY) / input.CamZ);
        var sizeDepth = isQuarterDepth ? input.CamZ >> 2 : input.CamZ;

        if (sizeDepth <= 0)
            return false;

        var dstWidth = (scaledW * camera.ProjScaleX) / sizeDepth;
        var dstHeight = (scaledH * camera.ProjScaleY) / sizeDepth;

        if (dstWidth <= 0 || dstHeight <= 0)
            return false;

        var screenX = topX - (dstWidth >> 1);
        var screenY = topY;
        const int clipRight = LevelRasterConstants.ViewportWidth - 1;
        const int clipBottom = LevelRasterConstants.ViewportHeight - 1;

        if (screenX + dstWidth <= 0 || screenX - dstWidth >= clipRight || screenY >= clipBottom || screenY + dstHeight <= 0)
            return false;

        rect = new(screenX, screenY, dstWidth, dstHeight);
        return true;
    }
}
