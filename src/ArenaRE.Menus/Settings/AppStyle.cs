namespace ArenaRE;

/// <summary>Application-scoped Blend UI recipes shared by ArenaRE settings and setup screens.</summary>
[App]
public class AppStyle(RootBlendUi bl)
{
    private static readonly Vec4 EditSurfaceColor = new(0.74f, 0.56f, 0.24f, 0.28f);
    private static readonly Vec4 AccentRuleColor = new(0.74f, 0.56f, 0.24f, 1f);

    /// <summary>Gets the warm ArenaRE gold accent color used on modal headers and active indicators.</summary>
    public Vec4 AccentColor => AccentRuleColor;

    /// <summary>Applies a single fixed-height horizontal row for a labeled setting group.</summary>
    public void SettingRow(EntMut node) => node.Mutate()
        .Mutate(bl.S.HorizontalRow)
        .SizeV((0f, bl.S.Metrics.ButtonHeight))
        .InnerSpacingV(6f);

    /// <summary>Applies a fixed-width muted label at the left of a setting row.</summary>
    public void SettingLabel(EntMut node) => node.Mutate()
        .Mutate(bl.S.MutedLabel)
        .SizeWeightTypeV(SizeWeightType.Self)
        .SizeRelativeV(Vec2.Zero)
        .SizeV((116f, bl.S.Metrics.ButtonHeight))
        .TextAlignmentV(Alignment.Left | Alignment.Vertical);

    /// <summary>Applies an interactive toggle pill whose highlight follows <paramref name="isActive"/>.</summary>
    public void TogglePill(EntMut node, Func<bool> isActive)
    {
        node.Mutate()
            .Mutate(bl.S.Board)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeTextRelativeV((1f, 0f))
            .SizeV((0f, bl.S.Metrics.ButtonHeight))
            .FontV(bl.S.TextFont)
            .FontSizeV(bl.S.Metrics.ButtonFontSize)
            .TextPaddingV((bl.S.Metrics.ButtonTextPadding, 0f, bl.S.Metrics.ButtonTextPadding, 0f))
            .TextAlignmentV(Alignment.Center)
            .IsSelectableV(true)
            .IsFocusableV(true)
            .CursorF(() => CursorShape.Hand)
            .ColorF(() => ResolvePillColor(node, isActive(), false))
            .TextColorF(() => isActive() || node.IsHoveredR ? bl.S.Palette.Text : bl.S.Palette.MutedText)
            .Mutate(bl.S.Border)
            .Mutate(bl.S.ActivateOnEnter);
        BlendStyle.Rule(
            node,
            Alignment.Bottom,
            (1f, 0f),
            (0f, 2f),
            () => isActive() ? bl.S.Palette.Accent : default);
    }

    /// <summary>Applies a clickable numeric value field with inline edit highlight.</summary>
    public void NumericValueField(EntMut node, float width, Func<bool> isEditing)
    {
        node.Mutate()
            .Mutate(bl.S.Board)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, bl.S.Metrics.ButtonHeight))
            .FontV(bl.S.TextFont)
            .FontSizeV(bl.S.Metrics.ButtonFontSize)
            .TextAlignmentV(Alignment.Center)
            .IsSelectableV(true)
            .IsFocusableV(true)
            .CursorF(() => CursorShape.Text)
            .ColorF(() => ResolvePillColor(node, false, isEditing()))
            .TextColorF(() => isEditing() || node.IsHoveredR ? bl.S.Palette.Text : bl.S.Palette.MutedText)
            .Mutate(bl.S.Border)
            .Mutate(bl.S.ActivateOnEnter);
        BlendStyle.Rule(
            node,
            Alignment.Bottom,
            (1f, 0f),
            (0f, 2f),
            () => isEditing() ? AccentRuleColor : default);
    }

    private Vec4 ResolvePillColor(EntMut node, bool isActive, bool isEditing)
    {
        if (isEditing)
            return EditSurfaceColor;

        if (isActive)
            return bl.S.Palette.ActiveSurface;

        if (node.IsPressedR)
            return bl.S.Palette.Selection;

        return node.IsHoveredR ? bl.S.Palette.Hover : bl.S.Palette.Panel;
    }
}
