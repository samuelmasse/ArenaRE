namespace ArenaRE;

/// <summary>
/// Drives smooth first-person KBM (WASD + free Mouse Look + Mount &amp; Blade directional melee) and Controller
/// (dual-stick + triggers + hold-B Quick Menu) gameplay input when Modern UI (<c>F6</c>) owns 3D gameplay.
/// </summary>
[App]
public class ModernGameplayInputDriver(
    RootScreen screen,
    RootInput rootInput,
    RootMouse rootMouse,
    RootUi rootUi,
    RootUiCursor uiCursor,
    AppModernControls modernControls,
    AppOverlayInput overlayInput,
    ModernHudQuickMenuView quickMenuView)
{
    private const float MouseYawScale = 0.28f;
    private const float MousePitchScale = 0.0034f;
    private const float MaxPitchRad = 1.38f;
    private const float StickYawUnitsPerSec = 175f;
    private const float StickPitchRadPerSec = 1.65f;

    private DriverState state;

    /// <summary>Gets whether the hold-to-open radial Quick Menu (<c>Tab</c> / <c>B</c>) is currently open.</summary>
    public bool IsQuickMenuOpen => quickMenuView.IsOpen;

    /// <summary>Gets whether a Mount &amp; Blade directional melee swing is currently primed.</summary>
    public bool HasMeleeDirection => state.Swing.HasPrimedDirection;

    /// <summary>Gets the crosshair directional pip offset in pixels for the primed melee swing direction.</summary>
    public Vec2 MeleeDirectionOffset => state.Swing.CrosshairPipOffset;

    /// <summary>Updates Modern 3D gameplay input and writes the per-frame override onto <paramref name="play"/>.</summary>
    public void Update(LevelPlayState play, double delta)
    {
        SyncActiveGrid(play);
        state.ActivePlay = play;
        var dt = (float)Math.Clamp(delta, 0.0, 0.1);
        var canControl = !play.IsFieldResting && !overlayInput.IsCapturingInput && !play.IsFading && !play.IsFadingOut;
        var isGamepad = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;

        SyncCursorCapture(canControl && !isGamepad);
        var mousePosDelta = SamplePointerDelta();
        var isCaptured = state.CursorCaptured && rootMouse.IsCursorCaptured;
        var mouseDelta = isCaptured ? modernControls.MouseLook.Value : Vec2.Zero;
        var quickMouseDelta = isCaptured ? modernControls.MouseLook.Value : mousePosDelta;
        var moveVec = modernControls.Move.Value;
        var stickLook = modernControls.LookStick.Value;
        var quickAction = quickMenuView.Update(canControl, quickMouseDelta, isGamepad ? moveVec : Vec2.Zero, stickLook);

        ref var modern = ref play.Runtime.Core.ModernInput;
        modern.HasOverride = true;
        modern.AttackSwingHeld = false;
        modern.PendingSwingDx = 0;
        modern.PendingSwingDy = 0;

        if (!canControl || quickMenuView.IsOpen || quickAction != LevelUiAction.None)
        {
            state.Swing.Reset();
            SyncFrozenLook(play);
            modern.Movement = default;
            modern.Action = ResolveModernUiAction(play, quickAction);
            return;
        }

        var allowCombat = state.CursorCaptured || !overlayInput.IsUiMouseHovered;
        ApplySmoothLook(play, mouseDelta, stickLook, dt);

        var forward = Math.Clamp(-moveVec.Y, -1f, 1f);
        var strafe = Math.Clamp(moveVec.X, -1f, 1f);
        var jumpHeld = modernControls.Jump.IsDown;
        modern.Movement = new(
            new(forward, strafe, 0f, -1, false, false, jumpHeld, jumpHeld && forward > 0.2f),
            modernControls.Interact.WasPressed);
        modern.Action = PollModernActions(play, forward, strafe, mouseDelta, stickLook, allowCombat, dt, ref modern);
    }

    /// <summary>Primes Modern gameplay override and camera pose on a same-frame transition back to 3D without polling actions.</summary>
    public void PrimeWithoutInput(LevelPlayState play)
    {
        SyncActiveGrid(play);
        state.ActivePlay = play;
        state.LastMousePos = rootMouse.Position;
        state.HasLastMousePos = true;
        var canControl = !play.IsFieldResting && !overlayInput.IsCapturingInput && !play.IsFading && !play.IsFadingOut;
        var isGamepad = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        SyncCursorCapture(canControl && !isGamepad);
        SyncFrozenLook(play);
        play.Runtime.Core.ModernInput = new() { HasOverride = true };
    }

    /// <summary>Releases pointer capture, closes the Quick Menu, and preserves look pose across in-level subscreens.</summary>
    public void Release(LevelPlayState? play) => Release(play, false);

    /// <summary>Releases pointer capture, closes the Quick Menu, and optionally resets look pose.</summary>
    public void Release(LevelPlayState? play, bool resetPitch)
    {
        quickMenuView.Reset();
        state.Swing.Reset();
        state.HasLastMousePos = false;
        SyncCursorCapture(false);
        var target = play ?? state.ActivePlay;

        if (resetPitch)
        {
            state.PitchRad = 0f;
            state.PendingYawUnits = 0f;
            state.ActiveGrid = null;
            state.ActivePlay = null;
        }

        if (target != null)
        {
            SyncFrozenLook(target);
            target.Runtime.Core.ModernInput = default;
        }
    }

    private void SyncActiveGrid(LevelPlayState play)
    {
        if (ReferenceEquals(state.ActiveGrid, play.Sim.Grid))
            return;

        state.ActiveGrid = play.Sim.Grid;
        state.PendingYawUnits = 0f;
        state.PitchRad = 0f;
        state.Swing.Reset();
    }

    private Vec2 SamplePointerDelta()
    {
        var current = rootMouse.Position;
        var delta = state.HasLastMousePos ? current - state.LastMousePos : Vec2.Zero;
        state.LastMousePos = current;
        state.HasLastMousePos = true;
        return delta;
    }

    private void SyncFrozenLook(LevelPlayState play)
    {
        var heading = state.ActiveGrid != null ? play.Sim.Motor.Heading + state.PendingYawUnits : (float?)null;
        play.RenderHelper.RenderHub.ModernRenderer?.SetLiveCameraLook(heading, state.PitchRad);
    }

    private void SyncCursorCapture(bool shouldCapture)
    {
        var desired = shouldCapture && screen.IsFocused;

        if (desired)
        {
            if (rootInput.CursorMode != CursorMode.Disabled)
                rootInput.CursorMode = CursorMode.Disabled;

            if (!rootInput.Track)
                rootInput.Track = true;

            rootUi.Mouse.IsSuppressed = true;
            state.CursorCaptured = true;
            return;
        }

        if (!state.CursorCaptured && !rootInput.Track && rootInput.CursorMode != CursorMode.Disabled)
            return;

        state.CursorCaptured = false;
        rootInput.Track = false;

        if (rootInput.CursorMode == CursorMode.Disabled)
            rootInput.CursorMode = CursorMode.Normal;

        rootUi.Mouse.IsSuppressed = uiCursor.IsHidden;
    }

    private void ApplySmoothLook(LevelPlayState play, Vec2 mouseDelta, Vec2 stickLook, float dt)
    {
        var status = play.Session.Player.Status.StatusFlags;
        var held = (status & PlayerMotorRules.PlayerStateHeld) != 0 || play.Session.Player.IsDead;

        if (held)
        {
            state.PendingYawUnits = 0f;
            play.RenderHelper.RenderHub.ModernRenderer?.SetLiveCameraLook(null, state.PitchRad);
            return;
        }

        var pad = modernControls.Actions.Settings.Gamepad;
        var timing = modernControls.Actions.Settings.Timing;
        var curved = InputMath.ApplyCurve(stickLook, timing.GamepadLookCurve);
        var speedScale = timing.GamepadLookSpeed / InputTimingSettings.Default.GamepadLookSpeed;
        var padX = curved.X * pad.Sensitivity.X * speedScale * (pad.InvertX ? -1f : 1f);
        var padY = curved.Y * pad.Sensitivity.Y * speedScale * (pad.InvertY ? -1f : 1f);
        var deltaUnits = mouseDelta.X * MouseYawScale + padX * StickYawUnitsPerSec * dt;
        state.PendingYawUnits += deltaUnits;
        var whole = (int)MathF.Truncate(state.PendingYawUnits);

        if (whole != 0)
        {
            state.PendingYawUnits -= whole;
            play.Sim.Motor.Heading = (play.Sim.Motor.Heading + whole) & PlayerMotorRules.HeadingMask;
        }

        var deltaPitch = -mouseDelta.Y * MousePitchScale - padY * StickPitchRadPerSec * dt;
        state.PitchRad = Math.Clamp(state.PitchRad + deltaPitch, -MaxPitchRad, MaxPitchRad);
        play.RenderHelper.RenderHub.ModernRenderer?.SetLiveCameraLook(
            play.Sim.Motor.Heading + state.PendingYawUnits,
            state.PitchRad);
    }

    private LevelUiAction PollModernActions(
        LevelPlayState play,
        float forward,
        float strafe,
        Vec2 mouseDelta,
        Vec2 stickLook,
        bool allowCombat,
        float dt,
        ref PlayModernInputState modern)
    {
        var shortcut = PollShortcutAction(play);

        if (shortcut != LevelUiAction.None)
            return shortcut;

        if (allowCombat && modernControls.CastSpell.WasPressed)
            return ResolveQuickCastAction(play);

        if (allowCombat)
            return PollAttackAction(play, forward, strafe, mouseDelta, stickLook, dt, ref modern);

        state.Swing.Flush(play, dt, ref modern);
        return LevelUiAction.None;
    }

    private LevelUiAction PollShortcutAction(LevelPlayState play)
    {
        if (modernControls.Pause.WasPressed)
            return LevelUiAction.OptionsMenu;

        if (modernControls.CharacterSheet.WasPressed)
            return LevelUiAction.CharacterSheet;

        if (modernControls.WorldMap.WasPressed)
            return LevelUiAction.WorldMap;

        if (modernControls.Automap.WasPressed || modernControls.MapJournal.WasPressed)
            return LevelUiAction.Automap;

        if (modernControls.Logbook.WasPressed)
            return LevelUiAction.Logbook;

        if (modernControls.DrawWeapon.WasPressed)
            return LevelUiAction.ToggleWeapon;

        if (modernControls.SpellPicker.WasPressed)
            return LevelUiAction.CastSpell;

        if (modernControls.UseItem.WasPressed)
            return LevelUiAction.UseItem;

        if (modernControls.CampRest.WasPressed)
            return LevelUiAction.CampRest;

        if (modernControls.Pilfer.WasPressed)
            return ResolveModernUiAction(play, LevelUiAction.Pilfer);

        if (modernControls.StatusBox.WasPressed)
            return LevelUiAction.StatusBox;

        if (modernControls.ToggleCompass.WasPressed)
            return LevelUiAction.ToggleCompass;

        return modernControls.Inspect.WasPressed ? LevelUiAction.ModernInspect : LevelUiAction.None;
    }

    private static LevelUiAction ResolveModernUiAction(LevelPlayState play, LevelUiAction action)
    {
        if (action != LevelUiAction.Pilfer || !play.Sim.Doors.IsPilferingArmed)
            return action;

        play.Sim.Doors.DisarmLockpick();
        play.Sim.Motor.ShowMessage("Lockpicking cancelled.", 40);
        return LevelUiAction.None;
    }

    private static LevelUiAction ResolveQuickCastAction(LevelPlayState play)
    {
        var player = play.Session.Player;

        if (!player.Identity.CanCastSpells)
            return LevelUiAction.CastSpell;

        var hasLast = (uint)player.Hud.LastCastSpellSlot < (uint)player.Pack.KnownSpellIds.Count;
        return hasLast ? LevelUiAction.RecastLastSpell : LevelUiAction.CastSpell;
    }

    private LevelUiAction PollAttackAction(
        LevelPlayState play,
        float forward,
        float strafe,
        Vec2 mouseDelta,
        Vec2 stickLook,
        float dt,
        ref PlayModernInputState modern)
    {
        var attackPressed = modernControls.Attack.WasPressed;
        var attackDown = modernControls.Attack.IsDown;

        if (!play.Sim.Motor.IsWeaponDrawn)
        {
            state.Swing.Reset();
            return attackPressed ? LevelUiAction.ToggleWeapon : LevelUiAction.None;
        }

        if (play.Sim.Combat.ActiveWeaponClass == LevelCombatRules.WeaponClassBow)
        {
            state.Swing.Reset();

            if (attackPressed)
                play.Sim.Combat.TriggerPlayerAttack(0);

            return LevelUiAction.None;
        }

        state.Swing.Update(play, attackPressed, attackDown, forward, strafe, mouseDelta, stickLook, dt, ref modern);
        return LevelUiAction.None;
    }

    private struct DriverState
    {
        public LevelVoxelGrid? ActiveGrid;
        public LevelPlayState? ActivePlay;
        public bool CursorCaptured;
        public bool HasLastMousePos;
        public Vec2 LastMousePos;
        public float PendingYawUnits;
        public float PitchRad;
        public ModernMeleeSwingTracker Swing;
    }
}
