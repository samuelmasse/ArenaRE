namespace ArenaRE;

/// <summary>Executes area, building, stair, wilderness, shop, NPC talk, vision, ending, and subscreen transitions.</summary>
[Level]
public class LevelPlayTransitionController(
    AppAudio audio,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayPalaceController palace,
    LevelPlayAreaTransitionHelper areaTransitions)
{
    /// <summary>Dispatches a pending <see cref="LevelTransitionRequest"/> produced by doors, stairs, or triggers.</summary>
    public void HandleLevelTransition(LevelTransitionRequest req)
    {
        runtime.Core.LoadFlags.LastRequestedTransition = req;

        switch (req.Kind)
        {
            case LevelTransitionKind.StairsDown:
                FadeToFloorChange(session.Geography.Place.CurrentFloorLevel + 1);
                break;
            case LevelTransitionKind.StairsUp when session.Geography.Place.CurrentFloorLevel > 0:
                FadeToFloorChange(session.Geography.Place.CurrentFloorLevel - 1);
                break;
            case LevelTransitionKind.ExitToOverworld:
                FadeToOverworldExit();
                break;
            case LevelTransitionKind.EnterBuilding:
                areaTransitions.BeginBuildingEntryTransition(req);
                break;
            case LevelTransitionKind.ExitBuilding:
                FadeToExitBuilding();
                break;
            case LevelTransitionKind.EnterWilderness:
                FadeToWildernessEntry(req.TriggerTile);
                break;
            case LevelTransitionKind.EnterCityFromWild:
                FadeToCityFromWild();
                break;
            case LevelTransitionKind.EnterWildDungeon:
                FadeToWildDungeon(false);
                break;
            case LevelTransitionKind.EnterWildDungeonFromFlat:
                FadeToWildDungeon(true);
                break;
            case LevelTransitionKind.OpenTravelMap:
                FadeToTravelMapGate();
                break;
            case LevelTransitionKind.OpenShopService when req.ShopKind != ArenaShopKind.None:
                OpenShopServiceTransition(req.ShopKind);
                break;
            case LevelTransitionKind.PalaceAudience:
                HandlePalaceAudienceTransition();
                break;
            case LevelTransitionKind.EnterImperialPalace:
                areaTransitions.BeginImperialPalaceTransition();
                break;
        }
    }

    /// <summary>Opens in-place NPC dialogue directly over the frozen 3D view without fading.</summary>
    public void OpenNpcTalk(EntMutIdx target)
    {
        PrepareNpcTalkHandoff();
        lifecycle.OpenNpcTalk(target);
    }

    /// <summary>Opens in-place NPC dialogue targeting a stationary indoor/city patron flat.</summary>
    public void OpenNpcTalkFlat(Vec2i tile, int flatKind)
    {
        PrepareNpcTalkHandoff();
        lifecycle.OpenNpcTalkFlat(tile, flatKind);
    }

    private void PrepareNpcTalkHandoff()
    {
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;
        lifecycle.Handoff.UseFullScreenNpcTalkReply = runtime.Core.CursorSave.ActiveClipBottom >= ClassicFramebuffer.Height;
        ref var df = ref runtime.Modal.DissolveFlags;

        if (df.ModalHasPreSavedVram)
        {
            var copy = new byte[ClassicFramebuffer.PixelCount];
            runtime.Buffers.ModalDissolveFromPixels.AsSpan().CopyTo(copy);
            lifecycle.Handoff.PendingNpcTalkDissolveFromPixels = copy;
            df.ModalHasPreSavedVram = false;
        }
        else lifecycle.Handoff.PendingNpcTalkDissolveFromPixels = null;
    }

    /// <summary>Records whether the classic Load/Save disk-access banner uses the full 200-pixel clip height.</summary>
    public void SetLoadSaveBannerFullScreen(bool fullScreen) =>
        lifecycle.Handoff.UseFullScreenLoadSaveBanner = fullScreen;

    /// <summary>Records the pre-Options viewport cursor drawn onto the classic Save/Load resume banner.</summary>
    public void SetLoadSaveResumeCursor((Vec2i Pos, int Region)? cursor) =>
        lifecycle.Handoff.PendingSaveLoadResumeCursor = cursor;

    /// <summary>Carries the session classic inline-edit blink counter into Load/Save subscreens.</summary>
    public void SyncLoadSaveCarriedEditBlink() =>
        lifecycle.Handoff.CarriedEditBlink = session.State.Carryover.Render.CarriedEditBlink;

    /// <summary>Opens the classic Load Game screen immediately.</summary>
    public void OpenLoadScreen(bool fromTitle)
    {
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;
        lifecycle.OpenLoadScreen(fromTitle);
    }

    /// <summary>Opens the classic Save Game screen with the supplied write callback.</summary>
    public void OpenSaveScreen(Func<int, string, bool> onSave)
    {
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;
        lifecycle.OpenSaveScreen(onSave, lifecycle.ResumeCurrentLevel);
    }

    /// <summary>Opens the Load/Save screen in <paramref name="mode"/> with the supplied write callback.</summary>
    public void OpenLoadSaveScreen(LoadSaveMode mode, Func<int, string, bool> onSave)
    {
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;
        lifecycle.OpenLoadSaveScreen(mode, onSave, lifecycle.ResumeCurrentLevel);
    }

    /// <summary>Fades out to the Character Sheet with optional level-up bonus points.</summary>
    public void FadeToCharSheet(int bonusPoints, int steps, int leadHoldRetraces) =>
        FadeToCharSheet(bonusPoints, steps, leadHoldRetraces, false);

    /// <summary>Fades out to the Character Sheet, optionally preserving the active clip bottom across HUD-bar returns.</summary>
    public void FadeToCharSheet(int bonusPoints, int steps, int leadHoldRetraces, bool preserveClipBottomOnResume)
    {
        runtime.Core.CursorSave.PreserveClipBottomOnResume = preserveClipBottomOnResume;
        FadeOrOpenSubscreen(() => lifecycle.OpenCharSheet(bonusPoints), steps, leadHoldRetraces);
    }

    /// <summary>Fades out to the Automap subscreen.</summary>
    public void FadeToAutomap()
    {
        runtime.Core.CursorSave.PreserveClipBottomOnResume = true;
        lifecycle.Handoff.PreserveWaterCacheOnNextResume = true;
        lifecycle.Handoff.PreserveHudPortraitOnNextResume = true;
        lifecycle.Handoff.SkipHudBarsOnNextResume = true;
        FadeOrOpenSubscreen(lifecycle.OpenAutomap, ClassicPaletteFade.DefaultFadeInSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Fades out to the Quest Logbook subscreen.</summary>
    public void FadeToLogbook() =>
        FadeOrOpenSubscreen(lifecycle.OpenLogbook, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);

    /// <summary>Fades out to the Travel Map subscreen.</summary>
    public void FadeToTravelMap() => FadeToTravelMap(true);

    /// <summary>Fades out to the Travel Map subscreen, recording hotkey tail-frame context when opened via keyboard.</summary>
    public void FadeToTravelMap(bool openedFromHudBar)
    {
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;

        if (!openedFromHudBar)
            session.State.Carryover.Render.CarriedFogLightRadius = false;

        areaTransitions.CaptureStaleColumnListActors();

        if (renderHelper.MenuHost.IsModernUiActive || renderHelper.MenuHost.Overlay.IsModernUiOwningScreen)
        {
            lifecycle.Handoff.PendingTravelHotkeyTail = null;
            lifecycle.OpenTravelMap();
            return;
        }

        lifecycle.Handoff.PendingTravelCursorHandoff = null;
        lifecycle.Handoff.PendingTravelHotkeyTail = openedFromHudBar
            ? null
            : areaTransitions.CaptureTravelHotkeyTailFrame();
        renderHelper.FadeTo(lifecycle.OpenTravelMap, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Fades out back to the Title Menu.</summary>
    public void FadeToTitleMenu() => renderHelper.FadeTo(
        renderHelper.MenuHost.IsModernUiActive ? lifecycle.ReturnToTitleMenu : lifecycle.ReturnToTitleIntro,
        ClassicPaletteFade.DefaultFadeInSteps, 0);

    /// <summary>Fades out into the victory or defeat ending sequence.</summary>
    public void FadeToEnding(bool isVictory, int steps, int leadHoldRetraces) =>
        renderHelper.FadeTo(() => lifecycle.PlayEnding(isVictory), steps, leadHoldRetraces);

    /// <summary>Fades out into a dream, Jagar warning, or palace vision cutscene with optional pre-fade hold.</summary>
    public void StartVisionFade(VisionRequest request, int preHoldRetraces, int fadeSteps, int leadHoldRetraces)
    {
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;
        void SaveAndResetCursor()
        {
            runtime.Core.CursorSave.SavedFadeCursorRegion = renderHelper.RenderHub.Input.ActiveCursorRegion;
            runtime.Core.CursorSave.SavedFadeCursorPos = renderHelper.RenderHub.Input.CursorPosition;
            renderHelper.RenderHub.Input.ResetTransientState();
        }

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            SaveAndResetCursor();
            runtime.Buffers.Fade.Reset();
            lifecycle.OpenVision(request);
            return;
        }

        void StartFadeWithMusic()
        {
            SaveAndResetCursor();
            void LaunchFadeOut()
            {
                if (!request.Flags.KeepCurrentSong && !string.IsNullOrWhiteSpace(request.Assets.SongName))
                {
                    audio.SavePreVisionSong();
                    audio.StopMusic();
                    audio.PlayMusic(request.Assets.SongName);
                }
                runtime.Buffers.Fade.StartFadeOut(() => lifecycle.OpenVision(request), fadeSteps, ClassicPaletteFade.FastFadeRetraces);
            }
            if (leadHoldRetraces > 0) runtime.Buffers.Fade.StartFullHold(leadHoldRetraces, LaunchFadeOut);
            else LaunchFadeOut();
        }

        if (preHoldRetraces > 0)
        {
            runtime.Core.CursorSave.SavedFadeCursorRegion = renderHelper.RenderHub.Input.ActiveCursorRegion;
            runtime.Core.CursorSave.SavedFadeCursorPos = renderHelper.RenderHub.Input.CursorPosition;
            runtime.Buffers.Fade.StartFullHold(preHoldRetraces, StartFadeWithMusic);
            return;
        }
        StartFadeWithMusic();
    }

    /// <summary>Runs the Jewel of Fire victory cutscene palette hold, music stop, and fade-out.</summary>
    public void StartVictoryCutsceneFade()
    {
        var input = renderHelper.RenderHub.Input;
        runtime.Core.CursorSave.SavedFadeCursorRegion = input.ActiveCursorRegion;
        runtime.Core.CursorSave.SavedFadeCursorPos = input.CursorPosition;
        input.ResetTransientState();

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            runtime.Modal.DissolveFlags.ModalHasPreSavedVram = false;
            runtime.Buffers.Fade.Reset();
            audio.StopMusic();
            lifecycle.PlayEnding(isVictory: true);
            return;
        }

        ref var df = ref runtime.Modal.DissolveFlags;

        if (df.ModalHasPreSavedVram)
        {
            var framebuffer = renderHelper.MenuHost.Screen;
            runtime.Buffers.ModalDissolveFromPixels.AsSpan().CopyTo(framebuffer.Pixels);
            framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
            df.ModalHasPreSavedVram = false;
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        }

        runtime.Buffers.Fade.StartFullHold(
            ClassicPaletteFade.ReadPaletteLeadRetraces,
            () =>
            {
                audio.StopMusic();
                runtime.Buffers.Fade.StartFadeOut(
                    () => lifecycle.PlayEnding(isVictory: true),
                    ClassicPaletteFade.DefaultFadeOutSteps,
                    ClassicPaletteFade.FastFadeRetraces);
            });
    }
    private void FadeToFloorChange(int targetFloor)
    {
        var prevHeading = sim.Motor.Heading;
        renderHelper.FadeTo(() => lifecycle.EnterFloorTransition(targetFloor, prevHeading), ClassicPaletteFade.DefaultFadeInSteps, 0);
    }
    private void FadeToOverworldExit()
    {
        var (exitHeading, wasWeaponDrawn) = (sim.Motor.Heading, sim.Motor.IsWeaponDrawn);
        renderHelper.FadeTo(() => lifecycle.ExitStartDungeonToHomeCity(exitHeading, wasWeaponDrawn), ClassicPaletteFade.DefaultFadeInSteps, 0);
    }
    private void FadeToExitBuilding()
    {
        areaTransitions.CaptureStaleColumnListActors();
        areaTransitions.CaptureCarriedProjectiles();
        renderHelper.FadeTo(lifecycle.ExitInteriorToOutside, ClassicPaletteFade.DefaultFadeInSteps, 0);
    }

    private void FadeToWildernessEntry(Vec2i gateTile)
    {
        areaTransitions.CaptureStaleColumnListActors();
        var (cityPos, heading) = (sim.Motor.Position, sim.Motor.Heading);
        renderHelper.FadeTo(() => lifecycle.EnterWildernessFromCity(cityPos, heading, gateTile), ClassicPaletteFade.DefaultFadeInSteps, 0);
    }

    private void FadeToCityFromWild()
    {
        areaTransitions.CaptureStaleColumnListActors();
        areaTransitions.ClearViewportForTransitionFade();
        lifecycle.Handoff.PreserveHudPortraitOnNextResume = true;
        renderHelper.FadeTo(lifecycle.EnterCityFromWilderness, ClassicPaletteFade.DefaultFadeInSteps, 0);
    }

    private void FadeToWildDungeon(bool clearViewport)
    {
        areaTransitions.CaptureStaleColumnListActors();
        areaTransitions.BeginWildDungeonTransition(clearViewport);
    }

    private void FadeToTravelMapGate()
    {
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;
        areaTransitions.CaptureStaleColumnListActors();
        areaTransitions.CaptureTravelMapExitCursorHandoff();
        renderHelper.FadeTo(() => lifecycle.OpenTravelMap(allowIndoorOverride: true),
            ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    private void OpenShopServiceTransition(ArenaShopKind shopKind)
    {
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;

        if (shopKind is ArenaShopKind.MagesGuild or ArenaShopKind.Temple && palace.TryHandleShopMainQuestContact(shopKind))
            return;

        LevelPlayWorldLookup.ClearRow146(renderHelper.MenuHost.Screen);
        LevelPlayWorldLookup.ClearRow146(runtime.Buffers.WorldHudNoCursorPixels);
        lifecycle.Handoff.PendingShopEntryHoldPixels = runtime.Buffers.ModalDissolveFromPixels;

        if (!renderHelper.MenuHost.IsModernUiActive)
            renderHelper.RenderHub.Input.ArmPostShopViewCursorReset(session.Clock);

        lifecycle.OpenShop(shopKind);
    }

    private void HandlePalaceAudienceTransition()
    {
        var isImperial = session.Geography.Location.ProvinceIndex == PlayPalaceQuestRules.ImperialProvinceIndex;

        if (!renderHelper.MenuHost.IsModernUiActive && isImperial)
            renderHelper.RenderHub.Input.ArmPostShopViewCursorReset(session.Clock);

        palace.HandlePalaceAudience();
    }

    private void FadeOrOpenSubscreen(Action open, int steps, int leadHoldRetraces)
    {
        session.State.Flags.PendingUnconsumedKeyInBuffer = false;

        if (renderHelper.MenuHost.IsModernUiActive || renderHelper.MenuHost.Overlay.IsModernUiOwningScreen)
            open();
        else renderHelper.FadeTo(open, steps, leadHoldRetraces);
    }
}
