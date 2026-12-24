namespace ArenaRE;

/// <summary>Renders first-person weapons, bows, bare/gauntleted hands, dual spell-casting hands, and boat prow.</summary>
[Level]
public class LevelHudFirstPersonRenderer(WorldSession session, LevelPlayerMotor motor, LevelTextureBank textures, LevelHudState state)
{
    private const int HandsFrameOffsetDelta = 0x14;
    private const int RaiseStepPixels = 20;
    private const int MaxRaisePixels = 60;

    /// <summary>Gets the vertical raise or sheathe transition offset in pixels.</summary>
    public int WeaponRaiseOffset
    {
        get
        {
            if (motor.IsWeaponDrawn && motor.Feedback.WeaponSwingFrame > 0)
                return 0;

            var frame = state.Weapon.WeaponFrame;

            if (frame >= LevelClassicHudRenderer.WeaponFrameReady)
                return 0;

            if (frame >= LevelClassicHudRenderer.WeaponFrameDrawStart)
                return (LevelClassicHudRenderer.WeaponFrameReady - frame) * RaiseStepPixels;

            return MaxRaisePixels;
        }
    }

    /// <summary>Starts the dual first-person spell-casting hand animation for <paramref name="elementIndex"/>.</summary>
    public void TriggerSpellCastAnim(int elementIndex)
    {
        var clamped = Math.Clamp(elementIndex, 0, 4);
        var asset = textures.GetSpellHandAsset(clamped);
        ref var hands = ref state.SpellHands;
        hands.SpellCastElement = clamped;
        hands.SpellCastFrame = 0;
        hands.SpellCastAnimTicks = (asset != null && asset.Frames.Count > 0 ? asset.Frames.Count : 8) + 1;
    }

    /// <summary>Advances weapon draw/sheathe, bow reload, and spell-casting hand animations by one tick.</summary>
    public void StepAnimationTick()
    {
        ref var weapon = ref state.Weapon;
        ref var hands = ref state.SpellHands;

        if (weapon.BowReloadTicks > 0)
            weapon.BowReloadTicks--;

        if (hands.SpellCastAnimTicks > 0)
        {
            hands.SpellCastFrame++;
            hands.SpellCastAnimTicks--;
            return;
        }

        StepWeaponDrawSheatheTick();
    }

    /// <summary>Draws the active first-person overlay (spell hands, boat prow, bow, melee weapon, or hands).</summary>
    public void DrawFirstPersonOverlay(ClassicFramebuffer framebuffer, bool drawLiveOverlays)
    {
        SyncWeaponToggleAndClock(drawLiveOverlays, out var advanceAfterDraw);

        if (!drawLiveOverlays)
            return;

        if (state.SpellHands.SpellCastAnimTicks > 1)
        {
            ref var hands = ref state.SpellHands;
            hands.LastDrawnElement = hands.SpellCastElement;
            hands.LastDrawnFrame = hands.SpellCastFrame;
            hands.DrewSpellHandsOnLastDraw = true;
            DrawSpellCastHands(framebuffer, hands.SpellCastElement, hands.SpellCastFrame);
            hands.SpellCastFrame++;
            hands.SpellCastAnimTicks--;
            return;
        }

        state.SpellHands.DrewSpellHandsOnLastDraw = false;

        if (state.SpellHands.SpellCastAnimTicks == 1)
            state.SpellHands.SpellCastAnimTicks = 0;

        if (DrawActiveWeaponOrProw(framebuffer) && advanceAfterDraw)
            StepClockNonCastTick();
    }

    /// <summary>Draws the active first-person overlay without advancing animation ticks or mutating HUD state.</summary>
    public void DrawFirstPersonOverlayReadOnly(ClassicFramebuffer framebuffer, bool drawLiveOverlays)
    {
        if (!drawLiveOverlays)
            return;

        if (state.SpellHands.DrewSpellHandsOnLastDraw)
            DrawSpellCastHands(framebuffer, state.SpellHands.LastDrawnElement, state.SpellHands.LastDrawnFrame);
        else DrawActiveWeaponOrProw(framebuffer);
    }

    private bool DrawActiveWeaponOrProw(ClassicFramebuffer framebuffer)
    {
        if (motor.IsInBoat)
        {
            DrawBoatProw(framebuffer);
            return false;
        }

        if (motor.IsInWater)
            return false;

        var weapon = session.Player.Pack.GetEquippedWeapon();
        var weaponType = state.Display.ExplicitDosWeaponFrame is >= 0 && state.Display.ExplicitDosWeaponType is { } explicitType
            ? explicitType
            : (weapon.IsOccupied ? weapon.ResolveBaseType() : -1);
        var isUnarmed = weaponType < 0;

        if (!isUnarmed && weaponType is 16 or 17)
            DrawBowOverlay(framebuffer, weaponType);
        else DrawMeleeOrHandsOverlay(framebuffer, isUnarmed, weaponType);

        return true;
    }

