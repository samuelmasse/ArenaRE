namespace ArenaRE;

/// <summary>Executes area-entry fades, stale-actor carryover snapshots, and travel-map handoff captures.</summary>
[Level]
public class LevelPlayAreaTransitionHelper(
    AppAudio audio,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper)
{
    /// <summary>Snapshots active slotted outdoor actors into <paramref name="dest"/> for arrival frame-0 carryover.</summary>
    public static void CaptureStaleActors(ReadOnlySpan<EntMutIdx> outdoorEnts, List<StaleColumnListActor> dest)
    {
        dest.Clear();

        for (var i = 0; i < outdoorEnts.Length; i++)
        {
            var ent = outdoorEnts[i];

            if (!ent.IsAlive || !ent.HasActorSlot)
                continue;

            var viewSector = ent.HasActorBehavior ? ent.ActorBehavior.ViewSector : 0;
            var encodedView = LevelTextureBank.EncodeDosActorView(viewSector, false);
            var colorMask = LevelRenderMath.ComputeTownsfolkColorMask(ent);
            dest.Add(new(ent.ActorSlot, ent.Position, encodedView, ent.AnimFrame, ent.CreatureTypeId, colorMask));
        }
    }

    /// <summary>Captures active slotted outdoor actors into the session carryover list.</summary>
    public void CaptureStaleColumnListActors() =>
        CaptureStaleActors(loot.ActorBag.Ents, session.State.Carryover.StaleColumnListActors);

    /// <summary>Captures active managed projectiles for classic building-exit carryover, or clears them in Modern UI.</summary>
    public void CaptureCarriedProjectiles()
    {
        if (renderHelper.MenuHost.IsModernUiActive)
            session.State.Carryover.CarriedProjectiles.Clear();
        else sim.Magic.CaptureCarriedProjectiles(session.State.Carryover.CarriedProjectiles);
    }

    /// <summary>Captures the classic black-viewport compass/cursor tail frame used when opening Travel Map via hotkey.</summary>
    public TravelHotkeyTailFrame CaptureTravelHotkeyTailFrame()
    {
        var tailFb = new ClassicFramebuffer();
        tailFb.Clear(0);
        var host = renderHelper.MenuHost;

        if (host.Assets.WorldPalette != null)
            tailFb.SetPalette(host.Assets.WorldPalette);

        var tailPal = tailFb.PaletteRgb6.ToArray();
        var isOutdoor = sim.Grid.Meta.IsOutdoorSky
            || sim.Grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;
        var isClearWeather = session.Geography.Weather.ActiveWeatherCode == WorldGeography.WeatherClear;
        var isOutdoorFog = session.Geography.Weather.IsOutdoorFog;

        if (isOutdoor)
        {
            var srcPal = host.Screen.PaletteRgb6;
            const int skyOff = LevelLightConstants.SkyPaletteStartIndex * 3;
            const int skyLen = LevelLightConstants.SkyPaletteEntryCount * 3;
            srcPal.Slice(skyOff, skyLen).CopyTo(tailPal.AsSpan(skyOff, skyLen));
            const int lampOff = LevelSkyConstants.StreetLampPaletteIndex * 3;
            srcPal.Slice(lampOff, 3).CopyTo(tailPal.AsSpan(lampOff, 3));
        }

        renderHelper.RenderHub.HudRenderer.DrawCompassIfVisible(tailFb);
        var input = renderHelper.RenderHub.Input;

        if (input.CursorPosition.Y < LevelClassicHudRenderer.HudTopY)
            renderHelper.RenderHub.HudRenderer.DrawCursorOverlay(tailFb, input.CursorPosition, input.ActiveCursorRegion);

        return new(tailFb.Pixels.ToArray(), tailPal, isOutdoor, isClearWeather, isOutdoorFog);
    }

    /// <summary>Captures the HUD-bar cursor backdrop patch for city-gate Travel Map exit handoff.</summary>
    public void CaptureTravelMapExitCursorHandoff()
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

    /// <summary>Starts the classic fade-out and black-hold sequence into a building interior.</summary>
    public void BeginBuildingEntryTransition(LevelTransitionRequest req)
    {
        CaptureStaleColumnListActors();
        var input = renderHelper.RenderHub.Input;
        runtime.Core.CursorSave.SavedFadeCursorRegion = input.ActiveCursorRegion;
        runtime.Core.CursorSave.SavedFadeCursorPos = input.CursorPosition;
        input.ResetTransientState();

        if (!renderHelper.MenuHost.IsModernUiActive)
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
            var viewBytes = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
            var preTickView = runtime.ModalBuffers.PreTickVramPixels.AsSpan(0, viewBytes);
            var liveView = runtime.Buffers.WorldHudNoCursorPixels.AsSpan(0, viewBytes);
            var prevHoldMask = runtime.Core.ModernHold.PrevTickHoldMask;

            if ((prevHoldMask & 2) != 0)
                runtime.Core.ModernHold.HoldModalOverlayUntilNextTick = true;
            else if ((prevHoldMask & 1) != 0 || !preTickView.SequenceEqual(liveView))
                runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;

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

    /// <summary>Fades into a wilderness dungeon, optionally clearing the viewport first.</summary>
    public void BeginWildDungeonTransition(bool clearViewport)
    {
        if (clearViewport && !renderHelper.MenuHost.IsModernUiActive)
            ClearViewportForTransitionFade();

        renderHelper.FadeTo(lifecycle.EnterWildernessDungeon, ClassicPaletteFade.DefaultFadeInSteps, 0);
    }

    /// <summary>Clears the 3D viewport strip on draw/screen buffers and latches viewport cursor suppression before a fade.</summary>
    public void ClearViewportForTransitionFade()
    {
        var viewBytes = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
        var bufs = runtime.Buffers;
        bufs.DrawPage.Pixels[..viewBytes].Clear();
        renderHelper.MenuHost.Screen.Pixels[..viewBytes].Clear();
        bufs.WorldHudNoCursorPixels.AsSpan(0, viewBytes).Clear();

        var cursorPos = renderHelper.RenderHub.Input.CursorPosition;
        ref var cf = ref runtime.Core.CursorFrame;
        cf.LastTickSuppressViewportCursor = true;
        runtime.Core.CursorSave.LastTickStatusBarsOverBarCursor = false;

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

    /// <summary>Fills Imperial Palace keys, records outdoor pose, and fades into the Emperor audience vision.</summary>
    public void BeginImperialPalaceTransition()
    {
        session.Player.Pack.HeldKeys.Fill(0xC5);
        session.Geography.Outdoor.Position = sim.Motor.Position;
        session.Geography.Outdoor.Heading = sim.Motor.Heading;
        var audienceReq = VisionRequest.CreateEmperorAudience(false);

        if (renderHelper.MenuHost.IsModernUiActive)
        {
            audio.StopMusic();
            renderHelper.FadeTo(
                () => lifecycle.OpenVision(audienceReq),
                ClassicPaletteFade.DefaultFadeOutSteps,
                ClassicPaletteFade.FastFadeRetraces);
            return;
        }

        runtime.Core.CursorSave.SavedFadeCursorRegion = renderHelper.RenderHub.Input.ActiveCursorRegion;
        runtime.Core.CursorSave.SavedFadeCursorPos = renderHelper.RenderHub.Input.CursorPosition;
        renderHelper.RenderHub.Input.ResetTransientState();
        runtime.Buffers.Fade.StartFullHold(
            ClassicPaletteFade.FastFadeRetraces,
            () =>
            {
                audio.StopMusic();
                runtime.Buffers.Fade.StartFadeOut(
                    () => lifecycle.OpenVision(audienceReq),
                    ClassicPaletteFade.DefaultFadeOutSteps,
                    ClassicPaletteFade.FastFadeRetraces);
            });
    }
}
