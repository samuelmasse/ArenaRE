namespace ArenaRE;

/// <summary>Drives travel map VGA palette fades, black-VRAM holds, Journey Summary dissolves, and level handoff.</summary>
[World]
public class WorldTravelMapTransitions(
    AppMenuHost host,
    AppWorldLifecycle lifecycle,
    WorldTravelMapRuntime runtime,
    WorldTravelMapRenderer renderer)
{
    private const ushort LevelFlagInWater = 0x0010;
    private const ushort PendingFlagInBoat = 0x0010;

    private readonly byte[] modalDissolveFromPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] modalBackdropPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] modalBoxPixels = new byte[ClassicFramebuffer.PixelCount];
    private Action? onModalDissolveOutComplete;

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
    public void CancelDissolve() => host.Dissolve.Cancel();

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
    public void StartJourneySummaryDissolve(int? dissolveFromHoveredIdx, string noticeText)
    {
        runtime.Modal.NoticeText = noticeText;
        runtime.Modal.NoticeReturnsToLevel = false;

        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.OpenJourneySummary(host, runtime);
            return;
        }

        if (dissolveFromHoveredIdx.HasValue && dissolveFromHoveredIdx.Value != runtime.View.HoveredLocationIdx)
        {
            var newHovered = runtime.View.HoveredLocationIdx;
            runtime.View.HoveredLocationIdx = dissolveFromHoveredIdx.Value;
            renderer.RenderProvinceMap(false);
            host.Ui.DrawCursor(host.Screen, runtime.View.CursorPos);
            host.Screen.Pixels.CopyTo(modalDissolveFromPixels);
            runtime.View.HoveredLocationIdx = newHovered;
            renderer.RenderProvinceMap(false);
            host.Screen.Pixels.CopyTo(modalBackdropPixels);
        }
        else
        {
            renderer.RenderProvinceMap(false);
            host.Screen.Pixels.CopyTo(modalBackdropPixels);
            host.Ui.DrawCursor(host.Screen, runtime.View.CursorPos);
            host.Screen.Pixels.CopyTo(modalDissolveFromPixels);
            modalBackdropPixels.AsSpan().CopyTo(host.Screen.Pixels);
        }

        var boxRect = host.Ui.DrawMessageBox(
            host.Screen, host.Ui.ParchTiles, host.Ui.ArenaFont, noticeText,
            WorldTravelMapRenderer.MapDefaultTextColor, 5, true, true, 0, 0, 0, ClassicFramebuffer.Height);
        host.Screen.Pixels.CopyTo(modalBoxPixels);
        PreserveShortBoxOvershootRowsInBackdrop(boxRect, noticeText);

        onModalDissolveOutComplete = null;
        runtime.View.Phase = TravelPhase.JourneySummary;
        runtime.Transition.ModalDissolvingOut = false;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalDissolveFromPixels, modalBoxPixels);
    }

    /// <summary>Dissolves the Journey Summary box over the previously saved province backdrop (used by Find).</summary>
    public void StartJourneySummaryDissolveFromBackdrop(string noticeText)
    {
        runtime.Modal.NoticeText = noticeText;
        runtime.Modal.NoticeReturnsToLevel = false;

        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.OpenJourneySummary(host, runtime);
            return;
        }

        modalBackdropPixels.AsSpan().CopyTo(modalDissolveFromPixels);
        modalBackdropPixels.AsSpan().CopyTo(host.Screen.Pixels);
        var boxRect = host.Ui.DrawMessageBox(
            host.Screen, host.Ui.ParchTiles, host.Ui.ArenaFont, noticeText,
            WorldTravelMapRenderer.MapDefaultTextColor, 5, true, true, 0, 0, 0, ClassicFramebuffer.Height);
        host.Screen.Pixels.CopyTo(modalBoxPixels);
        PreserveShortBoxOvershootRowsInBackdrop(boxRect, noticeText);

        onModalDissolveOutComplete = null;
        runtime.View.Phase = TravelPhase.JourneySummary;
        runtime.Transition.ModalDissolvingOut = false;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalDissolveFromPixels, modalBoxPixels);
    }

    /// <summary>Captures the province backdrop and dissolves a province-level notice parchment box into view.</summary>
    public void StartProvinceNoticeDissolve(string noticeText)
    {
        runtime.Modal.NoticeText = noticeText;
        runtime.Modal.NoticeReturnsToLevel = false;

        if (host.IsModernUiActive)
        {
            runtime.View.Phase = TravelPhase.RefusalNotice;
            runtime.Transition.ModalDissolvingOut = false;
            host.Dissolve.Cancel();
            return;
        }

        renderer.RenderProvinceMap(true);
        host.Screen.Pixels.CopyTo(modalBackdropPixels);
        host.Ui.DrawCursor(host.Screen, runtime.View.CursorPos);
        host.Screen.Pixels.CopyTo(modalDissolveFromPixels);
        modalBackdropPixels.AsSpan().CopyTo(host.Screen.Pixels);

        var boxRect = host.Ui.DrawMessageBox(
            host.Screen, host.Ui.ParchTiles, host.Ui.ArenaFont, noticeText,
            WorldTravelMapRenderer.MapDefaultTextColor, 5, true, true, 0, 0, 0, ClassicFramebuffer.Height);
        host.Screen.Pixels.CopyTo(modalBoxPixels);
        PreserveShortBoxOvershootRowsInBackdrop(boxRect, noticeText);

        onModalDissolveOutComplete = null;
        runtime.View.Phase = TravelPhase.RefusalNotice;
        runtime.Transition.ModalDissolvingOut = false;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalDissolveFromPixels, modalBoxPixels);
    }

    /// <summary>Captures the province backdrop and dissolves the Find-location parchment prompt into view.</summary>
    public void StartSearchInputDissolve(string promptText)
    {
        if (host.IsModernUiActive)
        {
            runtime.View.Phase = TravelPhase.SearchInput;
            runtime.Transition.ModalDissolvingOut = false;
            host.Dissolve.Cancel();
            return;
        }

        renderer.RenderProvinceMap(true);
        host.Screen.Pixels.CopyTo(modalBackdropPixels);
        host.Ui.DrawCursor(host.Screen, runtime.View.CursorPos);
        host.Screen.Pixels.CopyTo(modalDissolveFromPixels);
        modalBackdropPixels.AsSpan().CopyTo(host.Screen.Pixels);

        var formatted = $"{promptText}\r{new string(' ', 37)}\r";
        host.Ui.DrawMessageBox(
            host.Screen, host.Ui.ParchTiles, host.Ui.ArenaFont, formatted,
            WorldTravelMapRenderer.MapDefaultTextColor, 10, true, true, 0, 0, 0, ClassicFramebuffer.Height);
        host.Screen.Pixels.CopyTo(modalBoxPixels);

        onModalDissolveOutComplete = null;
        runtime.View.Phase = TravelPhase.SearchInput;
        runtime.Transition.ModalDissolvingOut = false;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalDissolveFromPixels, modalBoxPixels);
    }

    /// <summary>Dissolves the Find-location parchment box back out to the province backdrop, then runs <paramref name="onComplete"/>.</summary>
    public void StartSearchInputDismiss(Action? drawTypedText, Action? onComplete)
    {
        if (host.IsModernUiActive)
        {
            runtime.Transition.ModalDissolvingOut = false;
            host.Dissolve.Cancel();

            if (onComplete != null)
                onComplete();
            else runtime.View.Phase = TravelPhase.ProvinceMap;

            return;
        }

        modalBoxPixels.AsSpan().CopyTo(host.Screen.Pixels);
        drawTypedText?.Invoke();
        host.Screen.Pixels.CopyTo(modalDissolveFromPixels);
        onModalDissolveOutComplete = onComplete;
        runtime.Transition.ModalDissolvingOut = true;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalDissolveFromPixels, modalBackdropPixels);
    }

    /// <summary>Begins dissolving the Journey Summary parchment box back out to the province map.</summary>
    public void StartJourneySummaryDismiss()
    {
        if (host.IsModernUiActive)
        {
            WorldTravelMapModernTransitions.DismissJourneySummary(host, runtime);
            return;
        }

        onModalDissolveOutComplete = null;
        runtime.Transition.ModalDissolvingOut = true;
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        host.Dissolve.Start(modalBoxPixels, modalBackdropPixels);
    }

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

    /// <summary>Draws the clean Tamriel or Province map into the classic framebuffer without classic modals or dissolves.</summary>
    public void ModernDrawPixels() => renderer.RenderCleanMapForModern();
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

    /// <summary>Advances fades, mouse-release latching, and modal dissolves; returns true if input is locked.</summary>
    public bool StepFadeAndDissolve(double delta)
    {
        if (runtime.Transition.WaitingExitPitTick)
        {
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

        var wasFading = runtime.Fade.IsFading || runtime.Fade.IsFadingOut;
        runtime.Fade.Update(delta);

        if (wasFading || runtime.Fade.IsFading || runtime.Fade.IsFadingOut)
            return true;

        if (runtime.Transition.AwaitingModalMouseRelease && !host.Mouse.IsMainDown() && !host.Mouse.IsSecondaryDown())
            runtime.Transition.AwaitingModalMouseRelease = false;

        if (!host.Dissolve.IsActive)
            return false;

        StepModalDissolve(delta);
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

        if (!host.IsModernUiActive
            && (runtime.View.Phase == TravelPhase.JourneySummary
                || runtime.View.Phase == TravelPhase.SearchInput
                || (runtime.View.Phase == TravelPhase.RefusalNotice && runtime.View.SelectedProvince >= 0)))
        {
            if (host.Dissolve.IsActive)
                host.Dissolve.ApplyTo(host.Screen);
            else
            {
                modalBoxPixels.AsSpan().CopyTo(host.Screen.Pixels);

                if (runtime.View.Phase == TravelPhase.SearchInput)
                    drawSearchInputText?.Invoke();
            }

            host.Presenter.Present(host.Screen, runtime.Fade);
            return;
        }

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
        runtime.Fade.StartDirectUpload(
            zeroPal,
            worldPal,
            () =>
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
            });
    }

    private void StepModalDissolve(double delta)
    {
        var controls = host.Controls;
        var skipPressed = (!runtime.Transition.AwaitingModalMouseRelease
                && host.CanAcceptRawClick
                && (host.Mouse.IsMainPressed() || host.Mouse.IsSecondaryPressed()))
            || controls.MenuAdvance.WasPressed
            || controls.MenuConfirm.WasPressed
            || controls.MenuCancel.WasPressed;
        var done = skipPressed ? FinishDissolveImmediate() : host.Dissolve.Update(delta);

        if (!done)
            return;

        if (runtime.Transition.ModalDissolvingOut)
        {
            runtime.Transition.ModalDissolvingOut = false;
            modalBackdropPixels.AsSpan().CopyTo(host.Screen.Pixels);
            runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
            var nextAction = onModalDissolveOutComplete;
            onModalDissolveOutComplete = null;

            if (nextAction != null)
            {
                nextAction();
                return;
            }

            runtime.View.Phase = TravelPhase.ProvinceMap;
            runtime.View.BlinkCounter++;
            return;
        }

        modalBoxPixels.AsSpan().CopyTo(host.Screen.Pixels);
        runtime.Transition.AwaitingModalMouseRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
    }

    private void PreserveShortBoxOvershootRowsInBackdrop(Box2i boxRect, string text)
    {
        if (host.Ui.ParchTiles is not { Frames.Count: >= 9 } tiles || host.Ui.ArenaFont is not { } font)
            return;

        var tileH = tiles.Frames[0].Size.Y;
        var measured = ClassicUiTextFormatter.MeasureFormattedMessageSize(font, text, 0, 1);
        var rawH = Math.Max(font.Height + 1, measured.Y) + 10;
        var snappedH = ((rawH + tileH - 1) / tileH) * tileH;

        if (snappedH >= boxRect.Size.Y)
            return;

        var startY = Math.Clamp(boxRect.Min.Y + snappedH, 0, ClassicFramebuffer.Height);
        var endY = Math.Clamp(boxRect.Max.Y, startY, ClassicFramebuffer.Height);
        var startX = Math.Clamp(boxRect.Min.X, 0, ClassicFramebuffer.Width);
        var copyW = Math.Clamp(boxRect.Max.X, startX, ClassicFramebuffer.Width) - startX;

        if (copyW <= 0)
            return;

        for (var y = startY; y < endY; y++)
        {
            var off = y * ClassicFramebuffer.Width + startX;
            modalBoxPixels.AsSpan(off, copyW).CopyTo(modalBackdropPixels.AsSpan(off, copyW));
        }
    }

    private bool FinishDissolveImmediate() { host.Dissolve.Finish(host.Screen); return true; }
}
