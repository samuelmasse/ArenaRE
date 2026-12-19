namespace ArenaRE;

/// <summary>
/// Retro-2D Modern NPC Dialogue overlay framed over the unobstructed 100%-height live 3D street:
/// bottom-left veined dark-indigo marble speaker box and bottom-right stacked choice slab.
/// </summary>
[App]
public class ModernNpcTalkView(ArenaRetroStyle style, ModernNpcTalkData data)
{
    /// <summary>Refreshes speaker text, choices, and polls Modern controls.</summary>
    public void Update(NpcTalkState talk) => data.Update(talk);

    /// <summary>Clears transient dialogue state when returning to gameplay.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern NPC Dialogue overlay under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .SizeRelativeV((1f, 1f))
            .InnerSizingV(InnerSizing.None);
        {
            BuildSpeakerBox(root);
            BuildChoicesBox(root);
        }

        return root;
    }

    private void BuildSpeakerBox(EntMut root)
    {
        Node(root, out var box)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Left)
            .OffsetV((24f, -22f))
            .SizeRelativeV((0.55f, 0f))
            .SizeV((0f, 246f))
            .PaddingV((22f, 16f, 22f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(10f);
        style.MarbleSlab(box);
        {
            Node(box)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 30f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(22)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.SpeakerName);

            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(20)
                .TextAlignmentV(Alignment.Left | Alignment.Top)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.DialogueBody);
        }
    }

    private void BuildChoicesBox(EntMut root)
    {
        Node(root, out var box)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Right)
            .OffsetV((-24f, -22f))
            .SizeRelativeV((0.39f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((18f, 14f, 18f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(8f);
        style.MarbleSlab(box);
        {
            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.MenuTitle);

            for (var i = 0; i < ModernNpcTalkData.MaxVisibleChoices; i++)
            {
                var slot = i;
                Node(box, out var row)
                    .IsDisabledF(() => slot >= data.VisibleCount)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 40f))
                    .TextPaddingV((14f, 0f, 14f, 0f))
                    .TextF(() => data.GetChoiceLabel(slot))
                    .OnClickF(() => data.ActivateSlot(slot));
                style.MarbleRow(row, slot, () => data.SelectedSlot == slot);
            }

            BuildFooterStrip(box);
        }
    }

    private void BuildFooterStrip(EntMut box)
    {
        Node(box, out var strip)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 34f))
            .PaddingV((10f, 4f, 10f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(14f);
        style.GranitePanel(strip, addRivets: false);
        {
            Node(strip, out var kbm)
                .IsDisabledF(() => data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(14f);
            {
                style.AddKeycapPrompt(kbm, "Enter", "Ask / Select");
                style.AddKeycapPrompt(kbm, "Esc", "Back / Leave");
            }

            Node(strip, out var pad)
                .IsDisabledF(() => !data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(14f);
            {
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Ask");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Leave");
            }
        }
    }
}
