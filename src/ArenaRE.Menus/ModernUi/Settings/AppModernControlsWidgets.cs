namespace ArenaRE;

/// <summary>Shared Retro-2D chips, gamepad glyph badges, icon buttons, draggable sliders, and toggle rows for Modern Controls.</summary>
[App]
public class AppModernControlsWidgets(RootUi ui, ArenaRetroStyle style, AppModernControlsIcons icons)
{
    private static readonly Vec4 SliderFillColor = new(0.14f, 0.44f, 0.20f, 0.90f);
    private static readonly Vec4 SliderHandleColor = ArenaRetroPalette.FocusGoldLight;
    /// <summary>Gets the shared Retro-2D style helper.</summary>
    public ArenaRetroStyle Style => style;
    /// <summary>Gets the crisp 16x16 pixel-art icons.</summary>
    public AppModernControlsIcons Icons => icons;

    /// <summary>Applies subtle recessed stone row framing that highlights in hammered gold on hover or focus.</summary>
    public void StyleListRow(EntMut row, Func<bool> isSelected, bool isSubRow)
    {
        var idleFill = isSubRow ? new Vec4(0.025f, 0.024f, 0.038f, 0.92f) : new Vec4(0.045f, 0.043f, 0.068f, 0.88f);
        var idleBorder = isSubRow ? ArenaRetroPalette.GraniteLight * 0.55f : ArenaRetroPalette.MarbleLight;
        row.Mutate()
            .ColorF(() => isSelected() ? Vec4.Zero : idleFill)
            .TextureF(() => isSelected() ? style.Textures.BtnGoldSelected : null)
            .TextureSubSizeRelativeV((0.5f, 0.5f));
        ArenaRetroStyle.AddReactiveSolidBorder(
            row, () => isSelected() ? ArenaRetroPalette.FocusGoldLight : idleBorder, isSubRow ? 1f : 1.5f);
    }

