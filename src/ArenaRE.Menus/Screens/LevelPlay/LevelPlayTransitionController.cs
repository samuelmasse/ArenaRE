namespace ArenaRE;

/// <summary>Executes area, building, stair, wilderness, shop, NPC talk, vision, ending, and subscreen transitions.</summary>
[Level]
public class LevelPlayTransitionController(
    AppAudio audio,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayPalaceController palace)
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
                BeginBuildingEntryTransition(req);
                break;
            case LevelTransitionKind.ExitBuilding:
                CaptureStaleColumnListActors();
                renderHelper.FadeTo(lifecycle.ExitInteriorToOutside, ClassicPaletteFade.DefaultFadeInSteps, 0);
                break;
            case LevelTransitionKind.EnterWilderness:
                CaptureStaleColumnListActors();
                FadeToWildernessEntry(req.TriggerTile);
                break;
            case LevelTransitionKind.EnterCityFromWild:
                CaptureStaleColumnListActors();
                ClearViewportForTransitionFade();
                renderHelper.FadeTo(lifecycle.EnterCityFromWilderness, ClassicPaletteFade.DefaultFadeInSteps, 0);
                break;
            case LevelTransitionKind.EnterWildDungeon:
                CaptureStaleColumnListActors();
                BeginWildDungeonTransition();
                break;
            case LevelTransitionKind.OpenTravelMap:
                CaptureStaleColumnListActors();
                CaptureTravelMapExitCursorHandoff();
                renderHelper.FadeTo(
                    () => lifecycle.OpenTravelMap(allowIndoorOverride: true),
                    ClassicPaletteFade.DefaultFadeOutSteps,
                    ClassicPaletteFade.FastFadeRetraces);
                break;
            case LevelTransitionKind.OpenShopService when req.ShopKind != ArenaShopKind.None:
                lifecycle.OpenShop(req.ShopKind);
                break;
            case LevelTransitionKind.PalaceAudience:
                palace.HandlePalaceAudience();
                break;
            case LevelTransitionKind.EnterImperialPalace:
                BeginImperialPalaceTransition();
                break;
        }
    }

    private void FadeToFloorChange(int targetFloor)
    {
        var prevHeading = sim.Motor.Heading;
        renderHelper.FadeTo(() => lifecycle.EnterFloorTransition(targetFloor, prevHeading), ClassicPaletteFade.DefaultFadeInSteps, 0);
    }

    private void FadeToOverworldExit()
    {
        var exitHeading = sim.Motor.Heading;
        var wasWeaponDrawn = sim.Motor.IsWeaponDrawn;
        renderHelper.FadeTo(
            () => lifecycle.ExitStartDungeonToHomeCity(exitHeading, wasWeaponDrawn),
            ClassicPaletteFade.DefaultFadeInSteps,
            0);
    }

    private void FadeToWildernessEntry(Vec2i gateTile)
    {
        var cityPos = sim.Motor.Position;
        var heading = sim.Motor.Heading;
        renderHelper.FadeTo(
            () => lifecycle.EnterWildernessFromCity(cityPos, heading, gateTile),
            ClassicPaletteFade.DefaultFadeInSteps,
            0);
    }

    /// <summary>Opens in-place NPC dialogue directly over the frozen 3D view without fading.</summary>
    public void OpenNpcTalk(EntMutIdx target) => lifecycle.OpenNpcTalk(target);

    /// <summary>Opens the classic Load Game screen immediately.</summary>
    public void OpenLoadScreen(bool fromTitle) => lifecycle.OpenLoadScreen(fromTitle);

    /// <summary>Opens the classic Save Game screen with the supplied write callback.</summary>
    public void OpenSaveScreen(Func<int, string, bool> onSave) =>
        lifecycle.OpenSaveScreen(onSave, lifecycle.ResumeCurrentLevel);

    /// <summary>Opens the Load/Save screen in <paramref name="mode"/> with the supplied write callback.</summary>
    public void OpenLoadSaveScreen(LoadSaveMode mode, Func<int, string, bool> onSave) =>
        lifecycle.OpenLoadSaveScreen(mode, onSave, lifecycle.ResumeCurrentLevel);

    /// <summary>Fades out to the Character Sheet with optional level-up bonus points.</summary>
    public void FadeToCharSheet(int bonusPoints, int steps, int leadHoldRetraces)
    {
        if (renderHelper.MenuHost.IsModernUiActive || renderHelper.MenuHost.Overlay.IsModernUiOwningScreen)
            lifecycle.OpenCharSheet(bonusPoints);
        else renderHelper.FadeTo(() => lifecycle.OpenCharSheet(bonusPoints), steps, leadHoldRetraces);
    }

    /// <summary>Fades out to the Automap subscreen.</summary>
    public void FadeToAutomap()
    {
        if (renderHelper.MenuHost.IsModernUiActive || renderHelper.MenuHost.Overlay.IsModernUiOwningScreen)
            lifecycle.OpenAutomap();
        else renderHelper.FadeTo(lifecycle.OpenAutomap, ClassicPaletteFade.DefaultFadeInSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Fades out to the Quest Logbook subscreen.</summary>
    public void FadeToLogbook()
    {
        if (renderHelper.MenuHost.IsModernUiActive || renderHelper.MenuHost.Overlay.IsModernUiOwningScreen)
            lifecycle.OpenLogbook();
        else renderHelper.FadeTo(lifecycle.OpenLogbook, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
    }

    /// <summary>Fades out to the Travel Map subscreen.</summary>
    public void FadeToTravelMap()
    {
        CaptureStaleColumnListActors();

        if (renderHelper.MenuHost.IsModernUiActive || renderHelper.MenuHost.Overlay.IsModernUiOwningScreen)
            lifecycle.OpenTravelMap();
        else
        {
            lifecycle.Handoff.PendingTravelCursorHandoff = null;
            renderHelper.FadeTo(lifecycle.OpenTravelMap, ClassicPaletteFade.DefaultFadeOutSteps, ClassicPaletteFade.FastFadeRetraces);
        }
    }

    private void CaptureTravelMapExitCursorHandoff()
    {
        if (renderHelper.MenuHost.IsModernUiActive)
        {
            lifecycle.Handoff.PendingTravelCursorHandoff = null;
            return;
        }

        var cursorPos = renderHelper.RenderHub.Input.CursorPosition;

        if (cursorPos.Y < LevelClassicHudRenderer.HudTopY)
        {
            lifecycle.Handoff.PendingTravelCursorHandoff = null;
            return;
        }

        var patch = new byte[16 * 16];
        var src = runtime.Buffers.WorldHudNoCursorPixels;

        for (var py = 0; py < 16; py++)
        {
            var sy = cursorPos.Y + py;

            if ((uint)sy >= ClassicFramebuffer.Height)
                continue;

            for (var px = 0; px < 16; px++)
            {
                var sx = cursorPos.X + px;

                if ((uint)sx >= ClassicFramebuffer.Width)
                    continue;

                patch[py * 16 + px] = src[sy * ClassicFramebuffer.Width + sx];
            }
        }

        var arrowMoveY = renderHelper.MenuHost.Controls.MoveForward.Value != 0f ? cursorPos.Y : (int?)null;
        lifecycle.Handoff.PendingTravelCursorHandoff = new(cursorPos, patch, arrowMoveY, cursorPos);
    }

    /// <summary>Fades out back to the Title Menu.</summary>
    public void FadeToTitleMenu() =>
        renderHelper.FadeTo(lifecycle.ReturnToTitleMenu, ClassicPaletteFade.DefaultFadeInSteps, 0);

    /// <summary>Fades out into the victory or defeat ending sequence.</summary>
    public void FadeToEnding(bool isVictory, int steps, int leadHoldRetraces) =>
        renderHelper.FadeTo(() => lifecycle.PlayEnding(isVictory), steps, leadHoldRetraces);

    /// <summary>Fades out into a dream, Jagar warning, or palace vision cutscene with optional pre-fade hold.</summary>
    public void StartVisionFade(VisionRequest request, int preHoldRetraces, int fadeSteps, int leadHoldRetraces)
    {
        if (renderHelper.MenuHost.IsModernUiActive)
        {
            runtime.Core.CursorSave.SavedFadeCursorRegion = renderHelper.RenderHub.Input.ActiveCursorRegion;
            renderHelper.RenderHub.Input.ResetTransientState();
            runtime.Buffers.Fade.Reset();
            lifecycle.OpenVision(request);
            return;
        }

        if (preHoldRetraces > 0)
        {
            runtime.Core.CursorSave.SavedFadeCursorRegion = renderHelper.RenderHub.Input.ActiveCursorRegion;
            runtime.Buffers.Fade.StartFullHold(
                preHoldRetraces,
                () => renderHelper.FadeTo(() => lifecycle.OpenVision(request), fadeSteps, leadHoldRetraces));
            return;
        }

        renderHelper.FadeTo(() => lifecycle.OpenVision(request), fadeSteps, leadHoldRetraces);
    }

    /// <summary>Runs the Jewel of Fire victory cutscene palette hold, music stop, and fade-out.</summary>
    public void StartVictoryCutsceneFade()
    {
        var input = renderHelper.RenderHub.Input;
        runtime.Core.CursorSave.SavedFadeCursorRegion = input.ActiveCursorRegion;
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

    private void CaptureStaleColumnListActors()
    {
        session.State.Carryover.StaleColumnListActors.Clear();
        var outdoorEnts = loot.ActorBag.Ents;

        for (var i = 0; i < outdoorEnts.Length; i++)
        {
            var ent = outdoorEnts[i];

            if (!ent.IsAlive || !ent.HasActorSlot)
                continue;

            var viewSector = ent.HasActorBehavior ? ent.ActorBehavior.ViewSector : 0;
            var encodedView = LevelTextureBank.EncodeDosActorView(viewSector, false);
            var colorMask = LevelRenderMath.ComputeTownsfolkColorMask(ent);
            session.State.Carryover.StaleColumnListActors.Add(new(
                ent.ActorSlot, ent.Position, encodedView, ent.AnimFrame, ent.CreatureTypeId, colorMask));
        }
    }

    private void BeginBuildingEntryTransition(LevelTransitionRequest req)
    {
        CaptureStaleColumnListActors();

        var input = renderHelper.RenderHub.Input;
        runtime.Core.CursorSave.SavedFadeCursorRegion = input.ActiveCursorRegion;
        input.ResetTransientState();
        audio.StopMusic();

        var mif = req.InteriorMif;
        var bKind = req.BuildingKind;
        var bIdx = req.BuildingIndex;
        var track = req.MusicTrack;
        var breakIn = req.IsBreakIn;

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            runtime.Buffers.Fade.Reset();
            lifecycle.EnterBuildingInterior(mif, bKind, bIdx, track, breakIn);
            return;
        }

        if (runtime.Core.CursorFrame.HasRenderedWorldFrame)
        {
            runtime.ModalBuffers.PreTickVramPixels.AsSpan().CopyTo(renderHelper.MenuHost.Screen.Pixels);
            runtime.ModalBuffers.PreTickVramPixels.AsSpan().CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        }

        var fade = runtime.Buffers.Fade;
        var blackRetraces = ClassicPaletteFade.GetTotalRetraces(
            ClassicPaletteFade.DefaultFadeInSteps,
            ClassicPaletteFade.FastFadeRetraces);

        fade.StartFadeOut(
            () =>
            {
                renderHelper.MenuHost.Screen.Clear(0);
                runtime.Buffers.WorldHudNoCursorPixels.AsSpan().Clear();
                fade.StartBlackHold(blackRetraces, () => lifecycle.EnterBuildingInterior(mif, bKind, bIdx, track, breakIn));
            },
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }

    private void BeginWildDungeonTransition()
    {
        ClearViewportForTransitionFade();
        renderHelper.FadeTo(lifecycle.EnterWildernessDungeon, ClassicPaletteFade.DefaultFadeInSteps, 0);
    }

    private void ClearViewportForTransitionFade()
    {
        var viewBytes = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
        var bufs = runtime.Buffers;
        bufs.DrawPage.Pixels[..viewBytes].Clear();
        renderHelper.MenuHost.Screen.Pixels[..viewBytes].Clear();
        bufs.WorldHudNoCursorPixels.AsSpan(0, viewBytes).Clear();

        var cursorPos = renderHelper.RenderHub.Input.CursorPosition;
        ref var cf = ref runtime.Core.CursorFrame;
        cf.LastTickSuppressViewportCursor = true;

        if (cursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            cf.BarCursorShown = true;
            cf.BarCursorPos = cursorPos;
            cf.SuppressCursorUntilNextTick = false;
        }
        else
        {
            cf.BarCursorShown = false;
            cf.SuppressCursorUntilNextTick = true;
        }
    }

    private void BeginImperialPalaceTransition()
    {
        session.Player.Pack.HeldKeys.Fill(0xC5);
        session.Geography.Outdoor.Position = sim.Motor.Position;
        session.Geography.Outdoor.Heading = sim.Motor.Heading;
        audio.StopMusic();
        var audienceReq = VisionRequest.CreateEmperorAudience(false);
        renderHelper.FadeTo(
            () => lifecycle.OpenVision(audienceReq),
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }
}
