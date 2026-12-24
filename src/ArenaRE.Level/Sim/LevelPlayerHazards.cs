namespace ArenaRE;

/// <summary>Handles player water/boat flats, drowning, indoor lava burn, walk head-bob, and footstep/swim SFX.</summary>
[Level]
public class LevelPlayerHazards(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelSoundQueue sounds,
    LevelPlayerMotorState state)
{
    /// <summary>Snapshots the player's camera tile coordinate onto <see cref="LevelSoundQueue"/> for classic attenuation.</summary>
    public void SyncClassicSoundListener() => sounds.SetClassicListenerPosition(ComputeCameraPosition());

    /// <summary>Sets the active levitation bob flag on both local physics state and session carryover.</summary>
    public void SetLevitateActive(bool active)
    {
        state.Physics.SetFlag(PlayerPhysicsFlags.LevitateActive, active);
        session.State.Carryover.Motor.LevitateActive = active;
        var flags = session.State.Save.Meta.SavedLevelFlags;
        session.State.Save.Meta.SavedLevelFlags = active ? (ushort)(flags | 0x0001) : (ushort)(flags & ~0x0001);
    }

    /// <summary>Resets player placement, levitation carryover, cached speeds, and classic listener position.</summary>
    public void PlacePlayer(Vec3i position, int heading)
    {
        var inBoat = (session.State.Flags.PendingFlags & PlayerMotorRules.PendingFlagInBoat) != 0;
        var inWater = position.Z < PlayerMotorRules.StandingEyeHeight && grid.GetChasmKind(position.X >> 7, position.Y >> 7) >= 2;
        var motorCarry = session.State.Carryover.Motor;
        state.ResetForPlacement(position, heading, inBoat, inWater, motorCarry.LastStepX, motorCarry.LastStepY);

        var levitateActive = grid.Meta.IsLoadedFromSave
            ? (session.State.Save.Meta.SavedLevelFlags & 0x0001) != 0
            : motorCarry.LevitateActive;
        SetLevitateActive(levitateActive);
        state.Physics.CachedMovementSpeeds = PlayerMotorRules.ComputeMovementSpeeds(
            session.Player.Attributes.Attrs256[(int)PlayerAttribute.Speed], session.Player.Status.EncumbranceByte);
        SyncClassicSoundListener();
    }

    /// <summary>Runs pre-movement timers, boat carryover, drowning check, climb grace, and levitation bob.</summary>
    public bool BeginMovementTick(bool isLeftMouseDown, bool stepHudTextTimers)
    {
        if (stepHudTextTimers)
        {
            var cam = ComputeCameraPosition();
            state.Messages.StepTimers(new(cam.X >> 7, cam.Y >> 7));
        }

        state.Feedback.StepHurtFlash();
        var inBoat = (session.State.Flags.PendingFlags & PlayerMotorRules.PendingFlagInBoat) != 0;
        state.Physics.SetFlag(PlayerPhysicsFlags.InBoat, inBoat);

        if (inBoat)
            session.State.Carryover.IsWeaponDrawn = false;

        if (CheckHeldDrowning() || session.Player.IsDead)
            return false;

        var physics = state.Physics;
        physics.SetFlag(PlayerPhysicsFlags.LastLeftMouseDown, isLeftMouseDown);

        if (physics.ClimbCounter > 0)
            physics.ClimbCounter--;

        if (physics.HasFlag(PlayerPhysicsFlags.LevitateActive))
            ApplyLevitationBob();

        physics.SetFlag(PlayerPhysicsFlags.IsClimbing, false);
        return true;
    }

    /// <summary>Runs post-collision accel decay, water/lava hazards, walk bob, parity toggle, and automap reveal.</summary>
    public void FinishMovementTick(bool isLeftMouseDown, bool stepWalkBob)
    {
        var physics = state.Physics;

        if (PlayerMotorRules.ShouldDecayWalkAccel(isLeftMouseDown, session.State.Flags.UiFlags, physics.JumpCounter))
            physics.WalkAccel = Math.Max(0, physics.WalkAccel - PlayerMotorRules.WalkAccelStepDown);

        UpdateWaterAreaFlats();
        SetLevitateActive((session.Player.Status.TimedSpellFlags & PlayerMotorRules.TimedSpellFlagLevitate) != 0);
        TickLavaHazard();

        if (stepWalkBob)
            UpdateWalkBobAndFootsteps();

        physics.SetFlag(PlayerPhysicsFlags.HasSteppedPhysics, true);
        state.Pose.FrameParity ^= 1;
        var cam = ComputeCameraPosition();
        grid.RevealAutomapAround(cam.X >> 7, cam.Y >> 7, content);
    }

    /// <summary>Advances the 8-step vertical levitation bob while Levitation is active.</summary>
    public void ApplyLevitationBob()
    {
        var motorCarry = session.State.Carryover.Motor;
        motorCarry.LevBobStep = (motorCarry.LevBobStep + 1) & 7;
        var nextZ = PlayerMotorRules.ComputeNextLevitationZ(state.Pose.Position.Z, motorCarry.LevBobStep);
        state.Pose.Position = new(state.Pose.Position.X, state.Pose.Position.Y, nextZ);

        if (state.Physics.ClimbCounter == 0 && nextZ <= PlayerMotorRules.LevitationBobClimbThreshold)
            state.Physics.ClimbCounter = 1;
    }

    /// <summary>Checks whether a paralyzed player in water without a boat drowns immediately.</summary>
    public bool CheckHeldDrowning()
    {
        var player = session.Player;
        var isHeld = (player.Status.StatusFlags & PlayerMotorRules.PlayerStateHeld) != 0;
        var physics = state.Physics;

        if (!isHeld || !physics.HasFlag(PlayerPhysicsFlags.InWater) || physics.HasFlag(PlayerPhysicsFlags.InBoat))
            return false;

        player.Vitals.Hp = 0;
        player.Status.StatusFlags |= PlayerMotorRules.PlayerStatusDead;
        return true;
    }

    /// <summary>Dismounts the active wilderness boat and leaves the floating boat flat on the current tile.</summary>
    public void DismountBoat()
    {
        var physics = state.Physics;

        if (!physics.HasFlag(PlayerPhysicsFlags.InBoat)
            && (session.State.Flags.PendingFlags & PlayerMotorRules.PendingFlagInBoat) == 0)
        {
            return;
        }

        physics.SetFlag(PlayerPhysicsFlags.InBoat, false);
        session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~PlayerMotorRules.PendingFlagInBoat);

        if (TryGetBoatWallBaseFlat(out var boatBase))
        {
            var pose = state.Pose;
            var boatTile = (byte)((boatBase + 1) & 0xFF);
            grid.SetWall(pose.Position.X >> 7, pose.Position.Y >> 7, (ushort)(0x8000 | boatTile));
        }
    }

    /// <summary>Swaps water/boat wall flats and emits splash SFX when entering or leaving water.</summary>
    public void UpdateWaterAreaFlats()
    {
        var physics = state.Physics;

        if (!physics.HasFlag(PlayerPhysicsFlags.InWater))
        {
            session.State.Flags.PendingFlags =
                (ushort)(session.State.Flags.PendingFlags & ~PlayerMotorRules.PendingFlagSuppressSplash);

            if (!physics.HasFlag(PlayerPhysicsFlags.WasInWater))
                return;

            SwapWaterFlats(false);
            physics.SetFlag(PlayerPhysicsFlags.WasInWater, false);
            return;
        }

        if (physics.HasFlag(PlayerPhysicsFlags.WasInWater))
            return;

        SwapWaterFlats(true);
        physics.SetFlag(PlayerPhysicsFlags.WasInWater, true);

        if ((session.State.Flags.PendingFlags & PlayerMotorRules.PendingFlagSuppressSplash) != 0)
            return;

        var pose = state.Pose;
        var splashVoc = ResolveInfSound(PlayerMotorRules.SplashSoundId, "SPLASH.VOC");
        var tileWord = (((pose.Position.Y >> 7) & 0xFF) << 8) | (((pose.Position.X >> 7) & 0x7F) << 1);
        sounds.Enqueue(splashVoc, 0.85f, LevelSoundQueue.AutoPriority, PlayerMotorRules.SplashSoundId, tileWord);
    }

    /// <summary>Drains Magic Shield then HP each tick when standing in indoor lava without Resist Fire.</summary>
    public void TickLavaHazard()
    {
        var pose = state.Pose;

        if (!state.Physics.HasFlag(PlayerPhysicsFlags.InWater)
            || grid.Meta.IsOutdoorSky
            || grid.GetChasmKind(pose.Position.X >> 7, pose.Position.Y >> 7) != 3)
        {
            return;
        }

        var player = session.Player;

        if ((player.Status.TimedSpellFlags & PlayerMotorRules.TimedSpellFlagResistFire) != 0)
            return;

        if (player.Vitals.MagicShield > 0)
        {
            player.Vitals.MagicShield = Math.Max(0, player.Vitals.MagicShield - PlayerMotorRules.LavaDrainStep);
            return;
        }

        player.Vitals.Hp -= PlayerMotorRules.LavaDrainStep;

        if (player.Vitals.Hp <= 0)
            player.Status.StatusFlags |= PlayerMotorRules.PlayerStatusDead;
    }

    /// <summary>Updates distance-based walk head-bob and emits footstep or swimming SFX.</summary>
    public void UpdateWalkBobAndFootsteps()
    {
        var physics = state.Physics;
        var bob = state.Bob;
        var cam = ComputeCameraPosition();
        var absDx = Math.Abs(bob.LastStepX - cam.X);
        var absDy = Math.Abs(bob.LastStepY - cam.Y);
        var approxDist = (Math.Min(absDx, absDy) >> 2) + Math.Max(absDx, absDy);

        var stepped = false;

        if (approxDist > PlayerMotorRules.WalkStepDistanceThreshold)
        {
            bob.WalkBobIndex = (bob.WalkBobIndex + 1) & 7;
            bob.LastStepX = cam.X;
            bob.LastStepY = cam.Y;
            var motorCarry = session.State.Carryover.Motor;
            motorCarry.LastStepX = cam.X;
            motorCarry.LastStepY = cam.Y;
            stepped = true;
        }

        if (physics.HasFlag(PlayerPhysicsFlags.IsFalling))
        {
            bob.HeadBobOffset = 0;
            return;
        }

        var bobDelta = PlayerMotorRules.WalkBobTable[bob.WalkBobIndex];

        if (bobDelta != 0)
        {
            bob.WalkBobIndex = (bob.WalkBobIndex + 1) & 7;
            bobDelta = PlayerMotorRules.WalkBobTable[bob.WalkBobIndex];
        }

        bob.HeadBobOffset = bobDelta + bob.WaterEyeDelta;

        if (stepped)
            TriggerFootstepSound();
    }

    private void SwapWaterFlats(bool enteringWater)
    {
        if (!TryGetBoatWallBaseFlat(out var baseFlat))
            return;

        var fromFlat = enteringWater ? (byte)baseFlat : (byte)((baseFlat + 1) & 0xFF);
        var toFlat = enteringWater ? (byte)((baseFlat + 1) & 0xFF) : (byte)baseFlat;
        var wallPlane = grid.WallPlane;

        for (var i = 0; i < wallPlane.Length; i++)
        {
            var word = wallPlane[i];

            if ((word >> 12) == 0x8 && (byte)(word & 0xFF) == fromFlat)
                wallPlane[i] = (ushort)((word & 0xFF00) | toFlat);
        }
    }

    private void TriggerFootstepSound()
    {
        var bob = state.Bob;
        var physics = state.Physics;
        bob.FootstepParity ^= 1;

        if (bob.FootstepParity != 0
            && physics.HasFlag(PlayerPhysicsFlags.InWater)
            && physics.HasFlag(PlayerPhysicsFlags.InBoat))
        {
            return;
        }

        var spellFlags = session.Player.Status.TimedSpellFlags;
        var isLevitating = (spellFlags & PlayerMotorRules.TimedSpellFlagLevitate) != 0;

        if (physics.JumpCounter != 0 || LevelSoundRules.IsFootstepMuted(spellFlags, isLevitating))
            return;

        var tileWord = sounds.ClassicListenerTilePos;

        if (physics.HasFlag(PlayerPhysicsFlags.InWater))
        {
            var swimVoc = ResolveInfSound(PlayerMotorRules.SwimmingSoundId, "SWIMMING.VOC");
            sounds.Enqueue(swimVoc, 0.68f, LevelSoundQueue.PriorityFootstep, PlayerMotorRules.SwimmingSoundId, tileWord);
            return;
        }

        var inf = grid.Meta.Inf;

        if (inf == null)
        {
            sounds.Enqueue("DIRTL.VOC", 0.48f, LevelSoundQueue.PriorityFootstep, 0, tileWord);
            return;
        }

        var voc = PlayerMotorRules.FindInfSound(inf, 0);

        if (voc == null)
            return;

        sounds.Enqueue(voc, 0.48f, LevelSoundQueue.PriorityFootstep, 0, tileWord);
    }

    private string ResolveInfSound(int soundId, string defaultVoc)
    {
        var inf = grid.Meta.Inf;
        return (inf != null ? PlayerMotorRules.FindInfSound(inf, soundId) : null) ?? defaultVoc;
    }

    private bool TryGetBoatWallBaseFlat(out int baseFlat)
    {
        var inf = grid.Meta.Inf;

        if (inf != null && inf.ItemFlats.TryGetValue(PlayerMotorRules.BoatFlatItemId, out baseFlat))
            return true;

        baseFlat = -1;
        return false;
    }

    private Vec3i ComputeCameraPosition()
    {
        var trig = content.IsLoaded ? content.Catalog.TrigTables : (ArenaTrigTables?)null;
        return PlayerMotorRules.ComputeCameraPosition(
            state.Pose.Position,
            state.Pose.Heading,
            state.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics),
            trig);
    }
}