    private void SyncWeaponToggleAndClock(bool drawLiveOverlays, out bool advanceAfterDraw)
    {
        advanceAfterDraw = false;
        var gameFrames = session.Clock.PitTicks;
        ref var weapon = ref state.Weapon;

        if (!weapon.Initialized)
        {
            weapon.Initialized = true;
            weapon.LastPitTicks = gameFrames;
            weapon.PrevWeaponDrawn = motor.IsWeaponDrawn;
            weapon.WeaponFrame = motor.IsWeaponDrawn ? LevelClassicHudRenderer.WeaponFrameReady : 0;
            return;
        }

        SyncWeaponToggleTransition(drawLiveOverlays);

        if (gameFrames != weapon.LastPitTicks)
        {
            var delta = (int)Math.Clamp(gameFrames - weapon.LastPitTicks, 1, 4);
            weapon.LastPitTicks = gameFrames;
            weapon.HasClockMotion = true;

            if (weapon.HoldFirstFrame)
            {
                weapon.HoldFirstFrame = false;

                if (delta > 1)
                    AdvanceTicks(delta - 1);
            }
            else AdvanceTicks(delta);

            return;
        }

        if (weapon.HoldFirstFrame)
        {
            weapon.HoldFirstFrame = false;
            advanceAfterDraw = !weapon.HasClockMotion;
        }
        else if (!weapon.HasClockMotion)
            advanceAfterDraw = true;
    }

    private void SyncWeaponToggleTransition(bool drawLiveOverlays)
    {
        ref var weapon = ref state.Weapon;

        if (motor.IsWeaponDrawn == weapon.PrevWeaponDrawn)
            return;

        weapon.PrevWeaponDrawn = motor.IsWeaponDrawn;

        if (motor.IsWeaponDrawn)
        {
            weapon.WeaponFrame = LevelClassicHudRenderer.WeaponFrameDrawStart;

            if (state.SpellHands.SpellCastAnimTicks == 0)
                weapon.HoldFirstFrame = true;
        }
        else if (drawLiveOverlays)
        {
            weapon.WeaponFrame = weapon.WeaponFrame >= LevelClassicHudRenderer.WeaponFrameDrawStart
                ? Math.Min(weapon.WeaponFrame, LevelClassicHudRenderer.WeaponFrameReady)
                : LevelClassicHudRenderer.WeaponFrameReady;

            if (state.SpellHands.SpellCastAnimTicks == 0)
                weapon.HoldFirstFrame = true;
        }
        else
        {
            weapon.WeaponFrame = 0;
            weapon.HoldFirstFrame = false;
        }
    }

    private void AdvanceTicks(int count)
    {
        for (var i = 0; i < count; i++)
            StepClockNonCastTick();
    }

    private void StepClockNonCastTick()
    {
        ref var weapon = ref state.Weapon;

        if (weapon.BowReloadTicks > 0)
            weapon.BowReloadTicks--;

        if (state.SpellHands.SpellCastAnimTicks > 0)
            return;

        StepWeaponDrawSheatheTick();
    }

    private void StepWeaponDrawSheatheTick()
    {
        ref var weapon = ref state.Weapon;

        if (motor.IsInBoat)
        {
            weapon.WeaponFrame = 0;
            return;
        }

        if (motor.IsWeaponDrawn)
        {
            if (motor.Feedback.WeaponSwingFrame > 0)
                weapon.WeaponFrame = LevelClassicHudRenderer.WeaponFrameReady;
            else if (weapon.WeaponFrame < LevelClassicHudRenderer.WeaponFrameDrawStart)
                weapon.WeaponFrame = LevelClassicHudRenderer.WeaponFrameDrawStart;
            else if (weapon.WeaponFrame < LevelClassicHudRenderer.WeaponFrameReady)
                weapon.WeaponFrame++;
        }
        else if (weapon.WeaponFrame >= LevelClassicHudRenderer.WeaponFrameDrawStart)
            weapon.WeaponFrame--;
    }

