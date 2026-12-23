namespace ArenaRE;

/// <summary>Builds the press-to-bind capture, conflict resolution, and reset-defaults modals for Modern Controls.</summary>
[App]
public class ModernControlsModalsView(ArenaRetroStyle style, ModernControlsData data)
{
    /// <summary>Mounts the capture, conflict, and reset confirmation overlays under <paramref name="dim"/>.</summary>
    public void BuildAll(EntMut dim)
    {
        BuildCaptureModal(dim);
        BuildConflictModal(dim);
        BuildResetConfirmModal(dim);
    }

    private void BuildCaptureModal(EntMut dim)
    {
        Node(dim, out var over)
            .IsFloatingV(true).IsDisabledF(() => !data.IsCapturing)
            .SizeRelativeV((1f, 1f)).ColorV(ArenaRetroPalette.ModalDim);
        Node(over, out var box)
            .IsFloatingV(true).AlignmentV(Alignment.Center).SizeRelativeV(Vec2.Zero).SizeV((520f, 210f))
            .PaddingV((24f, 20f, 24f, 18f)).InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight).InnerSpacingV(14f);
        style.GranitePanel(box, addRivets: true);
        Node(box).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 30f))
            .FontV(style.Fonts.Heading).FontSizeV(20).TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.BrightGold).TextF(() => data.CaptureTitle);
        Node(box).SizeRelativeV((1f, 0f)).SizeWeightV(1f).FontV(style.Fonts.Body).FontSizeV(20)
            .TextAlignmentV(Alignment.Center).TextColorV(ArenaRetroPalette.FocusText).TextF(() => data.CapturePrompt);
        Node(box, out var cancel).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 42f))
            .TextF(() => data.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]").OnClickF(data.CancelRebind);
        style.StoneButton(cancel, 0, () => false, isDanger: false);
    }

    private void BuildConflictModal(EntMut dim)
    {
        Node(dim, out var over)
            .IsFloatingV(true).IsDisabledF(() => !data.HasConflict)
            .SizeRelativeV((1f, 1f)).ColorV(ArenaRetroPalette.ModalDim);
        Node(over, out var box)
            .IsFloatingV(true).AlignmentV(Alignment.Center).SizeRelativeV(Vec2.Zero).SizeV((576f, 264f))
            .PaddingV((28f, 24f, 28f, 22f)).InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight).InnerSpacingV(14f);
        style.OrnateMarbleWindow(box, tealVariant: false);
        Node(box).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 28f))
            .FontV(style.Fonts.Heading).FontSizeV(20).TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.BrightGold).TextV("BINDING CONFLICT");
        Node(box).SizeRelativeV((1f, 0f)).SizeWeightV(1f).TextWrapV(true).FontV(style.Fonts.Body).FontSizeV(18)
            .TextAlignmentV(Alignment.Center).TextColorV(ArenaRetroPalette.FocusText).TextF(() => data.ConflictBody);
        Node(box, out var btns).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 42f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(8f);
        AddConflictBtn(btns, "REPLACE", 0);
        AddConflictBtn(btns, "SWAP", 1);
        AddConflictBtn(btns, "KEEP BOTH", 2);
        AddConflictBtn(btns, "CANCEL", 3);
    }

    private void BuildResetConfirmModal(EntMut dim)
    {
        Node(dim, out var over)
            .IsFloatingV(true).IsDisabledF(() => !data.ConfirmResetOpen)
            .SizeRelativeV((1f, 1f)).ColorV(ArenaRetroPalette.ModalDim);
        Node(over, out var box)
            .IsFloatingV(true).AlignmentV(Alignment.Center).SizeRelativeV(Vec2.Zero).SizeV((500f, 210f))
            .PaddingV((24f, 20f, 24f, 18f)).InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight).InnerSpacingV(12f);
        style.OrnateMarbleWindow(box, tealVariant: false);
        Node(box).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 28f))
            .FontV(style.Fonts.Heading).FontSizeV(20).TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.BrightGold).TextV("RESET CONTROLS?");
        Node(box).SizeRelativeV((1f, 0f)).SizeWeightV(1f).TextWrapV(true).FontV(style.Fonts.Body).FontSizeV(18)
            .TextAlignmentV(Alignment.Center).TextColorV(ArenaRetroPalette.FocusText)
            .TextF(() => data.IsModernScheme
                ? "Restore factory default Modern Controls bindings?"
                : "Restore factory default Classic Controls bindings?");
        Node(box, out var btns).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 42f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(12f);
        Node(btns, out var yes).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
            .TextF(() => data.IsGamepadActive ? "RESET (A)" : "RESET [Enter]").OnClickF(() => data.ConfirmResetDefaults(true));
        style.StoneButton(yes, 0, () => true, isDanger: true);
        Node(btns, out var no).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
            .TextF(() => data.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]").OnClickF(() => data.ConfirmResetDefaults(false));
        style.StoneButton(no, 1, () => false, isDanger: false);
    }

    private void AddConflictBtn(EntMut row, string label, int option)
    {
        Node(row, out var btn).SizeRelativeV((0f, 1f)).SizeWeightV(1f).TextV(label).OnClickF(() => data.ResolveConflict(option));
        style.StoneButton(btn, option, () => data.ConflictOption == option, isDanger: false);
        btn.Mutate().FontSizeV(14);
    }
}
