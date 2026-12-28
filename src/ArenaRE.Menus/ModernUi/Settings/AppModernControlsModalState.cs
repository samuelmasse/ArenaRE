namespace ArenaRE;

/// <summary>Owns Layer 2/3 modal state (Action Modal, Binding Modal, Input Catalog, Conflict, and Reset Confirm) for Controls.</summary>
[App]
public class AppModernControlsModalState(RootControlsMenu controlsMenu)
{
    /// <summary>Number of visible entries in the Input Catalog picker viewport.</summary>
    public const int CatalogVisibleRows = 8;

    private readonly List<InputCatalogEntry> catalogItems = [];
    private ModalState state = new() { BindingSlot = -1, CatalogSlot = -1, CatalogStep = -1 };

    /// <summary>Gets the action currently open in the Layer 2 Action Modal, if any.</summary>
    public InputActionId? ActionTarget => state.ActionModal;
    /// <summary>Gets whether Advanced Action Options is open inside the Layer 2 Action Modal.</summary>
    public bool IsActionAdvancedOpen => state.ActionAdvancedOpen;
    /// <summary>Gets the binding index open in the Layer 3 Binding Options Modal, or -1 when closed.</summary>
    public int BindingSlot => state.BindingSlot;
    /// <summary>Gets whether the Input Catalog picker modal is open.</summary>
    public bool IsCatalogOpen => state.CatalogOpen;
    /// <summary>Gets the active Reset confirmation target.</summary>
    public AppModernControlsResetKind ConfirmResetKind => state.ResetKind;
    /// <summary>Gets the focused button index (0..3) in the conflict modal.</summary>
    public int ConflictOption => state.ConflictOption;
    /// <summary>Gets the filtered Input Catalog entries for the open catalog modal.</summary>
    public IReadOnlyList<InputCatalogEntry> CatalogItems => catalogItems;
    /// <summary>Gets the active Input Catalog scroll state.</summary>
    public ModernListScroll CatalogScroll => state.CatalogScroll;
    /// <summary>Gets a monotonically increasing revision incremented on modal state changes.</summary>
    public int Revision => state.Revision;

    /// <summary>Opens the Layer 2 centered Action Modal for <paramref name="id"/>.</summary>
    public void OpenAction(InputActionId id)
    {
        state.ActionModal = id;
        state.ActionAdvancedOpen = false;
        state.BindingSlot = -1;
        state.CatalogOpen = false;
        Bump();
    }

    /// <summary>Toggles the Advanced Action Options sub-view inside the Layer 2 Action Modal.</summary>
    public void SetActionAdvanced(bool open) { state.ActionAdvancedOpen = open; Bump(); }

    /// <summary>Opens the Layer 3 centered Binding Options Modal for one binding slot.</summary>
    public void OpenBinding(InputActionId id, int slot)
    {
        state.ActionModal = id;
        state.ActionAdvancedOpen = false;
        state.BindingSlot = slot;
        state.CatalogOpen = false;
        Bump();
    }

    /// <summary>Returns from Layer 3 Binding Modal back to Layer 2 Action Modal.</summary>
    public void CloseBinding() { state.BindingSlot = -1; state.CatalogOpen = false; Bump(); }

    /// <summary>Opens the Input Catalog picker modal for <paramref name="id"/>.</summary>
    public void OpenCatalog(InputActionId id, int slot, int step, bool isControllerScreen)
    {
        controlsMenu.CancelRebind();
        state.ActionModal = id;
        state.CatalogOpen = true;
        state.CatalogSlot = slot;
        state.CatalogStep = step;
        state.CatalogScroll.Reset(CatalogVisibleRows);
        RebuildCatalog(isControllerScreen);
        Bump();
    }

    /// <summary>Opens the Input Catalog directly from an active capture modal.</summary>
    public void OpenCatalogFromCapture(bool isControllerScreen) =>
        OpenCatalog(controlsMenu.PendingAction, controlsMenu.PendingSlot, controlsMenu.PendingCompositeStep, isControllerScreen);

    /// <summary>Closes the Input Catalog picker modal.</summary>
    public void CloseCatalog() { state.CatalogOpen = false; Bump(); }

