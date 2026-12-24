namespace ArenaRE;

/// <summary>Drives overland departure fades, dungeon splash reveals, world-palette upload, and level return transitions.</summary>
[World]
public class WorldTravelArrivalTransitions(
    AppMenuHost host,
    AppWorldLifecycle lifecycle,
    WorldTravelMapRuntime runtime,
    WorldTravelMapRenderer renderer)
{
    /// <summary>Fades out the province map, uploads the Tamriel travel palette, and invokes <paramref name="executeJourney"/>.</summary>
    public void StartOverlandFadeAndExecute(Action executeJourney)
    {
        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.ExecuteOverland(runtime, executeJourney);
            return;
        }

        runtime.Transition.FadeOutCursorPos = runtime.View.CursorPos;
        runtime.Fade.StartFadeOut(() =>
        {
            runtime.View.Phase = TravelPhase.Traveling;
            runtime.Transition.HoldBlackVram = true;
            renderer.ApplyWorldMapPaletteOnly();
            runtime.Fade.StartFadeIn(
                ClassicPaletteFade.DefaultFadeInSteps,
                ClassicPaletteFade.FastFadeRetraces,
                executeJourney);
        }, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Runs the departure fade into either the main-quest dungeon splash or the active destination level.</summary>
    public void FinishArrivalTransition(in TravelArrivalResult arrival)
    {
        runtime.Transition.TotalJourneyDays = arrival.TotalJourneyDays;
        runtime.Transition.TravelAnimFrame = arrival.FinalAnimFrame;
        runtime.View.Phase = TravelPhase.Traveling;
        runtime.ClearChosenDestination();
        runtime.Transition.HoldBlackVram = false;

        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.FinishArrival(host, lifecycle, runtime, in arrival);
            return;
        }

        if (arrival.ShowDungeonSplash)
        {
            StartDungeonSplashReveal(arrival.SplashImageName, arrival.SplashLines);
            return;
        }

        runtime.Fade.StartFadeOut(() =>
        {
            runtime.Transition.HoldDepartureCursorOnBlack = true;
            runtime.Fade.StartBlackHold(ClassicPaletteFade.FastFadeRetraces, UploadWorldPaletteAndEnterLevel);
        }, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Fades out a main-quest dungeon splash screen and enters the active destination level.</summary>
    public void ExitDungeonSplashToLevel()
    {
        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.EnterLevelImmediate(host, lifecycle, runtime);
            return;
        }

        runtime.Transition.FadeOutCursorPos = runtime.View.CursorPos;
        lifecycle.Handoff.PendingTravelCursorHandoff = null;
        runtime.Fade.StartFadeOut(() =>
        {
            runtime.Transition.HoldBlackVram = true;
            runtime.Fade.StartBlackHold(ClassicPaletteFade.FastFadeRetraces, UploadWorldPaletteAndEnterLevel);
        }, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Fades out back to the currently active level without changing destinations.</summary>
    public void ReturnToCurrentLevel()
    {
        lifecycle.Handoff.PendingTravelCursorHandoff = null;
        lifecycle.Handoff.PendingTravelHotkeyTail = null;

        if (host.IsModernUiActive || host.Overlay.IsModernUiOwningScreen)
            lifecycle.ResumeCurrentLevel();
        else
        {
            runtime.Transition.FadeOutCursorPos = runtime.View.CursorPos;
            runtime.Fade.StartFadeOut(lifecycle.ResumeCurrentLevel, 1, ClassicPaletteFade.FastFadeRetraces);
        }
    }

    /// <summary>Fades out and enters the newly prepared destination level.</summary>
    public void EnterDestinationLevel()
    {
        if (host.IsModernUiActive)
            WorldTravelMapModernTransitions.EnterLevelImmediate(host, lifecycle, runtime);
        else runtime.Fade.StartFadeOut(lifecycle.EnterActiveLevel);
    }

    /// <summary>Steps the post-hotkey-tail PIT tick wait before entering the arrival level; returns true while waiting.</summary>
    public bool StepExitPitTick(double delta)
    {
        if (!runtime.Transition.WaitingExitPitTick)
            return false;

        runtime.Transition.ExitPitTickElapsed += delta;

        if (runtime.Transition.ExitPitTickElapsed + 1e-6 >= LevelSimulation.SecondsPerGameFrame)
        {
            runtime.Transition.WaitingExitPitTick = false;
            runtime.Fade.StartFadeOut(
                lifecycle.EnterActiveLevel,
                ClassicPaletteFade.DefaultFadeInSteps,
                ClassicPaletteFade.FastFadeRetraces);
        }

        return true;
    }

    private void StartDungeonSplashReveal(string splashImageName, string[] splashLines)
    {
        runtime.Transition.FadeOutCursorPos = runtime.View.CursorPos;
        runtime.Modal.SplashImageName = splashImageName;
        runtime.Modal.SplashLines = splashLines;
        var fadeOutRetraces = ClassicPaletteFade.GetTotalRetraces(
            ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
        runtime.Fade.StartFadeOut(() =>
        {
            runtime.Transition.HoldDepartureCursorOnBlack = true;
            runtime.Fade.StartBlackHold(fadeOutRetraces, () =>
            {
                runtime.Transition.HoldDepartureCursorOnBlack = false;
                runtime.Transition.HoldBlackVram = true;
                runtime.Fade.StartBlackHold(fadeOutRetraces, () =>
                {
                    runtime.Transition.HoldBlackVram = false;
                    runtime.View.Phase = TravelPhase.DungeonSplash;
                    runtime.Fade.StartFadeIn(ClassicPaletteFade.DefaultFadeInSteps, ClassicPaletteFade.FastFadeRetraces);
                });
            });
        }, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    private void UploadWorldPaletteAndEnterLevel()
    {
        runtime.Transition.HoldDepartureCursorOnBlack = false;
        runtime.Transition.HoldBlackVram = true;
        runtime.Transition.HoldWorldPalette = true;
        var worldPal = new byte[ArenaPalette.RawByteCount];

        if (host.Assets.WorldPalette != null)
        {
            host.Screen.SetPalette(host.Assets.WorldPalette);
            host.Screen.PaletteRgb6.CopyTo(worldPal);
        }

        var zeroPal = new byte[ArenaPalette.RawByteCount];
        var travelHandoff = lifecycle.Handoff.PendingTravelCursorHandoff;
        runtime.Fade.StartDirectUpload(zeroPal, worldPal, () => CompleteWorldPaletteUpload(travelHandoff));
    }

    private void CompleteWorldPaletteUpload(TravelMapCursorHandoff? travelHandoff)
    {
        if (!host.IsModernUiActive && lifecycle.Handoff.PendingTravelHotkeyTail is { } hotkeyTail)
        {
            lifecycle.Handoff.PendingTravelHotkeyTail = null;
            lifecycle.Handoff.PendingTravelCursorHandoff = null;
            runtime.Transition.HoldBlackVram = false;
            runtime.Transition.HoldDepartureCursorOnBlack = false;
            renderer.ApplyOutdoorTailPalette(in hotkeyTail);
            runtime.Transition.HotkeyTailFrame = hotkeyTail;
            runtime.Transition.WaitingExitPitTick = true;
            runtime.Transition.ExitPitTickElapsed = 0.0;
            return;
        }

        if (!host.IsModernUiActive
            && travelHandoff is { ArrowMoveSavedMouseY: int savedY }
            && savedY >= LevelClassicHudRenderer.HudTopY)
        {
            var rawCursor = runtime.View.CursorPos;
            var restoredPos = new Vec2i(rawCursor.X, savedY);
            runtime.Transition.HoldBlackVram = false;
            runtime.Transition.HoldDepartureCursorOnBlack = true;
            runtime.Transition.FadeOutCursorPos = restoredPos;
            lifecycle.Handoff.PendingTravelCursorHandoff = new(restoredPos, null, savedY, rawCursor);
        }
        else lifecycle.Handoff.PendingTravelCursorHandoff = null;

        runtime.Fade.StartFadeOut(
            lifecycle.EnterActiveLevel,
            ClassicPaletteFade.DefaultFadeInSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }
}
