namespace ArenaRE;

/// <summary>Builds the press-to-bind capture, conflict resolution, and reset-defaults modals for Modern Controls.</summary>
[App]
public class AppModernControlsModalsView(ArenaRetroStyle style, AppModernControlsData data)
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
        var box = BuildDialogFrame(dim, () => !data.IsCapturing, (540f, 224f), false,
            () => AppModernControlsCatalog.FormatCaptureTitle(data.Menu), GetCapturePromptText);
        var btns = AddButtonRow(box, 40f, 10f);
        AddDialogBtn(btns, () => "+ PICK FROM CATALOG", 1, false, false,
            () => data.Modals.OpenCatalogFromCapture(data.IsControllerScreen),
            "Choose uncapturable keys (Esc, PrintScreen, Pad.Guide, Joy.*) directly.");
        AddDialogBtn(btns, () => data.IsGamepadHintActive
            ? $"CANCEL ({AppGamepadGlyphs.FormatBackToken(style.ActiveGlyphStyle)})"
            : "CANCEL [Esc]", 0, false, false,
            data.Menu.CancelRebind, string.Empty);
    }

    private void BuildConflictModal(EntMut dim)
    {
        var box = BuildDialogFrame(dim, () => !data.HasConflict, (584f, 264f), true,
            () => "BINDING CONFLICT", () => AppModernControlsCatalog.FormatConflictBody(data.Menu));
        var btns = AddButtonRow(box, 42f, 8f);
        AddConflictBtn(btns, "REPLACE", 0);
        AddConflictBtn(btns, "SWAP", 1);
        AddConflictBtn(btns, "KEEP BOTH", 2);
        AddConflictBtn(btns, "CANCEL", 3);
    }

    private void BuildResetConfirmModal(EntMut dim)
    {
        var box = BuildDialogFrame(dim, () => data.Modals.ConfirmResetKind == AppModernControlsResetKind.None,
            (512f, 214f), true, () => "RESET TO DEFAULTS?", GetResetMessage);
        var btns = AddButtonRow(box, 42f, 12f);
        AddDialogBtn(btns, () => data.IsGamepadHintActive
            ? $"RESET ({AppGamepadGlyphs.FormatConfirmToken(style.ActiveGlyphStyle)})"
            : "RESET [Enter]", 0, true, true,
            () => data.Modals.ConfirmReset(true, data.IsModernProfile), string.Empty);
        AddDialogBtn(btns, () => data.IsGamepadHintActive
            ? $"CANCEL ({AppGamepadGlyphs.FormatBackToken(style.ActiveGlyphStyle)})"
            : "CANCEL [Esc]", 1, false, false,
            () => data.Modals.ConfirmReset(false, data.IsModernProfile), string.Empty);
    }

    private EntMut BuildDialogFrame(
        EntMut dim,
        Func<bool> isDisabled,
        Vec2 size,
        bool ornate,
        Func<string> title,
        Func<string> message)
    {
        Node(dim, out var over)
            .IsFloatingV(true)
            .IsDisabledF(isDisabled)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        Node(over, out var box)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV(size)
            .PaddingV((24f, 24f, 24f, 20f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(12f);

        if (ornate) style.OrnateMarbleWindow(box, false);
        else style.GranitePanel(box, true);

        Node(box)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .FontV(style.Fonts.Heading)
            .FontSizeV(19)
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.BrightGold)
            .TextF(() => title());

        Node(box)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .TextWrapV(true)
            .FontV(style.Fonts.Body)
            .FontSizeV(18)
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.FocusText)
            .TextF(() => message());
        return box;
    }

    private static EntMut AddButtonRow(EntMut box, float height, float spacing)
    {
        Node(box, out var btns)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, height))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(spacing);
        return btns;
    }

    private void AddDialogBtn(
        EntMut row, Func<string> label, int stagger, bool primaryFocus, bool danger, Action onClick, string tooltip)
    {
        Node(row, out var btn)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextF(() => label())
            .OnClickF(onClick);

        if (tooltip.Length > 0)
            btn.Mutate().TooltipV(tooltip);

        style.StoneButton(btn, stagger, () => primaryFocus, danger);
        btn.Mutate().FontSizeV(14);
    }

    private void AddConflictBtn(EntMut row, string label, int option)
    {
        Node(row, out var btn)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextV(label)
            .OnClickF(() => data.Modals.ResolveConflict(option));
        style.StoneButton(btn, option, () => data.Modals.ConflictOption == option, false);
        btn.Mutate().FontSizeV(14);
    }

    private string GetCapturePromptText()
    {
        var live = data.Menu.LiveCaptureLabel;

        if (live.Length > 0)
            return live;

        return data.IsControllerScreen
            ? "Press any controller button, trigger, or stick... (Back/Esc to cancel)"
            : "Press any key, mouse button, or scroll... (Esc to cancel)";
    }

    private string GetResetMessage() => data.Modals.ConfirmResetKind switch
    {
        AppModernControlsResetKind.KbmBindings => data.IsModernProfile
            ? "Restore factory default Modern Controls keybindings?"
            : "Restore factory default Classic Controls keybindings?",
        AppModernControlsResetKind.ControllerBindings => "Restore factory default Controller button and stick bindings?",
        AppModernControlsResetKind.KbmSettings => "Restore default Mouse sensitivity and invert settings?",
        AppModernControlsResetKind.KbmAdvanced => "Restore default split Mouse sensitivity and key timing settings?",
        AppModernControlsResetKind.ControllerSettings => "Restore default Controller sensitivity, invert, and prompt settings?",
        AppModernControlsResetKind.ControllerAdvanced => "Restore default Controller deadzones, triggers, curves, and timing?",
        _ => string.Empty,
    };
}