    /// <summary>Adds a compact stone icon button (gear or reset) with an optional green active indicator dot.</summary>
    public void AddIconButton(
        EntMut parent, Texture2D icon, Vec4 iconTint, bool activeDot, string tooltip, Action onClick)
    {
        Node(parent, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((30f, 30f))
            .AlignmentV(Alignment.Vertical)
            .TooltipV(tooltip)
            .OnClickF(onClick);
        style.StoneButton(btn, 2, () => false, false);
        {
            Node(btn)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((15f, 15f))
                .TextureV(icon)
                .TextureColorV(iconTint);

            if (activeDot)
            {
                Node(btn)
                    .IsFloatingV(true)
                    .AlignmentV(Alignment.Top | Alignment.Right)
                    .OffsetV((-3f, 3f))
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((5f, 5f))
                    .ColorV(ArenaRetroPalette.ArenaGreen);
            }
        }
    }

    /// <summary>Adds a KBM binding chip with inline remove button and right-click options callback.</summary>
    public void AddKbmChip(
        EntMut parent, string label, string tooltip, Action onRebind, Action onRemove, Action onOptions)
    {
        Node(parent, out var chip)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .AlignmentV(Alignment.Vertical)
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .InnerLayoutV(InnerLayout.HorizontalList);
        ArenaRetroStyle.AddSolidBorder(chip, ArenaRetroPalette.SlotGoldBorder, 1.5f);
        {
            Node(chip)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .IsSelectableV(true)
                .CursorF(() => CursorShape.Hand)
                .FontV(style.Fonts.Mono)
                .FontSizeV(13)
                .TextPaddingV((8f, 0f, 6f, 0f))
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextV(label)
                .TooltipV(tooltip)
                .OnClickF(onRebind)
                .OnSecondaryClickF(onOptions);

            Node(chip)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((22f, 28f))
                .IsSelectableV(true)
                .CursorF(() => CursorShape.Hand)
                .FontV(style.Fonts.Glyph)
                .FontSizeV(12)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextV("x")
                .TooltipV("Remove this binding.")
                .OnClickF(onRemove);
        }
    }

    /// <summary>Adds a glyph-aware controller badge (icon or colored text) with click-to-rebind and right-click options.</summary>
    public void AddPadGlyphChip(
        EntMut parent, InputBinding binding, string fallbackLabel, Action onClick, Action onOptions)
    {
        var visual = ResolvePadChipVisual(binding, fallbackLabel);
        Node(parent, out var badge)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .AlignmentV(Alignment.Vertical)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .ColorV(visual.Fill)
            .TooltipV("Click to rebind. Right-click for binding options.")
            .OnClickF(onClick)
            .OnSecondaryClickF(onOptions);
        ArenaRetroStyle.AddSolidBorder(badge, ArenaRetroPalette.Black, 2f);

        if (visual.Icon != null)
        {
            badge.Mutate().SizeV((32f, 28f));
            Node(badge).AlignmentV(Alignment.Center).SizeRelativeV(Vec2.Zero).SizeV((16f, 16f)).TextureV(visual.Icon);
            return;
        }

        badge.Mutate()
            .SizeTextRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .FontV(style.Fonts.Glyph)
            .FontSizeV(13)
            .TextPaddingV((10f, 0f, 10f, 0f))
            .TextAlignmentV(Alignment.Center)
            .TextColorV(visual.TextColor)
            .TextV(visual.Text);
    }

    /// <summary>Adds a small '+' add-binding stone button.</summary>
    public void AddPlusChip(EntMut parent, string tooltip, Action onClick)
    {
        Node(parent, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((28f, 28f))
            .AlignmentV(Alignment.Vertical)
            .TextV("+")
            .TooltipV(tooltip)
            .OnClickF(onClick);
        style.StoneButton(btn, 5, () => false, false);
        btn.Mutate().FontSizeV(15);
    }

    /// <summary>Adds a labeled horizontal draggable slider row (<c>-</c> | click/drag fill bar | <c>+</c>).</summary>
    public void AddSliderRow(
        EntMut parent,
        string label,
        float labelWidth,
        Func<float> getFraction,
        Action<float> setFraction,
        Func<string> valueText,
        Action onDec,
        Action onInc,
        string tooltip)
    {
        Node(parent, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f)
            .TooltipV(tooltip);
        {
            Node(row)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((labelWidth, 38f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(14)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.GoldText)
                .TextV(label);

            AddStepBtn(row, "-", 36f, 38f, 0, onDec);
            AddSliderTrack(row, 15, getFraction, setFraction, valueText);
            AddStepBtn(row, "+", 36f, 38f, 1, onInc);
        }
    }

    /// <summary>Adds a compact labeled draggable slider for dense tuning cards (deadzones and look curve).</summary>
    public void AddCompactSlider(
        EntMut parent,
        string label,
        Func<float> getFraction,
        Action<float> setFraction,
        Func<string> valueText,
        Action onDec,
        Action onInc)
    {
        Node(parent).SizeRelativeV((1f, 0f)).SizeV((0f, 16f)).FontV(style.Fonts.Heading).FontSizeV(12)
            .TextColorV(ArenaRetroPalette.MutedGold).TextV(label);

        Node(parent, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(4f);
        {
            AddStepBtn(row, "-", 28f, 28f, 0, onDec);
            AddSliderTrack(row, 13, getFraction, setFraction, valueText);
            AddStepBtn(row, "+", 28f, 28f, 1, onInc);
        }
    }

    /// <summary>Adds a labeled binary OFF / ON toggle row using gold active tabs.</summary>
    public void AddToggleRow(
        EntMut parent, string label, float labelWidth, Func<bool> get, Action<bool> set, string tooltip)
    {
        Node(parent, out var row)
            .SizeRelativeV((1f, 0f)).SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(8f)
            .TooltipV(tooltip);
        {
            Node(row).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((labelWidth, 38f))
                .FontV(style.Fonts.Heading).FontSizeV(14).TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.GoldText).TextV(label);
            AddChoiceBtn(row, "OFF", 0, () => !get(), () => set(false));
            AddChoiceBtn(row, "ON", 1, get, () => set(true));
        }
    }

    /// <summary>Adds one weighted retro choice tab button inside a horizontal row.</summary>
    public void AddChoiceBtn(EntMut row, string label, int stagger, Func<bool> active, Action onClick)
    {
        Node(row, out var btn)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextV(label)
            .OnClickF(onClick);
        style.RetroTab(btn, stagger, active);
        btn.Mutate().FontSizeV(14);
    }

    private void AddSliderTrack(
        EntMut row, int fontSize, Func<float> getFraction, Action<float> setFraction, Func<string> valueText)
    {
        Node(row, out var track)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .OnPressF(() => ApplySliderDrag(track, setFraction))
            .OnUpdateF(() =>
            {
                if (track.IsPressedR)
                    ApplySliderDrag(track, setFraction);
            });
        ArenaRetroStyle.AddReactiveSolidBorder(
            track, () => track.IsHoveredR || track.IsPressedR ? ArenaRetroPalette.FocusGoldLight : ArenaRetroPalette.SlotGoldBorder, 2f);
        {
            Node(track)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Left | Alignment.Vertical)
                .OffsetV((2f, 0f))
                .SizeRelativeF(() => (Math.Clamp(getFraction(), 0f, 1f), 0.84f))
                .SizeV((-4f, 0f))
                .ColorV(SliderFillColor);

            Node(track)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Left | Alignment.Vertical)
                .OffsetF(() => (2f + MathF.Round(Math.Clamp(getFraction(), 0f, 1f) * Math.Max(0f, track.SizeR.X - 7f)), 0f))
                .SizeRelativeV((0f, 0.86f))
                .SizeV((3f, 0f))
                .ColorV(SliderHandleColor);

            Node(track)
                .IsFloatingV(true)
                .SizeRelativeV((1f, 1f))
                .FontV(style.Fonts.Mono)
                .FontSizeV(fontSize)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((1f, 1f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => valueText());
        }
    }

    private void ApplySliderDrag(EntMut track, Action<float> setFraction)
    {
        var innerW = Math.Max(1f, track.SizeR.X - 6f);
        var frac = Math.Clamp((ui.Mouse.Position.X - (track.PositionR.X + 3f)) / innerW, 0f, 1f);
        setFraction(frac);
    }

    private void AddStepBtn(EntMut row, string text, float width, float height, int stagger, Action onClick)
    {
        Node(row, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, height))
            .TextV(text)
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, false);
        btn.Mutate().FontSizeV(height <= 30f ? 14 : 17);
    }