    /// <summary>Applies a chosen entry from the Input Catalog picker (running conflict checks).</summary>
    public void PickCatalogEntry(InputCatalogEntry entry)
    {
        if (!state.ActionModal.HasValue)
            return;

        controlsMenu.ApplyBindingDirect(state.ActionModal.Value, state.CatalogSlot, state.CatalogStep, entry.Binding);
        state.CatalogOpen = false;
        Bump();
    }

    /// <summary>Resolves a pending conflict (0=Replace, 1=Swap, 2=Keep Both, 3=Cancel).</summary>
    public void ResolveConflict(int option)
    {
        if (option == 0) controlsMenu.ResolveReplaceConflicts();
        else if (option == 1) controlsMenu.ResolveSwapConflict();
        else if (option == 2) controlsMenu.ResolveAllowShared();
        else controlsMenu.CancelRebind();

        state.ConflictOption = 0;
        Bump();
    }

    /// <summary>Steps conflict focus option (0..3).</summary>
    public void StepConflictOption(int delta) { state.ConflictOption = (state.ConflictOption + delta + 4) % 4; Bump(); }

    /// <summary>Requests user confirmation before resetting a controls section.</summary>
    public void RequestReset(AppModernControlsResetKind kind) { state.ResetKind = kind; Bump(); }

    /// <summary>Applies or cancels the pending reset confirmation.</summary>
    public void ConfirmReset(bool apply, bool isModernProfile)
    {
        var kind = state.ResetKind;
        state.ResetKind = AppModernControlsResetKind.None;

        if (apply)
            AppModernControlsCatalog.ExecuteReset(controlsMenu, kind, isModernProfile);

        Bump();
    }

    /// <summary>Scrolls the Input Catalog modal by mouse wheel.</summary>
    public void ScrollCatalogWheel(float wheelY) { if (state.CatalogScroll.ScrollByWheel(wheelY)) Bump(); }
    /// <summary>Steps the Input Catalog scroll by rows.</summary>
    public void StepCatalogScroll(int rows) { if (state.CatalogScroll.ScrollBy(rows)) Bump(); }
    /// <summary>Scrubs the Input Catalog scroll to normalized fraction (0..1).</summary>
    public void SetCatalogScrollFraction(float frac) { if (state.CatalogScroll.SetFraction(frac)) Bump(); }

    /// <summary>Refreshes catalog rows when the catalog modal is open.</summary>
    public void SyncCatalog(bool isControllerScreen)
    {
        if (state.CatalogOpen)
            RebuildCatalog(isControllerScreen);
    }

    /// <summary>Closes all Layer 2, Layer 3, and confirmation modals cleanly.</summary>
    public void CloseAll()
    {
        state.ActionModal = null;
        state.ActionAdvancedOpen = false;
        state.BindingSlot = -1;
        state.CatalogOpen = false;
        state.ResetKind = AppModernControlsResetKind.None;
        state.ConflictOption = 0;
        Bump();
    }

    /// <summary>Resets all modal state on overlay unmount.</summary>
    public void Reset()
    {
        catalogItems.Clear();
        state = new() { BindingSlot = -1, CatalogSlot = -1, CatalogStep = -1 };
    }

    private void RebuildCatalog(bool isControllerScreen)
    {
        catalogItems.Clear();

        if (!state.ActionModal.HasValue || !controlsMenu.Actions.TryGetDefinition(state.ActionModal.Value, out var def))
            return;

        var src = state.CatalogStep >= 0
            ? InputBindingCatalog.GetStepEntries(isControllerScreen)
            : InputBindingCatalog.GetEntries(isControllerScreen, def.Kind);

        for (var i = 0; i < src.Count; i++)
            catalogItems.Add(src[i]);

        state.CatalogScroll.SyncTotal(catalogItems.Count, CatalogVisibleRows);
    }

    private void Bump() => state.Revision++;

    private struct ModalState
    {
        public InputActionId? ActionModal;
        public bool ActionAdvancedOpen;
        public int BindingSlot;
        public bool CatalogOpen;
        public int CatalogSlot;
        public int CatalogStep;
        public AppModernControlsResetKind ResetKind;
        public int ConflictOption;
        public ModernListScroll CatalogScroll;
        public int Revision;
    }
}
