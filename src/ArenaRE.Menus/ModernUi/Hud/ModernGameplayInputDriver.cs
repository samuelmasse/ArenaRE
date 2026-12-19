namespace ArenaRE;

/// <summary>
/// Drives smooth first-person KBM (WASD + Mouse Look + LMB/RMB) and Controller (dual-stick + triggers + LB wheel)
/// gameplay input when Modern UI (<c>F6</c>) owns live 3D gameplay, leaving Classic bindings completely separate.
/// </summary>
[App]
public class ModernGameplayInputDriver(
    RootScreen screen,
    RootInput rootInput,
    RootUiCursor uiCursor,
    AppModernControls modernControls,
    AppOverlayInput overlayInput,
    ModernHudWheelView wheelView)
{
    private const float MouseYawScale = 0.24f;
    private const float StickYawUnitsPerSec = 175f;
    private const float SwingStickDeadzone = 0.25f;

    private DriverState state;

    /// <summary>Gets whether the hold-<c>LB</c> 8-action HUD wheel is currently open and capturing gameplay.</summary>
    public bool IsWheelOpen => wheelView.IsOpen;

    /// <summary>Updates Modern 3D gameplay input and writes the per-frame override onto <paramref name="play"/>.</summary>
    public void Update(LevelPlayState play, double delta)
    {
        var isResting = play.IsFieldResting;
        var canControl = !isResting && !overlayInput.IsCapturingInput && !play.IsFading && !play.IsFadingOut;
        var isGamepad = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        var freeCursor = modernControls.FreeCursor.IsDown;

        var wheelAction = canControl
            ? wheelView.Update(modernControls.HudWheel.IsDown, modernControls.Move.Value)
            : CloseWheel();

        SyncCursorCapture(canControl && !freeCursor && !isGamepad && !wheelView.IsOpen);

        ref var modern = ref play.Runtime.Core.ModernInput;
        modern.HasOverride = true;
        modern.AttackSwingHeld = false;
        modern.PendingSwingDx = 0;
        modern.PendingSwingDy = 0;

        if (!canControl || wheelView.IsOpen)
        {
            modern.Movement = default;
            modern.Action = wheelAction;
            return;
        }

        if (wheelAction != LevelUiAction.None)
        {
            modern.Movement = default;
            modern.Action = wheelAction;
            return;
        }

        var moveVec = modernControls.Move.Value;
        var forward = Math.Clamp(-moveVec.Y, -1f, 1f);
        var strafe = Math.Clamp(moveVec.X, -1f, 1f);
        var mouseDelta = state.CursorCaptured ? modernControls.MouseLook.Value : Vec2.Zero;
        var stickLook = modernControls.LookStick.Value;

        ApplySmoothYaw(play, mouseDelta.X, stickLook.X, (float)Math.Clamp(delta, 0.0, 0.1));

        var jumpHeld = modernControls.Jump.IsDown;
        var runningJump = jumpHeld && forward > 0.2f;
        var interactPressed = modernControls.Interact.WasPressed;
        modern.Movement = new(new(forward, strafe, 0f, -1, false, false, jumpHeld, runningJump), interactPressed);

        var action = PollModernActions(play, forward, strafe, mouseDelta, freeCursor, ref modern);
        modern.Action = action;
    }

    /// <summary>Releases pointer capture, closes the HUD wheel, and clears overrides when leaving 3D gameplay.</summary>
    public void Release(LevelPlayState? play)
    {
        wheelView.Reset();
        SyncCursorCapture(false);
        state.PendingYawUnits = 0f;

        if (play != null)
            play.Runtime.Core.ModernInput = default;
    }

    private LevelUiAction CloseWheel()
    {
        wheelView.Reset();
        return LevelUiAction.None;
    }

    private void SyncCursorCapture(bool shouldCapture)
    {
        var desired = shouldCapture && screen.IsFocused;

        if (desired == state.CursorCaptured)
            return;

        state.CursorCaptured = desired;
        rootInput.CursorMode = desired ? CursorMode.Disabled : CursorMode.Normal;
    }

    private void ApplySmoothYaw(LevelPlayState play, float mouseDx, float stickX, float dt)
    {
        var status = play.Session.Player.Status.StatusFlags;
        var held = (status & PlayerMotorRules.PlayerStateHeld) != 0 || play.Session.Player.IsDead;

        if (held)
        {
            state.PendingYawUnits = 0f;
            return;
        }

        var mouseSens = modernControls.Actions.Settings.Mouse.Sensitivity.X;
        var padSens = modernControls.Actions.Settings.Gamepad.Sensitivity.X;
        var deltaUnits = mouseDx * MouseYawScale * mouseSens + stickX * StickYawUnitsPerSec * padSens * dt;
        state.PendingYawUnits += deltaUnits;
        var whole = (int)MathF.Truncate(state.PendingYawUnits);

        if (whole == 0)
            return;

        state.PendingYawUnits -= whole;
        play.Sim.Motor.Heading = (play.Sim.Motor.Heading + whole) & PlayerMotorRules.HeadingMask;
    }

    private LevelUiAction PollModernActions(
        LevelPlayState play,
        float forward,
        float strafe,
        Vec2 mouseDelta,
        bool freeCursor,
        ref PlayModernInputState modern)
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
            return LevelUiAction.Pilfer;

        if (modernControls.StatusBox.WasPressed)
            return LevelUiAction.StatusBox;

        if (modernControls.ToggleCompass.WasPressed)
            return LevelUiAction.ToggleCompass;

        if (modernControls.Inspect.WasPressed)
        {
            play.RenderHelper.RenderHub.Input.SetInspectCursor(new(160, 73));
            return LevelUiAction.InspectViewport;
        }

        if (!freeCursor && !overlayInput.IsUiMouseHovered && modernControls.CastSpell.WasPressed)
            return ResolveQuickCastAction(play);

        if (!freeCursor && !overlayInput.IsUiMouseHovered)
            return PollAttackAction(play, forward, strafe, mouseDelta, ref modern);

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
        ref PlayModernInputState modern)
    {
        var attackPressed = modernControls.Attack.WasPressed;
        var attackDown = modernControls.Attack.IsDown;

        if (!attackPressed && !attackDown)
            return LevelUiAction.None;

        var motor = play.Sim.Motor;

        if (!motor.IsWeaponDrawn)
            return attackPressed ? LevelUiAction.ToggleWeapon : LevelUiAction.None;

        var weaponClass = play.Sim.Combat.ActiveWeaponClass;

        if (weaponClass == LevelCombatRules.WeaponClassBow)
        {
            if (attackPressed)
                play.Sim.Combat.TriggerPlayerAttack(0);

            return LevelUiAction.None;
        }

        modern.AttackSwingHeld = true;

        if (!attackPressed && play.Runtime.Core.Timing.IsWeaponSwinging)
            return LevelUiAction.None;

        var (dx, dy) = ComputeSwingVector(forward, strafe, mouseDelta);
        modern.PendingSwingDx = dx;
        modern.PendingSwingDy = dy;
        return LevelUiAction.None;
    }

    private (int Dx, int Dy) ComputeSwingVector(float forward, float strafe, Vec2 mouseDelta)
    {
        if (MathF.Abs(mouseDelta.X) >= 3f || MathF.Abs(mouseDelta.Y) >= 3f)
        {
            var len = MathF.Max(1f, mouseDelta.Length);
            return ((int)MathF.Round(mouseDelta.X / len * 96f), (int)MathF.Round(mouseDelta.Y / len * 96f));
        }

        if (MathF.Abs(strafe) >= SwingStickDeadzone)
            return (strafe > 0f ? 96 : -96, 0);

        if (forward >= SwingStickDeadzone)
            return (0, -96);

        if (forward <= -SwingStickDeadzone)
            return (0, 96);

        state.SwingToggle ^= 1;
        return state.SwingToggle == 0 ? (84, 48) : (-84, 48);
    }

    private struct DriverState
    {
        public bool CursorCaptured;
        public float PendingYawUnits;
        public int SwingToggle;
    }
}
