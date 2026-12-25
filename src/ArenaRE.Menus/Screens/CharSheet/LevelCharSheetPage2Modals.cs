namespace ArenaRE;

/// <summary>Manages Character Sheet Page 2 drop confirmation dialogs, right-click inspection, and lower-left panel feedback.</summary>
[Level]
public class LevelCharSheetPage2Modals(
    AppMenuHost host,
    WorldSession session,
    LevelCharSheetItemActions actions,
    LevelCharSheetRenderer renderer,
    LevelCharSheetSpellbookController spellbook)
{
    private (Vec2i OpenedPos, Vec2i OverridePos, Vec2i RawAtOverride, bool HasOverride) confirmCursorWarp;
    private bool panelAwaitingDismiss;
    private bool hideCursorForPanel;

    /// <summary>Gets whether a classic lower-left panel message hides the cursor while awaiting dismissal.</summary>
    public bool HideCursorForPanel => hideCursorForPanel;

    /// <summary>Gets the cursor position recorded when the Page 2 drop confirmation menu opened.</summary>
    public Vec2i ConfirmOpenedCursorPos => confirmCursorWarp.OpenedPos;

    /// <summary>Resolves the effective 320x200 classic cursor position, preserving post-menu warps until the pointer moves.</summary>
    public Vec2i ResolveCursorPos(Vec2i rawPos)
    {
        if (host.IsModernUiActive)
        {
            confirmCursorWarp.HasOverride = false;
            return rawPos;
        }

        if (confirmCursorWarp.HasOverride)
        {
            if (rawPos == confirmCursorWarp.RawAtOverride)
                return confirmCursorWarp.OverridePos;

            confirmCursorWarp.HasOverride = false;
        }

        return rawPos;
    }

    /// <summary>Resets confirmation cursor warp and panel dismissal state.</summary>
    public void ResetState()
    {
        confirmCursorWarp = default;
        panelAwaitingDismiss = false;
        hideCursorForPanel = false;
    }

    /// <summary>Consumes dismissal input while a classic lower-left panel message is open; returns true if handled.</summary>
    public bool TryDismissPanel(CharSheetRuntime runtime, bool clicked, bool rightClicked)
    {
        if (!panelAwaitingDismiss)
            return false;

        var controls = host.Controls;
        var dismissed = clicked
            || rightClicked
            || controls.MenuAdvance.WasPressed
            || controls.MenuConfirm.WasPressed
            || controls.MenuCancel.WasPressed;

        if (dismissed)
        {
            runtime.PanelLines.Clear();
            panelAwaitingDismiss = false;
            hideCursorForPanel = false;
        }

        return true;
    }

    /// <summary>Commits or cancels the pending floor drop confirmation dialog for Modern UI.</summary>
    public void ModernConfirmDrop(CharSheetRuntime runtime, bool confirm)
    {
        if (confirm && runtime.Modal.PendingDropSlot >= 0)
        {
            actions.CommitPendingDrop(runtime.Modal.PendingDropSlot, runtime.Modal.PendingDropWillBeLost);
            CharSheetListHelper.ClampSelectionAndScroll(ref runtime.Page, GetTotalRowCount(runtime));
            runtime.PanelLines.Clear();
        }

        runtime.Modal.ConfirmPrompt = null;
        runtime.Modal.PendingDropSlot = -1;
    }

    /// <summary>Processes Yes/No keyboard and mouse confirmation for a pending floor drop.</summary>
    public void UpdateConfirmDialog(
        CharSheetRuntime runtime,
        bool clicked,
        bool rightClicked,
        Action renderWithConfirm,
        Action renderWithoutConfirmNoCursor)
    {
        var rects = renderer.LastConfirmRects;
        var effectiveCursor = !host.IsModernUiActive && rects.Length >= 2
            ? ClassicUiBoxHelper.ClampOrWarpMenuCursor(runtime.CursorPos, confirmCursorWarp.OpenedPos, rects[0], rects[^1])
            : runtime.CursorPos;
        var yesClicked = clicked && rects.Length > 0 && AppMenuHost.ContainsInclusive(rects[0], effectiveCursor);
        var noClicked = clicked && rects.Length > 1 && AppMenuHost.ContainsInclusive(rects[1], effectiveCursor);
        var controls = host.Controls;

        if (controls.MenuYes.WasPressed || controls.MenuConfirm.WasPressed || yesClicked)
        {
            CommitDropConfirm(runtime, rects, effectiveCursor, renderWithConfirm, renderWithoutConfirmNoCursor);
            return;
        }

        if (controls.MenuNo.WasPressed || controls.MenuCancel.WasPressed || rightClicked || noClicked)
            CancelDropConfirm(runtime, rects, effectiveCursor, renderWithConfirm, renderWithoutConfirmNoCursor);
    }

    /// <summary>Inspects the right-clicked equipment, quest, or spell row, or returns to Page 1 if outside the list.</summary>
    public void HandleRightClick(CharSheetRuntime runtime, Action renderWithCursor, Action renderSpecialNoCursor)
    {
        if (!AppMenuHost.ContainsInclusive(CharSheetLayout.P2ListRect, runtime.CursorPos))
        {
            runtime.Page.Page = 0;
            runtime.PanelLines.Clear();
            return;
        }

        var clickedRow = CharSheetListHelper.HitTestListRow(runtime.CursorPos, runtime.Page.Scroll, GetTotalRowCount(runtime));

        if (clickedRow < 0)
            return;

        InspectRightClickedRow(runtime, clickedRow, renderWithCursor, renderSpecialNoCursor);
    }

    /// <summary>Toggles between equipment and spellbook list views on Page 2, showing a refusal box for non-casters.</summary>
    public void ToggleEquipSpellsMode(
        CharSheetRuntime runtime, Action renderWithCursor, Action renderWithoutCursor)
    {
        if (!actions.CanToggleSpellbook(out var notice))
        {
            spellbook.StartModalDissolveIn(
                renderWithCursor,
                () =>
                {
                    runtime.Modal.ModalMessage = notice;
                    runtime.Modal.ModalTextColor = CharSheetLayout.Page2ModalColor;
                },
                renderWithoutCursor);
            return;
        }

        runtime.Page.ShowSpells = !runtime.Page.ShowSpells;
        runtime.Page.Display.ReturnedFromSpellbook = false;
        runtime.Page.SelectedRow = 0;
        runtime.Page.Scroll = 0;
        runtime.PanelLines.Clear();
    }

    /// <summary>Validates drop eligibility and opens a Yes/No confirmation prompt or lower-left refusal notice.</summary>
    public void RequestDropSelectedItem(CharSheetRuntime runtime)
    {
        var feedback = actions.RequestDropSelectedItem(
            runtime.Page.SelectedRow,
            out var dropSlot,
            out var dropWillBeLost,
            out var confirmPrompt);

        if (dropSlot >= 0)
        {
            confirmCursorWarp = (runtime.CursorPos, default, default, false);
            runtime.Modal.PendingDropSlot = dropSlot;
            runtime.Modal.PendingDropWillBeLost = dropWillBeLost;
            runtime.Modal.ConfirmPrompt = confirmPrompt;
        }

        ApplyFeedback(runtime, feedback);
    }

    /// <summary>Populates the lower-left info panel lines from an item action result.</summary>
    public void ApplyFeedback(CharSheetRuntime runtime, in CharSheetActionFeedback feedback)
    {
        runtime.PanelLines.Clear();

        if (!feedback.HasMessage)
            return;

        CharSheetListHelper.AppendFeedbackLine(runtime.PanelLines, feedback.Line1);
        CharSheetListHelper.AppendFeedbackLine(runtime.PanelLines, feedback.Line2);
        runtime.Modal.PanelFirstLineColor = feedback.FirstColor;
        runtime.Modal.PanelBodyColor = feedback.BodyColor;

        if (!host.IsModernUiActive)
        {
            panelAwaitingDismiss = true;
            hideCursorForPanel = false;
        }
    }

    /// <summary>Returns the total count of rows visible in the active Page 2 equipment or spell list.</summary>
    public int GetTotalRowCount(CharSheetRuntime runtime) =>
        runtime.Page.ShowSpells
            ? session.Player.Pack.KnownSpellIds.Count
            : ItemQueryRules.CountOccupiedSlots(session.Player.Pack.Inventory) + runtime.QuestLines.Count;

    private void CommitDropConfirm(
        CharSheetRuntime runtime,
        Box2i[] rects,
        Vec2i effectiveCursor,
        Action renderWithConfirm,
        Action renderWithoutConfirmNoCursor)
    {
        ApplyConfirmCursorWarp(runtime, rects, effectiveCursor);
        var slot = runtime.Modal.PendingDropSlot;
        var willBeLost = runtime.Modal.PendingDropWillBeLost;
        spellbook.StartModalDissolveOut(
            renderWithConfirm,
            renderWithoutConfirmNoCursor,
            () =>
            {
                actions.CommitPendingDrop(slot, willBeLost);
                runtime.Page.SelectedRow = -1;

                if (host.IsModernUiActive)
                    CharSheetListHelper.ClampScrollOnly(ref runtime.Page, GetTotalRowCount(runtime));

                runtime.PanelLines.Clear();
                runtime.Modal.ConfirmPrompt = null;
                runtime.Modal.PendingDropSlot = -1;
            });
    }

    private void CancelDropConfirm(
        CharSheetRuntime runtime,
        Box2i[] rects,
        Vec2i effectiveCursor,
        Action renderWithConfirm,
        Action renderWithoutConfirmNoCursor)
    {
        ApplyConfirmCursorWarp(runtime, rects, effectiveCursor);
        spellbook.StartModalDissolveOut(
            renderWithConfirm,
            renderWithoutConfirmNoCursor,
            () =>
            {
                runtime.Modal.ConfirmPrompt = null;
                runtime.Modal.PendingDropSlot = -1;
            });
    }

    private void ApplyConfirmCursorWarp(CharSheetRuntime runtime, Box2i[] rects, Vec2i effectiveCursor)
    {
        if (host.IsModernUiActive || rects.Length < 2)
            return;

        confirmCursorWarp = (confirmCursorWarp.OpenedPos, effectiveCursor, host.CursorPosition, true);
        runtime.CursorPos = effectiveCursor;
    }

    private void InspectRightClickedRow(
        CharSheetRuntime runtime, int clickedRow, Action renderWithCursor, Action renderSpecialNoCursor)
    {
        var changedSelection = clickedRow != runtime.Page.SelectedRow;

        if (runtime.Page.ShowSpells)
        {
            runtime.Page.SelectedRow = clickedRow;
            runtime.Modal.ModalMessage = actions.InspectRow(true, clickedRow, runtime.QuestLines);
            return;
        }

        var desc = actions.InspectEquipmentRow(clickedRow, runtime.QuestLines, out var isPlainColor, out var isSpecialPopup);

        if (string.IsNullOrEmpty(desc))
        {
            runtime.Page.SelectedRow = clickedRow;
            return;
        }

        if (isSpecialPopup)
        {
            spellbook.StartModalDissolveIn(
                renderWithCursor,
                () =>
                {
                    runtime.Page.SelectedRow = clickedRow;
                    runtime.Modal.ModalMessage = desc;
                    runtime.Modal.ModalTextColor = CharSheetLayout.SheetTextBright;
                    runtime.Modal.ModalIsSpecialItemPopup = true;
                },
                renderSpecialNoCursor);
            return;
        }

        runtime.Page.SelectedRow = clickedRow;

        runtime.PanelLines.Clear();
        var parts = desc.Split('\r');

        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
                runtime.PanelLines.Add(parts[i]);
        }

        runtime.Modal.PanelFirstLineColor = isPlainColor ? CharSheetLayout.SheetTextBright : CharSheetLayout.SheetTextDesc;
        runtime.Modal.PanelBodyColor = CharSheetLayout.SheetTextBright;

        if (!host.IsModernUiActive)
        {
            panelAwaitingDismiss = true;
            hideCursorForPanel = changedSelection;
        }
    }
}
