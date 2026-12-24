namespace ArenaRE;

/// <summary>Interactive Tamriel World Map and 9-Province Fast-Travel Map state.</summary>
[World]
public class TravelMapState(
    AppMenuHost host,
    WorldTravelMapRuntime runtime,
    WorldTravelMapTransitions transitions,
    WorldTravelMapController controller,
    WorldTravelMapSearchController searchController,
    WorldTravelMapOverlayRenderer overlays) : State, ITextEntryScreen
{
    private const double BlinkTickIntervalSeconds = 1.0 / 12.0;

    /// <inheritdoc />
    public bool IsTextEntryActive => runtime.View.Phase == TravelPhase.SearchInput;

    /// <summary>Gets whether a VGA palette fade or timed black/DAC hold is currently active.</summary>
    public bool IsFading => runtime.Fade.IsFading || runtime.Transition.WaitingExitPitTick;

    /// <summary>Gets whether the hotkey departure tail frame is waiting for a single game tick before fading out.</summary>
    public bool IsWaitingExitPitTick => runtime.Transition.WaitingExitPitTick;

    /// <summary>Gets whether an LCG pixel dissolve modal transition is currently active.</summary>
    public bool IsDissolving => host.Dissolve.IsActive;

    /// <summary>Gets whether the Tamriel World Map is active.</summary>
    public bool IsWorldMapOpen => runtime.View.Phase == TravelPhase.WorldMap;

    /// <summary>Gets whether a Province Map is active.</summary>
    public bool IsProvinceMapOpen => runtime.View.Phase == TravelPhase.ProvinceMap;

    /// <summary>Gets whether the travel screen is currently displaying a main-quest dungeon splash screen.</summary>
    public bool IsDungeonSplashOpen => runtime.View.Phase == TravelPhase.DungeonSplash;

    /// <summary>Gets whether the Journey Summary parchment box is open.</summary>
    public bool IsJourneySummaryOpen => runtime.View.Phase == TravelPhase.JourneySummary;

    /// <summary>Gets or sets the indoor travel override flag set when exiting a dungeon via stairs.</summary>
    public bool AllowIndoorOverride
    {
        get => runtime.View.AllowIndoorOverride;
        set => runtime.View.AllowIndoorOverride = value;
    }

    /// <summary>Gets the live travel map runtime state for Modern UI inspection.</summary>
    public WorldTravelMapRuntime Runtime => runtime;

    /// <summary>Opens the selected 0..8 Tamriel province map.</summary>
    public void ModernOpenProvince(int provinceIndex) => controller.OpenProvince(provinceIndex);

    /// <summary>Returns from a province map back to the Tamriel world map.</summary>
    public void ModernCloseProvince() => transitions.CloseProvinceMap();

    /// <summary>Selects a province destination by index and opens its Journey Summary.</summary>
    public void ModernSelectDestination(int locationIndex) => controller.SelectProvinceDestinationByIndex(locationIndex);

    /// <summary>Opens the province Find search prompt.</summary>
    public void ModernBeginSearch() => searchController.BeginSearchPrompt();

    /// <summary>Submits the active province Find search query from Modern UI.</summary>
    public void ModernSubmitSearch()
    {
        if (searchController.SubmitSearchQuery() is var matched and >= 0)
            controller.SelectProvinceDestinationByIndex(matched);
    }

    /// <summary>Hit-tests a classic 320x200 Tamriel world map coordinate (-1 if none).</summary>
    public int ModernHitTestWorldProvince(Vec2i classicPt) => controller.HitTestWorldProvince(classicPt);

    /// <summary>Highlights hovered province <paramref name="provinceIndex"/> on the Tamriel world map.</summary>
    public void ModernHoverWorldProvince(int provinceIndex) => controller.HoverWorldProvince(provinceIndex);

    /// <summary>Hit-tests a classic 320x200 province map coordinate against the bottom buttons (1 Travel, 2 Exit, 3 Find).</summary>
    public int ModernHitTestProvinceButton(Vec2i classicPt) => controller.HitTestProvinceButton(classicPt);

    /// <summary>Hit-tests a classic 320x200 province map coordinate against visible locations (-1 if none).</summary>
    public int ModernHitTestProvinceLocation(Vec2i classicPt) => controller.HitTestProvinceLocation(classicPt);

    /// <summary>Highlights hovered location <paramref name="locationIndex"/> on the active province map.</summary>
    public void ModernHoverProvinceLocation(int locationIndex) => controller.HoverProvinceLocation(locationIndex);

    /// <summary>Initiates overland travel to the currently selected province destination.</summary>
    public void ModernExecuteTravel() => controller.ExecuteSelectedTravel();

    /// <summary>Confirms or dismisses the active travel dialog (Journey Summary, Unwell Confirm, Notice, Arrival, or Splash).</summary>
    public void ModernConfirmActivePhase() => controller.ConfirmActivePhase();

    /// <summary>Cancels or steps back from the active travel dialog or closes the map to the level.</summary>
    public void ModernCancelActivePhase() => controller.CancelActivePhase();

    /// <summary>Draws the live travel map pixels into the classic framebuffer without presenting.</summary>
    public void ModernDrawPixels() => transitions.ModernDrawPixels();

    /// <summary>Closes the travel map and returns to live 3D gameplay.</summary>
    public void ModernCloseToLevel() => transitions.ReturnToCurrentLevel();

    /// <inheritdoc />
    public override void Load() => controller.InitializeOnLoad();

    /// <inheritdoc />
    public override void Update(double delta)
    {
        runtime.View.CursorPos = host.CursorPosition;

        if (transitions.StepFadeAndDissolve(delta))
            return;

        if (host.IsOverlayCapturingInput)
            return;

        if (runtime.View.Phase == TravelPhase.ProvinceMap)
        {
            runtime.View.BlinkTimer += delta;

            while (runtime.View.BlinkTimer >= BlinkTickIntervalSeconds)
            {
                runtime.View.BlinkTimer -= BlinkTickIntervalSeconds;
                runtime.View.BlinkCounter++;
            }
        }

        if (host.Overlay.IsModernUiOwningScreen)
        {
            if (runtime.View.Phase == TravelPhase.SearchInput)
                searchController.UpdateSearchInput(controller.SelectProvinceDestinationByIndex);

            return;
        }

        var clicked = host.CanAcceptRawClick && !runtime.Transition.AwaitingModalMouseRelease && host.Mouse.IsMainPressed();
        DispatchPhaseUpdate(clicked);
    }

    /// <inheritdoc />
    public override void Render() =>
        transitions.RenderFrame(() => overlays.DrawSearchInputEdit(searchController.SearchEdit, true));

    private void DispatchPhaseUpdate(bool clicked)
    {
        switch (runtime.View.Phase)
        {
            case TravelPhase.RefusalNotice:
                controller.UpdateNoticeModal(clicked);
                break;
            case TravelPhase.WorldMap:
                controller.UpdateWorldMap(clicked);
                break;
            case TravelPhase.ProvinceMap:
                if (controller.UpdateProvinceMap(clicked))
                    searchController.BeginSearchPrompt();
                break;
            case TravelPhase.SearchInput:
                searchController.UpdateSearchInput(controller.SelectProvinceDestinationFromSearch);
                break;
            case TravelPhase.SearchList:
                if (searchController.UpdateSearchList(clicked) is var picked and >= 0)
                    controller.SelectProvinceDestinationFromSearch(picked);
                break;
            case TravelPhase.JourneySummary:
                controller.UpdateJourneySummary(clicked);
                break;
            case TravelPhase.UnwellConfirm:
                controller.UpdateUnwellConfirm(clicked);
                break;
            case TravelPhase.ArrivalNotice:
                controller.UpdateArrivalNotice(clicked);
                break;
            case TravelPhase.DungeonSplash:
                controller.UpdateDungeonSplash(clicked);
                break;
        }
    }
}
