namespace ArenaRE;

/// <summary>Handles Character Sheet Page 2 equipment/spell list navigation, clicks, hotkeys, and subscreen handoffs.</summary>
[Level]
public class LevelCharSheetPage2Controller(
    AppMenuHost host,
    WorldSession session,
    LevelCharSheetItemActions actions,
    LevelCharSheetSpellbookController spellbook,
    LevelCharSheetPage2Modals modals)
{
    /// <summary>Gets whether a classic lower-left panel message hides the cursor while awaiting dismissal.</summary>
    public bool HideCursorForPanel => modals.HideCursorForPanel;
    /// <summary>Gets whether the Page 2 spellbook parchment viewer or a modal pixel dissolve is active.</summary>
    public bool IsTransitioning => spellbook.IsDissolving;
    /// <summary>Gets whether the full-screen <c>CHARSPEL.IMG</c> spellbook parchment viewer is open.</summary>
    public bool IsSpellbookOpen => spellbook.IsOpen;
    /// <summary>Gets whether inline spell renaming is active on <c>CHARSPEL.IMG</c>.</summary>
    public bool IsSpellRenameActive => spellbook.IsRenaming;
    /// <summary>Gets the cursor position recorded when the Page 2 drop confirmation menu opened.</summary>
    public Vec2i ConfirmOpenedCursorPos => modals.ConfirmOpenedCursorPos;

    /// <summary>Resolves the effective 320x200 classic cursor position, preserving post-menu warps until the pointer moves.</summary>
    public Vec2i ResolveCursorPos(Vec2i rawPos) => modals.ResolveCursorPos(rawPos);

    /// <summary>Writes wall-plane loot flats for newly dropped piles when closing the Character Sheet.</summary>
    public int MarkDroppedPilesOnMap() => actions.MarkDroppedPilesOnMap();

    /// <summary>Resets spellbook viewer and modal dissolve state on screen load/unload.</summary>
    public void ResetSubscreenState()
    {
        modals.ResetState();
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
                runtime.Modal.ModalIsSpecialItemPopup = false;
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
        modals.ApplyFeedback(runtime, actions.ActivateRow(showSpells, row));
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
        modals.RequestDropSelectedItem(runtime);
    }

    /// <summary>Inspects row <paramref name="row"/> and returns its modal description text.</summary>
    public string? ModernInspectRow(CharSheetRuntime runtime, bool showSpells, int row) =>
        actions.InspectRow(showSpells, row, runtime.QuestLines);

    /// <summary>Commits or cancels the pending floor drop confirmation dialog for Modern UI.</summary>
    public void ModernConfirmDrop(CharSheetRuntime runtime, bool confirm) => modals.ModernConfirmDrop(runtime, confirm);

    /// <summary>Processes Yes/No keyboard and mouse confirmation for a pending floor drop.</summary>
    public void UpdateConfirmDialog(
        CharSheetRuntime runtime,
        bool clicked,
        bool rightClicked,
        Action renderWithConfirm,
        Action renderWithoutConfirmNoCursor) =>
        modals.UpdateConfirmDialog(runtime, clicked, rightClicked, renderWithConfirm, renderWithoutConfirmNoCursor);

    /// <summary>Transitions from Page 1 into Page 2 after the classic 3-retrace hold.</summary>
    public void EnterPage2(CharSheetRuntime runtime)
    {
        runtime.Page.Display.HideCursorDuringHold = false;

        if (host.IsModernUiActive)
        {
            ApplyEnterPage2(runtime);
            return;
        }

        runtime.Fade.StartFullHold(ClassicPaletteFade.FastFadeRetraces, () => ApplyEnterPage2(runtime));
    }

    /// <summary>Processes Page 2 clicks, hotkeys, scrolling, item usage, and drop prompts.</summary>
    public void UpdatePage2(
        CharSheetRuntime runtime,
        bool clicked,
        bool rightClicked,
        Action<int> onOghmaBonus,
        Action renderWithCursor,
        Action renderWithoutCursor,
        Action renderSpecialNoCursor)
    {
        if (modals.TryDismissPanel(runtime, clicked, rightClicked))
            return;

        var controls = host.Controls;
        var donePressed = controls.MenuCancel.WasPressed
            || controls.MenuTab.WasPressed
            || (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P2DoneRect, runtime.CursorPos));

        if (donePressed)
        {
            ReturnToPage1(runtime);
            return;
        }

        if (rightClicked)
        {
            modals.HandleRightClick(runtime, renderWithCursor, renderSpecialNoCursor);
            return;
        }

        var toggleSpells = host.Keyboard.IsKeyPressed(Keys.S)
            || (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P2SpellbookRect, runtime.CursorPos));

        if (toggleSpells)
        {
            modals.ToggleEquipSpellsMode(runtime, renderWithCursor, renderWithoutCursor);
            return;
        }

        var openQuests = host.Keyboard.IsKeyPressed(Keys.Q)
            || (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P2QuestsRect, runtime.CursorPos));

        if (openQuests)
        {
            runtime.Modal.ModalMessage = actions.BuildQuestStaffProgressText();
            runtime.Modal.ModalTextColor = 0;
            runtime.Modal.ModalIsSpecialItemPopup = false;
            return;
        }

        UpdateListAndActions(runtime, clicked, onOghmaBonus, renderWithCursor);
    }

    private void ApplyEnterPage2(CharSheetRuntime runtime)
    {
        session.State.Flags.CharSheetPointsOffered = false;
        session.Player.Pack.SortInventory();
        actions.RebuildQuestLines(runtime.QuestLines);
        runtime.Page.Page = 1;
        runtime.Page.VisitedEquipmentPage = true;
        runtime.Page.Display.ReturnedFromSpellbook = false;
        runtime.Page.SelectedRow = 0;
        runtime.Page.Scroll = 0;
        runtime.PanelLines.Clear();
    }

    private static void ReturnToPage1(CharSheetRuntime runtime)
    {
        runtime.Page.Page = 0;
        runtime.Page.Display.ReturnedFromSpellbook = false;
        runtime.PanelLines.Clear();
        runtime.Page.Display.HideCursorDuringHold = true;
        runtime.Fade.StartFullHold(
            ClassicPaletteFade.FastFadeRetraces,
            () => runtime.Page.Display.HideCursorDuringHold = false);
    }

    private void UpdateListAndActions(
        CharSheetRuntime runtime, bool clicked, Action<int> onOghmaBonus, Action renderWithCursor)
    {
        var count = modals.GetTotalRowCount(runtime);

        if (host.IsModernUiActive)
            CharSheetListHelper.ClampScrollOnly(ref runtime.Page, count);

        CharSheetListHelper.ApplyVerticalNavigation(
            ref runtime.Page, host.Controls.MenuNavigate.DigitalStep.Y, count, runtime.PanelLines);

        if (clicked && HandleClick(runtime, count, onOghmaBonus, renderWithCursor))
            return;

        if (host.IsModernUiActive)
            CharSheetListHelper.ClampScrollOnly(ref runtime.Page, modals.GetTotalRowCount(runtime));

        ApplyListHotkeys(runtime, onOghmaBonus, renderWithCursor);
    }

    private void ApplyListHotkeys(CharSheetRuntime runtime, Action<int> onOghmaBonus, Action renderWithCursor)
    {
        if (host.Controls.MenuConfirm.WasPressed)
        {
            if (runtime.Page.ShowSpells)
                spellbook.OpenSpellPage(runtime, runtime.Page.SelectedRow, renderWithCursor);
            else modals.ApplyFeedback(runtime, actions.ActivateRow(false, runtime.Page.SelectedRow));
        }
        else if (host.Keyboard.IsKeyPressed(Keys.U) && !runtime.Page.ShowSpells)
            HandleUseSelectedItem(runtime, onOghmaBonus);
        else if (host.Keyboard.IsKeyPressed(Keys.D) && !runtime.Page.ShowSpells)
            modals.RequestDropSelectedItem(runtime);
        else if (host.Keyboard.IsKeyPressed(Keys.I) && runtime.Page.SelectedRow >= 0)
        {
            runtime.Modal.ModalMessage = actions.InspectRow(runtime.Page.ShowSpells, runtime.Page.SelectedRow, runtime.QuestLines);
            runtime.Modal.ModalTextColor = 0;
        }
    }

    private bool HandleClick(CharSheetRuntime runtime, int count, Action<int> onOghmaBonus, Action renderWithCursor)
    {
        if (TryHandleScrollArrowClick(runtime, count))
            return true;

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2UseRect, runtime.CursorPos) && !runtime.Page.ShowSpells)
        {
            HandleUseSelectedItem(runtime, onOghmaBonus);
            return true;
        }

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2DropRect, runtime.CursorPos) && !runtime.Page.ShowSpells)
        {
            modals.RequestDropSelectedItem(runtime);
            return true;
        }

        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2ListRect, runtime.CursorPos))
            return HandleListRowClick(runtime, count, renderWithCursor);

        return false;
    }

    private bool TryHandleScrollArrowClick(CharSheetRuntime runtime, int count)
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

        return false;
    }

    private bool HandleListRowClick(CharSheetRuntime runtime, int count, Action renderWithCursor)
    {
        var clickedRow = CharSheetListHelper.HitTestListRow(runtime.CursorPos, runtime.Page.Scroll, count);

        if (clickedRow < 0)
            return false;

        if (clickedRow != runtime.Page.SelectedRow)
        {
            runtime.Page.SelectedRow = clickedRow;
            runtime.PanelLines.Clear();
            return false;
        }

        if (runtime.Page.ShowSpells)
        {
            spellbook.OpenSpellPage(runtime, runtime.Page.SelectedRow, renderWithCursor);
            return true;
        }

        modals.ApplyFeedback(runtime, actions.ActivateRow(false, runtime.Page.SelectedRow));
        return false;
    }

    private void HandleUseSelectedItem(CharSheetRuntime runtime, Action<int> onOghmaBonus)
    {
        var feedback = actions.UseSelectedItem(runtime.Page.SelectedRow, out var triggeredOghma);

        if (triggeredOghma)
        {
            onOghmaBonus(CharSheetLayout.OghmaInfiniumBonusPoints);
            return;
        }

        CharSheetListHelper.ClampSelectionAndScroll(ref runtime.Page, modals.GetTotalRowCount(runtime));
        modals.ApplyFeedback(runtime, feedback);
    }
}