    private void DrawSpellCastHands(ClassicFramebuffer framebuffer, int element, int frameIndex)
    {
        var asset = textures.GetSpellHandAsset(element);

        if (asset == null || asset.Frames.Count == 0)
            return;

        session.State.Carryover.Render.CaptureCastHandsScratchTier(frameIndex);
        var frame = asset.Frames[Math.Clamp(frameIndex, 0, asset.Frames.Count - 1)];
        LevelHudPortraitRules.BlitViewportClipped(framebuffer, frame.Pixels, frame.Size, asset.Offset, false);
        var mirrorPos = new Vec2i(LevelClassicHudRenderer.CastHandsMirrorX, asset.Offset.Y);
        LevelHudPortraitRules.BlitViewportClipped(framebuffer, frame.Pixels, frame.Size, mirrorPos, true);
    }

    private void DrawBoatProw(ClassicFramebuffer framebuffer)
    {
        if (textures.GetBoatProwImage() is { } prow)
            LevelHudPortraitRules.BlitViewportClipped(framebuffer, prow.Pixels, prow.Size, prow.Offset, false);
    }

    private void DrawBowOverlay(ClassicFramebuffer framebuffer, int weaponType)
    {
        if (!motor.IsWeaponDrawn && state.Weapon.WeaponFrame < LevelClassicHudRenderer.WeaponFrameDrawStart)
            return;

        if (state.Weapon.BowReloadTicks > 0 || state.Display.ExplicitDosWeaponFrame == -1)
            return;

        var cif = textures.GetWeaponCif(weaponType);

        if (cif == null || cif.Frames.Count == 0)
            return;

        var frame = cif.Frames[0];
        var drawPos = new Vec2i(frame.Offset.X, frame.Offset.Y);
        LevelHudPortraitRules.BlitViewportClipped(framebuffer, frame.Pixels, frame.Size, drawPos, false);
    }

    private void DrawMeleeOrHandsOverlay(ClassicFramebuffer framebuffer, bool isUnarmed, int weaponType)
    {
        var cif = isUnarmed
            ? textures.GetGauntletHandCif(LevelHudPortraitRules.GetEquippedGauntletKind(session.Player))
            : textures.GetWeaponCif(weaponType);

        if (cif == null || cif.Frames.Count == 0)
            return;

        if (!TryResolveMeleeFrame(isUnarmed, out var dosFrame))
            return;

        var cifFrameIdx = isUnarmed && dosFrame >= LevelClassicHudRenderer.WeaponFrameDrawStart
            ? dosFrame - HandsFrameOffsetDelta
            : dosFrame;
        var mirrorX = false;

        if (cifFrameIdx >= cif.Frames.Count && !isUnarmed && dosFrame is >= 15 and < 25)
        {
            cifFrameIdx = dosFrame < 20 ? dosFrame - 5 : dosFrame - 15;
            mirrorX = true;
        }

        cifFrameIdx = Math.Clamp(cifFrameIdx, 0, cif.Frames.Count - 1);
        var frame = cif.Frames[cifFrameIdx];
        var drawX = mirrorX ? ClassicFramebuffer.Width - frame.Offset.X - frame.Size.X : frame.Offset.X;
        LevelHudPortraitRules.BlitViewportClipped(framebuffer, frame.Pixels, frame.Size, new(drawX, frame.Offset.Y), mirrorX);
    }

    private bool TryResolveMeleeFrame(bool isUnarmed, out int dosFrame)
    {
        var explicitFrame = state.Display.ExplicitDosWeaponFrame;

        if (explicitFrame.HasValue)
        {
            dosFrame = explicitFrame.Value;
            return explicitFrame.Value >= 0;
        }

        ref var weapon = ref state.Weapon;

        if (motor.IsWeaponDrawn && motor.Feedback.WeaponSwingFrame > 0)
        {
            var firstFrame = textures.ResolveSwingStartFrame(motor.Feedback.WeaponSwingSector, isUnarmed);
            var subStep = Math.Clamp(motor.Feedback.WeaponSwingFrame - 1, 0, 4);
            dosFrame = firstFrame + subStep;
            weapon.WeaponFrame = LevelClassicHudRenderer.WeaponFrameReady;
            return true;
        }

        if (motor.IsWeaponDrawn)
        {
            dosFrame = Math.Clamp(
                weapon.WeaponFrame, LevelClassicHudRenderer.WeaponFrameDrawStart, LevelClassicHudRenderer.WeaponFrameReady);
            return true;
        }

        if (weapon.WeaponFrame < LevelClassicHudRenderer.WeaponFrameDrawStart)
        {
            dosFrame = 0;
            return false;
        }

        dosFrame = Math.Clamp(
            weapon.WeaponFrame, LevelClassicHudRenderer.WeaponFrameDrawStart, LevelClassicHudRenderer.WeaponFrameReady);
        return true;
    }
}
