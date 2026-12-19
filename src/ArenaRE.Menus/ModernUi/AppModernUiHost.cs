namespace ArenaRE;

/// <summary>
/// Central application-scoped coordinator mounting and updating retro-textured Modern UI views
/// over active <see cref="RootState"/> screens when <see cref="AppRenderSettings.IsModernUiActive"/> is enabled.
/// </summary>
[App]
public class AppModernUiHost(
    RootState rootState,
    RootUi ui,
    AppRenderSettings renderSettings,
    AppOverlayInput overlayInput,
    ArenaRetroTheme theme,
    ModernPlayScreenViews playViews,
    ModernMenuScreenViews menuViews,
    ModernStartupScreenViews startupViews)
{
    private HostState state;

    /// <summary>Gets whether a Modern UI modal or overlay is currently capturing keyboard/gamepad focus.</summary>
    public bool IsModalCapturingInput => menuViews.Overlays.IsOpen;

    /// <summary>Gets whether a Modern UI view is currently mounted and owning the active screen.</summary>
    public bool IsOwningScreen => state.ActiveKind != ModernScreenKind.None;

    /// <summary>Toggles the retro-2D Display &amp; Audio Settings modal when Modern UI is active.</summary>
    public void ToggleDisplayAudioOverlay() => menuViews.Overlays.Toggle(ModernOverlayKind.DisplayAudio);

    /// <summary>Synchronizes the active Modern UI screen tree with <see cref="RootState.Current"/> and <c>F6</c> mode.</summary>
    public void Update(double delta)
    {
        if (!renderSettings.IsModernUiActive || overlayInput.IsDisplaySettingsOpen)
        {
            menuViews.Overlays.Close();
            UnmountCurrent();
            overlayInput.SetModernUiState(owningScreen: false, modalOpen: false);
            return;
        }

        if (menuViews.Overlays.Active == ModernOverlayKind.Controls)
        {
            ReleaseGameplayInput();
            EnsureMounted(ModernScreenKind.Controls, () => menuViews.Controls.Create(ui.Default.Root));
            menuViews.Controls.Update();
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: true);
            return;
        }

        if (menuViews.Overlays.Active == ModernOverlayKind.DisplayAudio)
        {
            ReleaseGameplayInput();
            EnsureMounted(ModernScreenKind.DisplayAudio, () => menuViews.DisplayAudio.Create(ui.Default.Root));
            menuViews.DisplayAudio.Update();
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: true);
            return;
        }

        if (rootState.Current is LevelPlayState play && !play.IsModalDissolving)
        {
            if (UpdateLevelPlayView(play, delta))
                return;
        }

        ReleaseGameplayInput();

        if (UpdateSubscreenView(delta))
            return;

        UnmountCurrent();
        overlayInput.SetModernUiState(owningScreen: false, modalOpen: false);
        startupViews.PollCutsceneInput(rootState.Current);
    }

    /// <summary>Unmounts any active Modern UI tree and disposes all procedural and unpacked GPU textures.</summary>
    public void Unload()
    {
        UnmountCurrent();
        overlayInput.SetModernUiState(owningScreen: false, modalOpen: false);
        theme.DisposeAll();
    }

    private bool UpdateLevelPlayView(LevelPlayState play, double delta)
    {
        var modal = play.CurrentModal;

        if (modal == ActivePlayModal.None)
        {
            state.LastPlay = play;
            EnsureMounted(ModernScreenKind.GameplayHud, () => playViews.Hud.Create(ui.Default.Root));
            playViews.GameplayInput.Update(play, delta);
            playViews.Hud.Update(play, renderSettings, delta);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: playViews.GameplayInput.IsWheelOpen);
            return true;
        }

        ReleaseGameplayInput();

        if (modal is ActivePlayModal.Options or ActivePlayModal.QuitConfirm)
        {
            EnsureMounted(ModernScreenKind.EscapeMenu, () => menuViews.Escape.Create(ui.Default.Root));
            menuViews.Escape.Update(play);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: true);
            return true;
        }

        if (modal is ActivePlayModal.CampRest or ActivePlayModal.CampHoursPrompt or ActivePlayModal.StatusDetail)
        {
            EnsureMounted(ModernScreenKind.CampStatus, () => menuViews.CampStatus.Create(ui.Default.Root));
            menuViews.CampStatus.Update(play);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: true);
            return true;
        }

        EnsureMounted(ModernScreenKind.PlayModals, () => menuViews.PlayModals.Create(ui.Default.Root));
        menuViews.PlayModals.Update(play);
        overlayInput.SetModernUiState(owningScreen: true, modalOpen: true);
        return true;
    }

    private bool UpdateSubscreenView(double delta)
    {
        if (rootState.Current is AutomapState or LogbookState
            || (rootState.Current is TravelMapState travel && travel.Runtime.View.Phase != TravelPhase.Traveling))
        {
            EnsureMounted(ModernScreenKind.ParchmentScroll, () => playViews.Scroll.Create(ui.Default.Root));
            playViews.Scroll.Update(rootState.Current, delta);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        if (rootState.Current is CharSheetState charSheet)
        {
            EnsureMounted(ModernScreenKind.CharSheet, () => playViews.CharSheet.Create(ui.Default.Root));
            playViews.CharSheet.Update(charSheet);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        if (rootState.Current is NpcTalkState npcTalk)
        {
            EnsureMounted(ModernScreenKind.NpcTalk, () => playViews.NpcTalk.Create(ui.Default.Root));
            playViews.NpcTalk.Update(npcTalk);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        if (rootState.Current is ShopServiceState shop && shop.CurrentOverlay != ShopOverlayKind.Spellmaker)
        {
            EnsureMounted(ModernScreenKind.Shop, () => playViews.Shop.Create(ui.Default.Root));
            playViews.Shop.Update(shop);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        if (rootState.Current is LoadSaveState loadSave)
        {
            EnsureMounted(ModernScreenKind.SaveLoad, () => menuViews.SaveLoad.Create(ui.Default.Root));
            menuViews.SaveLoad.Update(loadSave);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        if (rootState.Current is TitleMenuState title)
        {
            EnsureMounted(ModernScreenKind.TitleMenu, () => startupViews.Title.Create(ui.Default.Root));
            startupViews.Title.Update(title);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        if (rootState.Current is CharCreationState charGen)
        {
            EnsureMounted(ModernScreenKind.CharGen, () => startupViews.CharGen.Create(ui.Default.Root));
            startupViews.CharGen.Update(charGen);
            overlayInput.SetModernUiState(owningScreen: true, modalOpen: false);
            return true;
        }

        return false;
    }

    private void ReleaseGameplayInput()
    {
        if (state.LastPlay == null)
            return;

        playViews.GameplayInput.Release(state.LastPlay);
        state.LastPlay = null;
    }

    private void EnsureMounted(ModernScreenKind kind, Func<EntMut> create)
    {
        if (state.ActiveKind == kind && state.RootNode.IsAlive)
            return;

        UnmountCurrent();
        state.RootNode = create();
        state.ActiveKind = kind;
    }

    private void UnmountCurrent()
    {
        ReleaseGameplayInput();

        if (state.RootNode.IsAlive)
            NodesRemove(ui.Default.Root, state.RootNode);

        switch (state.ActiveKind)
        {
            case ModernScreenKind.GameplayHud: playViews.Hud.Reset(); break;
            case ModernScreenKind.ParchmentScroll: playViews.Scroll.Reset(); break;
            case ModernScreenKind.CharSheet: playViews.CharSheet.Reset(); break;
            case ModernScreenKind.NpcTalk: playViews.NpcTalk.Reset(); break;
            case ModernScreenKind.Shop: playViews.Shop.Reset(); break;
            case ModernScreenKind.EscapeMenu: menuViews.Escape.Reset(); break;
            case ModernScreenKind.SaveLoad: menuViews.SaveLoad.Reset(); break;
            case ModernScreenKind.CampStatus: menuViews.CampStatus.Reset(); break;
            case ModernScreenKind.PlayModals: menuViews.PlayModals.Reset(); break;
            case ModernScreenKind.Controls: menuViews.Controls.Reset(); break;
        }

        state.RootNode = default;
        state.ActiveKind = ModernScreenKind.None;
    }

    private enum ModernScreenKind
    {
        None = 0,
        GameplayHud = 1,
        ParchmentScroll = 2,
        CharSheet = 3,
        NpcTalk = 4,
        Shop = 5,
        EscapeMenu = 6,
        SaveLoad = 7,
        CampStatus = 8,
        PlayModals = 9,
        Controls = 10,
        DisplayAudio = 11,
        TitleMenu = 12,
        CharGen = 13,
    }

    private struct HostState
    {
        public EntMut RootNode;
        public ModernScreenKind ActiveKind;
        public LevelPlayState? LastPlay;
    }
}
