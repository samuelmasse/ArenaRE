namespace ArenaRE;

/// <summary>
/// Central application-scoped coordinator mounting a two-layer Modern UI stack (persistent base screen/HUD
/// plus floating modal/dialogue overlay) over active <see cref="RootState"/> screens when <c>F6</c> Modern UI is active.
/// </summary>
[App]
public class AppModernUiHost(
    RootState rootState,
    RootUi ui,
    AppRenderSettings renderSettings,
    AppOverlayInput overlayInput,
    ArenaRetroTheme theme,
    ModernScreenLayerStack layers,
    ModernPlayScreenViews playViews,
    ModernMenuScreenViews menuViews,
    ModernStartupScreenViews startupViews)
{
    private HostState state;

    /// <summary>Gets whether a Modern UI modal or overlay is currently capturing keyboard/gamepad focus.</summary>
    public bool IsModalCapturingInput => menuViews.Overlays.IsOpen;
    /// <summary>Gets whether the radial Quick Menu (<c>Tab</c> / <c>B</c>) is currently open in live gameplay.</summary>
    public bool IsQuickMenuOpen => playViews.GameplayInput.IsQuickMenuOpen;
    /// <summary>Gets whether a Modern UI view is currently mounted and owning the active screen.</summary>
    public bool IsOwningScreen => layers.IsOwningScreen;

    /// <summary>Toggles the retro-2D Display &amp; Audio Settings modal when Modern UI is active.</summary>
    public void ToggleDisplayAudioOverlay() => menuViews.Overlays.Toggle(ModernOverlayKind.DisplayAudio);

    /// <summary>Synchronizes the persistent base and floating overlay UI layers with <see cref="RootState.Current"/>.</summary>
    public void Update(double delta)
    {
        theme.Focus.Update();
        var before = CaptureSyncKey();
        RunSync(delta, pollInput: true);

        if (HasSyncKeyChanged(in before))
            RunSync(delta, pollInput: false);

        state.LastSync = CaptureSyncKey();
    }

    /// <summary>
    /// Re-synchronizes mounted Modern UI layers immediately after <see cref="RootState.Current"/> updates and before rendering,
    /// eliminating single-frame flashes of classic screens or stale overlays across state and modal transitions.
    /// </summary>
    public void SyncAfterStateUpdate(double delta)
    {
        if (!renderSettings.IsModernUiActive && !IsOwningScreen)
            return;

        if (!HasSyncKeyChanged(in state.LastSync))
            return;

        RunSync(delta, pollInput: false);
        state.LastSync = CaptureSyncKey();
    }

    /// <summary>Unmounts all active Modern UI trees and disposes procedural and unpacked GPU textures.</summary>
    public void Unload()
    {
        UnmountAll(resetPitch: true);
        overlayInput.SetModernUiState(owningScreen: false, modalOpen: false);
        state.LastSync = default;
        theme.DisposeAll();
    }

    private void RunSync(double delta, bool pollInput)
    {
        if (!renderSettings.IsModernUiActive || overlayInput.IsDisplaySettingsOpen)
        {
            menuViews.Overlays.Close();
            UnmountAll(resetPitch: !renderSettings.IsModernUiActive);
            overlayInput.SetModernUiState(owningScreen: false, modalOpen: false);
            return;
        }

        if (UpdateSettingsOverlay(delta, pollInput))
        {
            layers.UnmountKeyboard();
            menuViews.VirtualKeyboard.Reset();
            return;
        }

        var kbOpen = menuViews.VirtualKeyboard.UpdateForState(rootState.Current, pollInput);
        var screenPoll = pollInput && !kbOpen;

        if (rootState.Current is LevelPlayState play)
        {
            UpdateLevelPlayView(play, delta, screenPoll);
            SyncVirtualKeyboardLayer(kbOpen);
            return;
        }

        ReleaseGameplayInput();

        if (UpdateSubscreenView(delta, screenPoll))
        {
            SyncVirtualKeyboardLayer(kbOpen);
            return;
        }

        UnmountAll(resetPitch: false);
        overlayInput.SetModernUiState(owningScreen: false, modalOpen: false);

        if (pollInput)
            startupViews.PollCutsceneInput(rootState.Current);
    }

    private void SyncVirtualKeyboardLayer(bool kbOpen)
    {
        if (kbOpen)
            layers.EnsureKeyboard(() => menuViews.VirtualKeyboard.Create(ui.Default.Root));
        else layers.UnmountKeyboard();
    }

    private bool UpdateSettingsOverlay(double delta, bool pollInput)
    {
        if (menuViews.Overlays.Active == ModernOverlayKind.None)
            return false;

        ReleaseGameplayInput();
        RefreshPersistentHudIfActive(delta, suppressMessages: true);

        if (menuViews.Overlays.Active == ModernOverlayKind.Controls)
        {
            layers.EnsureOverlay(ModernScreenKind.Controls, () => menuViews.Controls.Create(ui.Default.Root));
            menuViews.Controls.Update(pollInput);
        }
        else if (menuViews.Overlays.Active == ModernOverlayKind.DisplayAudio)
        {
            layers.EnsureOverlay(ModernScreenKind.DisplayAudio, () => menuViews.DisplayAudio.Create(ui.Default.Root));
            menuViews.DisplayAudio.Update(pollInput);
        }

        overlayInput.SetModernUiState(owningScreen: true, modalOpen: true);
        return true;
    }

    private void UpdateLevelPlayView(LevelPlayState play, double delta, bool pollInput)
    {
        state.ActiveLevelPlay = play;
        layers.EnsureBase(ModernScreenKind.GameplayHud, () => playViews.Hud.Create(ui.Default.Root));
        var modal = play.CurrentModal;

        if (modal == ActivePlayModal.None)
        {
            theme.Focus.ClearKeyboardNavigation();
            state.LastPlay = play;
            layers.UnmountOverlay();

            if (pollInput)
                playViews.GameplayInput.Update(play, delta);
            else playViews.GameplayInput.PrimeWithoutInput(play);

            var quickOpen = playViews.GameplayInput.IsQuickMenuOpen;
            playViews.Hud.Update(
                play,
                renderSettings,
                delta,
                overlayActive: quickOpen,
                suppressMessages: quickOpen,
                hasMeleeDirection: playViews.GameplayInput.HasMeleeDirection,
                meleeDirectionOffset: playViews.GameplayInput.MeleeDirectionOffset);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: quickOpen);
            return;
        }

        ReleaseGameplayInput();
        playViews.Hud.Update(play, renderSettings, delta, overlayActive: true, suppressMessages: false);

        if (modal is ActivePlayModal.Options or ActivePlayModal.QuitConfirm)
        {
            layers.EnsureOverlay(ModernScreenKind.EscapeMenu, () => menuViews.Escape.Create(ui.Default.Root));
            menuViews.Escape.Update(play, pollInput);
        }
        else if (modal is ActivePlayModal.CampRest or ActivePlayModal.CampHoursPrompt or ActivePlayModal.StatusDetail)
        {
            layers.EnsureOverlay(ModernScreenKind.CampStatus, () => menuViews.CampStatus.Create(ui.Default.Root));
            menuViews.CampStatus.Update(play, pollInput);
        }
        else
        {
            layers.EnsureOverlay(ModernScreenKind.PlayModals, () => menuViews.PlayModals.Create(ui.Default.Root));
            menuViews.PlayModals.Update(play, pollInput);
        }

        overlayInput.SetModernUiState(owningScreen: true, modalOpen: true);
    }

    private bool UpdateSubscreenView(double delta, bool pollInput)
    {
        if (rootState.Current is NpcTalkState npcTalk)
        {
            if (state.ActiveLevelPlay != null)
            {
                layers.EnsureBase(ModernScreenKind.GameplayHud, () => playViews.Hud.Create(ui.Default.Root));
                playViews.Hud.Update(state.ActiveLevelPlay, renderSettings, delta, overlayActive: true, suppressMessages: true);
            }
            else layers.UnmountBase();

            layers.EnsureOverlay(ModernScreenKind.NpcTalk, () => playViews.NpcTalk.Create(ui.Default.Root));
            playViews.NpcTalk.Update(npcTalk, pollInput);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        layers.UnmountOverlay();

        if (rootState.Current is AutomapState or LogbookState
            || (rootState.Current is TravelMapState travel && travel.Runtime.View.Phase != TravelPhase.Traveling))
        {
            layers.EnsureBase(ModernScreenKind.ParchmentScroll, () => playViews.Scroll.Create(ui.Default.Root));
            playViews.Scroll.Update(rootState.Current, delta, pollInput);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        if (rootState.Current is CharSheetState charSheet)
        {
            layers.EnsureBase(ModernScreenKind.CharSheet, () => playViews.CharSheet.Create(ui.Default.Root));
            playViews.CharSheet.Update(charSheet, pollInput);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        if (rootState.Current is ShopServiceState shop)
        {
            if (shop.CurrentOverlay == ShopOverlayKind.Spellmaker)
            {
                layers.EnsureBase(ModernScreenKind.Spellmaker, () => playViews.Spellmaker.Create(ui.Default.Root));
                playViews.Spellmaker.Update(shop, pollInput);
            }
            else
            {
                layers.EnsureBase(ModernScreenKind.Shop, () => playViews.Shop.Create(ui.Default.Root));
                playViews.Shop.Update(shop, pollInput);
            }

            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        return UpdateOutOfWorldScreen(pollInput);
    }

    private bool UpdateOutOfWorldScreen(bool pollInput)
    {
        switch (rootState.Current)
        {
            case LoadSaveState loadSave:
                MountOutOfWorld(ModernScreenKind.SaveLoad, () => menuViews.SaveLoad.Create(ui.Default.Root));
                menuViews.SaveLoad.Update(loadSave, pollInput);
                return true;
            case TitleMenuState title:
                MountOutOfWorld(ModernScreenKind.TitleMenu, () => startupViews.Title.Create(ui.Default.Root));
                startupViews.Title.Update(title, pollInput);
                return true;
            case CharCreationState charGen:
                MountOutOfWorld(ModernScreenKind.CharGen, () => startupViews.CharGen.Create(ui.Default.Root));
                startupViews.CharGen.Update(charGen, pollInput);
                return true;
            case VisionState vision:
                MountOutOfWorld(ModernScreenKind.Cutscene, () => startupViews.Cutscene.Create(ui.Default.Root));
                startupViews.Cutscene.UpdateVision(vision, pollInput);
                return true;
            case EndingSequenceState ending:
                MountOutOfWorld(ModernScreenKind.Cutscene, () => startupViews.Cutscene.Create(ui.Default.Root));
                startupViews.Cutscene.UpdateEnding(ending, pollInput);
                return true;
            default:
                return false;
        }
    }

    private SyncKey CaptureSyncKey()
    {
        var cur = rootState.Current;
        return new(
            cur,
            cur is LevelPlayState lp ? lp.CurrentModal : ActivePlayModal.None,
            cur is ShopServiceState sh ? sh.CurrentOverlay : ShopOverlayKind.None,
            cur is TravelMapState tr ? tr.Runtime.View.Phase : TravelPhase.WorldMap,
            menuViews.Overlays.Active,
            renderSettings.IsModernUiActive,
            overlayInput.IsDisplaySettingsOpen);
    }

    private bool HasSyncKeyChanged(in SyncKey prev)
    {
        var now = CaptureSyncKey();
        return !ReferenceEquals(now.State, prev.State)
            || now.PlayModal != prev.PlayModal
            || now.ShopOverlay != prev.ShopOverlay
            || now.TravelPhase != prev.TravelPhase
            || now.SettingsOverlay != prev.SettingsOverlay
            || now.ModernUiActive != prev.ModernUiActive
            || now.DisplaySettingsOpen != prev.DisplaySettingsOpen;
    }

    private void MountOutOfWorld(ModernScreenKind kind, Func<EntMut> create)
    {
        state.ActiveLevelPlay = null;
        layers.EnsureBase(kind, create);
        overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
    }

    private void RefreshPersistentHudIfActive(double delta, bool suppressMessages)
    {
        if (layers.BaseKind == ModernScreenKind.GameplayHud && state.ActiveLevelPlay != null)
            playViews.Hud.Update(state.ActiveLevelPlay, renderSettings, delta, overlayActive: true, suppressMessages: suppressMessages);
    }

    private void ReleaseGameplayInput(bool resetPitch = false)
    {
        if (state.LastPlay == null && !resetPitch)
            return;

        playViews.GameplayInput.Release(state.LastPlay, resetPitch);
        state.LastPlay = null;
    }

    private void UnmountAll(bool resetPitch)
    {
        theme.Focus.ClearKeyboardNavigation();
        ReleaseGameplayInput(resetPitch);
        layers.UnmountAll();

        if (resetPitch)
            state.ActiveLevelPlay = null;
    }

    private readonly record struct SyncKey(
        State? State,
        ActivePlayModal PlayModal,
        ShopOverlayKind ShopOverlay,
        TravelPhase TravelPhase,
        ModernOverlayKind SettingsOverlay,
        bool ModernUiActive,
        bool DisplaySettingsOpen);

    private struct HostState
    {
        public LevelPlayState? LastPlay;
        public LevelPlayState? ActiveLevelPlay;
        public SyncKey LastSync;
    }
}
