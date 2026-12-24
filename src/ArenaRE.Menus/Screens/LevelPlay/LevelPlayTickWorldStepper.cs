namespace ArenaRE;

/// <summary>Executes per-tick 3D draw-page rendering, outdoor lighting, post-render physics, and weapon animation.</summary>
[Level]
public class LevelPlayTickWorldStepper(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayTickActionCoordinator tickActions)
{
    /// <summary>Gets the current player HUD portrait dirty serial.</summary>
    public int CurrentHudPortraitDirtySerial => session.Player.Hud.HudPortraitDirtySerial;

    /// <summary>Snapshots pre-render hurt carryover fields before 3D world rendering runs.</summary>
    public (byte TableKind, int FlashStep, short ViewBob) CapturePreRenderHurt()
    {
        var renderCarry = session.State.Carryover.Render;
        return (renderCarry.HurtTableKind, renderCarry.HurtFlashStep, renderCarry.HurtViewBobOffset);
    }

    /// <summary>Restores pre-render hurt carryover fields when an early transition aborts the tick.</summary>
    public void RestorePreRenderHurt((byte TableKind, int FlashStep, short ViewBob) preRenderHurt)
    {
        var renderCarry = session.State.Carryover.Render;
        renderCarry.HurtTableKind = preRenderHurt.TableKind;
        renderCarry.HurtFlashStep = preRenderHurt.FlashStep;
        renderCarry.HurtViewBobOffset = preRenderHurt.ViewBob;
    }

    /// <summary>Renders the 3D world into the offscreen draw page, steps frame-0 stale actors, and returns the pre-physics tile.</summary>
    public Vec2i RenderDrawPageAndStepStaleActors()
    {
        var prePhysicsCam = sim.Motor.CameraPosition;
        var prePhysicsTile = new Vec2i(prePhysicsCam.X >> 7, prePhysicsCam.Y >> 7);
        sim.Motor.SyncClassicSoundListener();
        var framebuffer = renderHelper.MenuHost.Screen;
        var drawPage = runtime.Buffers.DrawPage;
        var r3d = renderHelper.RenderHub.Renderer3D;

        drawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
        r3d.DosFrameCounter = Math.Max(0, sim.Ai.FrameCounter - 1);
        r3d.SuppressLiveCreatures = sim.ClockAndRest.IsResting;
        renderHelper.RenderHub.ModernRenderer?.CapturePreDrawEntSnapshots();
        r3d.RenderWorld(drawPage);
        r3d.SuppressLiveCreatures = false;

        if (r3d.DosFrameCounter == 0 && session.State.Carryover.StaleColumnListActors.Count > 0)
            StepStaleColumnListActors(prePhysicsTile, r3d.DetailRings);

        framebuffer.SetPaletteRgb6(drawPage.PaletteRgb6);
        return prePhysicsTile;
    }

    /// <summary>Updates outdoor lighting and sky palette after 3D rendering and mirrors the palette to the draw page.</summary>
    public void StepPostRenderOutdoorLight()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var lightEngine = renderHelper.RenderHub.LightEngine;
        var skyRenderer = renderHelper.RenderHub.SkyRenderer;
        lightEngine.UpdateOutdoorLight(framebuffer);

        if (lightEngine.NeedsSkyObjectRebuild)
        {
            skyRenderer.RebuildSkyObjects();
            lightEngine.AcknowledgeSkyObjectRebuild();
        }

        if (lightEngine.NeedsWaterRelight)
            lightEngine.AcknowledgeWaterRelight();

