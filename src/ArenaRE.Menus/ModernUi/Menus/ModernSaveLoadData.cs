namespace ArenaRE;

/// <summary>Live data model and KBM/Controller input controller for the Modern Save / Load screen.</summary>
[App]
public class ModernSaveLoadData(AppModernControls modernControls, RootUiCursor uiCursor)
{
    /// <summary>Number of large gold-bordered save slots shown simultaneously.</summary>
    public const int VisibleSlots = 5;

    private readonly string[] slotTitles = new string[VisibleSlots];
    private readonly string[] slotSubtitles = new string[VisibleSlots];
    private readonly bool[] slotOccupied = new bool[VisibleSlots];
    private ModernListScroll slotScroll;
    private SaveSnap snap = new()
    {
        SelectedHeader = string.Empty,
        SelectedBody = string.Empty,
        EditDraft = string.Empty,
        NoticeText = string.Empty,
    };

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets whether the Save tab is currently active (vs Load tab).</summary>
    public bool IsSaveMode => snap.IsSaveMode;
    /// <summary>Gets whether saving is currently permitted (false when opened from Title Menu or restricted building).</summary>
    public bool CanSaveTab => snap.CanSaveTab;
    /// <summary>Gets the highlighted visible slot index (0..VisibleSlots-1).</summary>
    public int SelectedRow => slotScroll.SelectedSlot;
    /// <summary>Gets the live scroll state for the save slot list.</summary>
    public ModernListScroll SlotScroll => slotScroll;
    /// <summary>Gets whether the save slot list spans multiple pages.</summary>
    public bool CanScroll => slotScroll.CanScroll;
    /// <summary>Gets the formatted visible slot range badge (e.g. <c>1-5 / 10</c>).</summary>
    public string RangeLabel => slotScroll.FormatRange();
    /// <summary>Gets whether inline save-label typing is active.</summary>
    public bool IsEditingLabel => snap.IsEditingLabel;
    /// <summary>Gets the live save label draft text with cursor.</summary>
    public string EditDraft => snap.EditDraft;
    /// <summary>Gets the selected slot detail heading.</summary>
    public string SelectedHeader => snap.SelectedHeader;
    /// <summary>Gets the selected slot detail metadata text.</summary>
    public string SelectedBody => snap.SelectedBody;
    /// <summary>Gets whether the selected slot currently holds saved game data.</summary>
    public bool IsSelectedOccupied => snap.IsSelectedOccupied;
    /// <summary>Gets any active notice dialog text (empty when none).</summary>
    public string NoticeText => snap.NoticeText;

    /// <summary>Gets the slot title line for visible row <paramref name="row"/>.</summary>
    public string GetSlotTitle(int row) => (uint)row < (uint)slotTitles.Length ? slotTitles[row] ?? string.Empty : string.Empty;
    /// <summary>Gets the slot subtitle line for visible row <paramref name="row"/>.</summary>
    public string GetSlotSubtitle(int row) => (uint)row < (uint)slotSubtitles.Length ? slotSubtitles[row] ?? string.Empty : string.Empty;
    /// <summary>Gets whether visible row <paramref name="row"/> holds an existing save.</summary>
    public bool IsSlotOccupied(int row) => (uint)row < (uint)slotOccupied.Length && slotOccupied[row];

    /// <summary>Refreshes save slot list, edit state, and processes Modern KBM/Controller controls.</summary>
    public void Update(LoadSaveState loadSave, bool pollInput = true)
    {
        snap.State = loadSave;
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        var sess = loadSave.Session;
        snap.IsSaveMode = sess.Ui.Mode == LoadSaveMode.Save;
        snap.CanSaveTab = loadSave.CanSaveNow;
        snap.IsEditingLabel = sess.Edit.EditingLabel;
        snap.EditDraft = snap.IsEditingLabel ? $"{sess.Edit.DraftLabel}_" : string.Empty;
        snap.NoticeText = sess.Ui.NoticeText ?? string.Empty;

        PopulateSlots(loadSave);

        if (!pollInput || loadSave.IsTransitioning || snap.IsEditingLabel)
            return;

        PollControls(loadSave, loadSave.Session.Buffers.Slots.Length);
    }

    /// <summary>Switches between Save and Load modes when permitted.</summary>
    public void SwitchMode(LoadSaveMode mode) => snap.State?.ModernSwitchMode(mode);

    /// <summary>Selects visible slot row <paramref name="row"/>.</summary>
    public void SelectRow(int row)
    {
        slotScroll.SelectedSlot = Math.Clamp(row, 0, Math.Max(0, slotScroll.VisibleCount - 1));

        if (snap.State != null)
        {
            snap.State.Session.Ui.SelectedIndex = slotScroll.SelectedAbs;
            PopulateSlots(snap.State);
        }
    }

