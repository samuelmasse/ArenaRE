namespace ArenaRE;

/// <summary>Drives player attack triggers, 18.2 Hz combat tick updates, and frame-by-frame classic weapon swings.</summary>
[Level]
public class LevelCombatSwingController(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelCombatState state,
    LevelCombatEffects effects,
    LevelCombatBowService bow,
    LevelCombatSwingScanner scanner)
{
    /// <summary>Starts a melee swing or fires a cursor-aimed bow arrow depending on the equipped weapon.</summary>
    public void TriggerPlayerAttack(int swingSector, int cursorX)
    {
        var player = session.Player;

        if (player.IsDead || (player.Status.StatusFlags & LevelCombatRules.StatusFlagParalyzed) != 0)
            return;

        if (motor.IsInBoat || motor.IsSwimming)
            return;

        var weaponClass = scanner.UpdateWeaponClass();

        if (!motor.IsWeaponDrawn)
        {
            motor.IsWeaponDrawn = true;
            return;
        }

        if (weaponClass == LevelCombatRules.WeaponClassBow)
        {
            bow.FirePlayerArrow(cursorX);
            return;
        }

        if (motor.Feedback.WeaponSwingFrame == 0)
        {
            var sector = swingSector & 0x0F;
            motor.Feedback.WeaponSwingSector = sector;
            state.Telemetry.CurrentSwingStartFrame = ResolveSwingStartFrame(sector, weaponClass);
            motor.Feedback.WeaponSwingFrame = 1;
            sounds.Enqueue("SWISH.VOC", 0.85f, LevelSoundQueue.AutoPriority, 11, 0);
        }
    }

    /// <summary>Advances bow reload, cooldowns, blood flats, guard call timer, and melee swings by one tick.</summary>
    public void StepTick()
    {
        ref var cd = ref state.Cooldowns;

        if (cd.BowCooldownTicks > 0)
            cd.BowCooldownTicks--;

        if (cd.AttackCooldownTicks > 0)
            cd.AttackCooldownTicks--;

        if (cd.GuardDelayTicks > 0)
        {
            cd.GuardDelayTicks--;

            if (cd.GuardDelayTicks == 0)
            {
                var guardVoc = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.GuardCallSoundFile;

                if (guardVoc.Length > 0)
                    sounds.Enqueue(guardVoc.ToUpperInvariant(), 0.95f);
            }
        }

        if (!state.DeferBloodSteppingToRenderer)
            effects.StepBloodEffects();

        scanner.UpdateWeaponClass();

        if (motor.IsInBoat || motor.IsSwimming || motor.Feedback.WeaponSwingFrame <= 0)
            return;

        motor.Feedback.WeaponSwingFrame++;

        if (motor.Feedback.WeaponSwingFrame == 4)
            scanner.ResolveMeleeHits();
        else if (motor.Feedback.WeaponSwingFrame >= 6)
            motor.Feedback.WeaponSwingFrame = 0;
    }

    /// <summary>Steps a classic weapon draw, sheath, or 16-sector directional swing frame-by-frame.</summary>
    public int StepDosWeaponFrame(
        ref int dosWeaponFrame, ref bool isSwinging, bool rightButtonDown, int mouseDeltaX, int mouseDeltaY)
    {
        var weaponClass = scanner.UpdateWeaponClass();

        if (motor.IsInBoat || motor.IsInWater)
            return -1;

        if (!motor.IsWeaponDrawn)
            return dosWeaponFrame < 30 ? -1 : dosWeaponFrame--;

        if (dosWeaponFrame is >= 30 and not 32)
            return dosWeaponFrame++;

        if (isSwinging && TryStepActiveSwing(ref dosWeaponFrame, ref isSwinging, out var swingFrame))
            return swingFrame;

        var player = session.Player;
        var inhibited = player.IsDead || (player.Status.StatusFlags & LevelCombatRules.StatusFlagParalyzed) != 0;

        if (rightButtonDown && !inhibited && LevelCombatMath.ApproxDistance(0, 0, mouseDeltaX, mouseDeltaY) >= 64)
        {
            var sector = (LevelCombatMath.ComputeHeading(0, mouseDeltaY, mouseDeltaX, 0) >> 5) & 0x0F;
            var firstFrame = ResolveSwingStartFrame(sector, weaponClass);
            isSwinging = true;
            dosWeaponFrame = firstFrame;
            state.Telemetry.CurrentSwingStartFrame = firstFrame;
            motor.Feedback.WeaponSwingSector = sector;
            sounds.Enqueue("SWISH.VOC", 0.85f, LevelSoundQueue.AutoPriority, 11, 0);
            return firstFrame;
        }

        dosWeaponFrame = 32;
        return 32;
    }

    private bool TryStepActiveSwing(ref int dosWeaponFrame, ref bool isSwinging, out int drawn)
    {
        if (dosWeaponFrame >= 30)
        {
            isSwinging = false;
            drawn = 0;
            return false;
        }

        drawn = dosWeaponFrame;
        var nextFrame = dosWeaponFrame + 1;
        dosWeaponFrame = nextFrame;
        var phase = nextFrame % 5;

        if (phase == 4)
            scanner.ResolveMeleeHits();
        else if (phase == 0)
        {
            isSwinging = false;
            dosWeaponFrame = 0;
        }

        return true;
    }

    private byte ResolveSwingStartFrame(int sector, byte weaponClass)
    {
        var clamped = sector & 0x0F;
        var isHands = weaponClass is >= LevelCombatRules.WeaponClassHandsMin and <= LevelCombatRules.WeaponClassHandsMax;
        var combat = content.Catalog.Tables.Combat;
        var table = isHands ? combat.SwingFramesHands : combat.SwingFramesWeapon;
        return table[clamped];
    }
}
