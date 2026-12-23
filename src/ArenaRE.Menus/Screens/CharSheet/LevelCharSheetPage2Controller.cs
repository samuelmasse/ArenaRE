namespace ArenaRE;

/// <summary>Handles Character Sheet Page 2 equipment/spell list input, popups, and drop confirmation dialogs.</summary>
[Level]
public class LevelCharSheetPage2Controller(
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

    /// <summary>Gets whether the Page 2 spellbook parchment viewer or a modal pixel dissolve is active.</summary>
    public bool IsTransitioning => spellbook.IsDissolving;

    /// <summary>Gets whether the full-screen <c>CHARSPEL.IMG</c> spellbook parchment viewer is open.</summary>
    public bool IsSpellbookOpen => spellbook.IsOpen;

    /// <summary>Gets whether inline spell renaming is active on <c>CHARSPEL.IMG</c>.</summary>
    public bool IsSpellRenameActive => spellbook.IsRenaming;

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

    /// <summary>Writes wall-plane loot flats for newly dropped piles when closing the Character Sheet.</summary>
    public int MarkDroppedPilesOnMap() => actions.MarkDroppedPilesOnMap();

    /// <summary>Resets spellbook viewer and modal dissolve state on screen load/unload.</summary>
    public void ResetSubscreenState()
    {
        confirmCursorWarp = default;
        panelAwaitingDismiss = false;
        hideCursorForPanel = false;
        spellbook.Reset();
    }

    /// <summary>Advances any active Page 2 modal pixel dissolve; returns true while dissolving.</summary>
    public bool UpdateDissolve(double delta) => spellbook.UpdateDissolve(delta);

    /// <summary>Polls controls on the active <c>CHARSPEL.IMG</c> spellbook parchment screen.</summary>
    public void UpdateSpellbook(CharSheetRuntime runtime, bool clicked, bool rightClicked) =>
        spellbook.UpdateSpellPage(runtime, clicked, rightClicked);

    /// <summary>Renders active dissolves, spell-page transitions, or the <c>CHARSPEL.IMG</c> parchment when active.</summary>
    public bool TryRenderSubscreen(ClassicFramebuffer screen, ClassicPaletteFade fade, Vec2i cursorPos, bool drawCursor) =>
        spellbook.TryRender(screen, fade, cursorPos, drawCursor);

    /// <summary>Dissolves the active Page 2 modal message box out to the clean Page 2 backdrop.</summary>
    public void DismissModalWithDissolve(CharSheetRuntime runtime, Action renderWithModal, Action renderWithoutModal) =>
        spellbook.StartModalDissolveOut(
            renderWithModal,
            renderWithoutModal,
            () =>
            {
                runtime.Modal.ModalMessage = null;
                runtime.Modal.ModalTextColor = 0;
            });
    /// <summary>Rebuilds the quest and Staff of Chaos lines for <paramref name="runtime"/>.</summary>
    public void RebuildQuestLines(CharSheetRuntime runtime) => actions.RebuildQuestLines(runtime.QuestLines);

    /// <summary>Builds the Quest &amp; Staff of Chaos summary text.</summary>
    public string BuildQuestProgressText() => actions.BuildQuestStaffProgressText();

    /// <summary>Activates (equips/selects) row <paramref name="row"/> for Modern UI.</summary>
    public void ModernActivateRow(CharSheetRuntime runtime, bool showSpells, int row)
    {
        runtime.Page.ShowSpells = showSpells;
        runtime.Page.SelectedRow = row;
        ApplyFeedback(runtime, actions.ActivateRow(showSpells, row));
    }

    /// <summary>Uses inventory item <paramref name="row"/> for Modern UI.</summary>
    public void ModernUseRow(CharSheetRuntime runtime, int row, Action<int> onOghmaBonus)
    {
        runtime.Page.ShowSpells = false;
        runtime.Page.SelectedRow = row;
        HandleUseSelectedItem(runtime, onOghmaBonus);
    }

    /// <summary>Requests floor drop for inventory item <paramref name="row"/> for Modern UI.</summary>
    public void ModernRequestDropRow(CharSheetRuntime runtime, int row)
    {
        runtime.Page.ShowSpells = false;
        runtime.Page.SelectedRow = row;
        HandleRequestDropSelectedItem(runtime);
    }

    /// <summary>Inspects row <paramref name="row"/> and returns its modal description text.</summary>
    public string? ModernInspectRow(CharSheetRuntime runtime, bool showSpells, int row) =>
        actions.InspectRow(showSpells, row, runtime.QuestLines);

    /// <summary>Commits or cancels the pending floor drop confirmation dialog for Modern UI.</summary>
    public void ModernConfirmDrop(CharSheetRuntime runtime, bool confirm)
    {
        if (confirm && runtime.Modal.PendingDropSlot >= 0)
        {
            actions.CommitPendingDrop(runtime.Modal.PendingDropSlot, runtime.Modal.PendingDropWillBeLost);
            ClampSelectionAndScroll(runtime, GetTotalRowCount(runtime));
            runtime.PanelLines.Clear();
        }

        runtime.Modal.ConfirmPrompt = null;
        runtime.Modal.PendingDropSlot = -1;
    }

    /// <summary>Transitions from Page 1 into Page 2 after the classic 3-retrace hold.</summary>
    public void EnterPage2(CharSheetRuntime runtime)
    {
        runtime.Page.HideCursorDuringHold = false;

        if (host.IsModernUiActive)
        {
            ApplyEnterPage2(runtime);
            return;
        }

        runtime.Fade.StartFullHold(ClassicPaletteFade.FastFadeRetraces, () => ApplyEnterPage2(runtime));
    }

    private void ApplyEnterPage2(CharSheetRuntime runtime)
    {
        session.State.Flags.CharSheetPointsOffered = false;
        session.Player.Pack.SortInventory();
        actions.RebuildQuestLines(runtime.QuestLines);
        runtime.Page.Page = 1;
        runtime.Page.VisitedEquipmentPage = true;
        runtime.Page.ReturnedFromSpellbook = false;
        runtime.Page.SelectedRow = 0;
        runtime.Page.Scroll = 0;
        runtime.PanelLines.Clear();
    }

    /// <summary>Processes Page 2 clicks, hotkeys, scrolling, item usage, and drop prompts.</summary>
    public void UpdatePage2(
        CharSheetRuntime runtime,
        bool clicked,
        bool rightClicked,
        Action<int> onOghmaBonus,
        Action renderWithCursor,
        Action renderWithoutCursor)
    {
        var controls = host.Controls;

        if (panelAwaitingDismiss)
        {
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

            return;
        }

        var donePressed = controls.MenuCancel.WasPressed
            || controls.MenuTab.WasPressed
            || (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P2DoneRect, runtime.CursorPos));

        if (donePressed)
        {
            runtime.Page.Page = 0;
            runtime.Page.ReturnedFromSpellbook = false;
            runtime.PanelLines.Clear();
            runtime.Page.HideCursorDuringHold = true;
            runtime.Fade.StartFullHold(ClassicPaletteFade.FastFadeRetraces, () => runtime.Page.HideCursorDuringHold = false);
            return;
        }

        if (rightClicked)
        {
            HandleRightClick(runtime);
            return;
        }

        var toggleSpells = host.Keyboard.IsKeyPressed(Keys.S)
            || (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P2SpellbookRect, runtime.CursorPos));

        if (toggleSpells)
        {
            ToggleEquipSpellsMode(runtime, renderWithCursor, renderWithoutCursor);
            return;
        }

        var openQuests = host.Keyboard.IsKeyPressed(Keys.Q)
            || (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P2QuestsRect, runtime.CursorPos));

        if (openQuests)
        {
            runtime.Modal.ModalMessage = actions.BuildQuestStaffProgressText();
            runtime.Modal.ModalTextColor = 0;
            return;
        }

        UpdateListAndActions(runtime, clicked, onOghmaBonus, renderWithCursor);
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
            if (!host.IsModernUiActive && rects.Length >= 2)
            {
                confirmCursorWarp = (confirmCursorWarp.OpenedPos, effectiveCursor, host.CursorPosition, true);
                runtime.CursorPos = effectiveCursor;
            }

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
                        ClampScrollOnly(runtime, GetTotalRowCount(runtime));

                    runtime.PanelLines.Clear();
                    runtime.Modal.ConfirmPrompt = null;
                    runtime.Modal.PendingDropSlot = -1;
                });
            return;
        }

        if (controls.MenuNo.WasPressed || controls.MenuCancel.WasPressed || rightClicked || noClicked)
        {
            if (!host.IsModernUiActive && rects.Length >= 2)
            {
                confirmCursorWarp = (confirmCursorWarp.OpenedPos, effectiveCursor, host.CursorPosition, true);
                runtime.CursorPos = effectiveCursor;
            }

            spellbook.StartModalDissolveOut(
                renderWithConfirm,
                renderWithoutConfirmNoCursor,
                () =>
                {
                    runtime.Modal.ConfirmPrompt = null;
                    runtime.Modal.PendingDropSlot = -1;
                });
        }
    }

    private void HandleRightClick(CharSheetRuntime runtime)
    {
        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2ListRect, runtime.CursorPos))
        {
            var row = (runtime.CursorPos.Y - 50) / 11;
            var totalCount = GetTotalRowCount(runtime);

            if (row is >= 0 and < CharSheetLayout.VisibleListRows && runtime.Page.Scroll + row < totalCount)
            {
                var clickedRow = runtime.Page.Scroll + row;
                var changedSelection = clickedRow != runtime.Page.SelectedRow;
                runtime.Page.SelectedRow = clickedRow;

                if (runtime.Page.ShowSpells)
                {
                    runtime.Modal.ModalMessage = actions.InspectRow(true, clickedRow, runtime.QuestLines);
                    return;
                }

                var desc = actions.InspectEquipmentRow(clickedRow, runtime.QuestLines, out var isPlainColor, out var isSpecialPopup);

                if (string.IsNullOrEmpty(desc))
                    return;

                if (isSpecialPopup)
                {
                    runtime.Modal.ModalMessage = desc;
                    runtime.Modal.ModalTextColor = 0;
                    return;
                }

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

            return;
        }

        runtime.Page.Page = 0;
        runtime.PanelLines.Clear();
    }

    private void UpdateListAndActions(
        CharSheetRuntime runtime,
        bool clicked,
        Action<int> onOghmaBonus,
        Action renderWithCursor)
    {
        var count = GetTotalRowCount(runtime);
        var controls = host.Controls;

        if (host.IsModernUiActive)
            ClampScrollOnly(runtime, count);

        var stepY = controls.MenuNavigate.DigitalStep.Y;

        if (stepY < 0)
        {
            if (runtime.Page.SelectedRow < 0 && count > 0)
                runtime.Page.SelectedRow = 0;
            else if (runtime.Page.SelectedRow > 0)
                runtime.Page.SelectedRow--;

            runtime.PanelLines.Clear();
            ClampSelectionAndScroll(runtime, count);
        }
        else if (stepY > 0)
        {
            if (runtime.Page.SelectedRow < 0 && count > 0)
                runtime.Page.SelectedRow = 0;
            else if (runtime.Page.SelectedRow + 1 < count)
                runtime.Page.SelectedRow++;

            runtime.PanelLines.Clear();
            ClampSelectionAndScroll(runtime, count);
        }

        if (clicked && HandleClick(runtime, count, onOghmaBonus, renderWithCursor))
            return;

        if (host.IsModernUiActive)
            ClampScrollOnly(runtime, GetTotalRowCount(runtime));

        if (controls.MenuConfirm.WasPressed)
        {
            if (runtime.Page.ShowSpells)
                spellbook.OpenSpellPage(runtime, runtime.Page.SelectedRow, renderWithCursor);
            else ApplyFeedback(runtime, actions.ActivateRow(false, runtime.Page.SelectedRow));
        }
        else if (host.Keyboard.IsKeyPressed(Keys.U) && !runtime.Page.ShowSpells)
            HandleUseSelectedItem(runtime, onOghmaBonus);
        else if (host.Keyboard.IsKeyPressed(Keys.D) && !runtime.Page.ShowSpells)
            HandleRequestDropSelectedItem(runtime);
        else if (host.Keyboard.IsKeyPressed(Keys.I) && runtime.Page.SelectedRow >= 0)
        {
            runtime.Modal.ModalMessage = actions.InspectRow(runtime.Page.ShowSpells, runtime.Page.SelectedRow, runtime.QuestLines);
            runtime.Modal.ModalTextColor = 0;
        }
    }

    private bool HandleClick(
        CharSheetRuntime runtime,
        int count,
        Action<int> onOghmaBonus,
        Action renderWithCursor)
    {
        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2UpRect, runtime.CursorPos) && runtime.Page.Scroll > 0)
        {
            if (host.IsModernUiActive)
                runtime.Page.Scroll--;
            else
            {
                runtime.Fade.StartFullHold(
                    CharSheetLayout.EquipScrollHoldRetraces,
                    () => runtime.Page.Scroll = Math.Max(0, runtime.Page.Scroll - 1));
            }

            return true;
        }

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2DownRect, runtime.CursorPos)
            && runtime.Page.Scroll + CharSheetLayout.VisibleListRows < count)
        {
            if (host.IsModernUiActive)
                runtime.Page.Scroll++;
            else
            {
                runtime.Fade.StartFullHold(
                    CharSheetLayout.EquipScrollHoldRetraces,
                    () => runtime.Page.Scroll++);
            }

            return true;
        }

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2UseRect, runtime.CursorPos) && !runtime.Page.ShowSpells)
        {
            HandleUseSelectedItem(runtime, onOghmaBonus);
            return true;
        }

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2DropRect, runtime.CursorPos) && !runtime.Page.ShowSpells)
        {
            HandleRequestDropSelectedItem(runtime);
            return true;
        }

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2ListRect, runtime.CursorPos))
        {
            var row = (runtime.CursorPos.Y - 50) / 11;

            if (row is >= 0 and < CharSheetLayout.VisibleListRows && runtime.Page.Scroll + row < count)
            {
                var clickedRow = runtime.Page.Scroll + row;

                if (clickedRow != runtime.Page.SelectedRow)
                {
                    runtime.Page.SelectedRow = clickedRow;
                    runtime.PanelLines.Clear();
                }
                else if (runtime.Page.ShowSpells)
                {
                    spellbook.OpenSpellPage(runtime, runtime.Page.SelectedRow, renderWithCursor);
                    return true;
                }
                else ApplyFeedback(runtime, actions.ActivateRow(false, runtime.Page.SelectedRow));
            }
        }

        return false;
    }

    private void ToggleEquipSpellsMode(
        CharSheetRuntime runtime,
        Action renderWithCursor,
        Action renderWithoutCursor)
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
        runtime.Page.ReturnedFromSpellbook = false;
        runtime.Page.SelectedRow = 0;
        runtime.Page.Scroll = 0;
        runtime.PanelLines.Clear();
    }

    private void HandleUseSelectedItem(CharSheetRuntime runtime, Action<int> onOghmaBonus)
    {
        var feedback = actions.UseSelectedItem(runtime.Page.SelectedRow, out var triggeredOghma);

        if (triggeredOghma)
        {
            onOghmaBonus(CharSheetLayout.OghmaInfiniumBonusPoints);
            return;
        }

        ClampSelectionAndScroll(runtime, GetTotalRowCount(runtime));
        ApplyFeedback(runtime, feedback);
    }

    private void HandleRequestDropSelectedItem(CharSheetRuntime runtime)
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

    private void ApplyFeedback(CharSheetRuntime runtime, in CharSheetActionFeedback feedback)
    {
        runtime.PanelLines.Clear();

        if (!feedback.HasMessage)
            return;

        AppendFeedbackLine(runtime.PanelLines, feedback.Line1);
        AppendFeedbackLine(runtime.PanelLines, feedback.Line2);
        runtime.Modal.PanelFirstLineColor = feedback.FirstColor;
        runtime.Modal.PanelBodyColor = feedback.BodyColor;

        if (!host.IsModernUiActive)
        {
            panelAwaitingDismiss = true;
            hideCursorForPanel = false;
        }
    }

    private static void AppendFeedbackLine(List<string> panelLines, string? line)
    {
        if (string.IsNullOrEmpty(line))
            return;

        var parts = line.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
                panelLines.Add(parts[i]);
        }
    }

    private int GetTotalRowCount(CharSheetRuntime runtime) =>
        runtime.Page.ShowSpells
            ? session.Player.Pack.KnownSpellIds.Count
            : ItemQueryRules.CountOccupiedSlots(session.Player.Pack.Inventory) + runtime.QuestLines.Count;

    private static void ClampScrollOnly(CharSheetRuntime runtime, int count)
    {
        if (count <= 0)
        {
            runtime.Page.SelectedRow = -1;
            runtime.Page.Scroll = 0;
            return;
        }

        if (runtime.Page.SelectedRow >= count)
            runtime.Page.SelectedRow = count - 1;

        var maxScroll = Math.Max(0, count - CharSheetLayout.VisibleListRows);
        runtime.Page.Scroll = Math.Clamp(runtime.Page.Scroll, 0, maxScroll);
    }

    private static void ClampSelectionAndScroll(CharSheetRuntime runtime, int count)
    {
        if (count <= 0)
        {
            runtime.Page.SelectedRow = 0;
            runtime.Page.Scroll = 0;
            return;
        }

        runtime.Page.SelectedRow = Math.Clamp(runtime.Page.SelectedRow, 0, count - 1);

        if (runtime.Page.SelectedRow < runtime.Page.Scroll)
            runtime.Page.Scroll = runtime.Page.SelectedRow;
        else if (runtime.Page.SelectedRow >= runtime.Page.Scroll + CharSheetLayout.VisibleListRows)
            runtime.Page.Scroll = runtime.Page.SelectedRow - CharSheetLayout.VisibleListRows + 1;

        var maxScroll = Math.Max(0, count - CharSheetLayout.VisibleListRows);
        runtime.Page.Scroll = Math.Clamp(runtime.Page.Scroll, 0, maxScroll);
    }
}
