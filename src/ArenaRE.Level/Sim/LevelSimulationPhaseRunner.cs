namespace ArenaRE;

/// <summary>Executes pre-render, post-render, real-time, and deferred clock phases across level simulation systems.</summary>
[Level]
public class LevelSimulationPhaseRunner(
    WorldSession session,
    LevelPlayerMotor motor,
    LevelDoorSystem doors,
    LevelCombatSystem combat,
    LevelMagicSystem magic,
    LevelAiSystem ai,
    CityWildGenerator cityWild,
    LevelClockAndRestSystem clockAndRest)
{
    /// <summary>Runs pre-render AI, projectiles, walk bob, and door stepping before rendering the 3D view.</summary>
    public void StepPreRender()
    {
        ai.StepTick(0);
        motor.Pose.FrameParity = Math.Max(0, ai.FrameCounter - 1) & 1;
        magic.UpdateProjectiles();
        motor.StepWalkBobAndFootsteps();
        motor.SyncClassicSoundListener();
        doors.StepPreRender();
    }

    /// <summary>Runs post-render player movement, wilderness window shift, doors, combat, magic, and optional guard alerts.</summary>
    public ClockAdvanceResult StepPostRenderCore(
        LevelControlInput input,
        bool deferClockMinuteTick,
        bool deferGuardCountdown)
    {
        if (input.InteractPressed)
            doors.TryInteractAhead();

        var clockAdvance = deferClockMinuteTick ? default : session.Clock.ConsumeElapsedMinutes();
        motor.StepTick(input.Motor, false, false);
        motor.RefreshCachedMovementSpeeds();
        cityWild.CheckWildernessWindowShift();
        doors.StepTick(false);
        combat.StepTick();
        magic.StepTick(clockAdvance.MinutesElapsed, false);

        if (!deferGuardCountdown)
            StepGuardAlertsAndCountdown();

        return clockAdvance;
    }

    /// <summary>Consumes pending crime alerts and ticks the city guard arrival countdown.</summary>
    public void StepGuardAlertsAndCountdown()
    {
        CheckGuardAlerts();
        ai.TickGuardCountdown();
    }

    /// <summary>Runs one combined real-time simulation step used by headless and automated callers.</summary>
    public void StepRealTimeCore(LevelControlInput input, int minuteSlice, bool allowJump)
    {
        var motorInput = allowJump ? input.Motor : input.Motor.WithoutJump();
        motor.StepTick(motorInput, false, true);
        motor.RefreshCachedMovementSpeeds();
        motor.SyncClassicSoundListener();
        var camPos = motor.CameraPosition;
        motor.Pose.RenderedPlayerTile = new(camPos.X >> 7, camPos.Y >> 7);
        doors.StepTick();
        combat.StepTick();
        ai.StepTick(minuteSlice);
        magic.StepTick(minuteSlice, true);
        cityWild.CheckWildernessWindowShift();
        CheckGuardAlerts();
        ai.TickGuardCountdown();
    }

    /// <summary>Triggers door interaction ahead when <paramref name="interactPressed"/> is set.</summary>
    public void TryInteractIfPressed(bool interactPressed)
    {
        if (interactPressed)
            doors.TryInteractAhead();
    }

    /// <summary>Executes the deferred minute-boundary advance after a field rest tick finishes.</summary>
    public void StepDeferredClockMinuteTick()
    {
        var clockAdvance = session.Clock.ConsumeElapsedMinutes();

        if (clockAdvance.MinutesElapsed > 0)
            magic.StepTick(clockAdvance.MinutesElapsed, false);

        ApplyClockMinuteAdvance(clockAdvance);
    }

    /// <summary>Applies minute-boundary progression, rest, and encounter rolls for <paramref name="clockAdvance"/>.</summary>
    public void ApplyClockMinuteAdvance(ClockAdvanceResult clockAdvance)
    {
        var tickResult = clockAndRest.StepClockTick(
            clockAdvance,
            true,
            ambush =>
            {
                ai.StartQuestEncounter(ambush.Count, ambush.CreatureType, ambush.Level);
                clockAndRest.SetPendingAmbushMessage(LevelQuestAmbushText.ExpandAndWrap(session.Content, session, in ambush));
            });

        if (tickResult.TriggeredEncounter is { IsQuestAmbush: false } enc)
            ai.StartQuestEncounter(enc.Count, enc.CreatureType, enc.Level);
    }

    private void CheckGuardAlerts()
    {
        var doorAlert = doors.ConsumePendingGuardAlert();
        var combatAlert = combat.ConsumePendingGuardAlert(out var isMurder);
        var magicAlert = magic.ConsumePendingGuardAlert();

        if (doorAlert || combatAlert || magicAlert)
            ai.ScheduleGuardArrival(combatAlert && isMurder);
    }
}
