namespace ArenaRE;

/// <summary>Responsive panel sizing and aspect-ratio fitting helpers for Modern UI overlays.</summary>
public static class ModernResponsiveLayout
{
    /// <summary>Classic CRT-corrected vertical pixel aspect multiplier (320x200 displayed at 4:3).</summary>
    public const float ClassicPixelAspect = 1.2f;

    /// <summary>Display aspect ratio of the cropped 180x126 local automap viewport with CRT pixel aspect.</summary>
    public const float AutomapDisplayAspect = 180f / (126f * ClassicPixelAspect);

    /// <summary>Display aspect ratio of the cropped 148x200 character paperdoll viewport with CRT pixel aspect.</summary>
    public const float PaperdollDisplayAspect = 148f / (200f * ClassicPixelAspect);

    /// <summary>Display aspect ratio of the 320x200 Tamriel world and province map (4:3).</summary>
    public const float ClassicScreenAspect = AppVulkanPresenter.ClassicDisplayAspect;

    /// <summary>Clamps a fixed panel size to fit cleanly inside <paramref name="parent"/> with margins.</summary>
    public static Vec2 FitSize(EntMut parent, float maxW, float maxH, float marginX, float marginY)
    {
        var avail = parent.SizeR;

        if (avail.X <= 1f || avail.Y <= 1f)
            return new(maxW, maxH);

        var w = maxW > 0f ? MathF.Min(maxW, MathF.Max(220f, avail.X - marginX)) : 0f;
        var h = maxH > 0f ? MathF.Min(maxH, MathF.Max(140f, avail.Y - marginY)) : 0f;
        return new(MathF.Floor(w), MathF.Floor(h));
    }

    /// <summary>Clamps a panel with fixed or auto height to fit horizontally inside <paramref name="parent"/>.</summary>
    public static Vec2 FitWidth(EntMut parent, float maxW, float height, float marginX)
    {
        var avail = parent.SizeR;

        if (avail.X <= 1f)
            return new(maxW, height);

        return new(MathF.Floor(MathF.Min(maxW, MathF.Max(180f, avail.X - marginX))), height);
    }

    /// <summary>Clamps a fixed-height panel with relative width vertically inside <paramref name="parent"/>.</summary>
    public static Vec2 FitHeight(EntMut parent, float width, float maxH, float marginY)
    {
        var avail = parent.SizeR;

        if (avail.Y <= 1f)
            return new(width, maxH);

        return new(width, MathF.Floor(MathF.Min(maxH, MathF.Max(160f, avail.Y - marginY))));
    }

    /// <summary>Fits an aspect-locked box inside <paramref name="frame"/> minus padding without stretching.</summary>
    public static Vec2 FitAspect(EntMut frame, float targetAspect, float padX, float padY)
    {
        var availW = MathF.Max(1f, frame.SizeR.X - padX);
        var availH = MathF.Max(1f, frame.SizeR.Y - padY);

        if (availW / availH > targetAspect)
            return new(MathF.Floor(availH * targetAspect), MathF.Floor(availH));

        return new(MathF.Floor(availW), MathF.Floor(availW / targetAspect));
    }

    /// <summary>Fits an aspect-locked box up to <c>(maxW, maxH)</c> inside <paramref name="parent"/> minus margins.</summary>
    public static Vec2 FitAspectCapped(EntMut parent, float maxW, float maxH, float marginX, float marginY)
    {
        var avail = parent.SizeR;

        if (avail.X <= 1f || avail.Y <= 1f)
            return new(maxW, maxH);

        var capW = MathF.Max(220f, avail.X - marginX);
        var capH = MathF.Max(160f, avail.Y - marginY);
        var scale = MathF.Min(1f, MathF.Min(capW / maxW, capH / maxH));
        return new(MathF.Floor(maxW * scale), MathF.Floor(maxH * scale));
    }

    /// <summary>Scales padding proportionally when an aspect-locked backdrop shrinks below its base dimensions.</summary>
    public static Vec4 ScalePadding(EntMut parent, float baseW, float baseH, float marginX, float marginY, Vec4 basePad)
    {
        var fitted = FitAspectCapped(parent, baseW, baseH, marginX, marginY);
        var sx = fitted.X / baseW;
        var sy = fitted.Y / baseH;
        return new(
            MathF.Round(basePad.X * sx),
            MathF.Round(basePad.Y * sy),
            MathF.Round(basePad.Z * sx),
            MathF.Round(basePad.W * sy));
    }

    /// <summary>Fits the province confirmation bar width clear of the left homeland sidebar on narrow windows.</summary>
    public static Vec2 FitProvinceConfirmSize(EntMut layer, float sidebarSpan, float maxW, float height)
    {
        var availW = layer.SizeR.X;

        if (availW <= 1f)
            return new(maxW, height);

        var maxFit = MathF.Max(260f, availW - sidebarSpan - 28f);
        return new(MathF.Floor(MathF.Min(maxW, maxFit)), height);
    }

    /// <summary>Computes a centered horizontal offset keeping the province bar clear of the left homeland sidebar.</summary>
    public static Vec2 FitProvinceConfirmOffset(EntMut layer, float sidebarSpan, float maxW, float offsetY)
    {
        var availW = layer.SizeR.X;

        if (availW <= 1f)
            return new(128f, offsetY);

        var barW = FitProvinceConfirmSize(layer, sidebarSpan, maxW, 0f).X;
        var desiredLeft = sidebarSpan + MathF.Max(12f, (availW - sidebarSpan - barW) * 0.5f);
        var offsetX = (desiredLeft + barW * 0.5f) - (availW * 0.5f);
        return new(MathF.Round(offsetX), offsetY);
    }

    /// <summary>Computes a centered bottom-dock horizontal offset that relaxes toward 0 on narrow windows.</summary>
    public static Vec2 FitBottomDockOffset(EntMut parent, float desiredWidth, float wideOffsetX, float offsetY)
    {
        var availW = parent.SizeR.X;

        if (availW <= 1f || availW >= desiredWidth + MathF.Abs(wideOffsetX) * 2f + 40f)
            return new(wideOffsetX, offsetY);

        return new(0f, offsetY);
    }
}
