namespace ArenaRE;

/// <summary>Handles Character Sheet Page 2 equipment/spell list input, popups, and drop confirmation dialogs.</summary>
[Level]
public class LevelCharSheetPage2Controller(
    AppMenuHost host,
    WorldSession session,
    LevelCharSheetItemActions actions,
    LevelCharSheetRenderer renderer)
{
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
        runtime.Page.SelectedRow = 0;
        runtime.Page.Scroll = 0;
        runtime.PanelLines.Clear();
    }

    /// <summary>Processes Page 2 clicks, hotkeys, scrolling, item usage, and drop prompts.</summary>
    public void UpdatePage2(CharSheetRuntime runtime, bool clicked, bool rightClicked, Action<int> onOghmaBonus)
    {
        var controls = host.Controls;
        var donePressed = controls.MenuCancel.WasPressed
            || controls.MenuTab.WasPressed
            || (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P2DoneRect, runtime.CursorPos));

        if (donePressed)
        {
            runtime.Page.Page = 0;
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
            ToggleEquipSpellsMode(runtime);
            return;
        }

        var openQuests = host.Keyboard.IsKeyPressed(Keys.Q)
            || (clicked && AppMenuHost.ContainsInclusive(CharSheetLayout.P2QuestsRect, runtime.CursorPos));

        if (openQuests)
        {
            runtime.Modal.ModalMessage = actions.BuildQuestStaffProgressText();
            return;
        }

        UpdateListAndActions(runtime, clicked, onOghmaBonus);
    }

    /// <summary>Processes Yes/No keyboard and mouse confirmation for a pending floor drop.</summary>
    public void UpdateConfirmDialog(CharSheetRuntime runtime, bool clicked, bool rightClicked)
    {
        var rects = renderer.LastConfirmRects;
        var yesClicked = clicked && rects.Length > 0 && AppMenuHost.ContainsInclusive(rects[0], runtime.CursorPos);
        var noClicked = clicked && rects.Length > 1 && AppMenuHost.ContainsInclusive(rects[1], runtime.CursorPos);

        var controls = host.Controls;

        if (controls.MenuYes.WasPressed || controls.MenuConfirm.WasPressed || yesClicked)
        {
            actions.CommitPendingDrop(runtime.Modal.PendingDropSlot, runtime.Modal.PendingDropWillBeLost);
            ClampSelectionAndScroll(runtime, GetTotalRowCount(runtime));
            runtime.PanelLines.Clear();
            runtime.Modal.ConfirmPrompt = null;
            runtime.Modal.PendingDropSlot = -1;
            return;
        }

        if (controls.MenuNo.WasPressed || controls.MenuCancel.WasPressed || rightClicked || noClicked)
        {
            runtime.Modal.ConfirmPrompt = null;
            runtime.Modal.PendingDropSlot = -1;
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
                runtime.Page.SelectedRow = runtime.Page.Scroll + row;
                runtime.Modal.ModalMessage = actions.InspectRow(runtime.Page.ShowSpells, runtime.Page.SelectedRow, runtime.QuestLines);
            }

            return;
        }

        runtime.Page.Page = 0;
        runtime.PanelLines.Clear();
    }

    private void UpdateListAndActions(CharSheetRuntime runtime, bool clicked, Action<int> onOghmaBonus)
    {
        var count = GetTotalRowCount(runtime);
        var controls = host.Controls;
        ClampSelectionAndScroll(runtime, count);
        var stepY = controls.MenuNavigate.DigitalStep.Y;

        if (stepY < 0 && runtime.Page.SelectedRow > 0)
        {
            runtime.Page.SelectedRow--;
            runtime.PanelLines.Clear();
        }
        else if (stepY > 0 && runtime.Page.SelectedRow + 1 < count)
        {
            runtime.Page.SelectedRow++;
            runtime.PanelLines.Clear();
        }

        if (clicked && HandleClick(runtime, count, onOghmaBonus))
            return;

        ClampSelectionAndScroll(runtime, GetTotalRowCount(runtime));

        if (controls.MenuConfirm.WasPressed)
            ApplyFeedback(runtime, actions.ActivateRow(runtime.Page.ShowSpells, runtime.Page.SelectedRow));
        else if (host.Keyboard.IsKeyPressed(Keys.U) && !runtime.Page.ShowSpells)
            HandleUseSelectedItem(runtime, onOghmaBonus);
        else if (host.Keyboard.IsKeyPressed(Keys.D) && !runtime.Page.ShowSpells)
            HandleRequestDropSelectedItem(runtime);
        else if (host.Keyboard.IsKeyPressed(Keys.I))
            runtime.Modal.ModalMessage = actions.InspectRow(runtime.Page.ShowSpells, runtime.Page.SelectedRow, runtime.QuestLines);
    }

    private bool HandleClick(CharSheetRuntime runtime, int count, Action<int> onOghmaBonus)
    {
        if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2UpRect, runtime.CursorPos) && runtime.Page.Scroll > 0)
            runtime.Page.Scroll--;
        else if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2DownRect, runtime.CursorPos)
            && runtime.Page.Scroll + CharSheetLayout.VisibleListRows < count)
        {
            runtime.Page.Scroll++;
        }
        else if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2UseRect, runtime.CursorPos) && !runtime.Page.ShowSpells)
        {
            HandleUseSelectedItem(runtime, onOghmaBonus);
            return true;
        }
        else if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2DropRect, runtime.CursorPos) && !runtime.Page.ShowSpells)
        {
            HandleRequestDropSelectedItem(runtime);
            return true;
        }
        else if (AppMenuHost.ContainsInclusive(CharSheetLayout.P2ListRect, runtime.CursorPos))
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
                else ApplyFeedback(runtime, actions.ActivateRow(runtime.Page.ShowSpells, runtime.Page.SelectedRow));
            }
        }

        return false;
    }

    private void ToggleEquipSpellsMode(CharSheetRuntime runtime)
    {
        if (!actions.CanToggleSpellbook(out var notice))
        {
            runtime.Modal.ModalMessage = notice;
            return;
        }

        runtime.Page.ShowSpells = !runtime.Page.ShowSpells;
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
            runtime.Modal.PendingDropSlot = dropSlot;
            runtime.Modal.PendingDropWillBeLost = dropWillBeLost;
            runtime.Modal.ConfirmPrompt = confirmPrompt;
        }

        ApplyFeedback(runtime, feedback);
    }

    private static void ApplyFeedback(CharSheetRuntime runtime, in CharSheetActionFeedback feedback)
    {
        runtime.PanelLines.Clear();

        if (!feedback.HasMessage)
            return;

        AppendFeedbackLine(runtime.PanelLines, feedback.Line1);
        AppendFeedbackLine(runtime.PanelLines, feedback.Line2);
        runtime.Modal.PanelFirstLineColor = feedback.FirstColor;
        runtime.Modal.PanelBodyColor = feedback.BodyColor;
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
