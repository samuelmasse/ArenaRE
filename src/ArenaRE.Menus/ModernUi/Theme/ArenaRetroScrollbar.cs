namespace ArenaRE;

/// <summary>Callbacks and fractions binding a retro vertical scrollbar to a list or text viewport.</summary>
public readonly record struct ArenaRetroScrollBindings(
    Func<bool> CanScroll,
    Func<bool> CanScrollUp,
    Func<bool> CanScrollDown,
    Func<float> ThumbSizeFrac,
    Func<float> ThumbOffsetFrac,
    Action<int> OnStep,
    Action<float> OnScrub);

/// <summary>
/// Builds crisp 1994 retro vertical scrollbars (gold up/down triangle steppers, recessed track,
/// click-to-jump and drag scrubbing, and proportional hammered-gold thumb) in Marble or Parchment style.
/// </summary>
[App]
public class ArenaRetroScrollbar(
    RootUi ui,
    ArenaRetroStyle style,
    ArenaRetroSprites sprites,
    ArenaRetroTextures textures)
{
    /// <summary>Width of a standard retro vertical scrollbar rail in logical UI pixels.</summary>
    public const float RailWidth = 24f;

    private const float ArrowHeight = 24f;
    private const float ArrowIconSize = 14f;
    private const float MinThumbHeight = 20f;
    private const float TrackInset = 2f;

    private static readonly Vec4 ArrowEnabledTint = Vec4.One;
    private static readonly Vec4 ArrowDisabledTint = new(0.55f, 0.50f, 0.42f, 0.45f);

    /// <summary>Mounts a self-sized vertical scrollbar rail as a sibling inside a horizontal-weight container.</summary>
    public EntMut AddVertical(EntMut parent, ArenaRetroScrollBindings bindings, bool parchment)
    {
        Node(parent, out var rail)
            .IsDisabledF(() => !bindings.CanScroll())
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0f, 1f))
            .SizeV((RailWidth, 0f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(4f);
        PopulateRail(rail, bindings, parchment);
        return rail;
    }

    /// <summary>Creates scrollbar bindings from a <see cref="ModernListScroll"/> accessor and step/scrub handlers.</summary>
    public static ArenaRetroScrollBindings BindList(
        Func<ModernListScroll> read,
        Action<int> onStep,
        Action<float> onScrub) => new(
            () => read().CanScroll,
            () => read().CanScrollUp,
            () => read().CanScrollDown,
            () => read().ThumbSizeFrac,
            () => read().ThumbOffsetFrac,
            onStep,
            onScrub);

    /// <summary>Creates scrollbar bindings from a <see cref="ModernTextScroll"/> handle.</summary>
    public static ArenaRetroScrollBindings BindText(ModernTextScroll scroll) => new(
        () => scroll.CanScroll,
        () => scroll.CanScrollUp,
        () => scroll.CanScrollDown,
        () => scroll.ThumbSizeFrac,
        () => scroll.ThumbOffsetFrac,
        step => scroll.ScrollByLines(step * 2),
        scroll.SetFraction);

    private void PopulateRail(EntMut rail, ArenaRetroScrollBindings bindings, bool parchment)
    {
        AddArrowButton(rail, true, bindings, parchment);
        AddTrack(rail, bindings, parchment);
        AddArrowButton(rail, false, bindings, parchment);
    }

    private void AddArrowButton(EntMut rail, bool isUp, ArenaRetroScrollBindings bindings, bool parchment)
    {
        var canMove = isUp ? bindings.CanScrollUp : bindings.CanScrollDown;
        var step = isUp ? -1 : 1;
        Node(rail, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, ArrowHeight))
            .OnClickF(() =>
            {
                if (canMove())
                    bindings.OnStep(step);
            });

        if (parchment)
            style.Parchment.ParchmentButton(btn, isUp ? 31 : 32, () => false, false);
        else style.StoneButton(btn, isUp ? 31 : 32, () => false, false);

        btn.Mutate().CursorF(() => canMove() ? CursorShape.Hand : CursorShape.Default);

        Node(btn)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((ArrowIconSize, ArrowIconSize))
            .TextureF(() => isUp ? sprites.GoldTriangleUp : sprites.GoldTriangleDown)
            .TextureColorF(() => canMove() ? ArrowEnabledTint : ArrowDisabledTint);
    }

    private void AddTrack(EntMut rail, ArenaRetroScrollBindings bindings, bool parchment)
    {
        var trackFill = parchment ? ArenaRetroPalette.ParchmentNoteFill : ArenaRetroPalette.RecessedBlack;
        var trackBorder = parchment ? ArenaRetroPalette.ParchmentBorder : ArenaRetroPalette.SlotGoldBorder;
        Node(rail, out var track)
            .SizeRelativeV((1f, 1f))
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .ColorV(trackFill)
            .OnPressF(() => ApplyScrub(track, bindings))
            .OnUpdateF(() =>
            {
                if (track.IsPressedR)
                    ApplyScrub(track, bindings);
            });
        ArenaRetroStyle.AddSolidBorder(track, trackBorder, TrackInset);

        Node(track, out var thumb)
            .IsFloatingV(true)
            .IsPostSizedV(true)
            .AlignmentV(Alignment.Top | Alignment.Horizontal)
            .SizeRelativeV((1f, 0f))
            .SizeF(() => (-6f, ComputeThumbHeight(track, bindings)))
            .OffsetF(() => (0f, ComputeThumbOffset(track, bindings)))
            .TextureV(textures.GoldPlaque)
            .TextureSubSizeRelativeV((0.5f, 0.5f));
        ArenaRetroStyle.AddBevelFrame(thumb, ArenaRetroPalette.PlaqueLight, ArenaRetroPalette.PlaqueDark, 2f);
    }

    private void ApplyScrub(EntMut track, ArenaRetroScrollBindings bindings)
    {
        if (!bindings.CanScroll())
            return;

        var innerH = Math.Max(1f, track.SizeR.Y - TrackInset * 2f);
        var thumbH = ComputeThumbHeight(track, bindings);
        var travel = Math.Max(1f, innerH - thumbH);
        var localY = ui.Mouse.Position.Y - (track.PositionR.Y + TrackInset) - thumbH * 0.5f;
        bindings.OnScrub(Math.Clamp(localY / travel, 0f, 1f));
    }

    private static float ComputeThumbHeight(EntMut track, ArenaRetroScrollBindings bindings)
    {
        var innerH = Math.Max(MinThumbHeight, track.SizeR.Y - TrackInset * 2f);
        return Math.Clamp(MathF.Round(innerH * bindings.ThumbSizeFrac()), MinThumbHeight, innerH);
    }

    private static float ComputeThumbOffset(EntMut track, ArenaRetroScrollBindings bindings)
    {
        var innerH = Math.Max(MinThumbHeight, track.SizeR.Y - TrackInset * 2f);
        var thumbH = ComputeThumbHeight(track, bindings);
        var travel = Math.Max(0f, innerH - thumbH);
        return TrackInset + MathF.Round(bindings.ThumbOffsetFrac() * travel);
    }
}
