namespace ArenaRE;

/// <summary>Instant Modern UI travel-map state transitions with all classic palette fades, holds, and dissolves removed.</summary>
internal static class WorldTravelMapModernTransitions
{
    /// <summary>Clears any opening black-VRAM hold or fade for Modern UI.</summary>
    public static void ResetOpening(WorldTravelMapRuntime runtime)
    {
        runtime.Transition.HoldBlackVram = false;
        runtime.Fade.Reset();
    }

    /// <summary>Switches directly to a province map without fade-out, direct palette upload, or full hold.</summary>
    public static void OpenProvince(
        WorldTravelMapRuntime runtime,
        WorldTravelMapRenderer renderer,
        int provinceIndex,
        Action finishOpen)
    {
        runtime.View.SelectedProvince = Math.Clamp(provinceIndex, 0, WorldTravelLocationRules.ImperialProvinceIndex);
        runtime.View.HoveredLocationIdx = 0;
        runtime.View.BlinkCounter = 0;
        runtime.View.Phase = TravelPhase.ProvinceMap;
        renderer.ApplyProvincePaletteOnly();
        runtime.Fade.Reset();
        finishOpen();
    }

    /// <summary>Returns directly from a province map to the Tamriel world map.</summary>
    public static void CloseProvince(WorldTravelMapRuntime runtime)
    {
        runtime.View.SelectedProvince = -1;
        runtime.View.Phase = TravelPhase.WorldMap;
        runtime.Transition.HoldBlackVram = false;
        runtime.Fade.Reset();
    }

    /// <summary>Opens the Journey Summary modal immediately without pixel dissolve.</summary>
    public static void OpenJourneySummary(AppMenuHost host, WorldTravelMapRuntime runtime)
    {
        runtime.View.Phase = TravelPhase.JourneySummary;
        runtime.Transition.ModalDissolvingOut = false;
        host.Dissolve.Cancel();
    }

    /// <summary>Dismisses the Journey Summary modal back to the province map without pixel dissolve.</summary>
    public static void DismissJourneySummary(AppMenuHost host, WorldTravelMapRuntime runtime)
    {
        runtime.Transition.ModalDissolvingOut = false;
        runtime.View.Phase = TravelPhase.ProvinceMap;
        runtime.View.BlinkCounter++;
        host.Dissolve.Cancel();
    }

    /// <summary>Executes overland travel immediately without province fade-out or Tamriel fade-in.</summary>
    public static void ExecuteOverland(WorldTravelMapRuntime runtime, Action executeJourney)
    {
        runtime.Transition.HoldBlackVram = false;
        runtime.Fade.Reset();
        executeJourney();
    }

    /// <summary>Presents a dungeon splash immediately or enters the destination level with zero fades/black holds.</summary>
    public static void FinishArrival(
        AppMenuHost host,
        AppWorldLifecycle lifecycle,
        WorldTravelMapRuntime runtime,
        in TravelArrivalResult arrival)
    {
        if (arrival.ShowDungeonSplash)
        {
            runtime.Modal.SplashImageName = arrival.SplashImageName;
            runtime.Modal.SplashLines = arrival.SplashLines;
            runtime.Transition.HoldDepartureCursorOnBlack = false;
            runtime.Transition.HoldBlackVram = false;
            runtime.View.Phase = TravelPhase.DungeonSplash;
            runtime.Fade.Reset();
            return;
        }

        EnterLevelImmediate(host, lifecycle, runtime);
    }

    /// <summary>Restores the world palette and enters the active destination level immediately.</summary>
    public static void EnterLevelImmediate(AppMenuHost host, AppWorldLifecycle lifecycle, WorldTravelMapRuntime runtime)
    {
        runtime.Transition.HoldDepartureCursorOnBlack = false;
        runtime.Transition.HoldBlackVram = false;
        runtime.Transition.HoldWorldPalette = false;

        if (host.Assets.WorldPalette != null)
            host.Screen.SetPalette(host.Assets.WorldPalette);

        runtime.Fade.Reset();
        lifecycle.EnterActiveLevel();
    }
}
