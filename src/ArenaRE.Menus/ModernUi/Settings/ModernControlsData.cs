namespace ArenaRE;

/// <summary>
/// Live data model and input controller for the independent Modern/Classic Controls rebinding screen,
/// backed by <see cref="RootControlsMenu"/> with press-to-bind capture and conflict resolution.
/// </summary>
[App]
public class ModernControlsData(
    RootControlsMenu controlsMenu,
    AppModernControls modernControls,
    RootUiCursor uiCursor,
    ModernOverlayCoordinator overlays)
{
    /// <summary>Number of binding rows displayed per column (2 columns = 14 rows per page).</summary>
    public const int RowsPerColumn = 7;
    /// <summary>Total visible binding rows per page across both columns.</summary>
    public const int PageSize = RowsPerColumn * 2;

    private static readonly string[] ModernCategories = ["Modern Gameplay", "Modern Automap", "Modern Menu"];
    private static readonly string[] ClassicCategories = ["Gameplay", "Automap", "Menu", "Overlay"];

    private readonly List<InputActionDefinition> filtered = [];
    private readonly string[] rowNames = new string[PageSize];
    private readonly string[] rowBindings = new string[PageSize];
    private ControlsSnap snap = new()
    {
        PageLabel = "Page 1 / 1",
        CaptureTitle = string.Empty,
        CapturePrompt = string.Empty,
        ConflictBody = string.Empty,
    };

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets whether the Modern Controls profile tab is selected (vs Classic Controls).</summary>
    public bool IsModernScheme => snap.IsModernScheme;
    /// <summary>Gets whether the Controller device sub-tab is selected (vs Keyboard &amp; Mouse).</summary>
    public bool IsControllerDevice => snap.IsControllerDevice;
    /// <summary>Gets the count of visible action rows on the current page.</summary>
    public int VisibleCount => snap.VisibleCount;
    /// <summary>Gets the highlighted row slot on the current page (0..PageSize-1).</summary>
    public int SelectedSlot => snap.SelectedSlot;
    /// <summary>Gets the formatted page indicator string.</summary>
    public string PageLabel => snap.PageLabel;
    /// <summary>Gets whether interactive press-to-bind capture is currently active.</summary>
    public bool IsCapturing => controlsMenu.IsCapturing;
    /// <summary>Gets whether a binding conflict prompt awaits resolution.</summary>
    public bool HasConflict => controlsMenu.HasPendingConflict;
    /// <summary>Gets the press-to-bind capture modal title.</summary>
    public string CaptureTitle => snap.CaptureTitle;
    /// <summary>Gets the press-to-bind live preview prompt text.</summary>
    public string CapturePrompt => snap.CapturePrompt;
    /// <summary>Gets the conflict description shown in the conflict resolution modal.</summary>
    public string ConflictBody => snap.ConflictBody;

    /// <summary>Gets the display name for visible slot <paramref name="slot"/>.</summary>
    public string GetRowName(int slot) => (uint)slot < (uint)rowNames.Length ? rowNames[slot] ?? string.Empty : string.Empty;
    /// <summary>Gets the formatted live binding badge text for visible slot <paramref name="slot"/>.</summary>
    public string GetRowBinding(int slot) => (uint)slot < (uint)rowBindings.Length ? rowBindings[slot] ?? string.Empty : string.Empty;

    /// <summary>Initializes active device sub-tab on first open and updates capture/list/controls each frame.</summary>
    public void Update(bool pollInput = true)
    {
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;

        if (!snap.Initialized)
        {
            snap.Initialized = true;
            snap.IsModernScheme = true;
            snap.IsControllerDevice = snap.IsGamepadActive;
            snap.PageIndex = 0;
            snap.SelectedSlot = 0;
        }

        controlsMenu.Update();
        RebuildFilteredList();
        RefreshCaptureAndConflictText();

        if (!pollInput || controlsMenu.IsCapturing)
            return;

        PollNavigation();
    }

    /// <summary>Switches between Modern Controls and Classic Controls tabs.</summary>
    public void SetScheme(bool modern)
    {
        if (snap.IsModernScheme == modern)
            return;

        snap.IsModernScheme = modern;
        snap.PageIndex = 0;
        snap.SelectedSlot = 0;
    }

    /// <summary>Switches between Keyboard &amp; Mouse and Controller binding views.</summary>
    public void SetDevice(bool controller)
    {
        if (snap.IsControllerDevice == controller)
            return;

        snap.IsControllerDevice = controller;
        snap.PageIndex = 0;
        snap.SelectedSlot = 0;
    }

    /// <summary>Steps the binding page forward or backward by <paramref name="delta"/>.</summary>
    public void StepPage(int delta)
    {
        var pages = Math.Max(1, (filtered.Count + PageSize - 1) / PageSize);
        snap.PageIndex = (snap.PageIndex + delta + pages) % pages;
        snap.SelectedSlot = 0;
    }

    /// <summary>Starts press-to-bind capture for visible binding slot <paramref name="slot"/>.</summary>
    public void BeginRebindSlot(int slot)
    {
        var abs = snap.PageIndex * PageSize + slot;

        if ((uint)abs >= (uint)filtered.Count)
            return;

        snap.SelectedSlot = slot;
        var def = filtered[abs];

        if (def.Kind != InputActionKind.Digital)
            return;

        var targetSlot = FindMatchingDeviceSlot(def, snap.IsControllerDevice);
        var filter = snap.IsControllerDevice ? InputCaptureFilter.Gamepad : InputCaptureFilter.KeyboardMouse;
        snap.CaptureTitle = $"REBIND: {def.DisplayName.ToUpperInvariant()}";
        controlsMenu.BeginRebind(def.Id, targetSlot, filter);
    }

    /// <summary>Cancels active press-to-bind capture or conflict prompt.</summary>
    public void CancelRebind() => controlsMenu.CancelRebind();

    /// <summary>Resolves a pending binding conflict (0=Replace, 1=Swap, 2=Allow Shared, 3=Cancel).</summary>
    public void ResolveConflict(int option)
    {
        switch (option)
        {
            case 0: controlsMenu.ResolveReplaceConflicts(); break;
            case 1: controlsMenu.ResolveSwapConflict(); break;
            case 2: controlsMenu.ResolveAllowShared(); break;
            default: controlsMenu.CancelRebind(); break;
        }
    }

    /// <summary>Resets ONLY the currently selected scheme (Modern OR Classic) to factory defaults.</summary>
    public void ResetActiveSchemeDefaults()
    {
        var cats = snap.IsModernScheme ? ModernCategories : ClassicCategories;

        for (var i = 0; i < cats.Length; i++)
            controlsMenu.ResetCategory(cats[i]);
    }

    /// <summary>Closes the Controls screen back to Escape Menu or Title Menu.</summary>
    public void Close()
    {
        controlsMenu.CancelRebind();
        overlays.Close();
    }

    /// <summary>Resets transient state when unmounting the Controls overlay.</summary>
    public void Reset()
    {
        controlsMenu.CancelRebind();
        snap.Initialized = false;
        snap.PageIndex = 0;
        snap.SelectedSlot = 0;
    }

    private void RebuildFilteredList()
    {
        filtered.Clear();
        var defs = controlsMenu.Actions.Definitions;

        for (var i = 0; i < defs.Count; i++)
        {
            var def = defs[i];
            var isModernCtx = def.Id.Context.StartsWith("Modern", StringComparison.Ordinal);

            if (snap.IsModernScheme)
            {
                if (!isModernCtx)
                    continue;
            }
            else if (isModernCtx || def.Id.Context is "Engine" or "Ui" or "OverlayModal")
            {
                continue;
            }

            filtered.Add(def);
        }

        var pages = Math.Max(1, (filtered.Count + PageSize - 1) / PageSize);
        snap.PageIndex = Math.Clamp(snap.PageIndex, 0, pages - 1);
        snap.PageLabel = $"Page {snap.PageIndex + 1} / {pages}";

        var start = snap.PageIndex * PageSize;
        var vis = Math.Min(PageSize, Math.Max(0, filtered.Count - start));

        for (var i = 0; i < vis; i++)
        {
            var def = filtered[start + i];
            rowNames[i] = def.DisplayName;
            rowBindings[i] = FormatDeviceBinding(def, snap.IsControllerDevice);
        }

        snap.VisibleCount = vis;
        snap.SelectedSlot = Math.Clamp(snap.SelectedSlot, 0, Math.Max(0, vis - 1));
    }

    private string FormatDeviceBinding(InputActionDefinition def, bool wantGamepad)
    {
        var device = wantGamepad ? InputDeviceKind.Gamepad : InputDeviceKind.KeyboardMouse;

        if (controlsMenu.Prompts.TryGetPrimaryToken(def.Id, device, out var tok)
            && tok.Device == device
            && tok.Label.Length > 0)
        {
            return tok.Label;
        }

        return "Unbound";
    }

    private static int FindMatchingDeviceSlot(InputActionDefinition def, bool wantGamepad)
    {
        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (def.Bindings[i].IsGamepad == wantGamepad)
                return i;
        }

        return -1;
    }

    private void RefreshCaptureAndConflictText()
    {
        if (controlsMenu.IsCapturing)
        {
            var live = controlsMenu.LiveCaptureLabel;
            snap.CapturePrompt = live.Length > 0
                ? live
                : (snap.IsControllerDevice ? "Press any gamepad button or trigger..." : "Press any key or mouse button... (Esc to cancel)");
        }

        if (controlsMenu.HasPendingConflict)
        {
            var c = controlsMenu.PendingConflicts[0];
            snap.ConflictBody = $"Input is already bound to '{c.DisplayName}' in {c.ActionId.Context}."
                + "\nChoose how to resolve this conflict:";
        }
    }

    private void PollNavigation()
    {
        if (controlsMenu.HasPendingConflict)
        {
            if (modernControls.MenuConfirm.WasPressed)
                ResolveConflict(0);
            else if (modernControls.MenuCancel.WasPressed)
                ResolveConflict(3);

            return;
        }

        if (modernControls.MenuCancel.WasPressed)
        {
            Close();
            return;
        }

        if (modernControls.MenuTabPrev.WasPressed || modernControls.MenuTabNext.WasPressed)
            SetScheme(!snap.IsModernScheme);

        if (modernControls.MenuSubTabPrev.WasPressed || modernControls.MenuSubTabNext.WasPressed)
            SetDevice(!snap.IsControllerDevice);

        var nav = modernControls.MenuNavigate.DigitalStep;

        if (nav.Y != 0 && snap.VisibleCount > 0)
            snap.SelectedSlot = (snap.SelectedSlot + nav.Y + snap.VisibleCount) % snap.VisibleCount;
        else if (nav.X != 0 && snap.VisibleCount > RowsPerColumn)
            snap.SelectedSlot = (snap.SelectedSlot + RowsPerColumn) % snap.VisibleCount;

        if (modernControls.MenuConfirm.WasPressed && snap.VisibleCount > 0)
            BeginRebindSlot(snap.SelectedSlot);
        else if (modernControls.MenuSecondary.WasPressed)
            StepPage(1);
        else if (modernControls.MenuTertiary.WasPressed)
            ResetActiveSchemeDefaults();
    }

    private struct ControlsSnap
    {
        public string PageLabel;
        public string CaptureTitle;
        public string CapturePrompt;
        public string ConflictBody;
        public int PageIndex;
        public int VisibleCount;
        public int SelectedSlot;
        public bool Initialized;
        public bool IsGamepadActive;
        public bool IsModernScheme;
        public bool IsControllerDevice;
    }
}
