namespace ArenaRE;

/// <summary>Handles <see cref="LevelPlayState"/> load/unload lifecycle, palette setup, and event hooks.</summary>
[Level]
public class LevelPlayLifecycleController(
    Log log,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayAudioController audioController,
    LevelPlayVisionReturnHandler visionReturn,
    LevelPlayResumeTransitionHandler resumeTransitions)
{
    /// <summary>Gets the active world session bound to this level.</summary>
    public WorldSession Session => session;

    /// <summary>Initializes gameplay state, restores screen handoffs, wires callbacks, and starts entry fade.</summary>
    public void Load()
    {
        runtime.Core.Timing.IsUnloaded = false;

        if (!resumeTransitions.Handoff.PreserveHudPortraitOnNextResume)
            session.Player.Hud.HudPortraitDirty = true;

        resumeTransitions.FlushPendingSubstatePitTick();
        var (skipFadeIn, resumeSlowFadeIn, skippedSlowRestoreForModern) = ConsumeEntryFadeModes();

        if (!skipFadeIn && !resumeSlowFadeIn)
            ResetFlagsForFreshLevelLoad();

        InitializePaletteAndClipBottom(skipFadeIn, resumeSlowFadeIn);
        WireRendererAndCombatCallbacks();
        runtime.ResetTransientOnLoad(sim.Combat.LowHpRedrawSerial, resumeSlowFadeIn);
        SyncEquippedWeaponOnLoad(runtime.Core.LoadFlags.SkipAreaArrivalMusicOnNextLoad);
        RestoreSavedSubscreenPixels(skipFadeIn, resumeSlowFadeIn);
        renderHelper.MenuHost.Dissolve.Cancel();

        if (!skipFadeIn && !resumeSlowFadeIn)
            renderHelper.RenderHub.ModernRenderer?.ResetInterpolation(resetPitch: true);

        audioController.DrainAndDiscardSounds();
        var hadSaveLoadResumeBanner = !renderHelper.MenuHost.IsModernUiActive
            && resumeTransitions.Handoff.PendingSaveLoadResumePixels != null;
        var willRunSplitUpload = !skipFadeIn && !resumeSlowFadeIn && !hadSaveLoadResumeBanner;
        var deferTownJingle = HandleArrivalMusicOnLoad(hadSaveLoadResumeBanner, willRunSplitUpload);
        resumeTransitions.ApplyInitialScreenTransition(
            skipFadeIn,
            resumeSlowFadeIn,
            skippedSlowRestoreForModern,
            deferTownJingle ? audioController.PlayTownArrivalJingle : null);
        FinishLoadBindingsAndLog();
    }

    /// <summary>Detaches callbacks and preserves cursor region when leaving active gameplay.</summary>
    public void Unload()
    {
        runtime.Core.Timing.IsUnloaded = true;
        var input = renderHelper.RenderHub.Input;

        if (input.ActiveCursorRegion >= 0)
        {
            runtime.Core.CursorSave.SavedFadeCursorRegion = input.ActiveCursorRegion;
            runtime.Core.CursorSave.SavedFadeCursorPos = input.CursorPosition;
        }

        var msgs = sim.Motor.Messages;
        var motorCarry = session.State.Carryover.Motor;

        if (msgs.HudMessageTicks > 0
            && msgs.HudMessageTicks < PlayerMotorMessages.StickyMessageTicks - 1
            && !string.IsNullOrEmpty(msgs.HudMessage))
        {
            motorCarry.HudMessage = msgs.HudMessage;
            motorCarry.HudMessageTicks = msgs.HudMessageTicks;
        }
        else motorCarry.ClearHudMessage();

        sim.Magic.OnTempWallChanged -= HandleTempWallChanged;
        sim.Magic.OnPlayerSpellCast -= HandlePlayerSpellCast;
        var r3d = renderHelper.RenderHub.Renderer3D;
        r3d.OnActivateFlatCreature = null;
        r3d.ResolveHumanoidOutfit = null;
        input.ResetTransientState();
    }

    private (bool SkipFadeIn, bool ResumeSlowFadeIn, bool SkippedSlowRestoreForModern) ConsumeEntryFadeModes()
    {
        ref var lf = ref runtime.Core.LoadFlags;
        var skipFadeIn = lf.SkipFadeInOnNextLoad;
        lf.SkipFadeInOnNextLoad = false;
        var resumeSlowFadeIn = lf.UseSlowFadeInOnNextLoad;
        lf.UseSlowFadeInOnNextLoad = false;
        var skippedSlowRestoreForModern = (renderHelper.MenuHost.IsModernUiActive
                || renderHelper.MenuHost.Overlay.IsModernUiOwningScreen)
            && resumeSlowFadeIn;

        if (skippedSlowRestoreForModern)
        {
            skipFadeIn = true;
            resumeSlowFadeIn = false;
        }

        return (skipFadeIn, resumeSlowFadeIn, skippedSlowRestoreForModern);
    }

    private void ResetFlagsForFreshLevelLoad()
    {
        runtime.Core.LoadFlags.IsInteriorLevelUpSuppressed = sim.Grid.Meta.AreaKind == ArenaAreaKind.Interior
            && session.Geography.Place.BuildingKind is WorldGeography.BuildingKindPalace
                or WorldGeography.BuildingKindTemple
                or WorldGeography.BuildingKindEquipmentStore
                or WorldGeography.BuildingKindMagesGuild;
        session.State.Flags.UiFlags =
            (ushort)(session.State.Flags.UiFlags & ~LevelPlayFramePresenter.UiFlagQuestNoticeShown);
        session.State.Flags.PendingFlags =
            (ushort)(session.State.Flags.PendingFlags & ~LevelPlayFramePresenter.PendingFlagQuestScene);
        var motorCarry = session.State.Carryover.Motor;

        if (sim.Grid.Meta.IsLoadedFromSave)
        {
            sim.Doors.RebuildActiveDoorsFromGrid();
            motorCarry.ClearHudMessage();
            session.State.Carryover.CarriedProjectiles.Clear();
        }
        else
        {
            if (session.State.Carryover.CarriedProjectiles.Count > 0)
                sim.Magic.RestoreCarriedProjectiles(session.State.Carryover.CarriedProjectiles);

            if (sim.Motor.Messages.HudMessageTicks == 0
                && motorCarry.HudMessageTicks > 0
                && !string.IsNullOrEmpty(motorCarry.HudMessage))
            {
                sim.Motor.Messages.ShowMessage(motorCarry.HudMessage, motorCarry.HudMessageTicks);
                motorCarry.ClearHudMessage();
            }
        }
    }

    private void FinishLoadBindingsAndLog()
    {
        audioController.SyncDetailLevel(renderHelper.RenderHub.Renderer3D.DetailRings);
        sim.Magic.OnTempWallChanged += HandleTempWallChanged;
        sim.Magic.OnPlayerSpellCast += HandlePlayerSpellCast;
        resumeTransitions.ApplyTravelCursorHandoff();

        if (visionReturn.TryHandlePendingVisionReturn())
            return;

        log.Info(
            $"Entered 3D gameplay in '{session.Geography.Location.LocationName}' at tile "
            + $"({sim.Motor.TileX},{sim.Motor.TileY}) heading {sim.Motor.Heading}.");
    }

    private void InitializePaletteAndClipBottom(bool skipFadeIn, bool resumeSlowFadeIn)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (runtime.Modal.StoryState.PendingAfterJagarWarningRestore
            && runtime.Core.CursorSave.HasSavedSubscreenRestore)
        {
            framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
            return;
        }

        var preserveExisting = (skipFadeIn || resumeSlowFadeIn) && runtime.Core.CursorFrame.HasRenderedWorldFrame;

        if (preserveExisting)
        {
            session.State.Carryover.StaleColumnListActors.Clear();
            framebuffer.SetPaletteRgb6(bufs.DrawPage.PaletteRgb6);
            var preserveClip = runtime.Core.CursorSave.PreserveClipBottomOnResume;
            runtime.Core.CursorSave.PreserveClipBottomOnResume = false;

            if (!preserveClip && (resumeSlowFadeIn || resumeTransitions.Handoff.PendingSaveLoadResumePixels == null))
                runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;

            return;
        }

        var hasFullScreenClip = sim.Grid.Meta.AreaKind == ArenaAreaKind.StartDungeon
            || sim.Grid.Meta.IsLoadedFromSave
            || (sim.Grid.Meta.AreaKind == ArenaAreaKind.Interior
                && session.Geography.Place.BuildingKind is WorldGeography.BuildingKindHouse or WorldGeography.BuildingKindNobleHouse);
        runtime.Core.CursorSave.ActiveClipBottom = hasFullScreenClip
            ? ClassicFramebuffer.Height
            : LevelClassicHudRenderer.HudTopY;

        var preserveIndoorSaveDac = sim.Grid.Meta.IsLoadedFromSave
            && session.State.Carryover.PreserveClassicInGameLoadQuirks
            && sim.Grid.Meta.AreaKind is not (ArenaAreaKind.City or ArenaAreaKind.Wilderness);
        Span<byte> savedSkyDac = stackalloc byte[8 * 3];
        Span<byte> savedLampDac = stackalloc byte[3];

        if (preserveIndoorSaveDac)
        {
            framebuffer.PaletteRgb6.Slice(1 * 3, 8 * 3).CopyTo(savedSkyDac);
            framebuffer.PaletteRgb6.Slice(0x71 * 3, 3).CopyTo(savedLampDac);
        }

        if (renderHelper.MenuHost.Assets.WorldPalette != null)
            framebuffer.SetPalette(renderHelper.MenuHost.Assets.WorldPalette);

        if (!visionReturn.HasPendingVisionReturn)
        {
            var initWeatherDrops = sim.Grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness
                || sim.Grid.Meta.IsLoadedFromSave;
            renderHelper.RenderHub.SkyRenderer.PrepareAreaSkyOrPalette(framebuffer, initWeatherDrops);
        }

        if (preserveIndoorSaveDac)
        {
            for (var idx = 0; idx < 8; idx++)
                framebuffer.SetPaletteEntryRgb6(1 + idx, savedSkyDac[idx * 3], savedSkyDac[idx * 3 + 1], savedSkyDac[idx * 3 + 2]);

            framebuffer.SetPaletteEntryRgb6(0x71, savedLampDac[0], savedLampDac[1], savedLampDac[2]);
        }

        session.State.Carryover.PreserveClassicInGameLoadQuirks = false;

        bufs.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);

        if (!visionReturn.HasPendingVisionReturn)
            framebuffer.Pixels.CopyTo(bufs.DrawPage.Pixels);
    }

    private void WireRendererAndCombatCallbacks()
    {
        var r3d = renderHelper.RenderHub.Renderer3D;

        if (sim.Grid.Meta.IsLoadedFromSave)
            r3d.FloorAnimState = 0xFF;

        r3d.OnActivateFlatCreature = sim.Ai.ActivateFlatCreature;
        r3d.ResolveHumanoidOutfit = sim.Ai.TryGetHumanoidOutfitInfo;
        r3d.StepEffectFlatsOnDraw = true;
        r3d.DeferViewShakeToPresent = true;
        r3d.DeferFogOverlayToPostPhysics = true;
        r3d.DeferOutdoorLightToPostRender = true;
        sim.Combat.DeferBloodSteppingToRenderer = true;
    }

    private void SyncEquippedWeaponOnLoad(bool skipArrivalMusic)
    {
        var weaponClass = LevelCombatInventoryRules.ComputeWeaponClass(session.Player.Pack.Inventory);
        ref var timing = ref runtime.Core.Timing;

        if (!skipArrivalMusic || weaponClass != timing.LastLoadedWeaponType)
        {
            timing.DosWeaponFrame = sim.Motor.IsWeaponDrawn ? LevelClassicHudRenderer.WeaponFrameReady : 0;
            timing.IsWeaponSwinging = false;
        }

        timing.LastLoadedWeaponType = weaponClass;
        renderHelper.RenderHub.HudRenderer.ExplicitDosWeaponFrame = timing.DosWeaponFrame;

        if (renderHelper.RenderHub.Textures.TryReadWeaponClassRawBytes(weaponClass, out var raw))
            session.State.Carryover.Render.WriteHandsEmsBank(raw);
    }

    private void RestoreSavedSubscreenPixels(bool skipFadeIn, bool resumeSlowFadeIn)
    {
        ref var cs = ref runtime.Core.CursorSave;
        ref var cf = ref runtime.Core.CursorFrame;

        if (resumeSlowFadeIn && cs.HasSavedSubscreenRestore)
        {
            runtime.Buffers.SavedSubscreenRestorePixels.AsSpan().CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
            renderHelper.RenderHub.ModernRenderer?.CommitPresentedSnapshot();
            cs.HasSavedSubscreenRestore = false;
            cf.HasRenderedWorldFrame = true;
            runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
            runtime.Core.ModernHold.IsRawDrawPageFadeIn = true;
            return;
        }

        runtime.Core.ModernHold.IsRawDrawPageFadeIn = false;

        if (!(skipFadeIn || resumeSlowFadeIn))
        {
            cs.PendingPostSubscreenFogOverlay = false;
            cf.HasRenderedWorldFrame = false;
            runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        }
    }

    private bool HandleArrivalMusicOnLoad(bool hadSaveLoadResumeBanner, bool willRunSplitPaletteUpload)
    {
        ref var lf = ref runtime.Core.LoadFlags;
        var skipArrivalMusic = lf.SkipAreaArrivalMusicOnNextLoad;
        lf.SkipAreaArrivalMusicOnNextLoad = false;
        var wasJustLoadedFromSave = (session.State.Flags.PendingFlags & 0x4000) != 0;

        if (wasJustLoadedFromSave)
        {
            session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~0x4000);

            if (hadSaveLoadResumeBanner)
                sim.Ai.FrameCounter = 1;
        }

        if (!skipArrivalMusic)
            return audioController.PlayArrivalMusic(wasJustLoadedFromSave, willRunSplitPaletteUpload);

        return false;
    }

    private void HandleTempWallChanged(int tileX, int tileY, bool isCreateWall, int durationTicks) =>
        renderHelper.RenderHub.Renderer3D.AddTempWallAnim(tileX, tileY, isCreateWall, durationTicks);

    private void HandlePlayerSpellCast(int elementIndex)
    {
        ref var timing = ref runtime.Core.Timing;
        timing.DosWeaponFrame = LevelClassicHudRenderer.WeaponFrameDrawStart;
        timing.WeaponClassNeedsReloadAfterCast = true;

        if (renderHelper.RenderHub.Textures.TryReadSpellHandRawBytes(elementIndex, out var raw))
            session.State.Carryover.Render.WriteHandsEmsBank(raw);

        renderHelper.RenderHub.HudRenderer.TriggerSpellCastAnim(elementIndex);
    }
}
