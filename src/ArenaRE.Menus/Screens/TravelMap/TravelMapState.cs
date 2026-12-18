namespace ArenaRE;

/// <summary>Interactive Tamriel World Map and 9-Province Fast-Travel Map state.</summary>
[World]
public class TravelMapState(
    AppMenuHost host,
    WorldTravelMapRuntime runtime,
    WorldTravelMapTransitions transitions,
    WorldTravelMapController controller,
    WorldTravelMapSearchController searchController) : State, ITextEntryScreen
{
    private const double BlinkTickIntervalSeconds = 1.0 / 12.0;

    /// <inheritdoc />
    public bool IsTextEntryActive => runtime.View.Phase == TravelPhase.SearchInput;

    /// <summary>Gets whether a VGA palette fade or timed black/DAC hold is currently active.</summary>
    public bool IsFading => runtime.Fade.IsFading;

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

        runtime.View.BlinkTimer += delta;

        while (runtime.View.BlinkTimer >= BlinkTickIntervalSeconds)
        {
            runtime.View.BlinkTimer -= BlinkTickIntervalSeconds;
            runtime.View.BlinkCounter++;
        }

        var clicked = host.CanAcceptRawClick && !runtime.Transition.AwaitingModalMouseRelease && host.Mouse.IsMainPressed();
        DispatchPhaseUpdate(clicked);
    }

    /// <inheritdoc />
    public override void Render() => transitions.RenderFrame();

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
                if (searchController.UpdateSearchInput() is var matched and >= 0)
                    controller.SelectProvinceDestinationByIndex(matched);
                break;
            case TravelPhase.SearchList:
                if (searchController.UpdateSearchList(clicked) is var picked and >= 0)
                    controller.SelectProvinceDestinationByIndex(picked);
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
