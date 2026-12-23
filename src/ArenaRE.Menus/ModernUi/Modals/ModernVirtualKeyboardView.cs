namespace ArenaRE;

/// <summary>
/// Retro 1994 chiseled-stone on-screen virtual keyboard docked cleanly at bottom-center
/// over any active Modern UI text prompt when using a controller (or toggled manually).
/// </summary>
[App]
public class ModernVirtualKeyboardView(
    ArenaRetroStyle style,
    ArenaRetroFonts fonts,
    ModernVirtualKeyboardData data,
    ModernTextInputBinder binder)
{
    private const float PanelWidth = 840f;
    private const float PanelHeight = 326f;

    /// <summary>Gets whether the virtual keyboard is currently open.</summary>
    public bool IsOpen => data.IsOpen;

    /// <summary>Resolves any active text prompt on <paramref name="current"/> and polls virtual keyboard controls.</summary>
    public bool UpdateForState(State? current, bool pollInput)
    {
        var hasTarget = binder.TryResolve(current, out var target);
        return data.Update(hasTarget, in target, pollInput);
    }

    /// <summary>Creates the floating virtual keyboard root node.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .IsFloatingV(true)
            .SizeRelativeV((1f, 1f));
        BuildPanel(root);
        return root;
    }

    /// <summary>Resets cached virtual keyboard state on unmount.</summary>
    public void Reset() => data.Close();

    private void BuildPanel(EntMut root)
    {
        Node(root, out var card)
            .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
            .OffsetV((0f, -14f))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((PanelWidth, PanelHeight))
            .PaddingV((20f, 14f, 20f, 12f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(6f);
        style.GranitePanel(card, true);

        BuildHeaderRow(card);
        BuildPreviewBox(card);

        for (var r = 0; r < ModernVirtualKeyboardData.CharRows; r++)
            BuildCharRow(card, r);

        BuildActionRow(card);
        BuildFooterRow(card);
    }

    private void BuildHeaderRow(EntMut card)
    {
        Node(card, out var header)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 26f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);

        Node(header)
            .SizeRelativeV((1f, 1f))
            .FontV(fonts.Heading)
            .FontSizeV(17)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.BrightGold)
            .TextShadowOffsetV((2f, 2f))
            .TextShadowColorV(ArenaRetroPalette.Black)
            .TextF(() => data.Title);

        Node(header, out var randBtn)
            .IsDisabledF(() => !data.HasRandomize)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((136f, 26f))
            .OnClickF(data.PressRandomize)
            .TextV("RANDOM NAME");
        style.StoneButton(randBtn, 70, () => false, false);
        randBtn.Mutate().FontSizeV(13);
    }

    private void BuildPreviewBox(EntMut card)
    {
        Node(card, out var box)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 34f))
            .FontV(fonts.Body)
            .FontSizeV(20)
            .TextPaddingV((12f, 0f, 12f, 0f))
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.FocusText)
            .TextShadowOffsetV((2f, 2f))
            .TextShadowColorV(ArenaRetroPalette.Black)
            .TextF(() => data.PreviewText);
        style.GoldFramedBox(box, () => false);
    }

    private void BuildCharRow(EntMut card, int row)
    {
        Node(card, out var line)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(5f);

        for (var col = 0; col < ModernVirtualKeyboardData.CharCols; col++)
        {
            var r = row;
            var c = col;
            Node(line, out var key)
                .SizeRelativeV((1f, 1f))
                .OnClickF(() => data.PressChar(r, c))
                .TextF(() => data.GetCharLabel(r, c));
            style.StoneButton(key, r * 11 + c, () => data.FocusRow == r && data.FocusCol == c, false);
            key.Mutate().FontSizeV(17);
        }
    }

    private void BuildActionRow(EntMut card)
    {
        Node(card, out var line)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f);

        for (var col = 0; col < ModernVirtualKeyboardData.ActionCols; col++)
        {
            var c = col;
            var weight = c == 1 ? 1.8f : (c is 4 or 5 ? 1.3f : 1f);
            var isDanger = c == 5;
            Node(line, out var btn)
                .SizeWeightV(weight)
                .SizeRelativeV((1f, 1f))
                .OnClickF(() => data.PressAction(c))
                .TextF(() => data.GetActionLabel(c));
            style.StoneButton(
                btn,
                50 + c,
                () => data.FocusRow == ModernVirtualKeyboardData.CharRows && data.FocusCol == c,
                isDanger);
            btn.Mutate().FontSizeV(15);
        }
    }

    private void BuildFooterRow(EntMut card)
    {
        Node(card, out var strip)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 26f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);

        style.AddGamepadPrompt(strip, "A", ArenaRetroPalette.PadAGreen, ArenaRetroPalette.FocusText, "Type");
        style.AddGamepadPrompt(strip, "X", ArenaRetroPalette.PadXBlue, ArenaRetroPalette.FocusText, "Backspace");
        Node(strip, out var yRandom).IsDisabledF(() => !data.HasRandomize)
            .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeInnerSumRelativeV((1f, 0f)).SizeV((0f, 26f));
        style.AddGamepadPrompt(yRandom, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk, "Random");
        Node(strip, out var ySpace).IsDisabledF(() => data.HasRandomize)
            .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeInnerSumRelativeV((1f, 0f)).SizeV((0f, 26f));
        style.AddGamepadPrompt(ySpace, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk, "Space");
        style.AddGamepadPrompt(strip, "Start", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Done");
        style.AddGamepadPrompt(strip, "B", ArenaRetroPalette.PadBRed, ArenaRetroPalette.FocusText, "Cancel");
    }
}