    private GamepadBadgeVisual ResolvePadChipVisual(InputBinding binding, string fallbackLabel)
    {
        var glyphStyle = style.ActiveGlyphStyle;

        if (binding.Kind == InputBindingKind.Single
            && binding.Primary.Source == InputSourceKind.GamepadButton
            && binding.Primary.ChordButton == GamepadButtons.None
            && binding.Primary.ChordTriggers == GamepadTriggerMask.None)
        {
            var btn = (GamepadButtons)binding.Primary.Code;

            if (btn is GamepadButtons.A or GamepadButtons.B or GamepadButtons.X or GamepadButtons.Y)
                return style.GamepadGlyphs.ResolveFaceButton(btn, glyphStyle);
        }

        if (glyphStyle == GamepadGlyphStyle.Generic)
            fallbackLabel = FormatGenericLabel(fallbackLabel);

        return new(null, fallbackLabel, ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText);
    }

    private static string FormatGenericLabel(string label) =>
        label.Replace("LB", "L1", StringComparison.Ordinal)
            .Replace("RB", "R1", StringComparison.Ordinal)
            .Replace("LT", "L2", StringComparison.Ordinal)
            .Replace("RT", "R2", StringComparison.Ordinal)
            .Replace("Back", "Select", StringComparison.Ordinal);
}
