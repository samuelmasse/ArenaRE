namespace ArenaRE;

/// <summary>Drives travel map VGA palette fades, black-VRAM holds, Journey Summary dissolves, and level handoff.</summary>
[World]
public class WorldTravelMapTransitions(
    AppMenuHost host,
    AppWorldLifecycle lifecycle,
    WorldTravelMapRuntime runtime,
    WorldTravelMapRenderer renderer,
    WorldTravelModalDissolve modalDissolve,
    WorldTravelArrivalTransitions arrivalTransitions)
{
    private const ushort LevelFlagInWater = 0x0010;
    private const ushort PendingFlagInBoat = 0x0010;

    /// <summary>Evaluates active level and session pre-flight fast-travel guards.</summary>
    public TravelGuardFailure EvaluateActiveTravelGuard(WorldSession session)
    {
        var isInBoatOnWater = (session.State.Flags.PendingFlags & PendingFlagInBoat) != 0
            && (session.State.Save.Meta.SavedLevelFlags & LevelFlagInWater) != 0;
        var enemiesNear = false;

        if (lifecycle.ActiveLevel is { } level)
        {
            var motor = level.Get<LevelPlayerMotor>();
            isInBoatOnWater = isInBoatOnWater || (motor.IsInBoat && motor.IsInWater);
            enemiesNear = level.Get<LevelAiSystem>().HasHostileEnemiesNearby();
        }

        return WorldTravelRouteRules.CheckPreFlightTravelGuard(
            session.Geography.Location.AreaKind,
            session.State.Save.Meta.SavedMapFlags,
            session.Player.IsDead,
            isInBoatOnWater,
            enemiesNear,
            runtime.View.AllowIndoorOverride);
    }

    /// <summary>Cancels any in-flight modal pixel dissolve.</summary>
    public void CancelDissolve() => modalDissolve.Cancel();

    /// <summary>Draws the clean Tamriel or Province map into the classic framebuffer without classic modals or dissolves.</summary>
    public void ModernDrawPixels() => renderer.RenderCleanMapForModern();

    /// <summary>Starts the opening world-map black hold and fade-in, or refusal notice fade-in.</summary>
    public void StartOpeningFade(bool travelAllowed)
    {
        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.ResetOpening(runtime);
            return;
        }

        if (!travelAllowed)
        {
            runtime.Fade.StartFadeIn(ClassicPaletteFade.WindowFadeSteps, ClassicPaletteFade.FastFadeRetraces);
            return;
        }

        runtime.Transition.HoldBlackVram = true;
        var holdRetraces = ClassicPaletteFade.ReadPaletteLeadRetraces
            + ClassicPaletteFade.GetTotalRetraces(ClassicPaletteFade.WindowFadeSteps, ClassicPaletteFade.FastFadeRetraces);
        runtime.Fade.StartBlackHold(
            holdRetraces,
            () =>
            {
                runtime.Transition.HoldBlackVram = false;
                runtime.Fade.StartFadeIn(ClassicPaletteFade.WindowFadeSteps, ClassicPaletteFade.FastFadeRetraces);
            });
    }

    /// <summary>Fades out the world map and uploads the selected province map directly without fade-in.</summary>
    public void OpenProvinceMap(int provinceIndex, Func<int, ProvinceRecord?> getProvince)
    {
        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.OpenProvince(
                runtime, renderer, provinceIndex, () => FinishOpenProvinceMap(getProvince));
            return;
        }

        runtime.Transition.FadeOutCursorPos = runtime.View.CursorPos;
        runtime.Fade.StartFadeOut(() =>
        {
            runtime.View.SelectedProvince = Math.Clamp(provinceIndex, 0, WorldTravelLocationRules.ImperialProvinceIndex);

            if (runtime.View.SelectedProvince != WorldTravelLocationRules.ImperialProvinceIndex)
                runtime.View.HoveredLocationIdx = 0;

            runtime.View.BlinkCounter = 0;
            runtime.View.BlinkTimer = 0.0;
            runtime.View.Phase = TravelPhase.ProvinceMap;
            runtime.Transition.HoldBlackVram = true;
            renderer.ApplyProvincePaletteOnly();
            var provPal = new byte[ArenaPalette.RawByteCount];
            host.Screen.PaletteRgb6.CopyTo(provPal);
            var zeroPal = new byte[ArenaPalette.RawByteCount];
            runtime.Fade.StartDirectUpload(
                zeroPal,
                provPal,
                () => runtime.Fade.StartFullHold(
                    ClassicPaletteFade.ReadPaletteLeadRetraces + 3,
                    () => FinishOpenProvinceMap(getProvince)));
        }, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Fades out the province map and re-opens the Tamriel world map.</summary>
    public void CloseProvinceMap()
    {
        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.CloseProvince(runtime);
            return;
        }

        runtime.Transition.FadeOutCursorPos = runtime.View.CursorPos;
        runtime.Fade.StartFullHold(
            ClassicPaletteFade.ReadPaletteLeadRetraces,
            () => runtime.Fade.StartFadeOut(() =>
            {
                if (lifecycle.Handoff.PendingTravelCursorHandoff is { } travelHandoff)
                    lifecycle.Handoff.PendingTravelCursorHandoff = travelHandoff with { SavedHudCursorPatch = null };

                runtime.View.SelectedProvince = -1;
                runtime.View.Phase = TravelPhase.WorldMap;
                runtime.Transition.HoldBlackVram = false;
                runtime.Fade.StartFadeIn(ClassicPaletteFade.WindowFadeSteps, ClassicPaletteFade.FastFadeRetraces);
            }, ClassicPaletteFade.WindowFadeSteps, ClassicPaletteFade.FastFadeRetraces));
    }

    /// <summary>Captures the province backdrop and dissolves the Journey Summary parchment box into view.</summary>
    public void StartJourneySummaryDissolve(
        int? dissolveFromHoveredIdx,
        in TravelDestinationState previousDestination,
        string noticeText) =>
        modalDissolve.StartJourneySummaryDissolve(dissolveFromHoveredIdx, in previousDestination, noticeText);

    /// <summary>Dissolves the Journey Summary box over the previously saved province backdrop (used by Find).</summary>
    public void StartJourneySummaryDissolveFromBackdrop(string noticeText) =>
        modalDissolve.StartJourneySummaryDissolveFromBackdrop(noticeText);

    /// <summary>Captures the province backdrop and dissolves a province-level notice parchment box into view.</summary>
    public void StartProvinceNoticeDissolve(string noticeText) =>
        modalDissolve.StartProvinceNoticeDissolve(noticeText);

    /// <summary>Captures the province backdrop and dissolves the Find-location parchment prompt into view.</summary>
    public void StartSearchInputDissolve(string promptText) =>
        modalDissolve.StartSearchInputDissolve(promptText);

    /// <summary>
    /// Dissolves the Find-location parchment box back out to the province backdrop, then runs <paramref name="onComplete"/>.
    /// </summary>
    public void StartSearchInputDismiss(Action? drawTypedText, Action? onComplete) =>
        modalDissolve.StartSearchInputDismiss(drawTypedText, onComplete);

    /// <summary>Begins dissolving the Journey Summary parchment box back out to the province map.</summary>
    public void StartJourneySummaryDismiss() => modalDissolve.StartJourneySummaryDismiss();

    /// <summary>Fades out the province map, uploads the Tamriel travel palette, and invokes <paramref name="executeJourney"/>.</summary>
    public void StartOverlandFadeAndExecute(Action executeJourney) =>
        arrivalTransitions.StartOverlandFadeAndExecute(executeJourney);

    /// <summary>Runs any queued overland quest-expiration notices, then enters the destination or dungeon splash.</summary>
    public void FinishArrivalTransition(in TravelArrivalResult arrival)
    {
        if (!host.IsModernUiActive && arrival.ExpiryNotices.Count > 0)
        {
            runtime.PendingExpiryNotices.Clear();

            for (var i = 0; i < arrival.ExpiryNotices.Count; i++)
                runtime.PendingExpiryNotices.Enqueue(arrival.ExpiryNotices[i]);

            runtime.PendingArrivalAfterExpiry = arrival with { ExpiryNotices = [] };
            var first = runtime.PendingExpiryNotices.Dequeue();
            modalDissolve.StartTravelExpiryDissolve(first.AnimFrame, first.Text);
            return;
        }

        arrivalTransitions.FinishArrivalTransition(in arrival);
    }

    /// <summary>Dissolves the active overland quest-expiration notice out and opens the next notice or finishes arrival.</summary>
    public void DismissTravelExpiryNotice()
    {
        modalDissolve.StartTravelExpiryDismiss(() =>
        {
            if (runtime.PendingExpiryNotices.Count > 0)
            {
                var next = runtime.PendingExpiryNotices.Dequeue();
                modalDissolve.StartTravelExpiryDissolve(next.AnimFrame, next.Text);
                return;
            }

            var deferred = runtime.PendingArrivalAfterExpiry;
            runtime.PendingArrivalAfterExpiry = null;

            if (deferred is { } arrivalValue)
                arrivalTransitions.FinishArrivalTransition(in arrivalValue);
            else arrivalTransitions.EnterDestinationLevel();
        });
    }

    /// <summary>Fades out a main-quest dungeon splash screen and enters the active destination level.</summary>
    public void ExitDungeonSplashToLevel() => arrivalTransitions.ExitDungeonSplashToLevel();

    /// <summary>Fades out back to the currently active level without changing destinations.</summary>
    public void ReturnToCurrentLevel() => arrivalTransitions.ReturnToCurrentLevel();

    /// <summary>Fades out and enters the newly prepared destination level.</summary>
    public void EnterDestinationLevel() => arrivalTransitions.EnterDestinationLevel();

    /// <summary>Advances fades, mouse-release latching, and modal dissolves; returns true if input is locked.</summary>
    public bool StepFadeAndDissolve(double delta)
    {
        if (arrivalTransitions.StepExitPitTick(delta))
            return true;

        var wasFading = runtime.Fade.IsFading || runtime.Fade.IsFadingOut;
        runtime.Fade.Update(delta);

        if (wasFading || runtime.Fade.IsFading || runtime.Fade.IsFadingOut)
            return true;

        if (runtime.Transition.AwaitingModalMouseRelease && !host.Mouse.IsMainDown() && !host.Mouse.IsSecondaryDown())
            runtime.Transition.AwaitingModalMouseRelease = false;

        if (!host.Dissolve.IsActive)
            return false;

        modalDissolve.StepModalDissolve(delta);
        return true;
    }

    /// <summary>Renders and presents the current travel map frame, black holds, or dissolve buffer.</summary>
    public void RenderFrame(Action? drawSearchInputText)
    {
        if (runtime.Transition.HotkeyTailFrame is { } hotkeyTail)
        {
            hotkeyTail.Pixels.AsSpan().CopyTo(host.Screen.Pixels);
            host.Screen.SetPaletteRgb6(hotkeyTail.PaletteRgb6);
            host.Presenter.Present(host.Screen, runtime.Fade);
            return;
        }

        if (runtime.Transition.HoldDepartureCursorOnBlack)
        {
            host.Screen.Clear(0);

            if (runtime.Transition.HoldWorldPalette && host.Assets.WorldPalette != null)
                host.Screen.SetPalette(host.Assets.WorldPalette);

            host.Ui.DrawCursor(host.Screen, runtime.Transition.FadeOutCursorPos);
            host.Presenter.Present(host.Screen, runtime.Fade);
            return;
        }

        if (runtime.Transition.HoldBlackVram)
        {
            renderer.RenderHoldBlackVram();
            host.Presenter.Present(host.Screen, runtime.Fade);
            return;
        }

        if (modalDissolve.TryRenderModalPhase(drawSearchInputText))
            return;

        var drawCursorPos = runtime.Fade.IsFadingOut ? runtime.Transition.FadeOutCursorPos : runtime.View.CursorPos;
        renderer.RenderActivePhase(drawCursorPos, runtime.Fade.IsFadingIn, runtime.Fade.IsBlackHold);
        host.Presenter.Present(host.Screen, runtime.Fade);
    }

    private void FinishOpenProvinceMap(Func<int, ProvinceRecord?> getProvince)
    {
        runtime.Transition.HoldBlackVram = false;

        if (runtime.View.SelectedProvince == WorldTravelLocationRules.ImperialProvinceIndex)
            return;

        var prov = getProvince(runtime.View.SelectedProvince);

        if (prov != null)
        {
            var nearest = WorldTravelLocationRules.FindNearestVisibleLocation(
                prov.Value, runtime.View.SelectedProvince, runtime.View.CursorPos.X, runtime.View.CursorPos.Y);
            runtime.View.HoveredLocationIdx = nearest.LocationIndex;
        }
    }
}
