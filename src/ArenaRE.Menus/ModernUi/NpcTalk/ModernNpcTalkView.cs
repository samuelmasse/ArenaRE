namespace ArenaRE;

/// <summary>
/// Compact retro-2D Modern NPC Dialogue overlay anchored cleanly at bottom-center,
/// keeping the live 3D street, NPC, drawn weapon, and top-left HUD steady.
/// </summary>
[App]
public class ModernNpcTalkView(ArenaRetroStyle style, ModernNpcTalkData data)
{
    /// <summary>Refreshes speaker text, choices, and optionally polls Modern controls.</summary>
    public void Update(NpcTalkState talk, bool pollInput = true) => data.Update(talk, pollInput);

    /// <summary>Clears transient dialogue state when returning to gameplay.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern NPC Dialogue overlay under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .IsFloatingV(true)
            .SizeRelativeV((1f, 1f))
            .InnerSizingV(InnerSizing.None);
        {
            Node(root, out var dock)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
                .OffsetV((-56f, -16f))
                .SizeRelativeV(Vec2.Zero)
                .SizeV((892f, 0f))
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
            .SizeV((560f, 0f))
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

            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeTextRelativeV((0f, 1f))
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Left | Alignment.Top)
                .TextColorV(ArenaRetroPalette.ClassicYellow)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.DialogueBody);
        }
    }

    private void BuildChoicesBox(EntMut dock)
    {
        Node(dock, out var box)
            .AlignmentV(Alignment.Bottom)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((320f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((16f, 14f, 16f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(5f);
        style.MarbleSlab(box);
        {
            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 24f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(18)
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
                    .SizeV((0f, 36f))
                    .TextPaddingV((12f, 0f, 12f, 0f))
                    .TextF(() => data.GetChoiceLabel(slot))
                    .OnClickF(() => data.ActivateSlot(slot));
                style.MarbleRow(row, slot, () => data.SelectedSlot == slot);
                row.Mutate().FontSizeV(17);
            }

            BuildFooterStrip(box);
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
        style.GranitePanel(strip, addRivets: false);
        {
            Node(strip, out var kbm)
                .IsDisabledF(() => data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(12f);
            {
                style.AddKeycapPrompt(kbm, "Enter", "Ask");
                style.AddKeycapPrompt(kbm, "Esc", "Leave");
            }

            Node(strip, out var pad)
                .IsDisabledF(() => !data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(12f);
            {
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Ask");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Leave");
            }
        }
    }
}