        skyRenderer.UpdateOutdoorLight(framebuffer);
        runtime.Buffers.DrawPage.SetPaletteRgb6(framebuffer.PaletteRgb6);
    }

    /// <summary>Unfreezes resting portrait recovery if needed and draws the classic HUD panel and status bars.</summary>
    public void DrawHudBarsBeforePhysics(ref int tickStartHudDirtySerial)
    {
        var hud = renderHelper.RenderHub.HudRenderer;

        if (!sim.ClockAndRest.IsResting && hud.FreezePortraitRecovery)
        {
            hud.FreezePortraitRecovery = false;
            session.Player.Hud.HudPortraitDirty = true;
            tickStartHudDirtySerial++;
        }

        hud.DrawHudPanelAndBars(renderHelper.MenuHost.Screen);
    }

    /// <summary>Mirrors spell-casting hands scratch-tier bytes before minute-boundary effects run.</summary>
    public void SyncSpellCastHandsScratchTier()
    {
        var hud = renderHelper.RenderHub.HudRenderer;

        if (hud.WillDrawSpellCastHandsThisTick)
            session.State.Carryover.Render.CaptureCastHandsScratchTier(hud.SpellCastFrame);
    }

    /// <summary>Runs post-render player/world physics with interior level-up suppression and in-place stair handling.</summary>
    public void StepPostRenderPhysics(
        LevelControlInput continuousMovement,
        bool isFieldResting,
        bool deferClockForPicker,
        bool jump,
        bool runningJump)
    {
        var tickMovement = BuildPostRenderMovement(continuousMovement, isFieldResting, jump, runningJump);
        var suppressInteriorLevelUp = runtime.Core.LoadFlags.IsInteriorLevelUpSuppressed;
        var hadPendingLevelFlag = false;
        var hadPlayerPendingLevel = false;

        if (suppressInteriorLevelUp)
        {
            hadPendingLevelFlag = (session.State.Flags.PendingFlags & LevelClockRules.PendingFlagLevelCheck) != 0;
            hadPlayerPendingLevel = session.Player.Status.PendingLevelCheck;
            session.State.Flags.PendingFlags =
                (ushort)(session.State.Flags.PendingFlags & ~LevelClockRules.PendingFlagLevelCheck);
            session.Player.Status.PendingLevelCheck = false;
        }

        var deferGuardCountdown = !isFieldResting && runtime.Modal.RestState.PendingTavernRestStepsRemaining <= 0;
        sim.Motor.SetInPlaceFloorChangeHandler(TryPerformInPlaceFloorChangeWithHold);
        sim.Simulation.StepPostRender(tickMovement, false, isFieldResting || deferClockForPicker, deferGuardCountdown);
        sim.Motor.SetInPlaceFloorChangeHandler(null);

        if (suppressInteriorLevelUp)
        {
            if (hadPendingLevelFlag)
                session.State.Flags.PendingFlags |= LevelClockRules.PendingFlagLevelCheck;

            if (hadPlayerPendingLevel)
                session.Player.Status.PendingLevelCheck = true;
        }
    }

    /// <summary>Attempts an in-place floor reload and latches Modern opaque VRAM holds in Classic UI mode.</summary>
    public bool TryPerformInPlaceFloorChangeWithHold(LevelTransitionKind kind)
    {
        if (!tickActions.TryPerformInPlaceFloorChange(kind))
            return false;

        if (!renderHelper.MenuHost.IsModernUiActive)
        {
            runtime.Core.ModernHold.HoldOpaqueVramUntilNextTick = true;
            runtime.Core.ModernHold.HoldOpaqueVramDuringModal = true;
        }

        return true;
    }

    /// <summary>Advances the classic weapon/hands animation frame and updates HUD first-person render state.</summary>
    public void StepWeaponAnimationFrame()
    {
        var render = renderHelper.RenderHub;
        ref var timing = ref runtime.Core.Timing;
        SyncWeaponClassBeforeStep(render, ref timing);

        var rightHeld = runtime.Core.ModernInput.HasOverride
            ? runtime.Core.ModernInput.AttackSwingHeld
            : render.Input.IsRightMouseDown;
        var cursorPos = render.Input.CursorPosition;
        var aimCursorX = render.Input.ResolveAimCursorX(render.Input.ViewportCursorPosition.X);
        var bowAimReady = cursorPos.Y < LevelClassicHudRenderer.HudTopY;
        var preStepWeapon = session.Player.Pack.GetEquippedWeapon();
        var preStepWeaponType = preStepWeapon.IsOccupied ? preStepWeapon.ResolveBaseType() : -1;
        var skipWeaponFrame = render.HudRenderer.WillDrawSpellCastHandsThisTick || sim.Magic.HasPendingCast;
        var (mdx, mdy) = ReadWeaponMouseDelta(render, skipWeaponFrame, timing.DosWeaponFrame);
        var drawnWepFrame = skipWeaponFrame
            ? -1
            : sim.Combat.StepDosWeaponFrame(
                ref timing.DosWeaponFrame,
                ref timing.IsWeaponSwinging,
                rightHeld,
                mdx,
                mdy,
                aimCursorX,
                bowAimReady);
        render.HudRenderer.BowReloadTicks = sim.Combat.BowCooldownTicks;
        render.HudRenderer.ExplicitDosWeaponFrame = timing.WeaponClassNeedsReloadAfterCast ? -1 : drawnWepFrame;
        render.HudRenderer.ExplicitDosWeaponType = !timing.WeaponClassNeedsReloadAfterCast && drawnWepFrame >= 0
            ? preStepWeaponType
            : null;
    }

    private (int Dx, int Dy) ReadWeaponMouseDelta(LevelPlayRenderHub render, bool skipWeaponFrame, int dosWeaponFrame)
    {
        var weaponClass = LevelCombatInventoryRules.ComputeWeaponClass(session.Player.Pack.Inventory);
        var consumesDelta = !skipWeaponFrame
            && !sim.Motor.IsInBoat
            && !sim.Motor.IsInWater
            && weaponClass != LevelCombatRules.WeaponClassBow
            && sim.Motor.IsWeaponDrawn
            && dosWeaponFrame is < LevelClassicHudRenderer.WeaponFrameDrawStart
                or >= LevelClassicHudRenderer.WeaponFrameReady;

        if (consumesDelta)
            return render.Input.ConsumeRawMouseDelta();

        render.Input.ClearViewCenterCursorHold();
        return (0, 0);
    }

    private void SyncWeaponClassBeforeStep(LevelPlayRenderHub render, ref PlayFrameTimingState timing)
    {
        if (timing.WeaponClassNeedsReloadAfterCast
            && render.HudRenderer.SpellCastAnimTicks == 0
            && !sim.Magic.HasPendingCast)
        {
            timing.WeaponClassNeedsReloadAfterCast = false;
            timing.DosWeaponFrame = 0;
            var reloadedClass = LevelCombatInventoryRules.ComputeWeaponClass(session.Player.Pack.Inventory);
            timing.LastLoadedWeaponType = reloadedClass;

            if (render.Textures.TryReadWeaponClassRawBytes(reloadedClass, out var raw))
                session.State.Carryover.Render.WriteHandsEmsBank(raw);
        }

        if (!render.HudRenderer.WillDrawSpellCastHandsThisTick && !sim.Motor.IsInBoat)
        {
            var weaponClass = LevelCombatInventoryRules.ComputeWeaponClass(session.Player.Pack.Inventory);

            if (weaponClass != timing.LastLoadedWeaponType)
            {
                timing.LastLoadedWeaponType = weaponClass;
                timing.DosWeaponFrame = 0;

                if (render.Textures.TryReadWeaponClassRawBytes(weaponClass, out var raw))
                    session.State.Carryover.Render.WriteHandsEmsBank(raw);
            }
        }
    }

    private LevelControlInput BuildPostRenderMovement(
        LevelControlInput continuousMovement,
        bool isFieldResting,
        bool jump,
        bool runningJump)
    {
        var input = renderHelper.RenderHub.Input;
        var hasModern = runtime.Core.ModernInput.HasOverride;

        if (isFieldResting)
        {
            return new(
                new(
                    continuousMovement.Forward,
                    continuousMovement.Strafe,
                    continuousMovement.Turn,
                    hasModern ? -1 : input.ActiveCursorRegion,
                    false,
                    false,
                    false,
                    false,
                    !hasModern && continuousMovement.Motor.IsCoasting),
                false);
        }

        return new(
            new(
                continuousMovement.Forward,
                continuousMovement.Strafe,
                continuousMovement.Turn,
                hasModern ? (jump ? 1 : -1) : input.ActiveCursorRegion,
                !hasModern && input.IsLeftMouseDown,
                !hasModern && input.IsLeftMouseReleased,
                jump,
                runningJump,
                !hasModern && continuousMovement.Motor.IsCoasting),
            false);
    }

    private void StepStaleColumnListActors(Vec2i prePhysicsTile, int detailRings)
    {
        uint occupiedSlots = 0;
        var curEnts = loot.ActorBag.Ents;

        for (var i = 0; i < curEnts.Length; i++)
        {
            var cur = curEnts[i];

            if (cur.IsAlive && cur.HasActorSlot && (uint)cur.ActorSlot < 32u)
                occupiedSlots |= 1u << cur.ActorSlot;
        }

        var carryover = session.State.Carryover;

        foreach (var stale in carryover.StaleColumnListActors)
        {
            var staleSlot = stale.Slot;
            var staleCol = stale.Position.X >> 7;
            var staleRow = stale.Position.Y >> 7;

            if ((uint)staleSlot >= (uint)carryover.ActorSlotFrames.Length)
                continue;

            if (staleSlot < 32 && (occupiedSlots & (1u << staleSlot)) != 0)
                continue;

            if (!sim.Grid.InBounds(staleCol, staleRow))
                continue;

            if (Math.Max(Math.Abs(staleCol - prePhysicsTile.X), Math.Abs(staleRow - prePhysicsTile.Y)) > detailRings)
                continue;

            carryover.ActorSlotFrames[staleSlot] = (carryover.ActorSlotFrames[staleSlot] + 1) & 0xFF;
        }

        carryover.StaleColumnListActors.Clear();
    }
}
