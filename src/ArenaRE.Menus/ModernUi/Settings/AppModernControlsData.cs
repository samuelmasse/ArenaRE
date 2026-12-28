namespace ArenaRE;

/// <summary>
/// Central screen state and mutation controller for the separated KBM &amp; Controller Controls screen
/// with 100% <c>Controls.toml</c> coverage.
/// </summary>
[App]
public class AppModernControlsData(
    RootControlsMenu controlsMenu,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus,
    ModernOverlayCoordinator overlays,
    AppModernControlsModalState modals)
{
    /// <summary>Number of binding rows displayed per column on the Controller screen (2 columns = 14/page).</summary>
    public const int PadRowsPerColumn = 7;
    /// <summary>Total binding rows displayed per Controller page.</summary>
    public const int PadPageSize = PadRowsPerColumn * 2;
    /// <summary>Number of visible rows in the KBM scrollable binding viewport.</summary>
    public const int KbmVisibleRows = 9;

    private readonly HashSet<InputActionId> expanded = [new("ModernGameplay", "Move")];
    private readonly List<AppModernControlsListRow> kbmRows = [];
    private readonly List<InputActionDefinition> padActions = [];
    private ScreenState screen = new() { SearchQuery = string.Empty };
    private ScrollState scroll;

    /// <summary>Gets the underlying headless controls menu controller.</summary>
    public RootControlsMenu Menu => controlsMenu;
    /// <summary>Gets the Layer 2/3 modal state controller.</summary>
    public AppModernControlsModalState Modals => modals;
    /// <summary>Gets whether the Controller screen is currently open (never auto-switched after initial open).</summary>
    public bool IsControllerScreen => screen.IsControllerScreen;
    /// <summary>Gets whether the Settings tab is active (false = Keybindings / Buttons &amp; Sticks).</summary>
    public bool IsSettingsTab => screen.IsSettingsTab;
    /// <summary>Gets whether Layer 2 Advanced Settings is open inside the Settings tab.</summary>
    public bool IsAdvancedSettingsOpen => screen.AdvancedSettingsOpen;
    /// <summary>Gets whether the KBM Modern profile is selected (false = Classic DOS profile).</summary>
    public bool IsModernProfile => screen.IsModernProfile;
    /// <summary>Gets the selected KBM category tab index (0=ALL..4=SYSTEM).</summary>
    public int KbmCategoryIndex => screen.KbmCategoryIndex;
    /// <summary>Gets whether the KBM list is filtered to modified actions only.</summary>
    public bool OnlyModified => screen.OnlyModified;
    /// <summary>Gets the active KBM search query text.</summary>
    public string SearchQuery => screen.SearchQuery;
    /// <summary>Gets whether the KBM search input box is focused and capturing typed text.</summary>
    public bool IsSearchFocused => screen.SearchFocused;
    /// <summary>Gets the flattened KBM rows (action rows plus expanded composite sub-rows).</summary>
    public IReadOnlyList<AppModernControlsListRow> KbmRows => kbmRows;
    /// <summary>Gets the active KBM scroll state.</summary>
    public ModernListScroll KbmScroll => scroll.Kbm;
    /// <summary>Gets the current Controller page index.</summary>
    public int PadPageIndex => scroll.PadPage;
    /// <summary>Gets the total Controller page count.</summary>
    public int PadPageCount => Math.Max(1, (padActions.Count + PadPageSize - 1) / PadPageSize);
    /// <summary>Gets the focused Controller slot on the active page (0..13).</summary>
    public int PadSelectedSlot => scroll.PadSlot;
    /// <summary>Gets whether interactive press-to-bind capture is active.</summary>
    public bool IsCapturing => controlsMenu.IsCapturing;
    /// <summary>Gets whether a binding conflict prompt awaits resolution.</summary>
    public bool HasConflict => controlsMenu.HasPendingConflict;
    /// <summary>Gets a combined revision counter incremented whenever bindings or local UI state change.</summary>
    public long CombinedRevision => (controlsMenu.Actions.Revision << 24) ^ ((long)screen.UiRevision << 12) ^ (uint)modals.Revision;
    /// <summary>Gets whether the live gamepad device is currently active (for footer hints only).</summary>
    public bool IsGamepadHintActive => menuFocus.IsGamepadActive;
    /// <summary>Gets whether Southpaw stick layout (RS Move / LS Look) is active on Controller.</summary>
    public bool IsSouthpawStickLayout => HasStick(modernControls.Move.Id, GamepadStick.Right);
    /// <summary>Gets the active capture filter for the currently selected device screen (never the pointer device).</summary>
    public InputCaptureFilter ScreenCaptureFilter =>
        screen.IsControllerScreen ? InputCaptureFilter.GamepadAll : InputCaptureFilter.KeyboardMouse;

    /// <summary>Initializes smart first-open device screen once and refreshes cached lists each frame.</summary>
    public void EnsureInitializedAndRefresh()
    {
        if (!screen.Initialized)
        {
            screen.Initialized = true;
            screen.IsControllerScreen = menuFocus.IsGamepadActive;
            screen.IsModernProfile = true;
            scroll.Kbm.Reset(KbmVisibleRows);
            Bump();
        }

        controlsMenu.Update();
        RebuildLists();
    }

    /// <summary>Manually switches between Keyboard &amp; Mouse and Controller screens without auto-flipping.</summary>
    public void SetControllerScreen(bool controller)
    {
        if (screen.IsControllerScreen == controller)
            return;

        BlurSearch();
        modals.CloseAll();
        screen.IsControllerScreen = controller;
        screen.AdvancedSettingsOpen = false;
        scroll.PadPage = 0;
        scroll.PadSlot = 0;
        Bump();
    }

    /// <summary>Switches between the Bindings tab and the Settings tab.</summary>
    public void SetSettingsTab(bool settings)
    {
        if (screen.IsSettingsTab == settings && !screen.AdvancedSettingsOpen)
            return;

        BlurSearch();
        screen.IsSettingsTab = settings;
        screen.AdvancedSettingsOpen = false;
        Bump();
    }

    /// <summary>Opens or closes Layer 2 Advanced Settings inside the Settings tab.</summary>
    public void SetAdvancedSettingsOpen(bool open) { screen.AdvancedSettingsOpen = open; Bump(); }

    /// <summary>Switches KBM profile between Modern Controls and Classic Controls.</summary>
    public void SetModernProfile(bool modern)
    {
        if (screen.IsModernProfile == modern)
            return;

        screen.IsModernProfile = modern;
        scroll.Kbm.Reset(KbmVisibleRows);
        Bump();
    }

    /// <summary>Selects one of the KBM category tabs (0=ALL..4=SYSTEM).</summary>
    public void SetKbmCategory(int index)
    {
        screen.KbmCategoryIndex = Math.Clamp(index, 0, AppModernControlsCatalog.KbmCategoryLabels.Length - 1);
        scroll.Kbm.Reset(KbmVisibleRows);
        Bump();
    }

    /// <summary>Toggles the KBM Modified-only filter.</summary>
    public void ToggleOnlyModified() { screen.OnlyModified = !screen.OnlyModified; scroll.Kbm.Reset(KbmVisibleRows); Bump(); }

    /// <summary>Focuses the KBM search input box and acquires the <c>TextEntry</c> context lease.</summary>
    public void FocusSearch()
    {
        if (screen.SearchFocused)
            return;

        screen.SearchFocused = true;
        screen.SearchLease = controlsMenu.Actions.TextEntryContext.Acquire();
        Bump();
    }

    /// <summary>Blurs the KBM search input box and releases the <c>TextEntry</c> context lease.</summary>
    public void BlurSearch()
    {
        if (!screen.SearchFocused)
            return;

        screen.SearchFocused = false;
        screen.SearchLease.Dispose();
        Bump();
    }

    /// <summary>Updates the KBM search query text and resets scroll to the top.</summary>
    public void SetSearchQuery(string value)
    {
        var next = value ?? string.Empty;

        if (next == screen.SearchQuery)
            return;

        screen.SearchQuery = next;
        scroll.Kbm.Reset(KbmVisibleRows);
        Bump();
    }

    /// <summary>Toggles directional sub-row expansion on an expandable composite action.</summary>
    public void ToggleExpanded(InputActionId id) { if (!expanded.Add(id)) expanded.Remove(id); Bump(); }

    /// <summary>Opens the Layer 2 Action Modal while blurring search input.</summary>
    public void OpenActionModal(InputActionId id) { BlurSearch(); modals.OpenAction(id); }

    /// <summary>Opens the Layer 3 Binding Options Modal while blurring search input.</summary>
    public void OpenBindingModal(InputActionId id, int slot) { BlurSearch(); modals.OpenBinding(id, slot); }

    /// <summary>Starts press-to-bind capture using the active screen's device filter.</summary>
    public void BeginRebind(InputActionId id, int slot, bool allowAnalog)
    {
        BlurSearch();
        controlsMenu.BeginRebind(id, slot, allowAnalog ? ScreenCaptureFilter | InputCaptureFilter.Analog : ScreenCaptureFilter);
        Bump();
    }

    /// <summary>Starts press-to-bind capture for one composite direction step.</summary>
    public void BeginRebindStep(InputActionId id, int bindingSlot, int stepIndex)
    {
        BlurSearch();
        controlsMenu.BeginRebindCompositeStep(id, bindingSlot, stepIndex, ScreenCaptureFilter);
        Bump();
    }

    /// <summary>Starts press-to-bind capture for appending the next step in a sequence.</summary>
    public void BeginSequenceStep(InputActionId id, int bindingSlot)
    {
        BlurSearch();
        controlsMenu.BeginSequenceStepCapture(id, bindingSlot, ScreenCaptureFilter);
        Bump();
    }

    /// <summary>Swaps Left Stick and Right Stick bindings between Move and LookStick on Controller.</summary>
    public void SwapControllerSticks()
    {
        controlsMenu.SwapBindingsBetweenActions(modernControls.Move.Id, modernControls.LookStick.Id, true);
        Bump();
    }

    /// <summary>Sets Standard (LS Move) or Southpaw (RS Move) stick layout on Controller.</summary>
    public void SetStickLayout(bool southpaw) { if (IsSouthpawStickLayout != southpaw) SwapControllerSticks(); }

    /// <summary>Applies a functional update to global <see cref="InputSettings"/>.</summary>
    public void UpdateSettings(Func<InputSettings, InputSettings> mutator)
    {
        controlsMenu.Actions.Settings = mutator(controlsMenu.Actions.Settings);
        Bump();
    }
    /// <summary>Scrolls KBM list by wheel delta.</summary>
    public void ScrollKbmWheel(float wheelY) { if (scroll.Kbm.ScrollByWheel(wheelY)) Bump(); }
    /// <summary>Steps KBM scroll by whole rows.</summary>
    public void StepKbmScroll(int rows) { if (scroll.Kbm.ScrollBy(rows)) Bump(); }
    /// <summary>Scrubs KBM scroll to normalized fraction (0..1).</summary>
    public void SetKbmScrollFraction(float frac) { if (scroll.Kbm.SetFraction(frac)) Bump(); }
    /// <summary>Steps KBM selection highlight.</summary>
    public void StepKbmSelection(int deltaY) { if (menuFocus.StepList(ref scroll.Kbm, deltaY)) Bump(); }
    /// <summary>Steps Controller page forward or backward.</summary>
    public void StepPadPage(int delta)
    {
        scroll.PadPage = (scroll.PadPage + delta + PadPageCount) % PadPageCount;
        scroll.PadSlot = 0;
        Bump();
    }
    /// <summary>Sets highlighted Controller slot on the current page.</summary>
    public void SetPadSelectedSlot(int slot) { scroll.PadSlot = Math.Clamp(slot, 0, Math.Max(0, GetPadVisibleCount() - 1)); Bump(); }
    /// <summary>Returns the count of Controller rows visible on the active page.</summary>
    public int GetPadVisibleCount() => Math.Min(PadPageSize, Math.Max(0, padActions.Count - scroll.PadPage * PadPageSize));
    /// <summary>Returns the Controller action definition at page slot <paramref name="slot"/>, or <c>null</c>.</summary>
    public InputActionDefinition? GetPadActionAt(int slot) =>
        (uint)(scroll.PadPage * PadPageSize + slot) < (uint)padActions.Count ? padActions[scroll.PadPage * PadPageSize + slot] : null;

    /// <summary>Closes the Controls overlay cleanly.</summary>
    public void Close() { BlurSearch(); controlsMenu.CancelRebind(); modals.CloseAll(); overlays.Close(); }

    /// <summary>Clears transient state when unmounting the Controls screen.</summary>
    public void Reset()
    {
        BlurSearch();
        controlsMenu.CancelRebind();
        modals.Reset();
        screen = new() { SearchQuery = string.Empty };
        scroll = default;
    }

    private void RebuildLists()
    {
        AppModernControlsCatalog.BuildKbmRows(
            controlsMenu, screen.IsModernProfile, screen.KbmCategoryIndex, screen.OnlyModified, screen.SearchQuery, expanded, kbmRows);
        scroll.Kbm.SyncTotal(kbmRows.Count, KbmVisibleRows);
        AppModernControlsCatalog.BuildControllerActions(controlsMenu, padActions);
        scroll.PadPage = Math.Clamp(scroll.PadPage, 0, PadPageCount - 1);
        scroll.PadSlot = Math.Clamp(scroll.PadSlot, 0, Math.Max(0, GetPadVisibleCount() - 1));
        modals.SyncCatalog(screen.IsControllerScreen);
    }

    private bool HasStick(InputActionId id, GamepadStick stick)
    {
        if (!controlsMenu.Actions.TryGetDefinition(id, out var def))
            return false;

        var target = InputBinding.Stick(stick);

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (def.Bindings[i].Equals(target))
                return true;
        }

        return false;
    }

    private void Bump()
    {
        RebuildLists();
        screen.UiRevision++;
    }

    private struct ScreenState
    {
        public bool Initialized;
        public bool IsControllerScreen;
        public bool IsSettingsTab;
        public bool AdvancedSettingsOpen;
        public bool IsModernProfile;
        public int KbmCategoryIndex;
        public bool OnlyModified;
        public string SearchQuery;
        public bool SearchFocused;
        public InputContextLease SearchLease;
        public int UiRevision;
    }

    private struct ScrollState
    {
        public ModernListScroll Kbm;
        public int PadPage;
        public int PadSlot;
    }
}