    /// <summary>Scrolls the save slot list by <paramref name="delta"/> rows.</summary>
    public void ScrollBy(int delta)
    {
        if (slotScroll.ScrollBy(delta) && snap.State != null)
            PopulateSlots(snap.State);
    }

    /// <summary>Applies mouse wheel scrolling to the save slot list.</summary>
    public void ScrollByWheel(float wheelY)
    {
        if (slotScroll.ScrollByWheel(wheelY) && snap.State != null)
            PopulateSlots(snap.State);
    }

    /// <summary>Sets save slot scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetScrollFraction(float fraction)
    {
        if (slotScroll.SetFraction(fraction) && snap.State != null)
            PopulateSlots(snap.State);
    }

    /// <summary>Activates (loads or starts save-label entry for) the currently selected slot.</summary>
    public void ActivateSelected() => snap.State?.ModernActivateSlot(Math.Max(0, slotScroll.SelectedAbs));
    /// <summary>Commits or cancels the active save-label edit.</summary>
    public void ResolveEdit(bool commit)
    {
        if (commit)
            snap.State?.ModernCommitSaveEdit();
        else snap.State?.ModernCancelEdit();
    }

    /// <summary>Dismisses any active notice modal.</summary>
    public void DismissNotice() => snap.State?.ModernDismissNotice();
    /// <summary>Exits Save/Load back to gameplay or the Title Menu.</summary>
    public void Exit() => snap.State?.ModernExit();

    /// <summary>Clears cached references on unmount.</summary>
    public void Reset()
    {
        snap.State = null;
        slotScroll.Reset(VisibleSlots);
    }

    private void PopulateSlots(LoadSaveState loadSave)
    {
        var slots = loadSave.Session.Buffers.Slots;
        var total = slots.Length;
        slotScroll.SyncTotal(total, VisibleSlots);

        for (var i = 0; i < VisibleSlots; i++)
        {
            var idx = slotScroll.ScrollOffset + i;

            if (idx < total)
            {
                var s = slots[idx];
                slotOccupied[i] = s.HasSaveData;
                slotTitles[i] = s.HasSaveData && !string.IsNullOrWhiteSpace(s.Label) ? s.Label : "EMPTY SLOT";
                slotSubtitles[i] = $"SLOT {idx + 1}  -  {(s.HasSaveData ? "SAVED GAME" : "AVAILABLE")}";
            }
            else
            {
                slotOccupied[i] = false;
                slotTitles[i] = string.Empty;
                slotSubtitles[i] = string.Empty;
            }
        }

        var absIdx = Math.Clamp(slotScroll.SelectedAbs, 0, Math.Max(0, total - 1));
        snap.IsSelectedOccupied = total > 0 && slots[absIdx].HasSaveData;
        snap.SelectedHeader = $"SLOT {absIdx + 1}";
        var actionHint = snap.IsSaveMode
            ? "Press Save to overwrite this slot."
            : "Press Load to resume this adventure.";
        snap.SelectedBody = snap.IsSelectedOccupied
            ? $"Saved Label:\n{slots[absIdx].Label}\n\n{actionHint}"
            : (snap.IsSaveMode
                ? "Empty save slot.\n\nPress Save to record your current adventure."
                : "This slot has no saved game.");
    }

    private void PollControls(LoadSaveState loadSave, int total)
    {
        if (snap.NoticeText.Length > 0)
        {
            if (modernControls.MenuConfirm.WasPressed || modernControls.MenuCancel.WasPressed)
                loadSave.ModernDismissNotice();

            return;
        }

        if (modernControls.MenuCancel.WasPressed)
        {
            loadSave.ModernExit();
            return;
        }

        if (snap.CanSaveTab && (modernControls.MenuTabNext.WasPressed || modernControls.MenuTabPrev.WasPressed))
            loadSave.ModernSwitchMode(snap.IsSaveMode ? LoadSaveMode.Load : LoadSaveMode.Save);

        var navY = modernControls.MenuNavigate.DigitalStep.Y;
        var moved = (navY != 0 && slotScroll.StepSelection(navY))
            | slotScroll.ScrollByStick(modernControls.MenuScroll.Value.Y, 1f / 60f);

        if (moved && total > 0)
        {
            loadSave.Session.Ui.SelectedIndex = Math.Max(0, slotScroll.SelectedAbs);
            PopulateSlots(loadSave);
        }

        if (modernControls.MenuConfirm.WasPressed)
            ActivateSelected();
    }

    private struct SaveSnap
    {
        public LoadSaveState? State;
        public string SelectedHeader;
        public string SelectedBody;
        public string EditDraft;
        public string NoticeText;
        public bool IsGamepadActive;
        public bool IsSaveMode;
        public bool CanSaveTab;
        public bool IsEditingLabel;
        public bool IsSelectedOccupied;
    }
}
