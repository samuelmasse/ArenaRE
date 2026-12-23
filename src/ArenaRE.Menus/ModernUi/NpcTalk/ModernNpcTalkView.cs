namespace ArenaRE;

/// <summary>
/// Compact retro-2D Modern NPC Dialogue overlay anchored cleanly at bottom-center,
/// keeping the live 3D street, NPC, drawn weapon, and top-left HUD steady.
/// </summary>
[App]
public class ModernNpcTalkView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    ArenaRetroScrollText scrollText,
    ModernNpcTalkData data)
{
    private const float ChoiceRowHeight = 36f;
    private const float ChoiceRowSpacing = 5f;

    private readonly ModernTextScroll dialogueScroll = new();

    /// <summary>Refreshes speaker text and choices while polling Modern controls.</summary>
    public void Update(NpcTalkState talk) => data.Update(talk, true);

    /// <summary>Refreshes speaker text, choices, and optionally polls Modern controls.</summary>
    public void Update(NpcTalkState talk, bool pollInput) => data.Update(talk, pollInput);

    /// <summary>Clears transient dialogue state when returning to gameplay.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern NPC Dialogue overlay under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .IsFloatingV(true)
            .SizeRelativeV((1f, 1f))
            .InnerSizingV(InnerSizing.None)
            .IsScrollableF(() => data.CanScroll)
            .OnScrollF(wheel => data.ScrollByWheel(wheel.Y));
        {
            Node(root, out var dock)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
                .OffsetF(() => ModernResponsiveLayout.FitBottomDockOffset(root, 920f, -56f, -16f))
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitWidth(root, 920f, 0f, 32f))
                .SizeInnerSumRelativeV((0f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(12f);
            {
                BuildSpeakerBox(dock);
                BuildChoicesBox(dock);
            }
        }

        return root;
    }

    private void BuildSpeakerBox(EntMut dock)
    {
        Node(dock, out var box)
            .AlignmentV(Alignment.Bottom)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => (MathF.Floor(MathF.Max(220f, (dock.SizeR.X - 12f) * 0.61f)), 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((18f, 14f, 18f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(6f);
        style.MarbleSlab(box);
        {
            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 24f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.SpeakerName);

            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 2f))
                .ColorV(ArenaRetroPalette.FiligreeGoldRule);

            scrollText.Add(box, dialogueScroll, new(
                () => data.DialogueBody,
                style.Fonts.Body,
                19,
                () => ArenaRetroPalette.ClassicYellow,
                () => Alignment.Left | Alignment.Top,
                false,
                true,
                240f));
        }
    }

    private void BuildChoicesBox(EntMut dock)
    {
        Node(dock, out var box)
            .AlignmentV(Alignment.Bottom)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => (MathF.Floor(MathF.Max(180f, (dock.SizeR.X - 12f) * 0.39f)), 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((16f, 14f, 16f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(6f);
        style.MarbleSlab(box);
        {
            BuildChoicesHeader(box);
            BuildChoicesBody(box);
            BuildFooterStrip(box);
        }
    }

    private void BuildChoicesHeader(EntMut box)
    {
        Node(box, out var header)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 24f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f);
        {
            Node(header)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(18)
                .TextAlignmentF(() => data.CanScroll ? Alignment.Left | Alignment.Vertical : Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.MenuTitle);

            Node(header)
                .IsDisabledF(() => !data.CanScroll)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 24f))
                .FontV(style.Fonts.Body)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextShadowOffsetV((1f, 1f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.ScrollRangeLabel);
        }
    }

    private void BuildChoicesBody(EntMut box)
    {
        Node(box, out var body)
            .SizeRelativeV((1f, 0f))
            .SizeF(() => (0f, ComputeRowsHeight(data.VisibleCount)))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f);
        {
            Node(body, out var rowsCol)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(ChoiceRowSpacing);
            {
                for (var i = 0; i < ModernNpcTalkData.MaxVisibleChoices; i++)
                {
                    var slot = i;
                    Node(rowsCol, out var row)
                        .IsDisabledF(() => slot >= data.VisibleCount)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, ChoiceRowHeight))
                        .TextPaddingV((12f, 0f, 12f, 0f))
                        .TextF(() => data.GetChoiceLabel(slot))
                        .TooltipF(() => data.GetChoiceLabel(slot))
                        .OnClickF(() => data.ActivateSlot(slot));
                    style.MarbleRow(row, slot, () => data.SelectedSlot == slot);
                    row.Mutate().FontSizeV(17);
                }
            }

            scrollbar.AddVertical(body, new(
                () => data.CanScroll,
                () => data.CanScrollUp,
                () => data.CanScrollDown,
                () => data.TotalCount > 0 ? Math.Clamp((float)data.VisibleCount / data.TotalCount, 0.16f, 1f) : 1f,
                () => data.MaxScrollOffset > 0 ? (float)data.ScrollOffset / data.MaxScrollOffset : 0f,
                data.ScrollBy,
                data.SetScrollFraction), false);
        }
    }

    private void BuildFooterStrip(EntMut box)
    {
        Node(box, out var strip)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .PaddingV((8f, 2f, 8f, 2f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(12f);
        style.GranitePanel(strip, false);
        {
            BuildKbmFooter(strip);
            BuildPadFooter(strip);
        }
    }

    private void BuildKbmFooter(EntMut strip)
    {
        Node(strip, out var kbm)
            .IsDisabledF(() => data.IsGamepadActive)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(12f);
        {
            AddFooterConfirmSlot(kbm, false, true);
            AddFooterConfirmSlot(kbm, false, false);
            AddFooterBackSlot(kbm, false, true);
            AddFooterBackSlot(kbm, false, false);
        }
    }

    private void BuildPadFooter(EntMut strip)
    {
        Node(strip, out var pad)
            .IsDisabledF(() => !data.IsGamepadActive)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(12f);
        {
            AddFooterConfirmSlot(pad, true, true);
            AddFooterConfirmSlot(pad, true, false);
            AddFooterBackSlot(pad, true, true);
            AddFooterBackSlot(pad, true, false);
        }
    }

    private void AddFooterConfirmSlot(EntMut parent, bool isGamepad, bool forReply)
    {
        var label = forReply ? "Continue" : "Ask";
        Node(parent, out var slot)
            .IsDisabledF(() => data.IsTextReply != forReply)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 26f));

        if (isGamepad)
            style.AddGamepadPrompt(slot, "A", ArenaRetroPalette.PadAGreen, Vec4.One, label);
        else style.AddKeycapPrompt(slot, "Enter", label);
    }

    private void AddFooterBackSlot(EntMut parent, bool isGamepad, bool forSubmenu)
    {
        var label = forSubmenu ? "Back" : "Leave";
        Node(parent, out var slot)
            .IsDisabledF(() => data.IsInSubmenu != forSubmenu)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 26f))
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .OnClickF(data.Back);

        if (isGamepad)
            style.AddGamepadPrompt(slot, "B", ArenaRetroPalette.PadBRed, Vec4.One, label);
        else style.AddKeycapPrompt(slot, "Esc", label);
    }

    private static float ComputeRowsHeight(int visibleCount) =>
        visibleCount > 0 ? visibleCount * ChoiceRowHeight + (visibleCount - 1) * ChoiceRowSpacing : ChoiceRowHeight;
}
