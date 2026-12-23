namespace ArenaRE;

/// <summary>Styling and sizing specification for a clipped scrollable retro text viewport.</summary>
public readonly record struct ArenaRetroScrollTextSpec(
    Func<string> GetText,
    Font Font,
    int FontSize,
    Func<Vec4> TextColor,
    Func<Alignment> TextAlignment,
    bool Parchment,
    bool DropShadow,
    float MaxHeight);

/// <summary>
/// Builds clipped, word-wrapped scrollable retro text viewports with automatic mouse-wheel,
/// right-stick controller scrolling, and an auto-hiding retro vertical scrollbar.
/// </summary>
[App]
public class ArenaRetroScrollText(
    ArenaRetroScrollbar scrollbar,
    AppModernControls modernControls)
{
    private const float FixedStickStepSeconds = 1f / 60f;
    private const float MinCappedHeight = 44f;

    /// <summary>
    /// Mounts a scrollable wrapped text viewport inside <paramref name="parent"/>.
    /// When <see cref="ArenaRetroScrollTextSpec.MaxHeight"/> is 0, the container fills its weighted parent height;
    /// otherwise it auto-sizes to wrapped content height up to <see cref="ArenaRetroScrollTextSpec.MaxHeight"/>.
    /// </summary>
    public EntMut Add(EntMut parent, ModernTextScroll scroll, ArenaRetroScrollTextSpec spec)
    {
        var isCapped = spec.MaxHeight > 0f;
        Node(parent, out var box)
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f)
            .IsScrollableF(() => scroll.CanScroll)
            .OnScrollF(wheel => scroll.ScrollByWheel(wheel.Y));

        if (isCapped)
        {
            box.Mutate()
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeF(() => (0f, ComputeCappedHeight(scroll, spec.MaxHeight)));
        }
        else
        {
            box.Mutate().SizeRelativeV((1f, 1f));
        }

        MountViewportAndRail(box, scroll, spec);
        return box;
    }

    private void MountViewportAndRail(EntMut box, ModernTextScroll scroll, ArenaRetroScrollTextSpec spec)
    {
        Node(box, out var viewport)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerScrollOffsetF(() => (0f, -MathF.Round(scroll.OffsetPx)));

        Node(viewport, out var content)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeTextRelativeV((0f, 1f))
            .FontV(spec.Font)
            .FontSizeV(spec.FontSize)
            .TextWrapV(true)
            .TextAlignmentF(() => spec.TextAlignment())
            .TextColorF(spec.TextColor)
            .TextF(() => spec.GetText());

        if (spec.DropShadow)
        {
            content.Mutate()
                .TextShadowOffsetV(spec.Parchment ? (1f, 1f) : (2f, 2f))
                .TextShadowColorV(spec.Parchment ? ArenaRetroPalette.ParchmentBevelLight : ArenaRetroPalette.Black);
        }

        viewport.Mutate().OnUpdateF(() =>
        {
            scroll.Sync(viewport, content, spec.GetText());

            if (scroll.CanScroll)
                scroll.ScrollByStick(modernControls.MenuScroll.Value.Y, FixedStickStepSeconds);
        });

        scrollbar.AddVertical(box, ArenaRetroScrollbar.BindText(scroll), spec.Parchment);
    }

    private static float ComputeCappedHeight(ModernTextScroll scroll, float maxHeight)
    {
        var desired = scroll.ContentHeight > 1f ? scroll.ContentHeight + 6f : MinCappedHeight;
        return Math.Clamp(MathF.Ceiling(desired), MinCappedHeight, maxHeight);
    }
}
