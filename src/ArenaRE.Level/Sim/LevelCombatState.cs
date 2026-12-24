namespace ArenaRE;

/// <summary>Shared level-scoped combat state holding cooldowns, hit telemetry, flags, and defense hooks.</summary>
[Level]
public class LevelCombatState
{
    private CombatCooldowns cooldowns;
    private CombatHitTelemetry telemetry = new() { ActiveWeaponClass = LevelCombatRules.WeaponClassHandsMax };
    private CombatRuntimeFlags flags;
    private Action<int, CreatureSpecialAttackOutcome, int>? specialAttackTriggered;
    private string? pendingSurrenderMessage;

    /// <summary>Gets or sets whether a witnessed crime or townsperson murder has alerted city guards.</summary>
    public bool PendingGuardAlert
    {
        get => (flags & CombatRuntimeFlags.PendingGuardAlert) != 0;
        set => SetFlag(CombatRuntimeFlags.PendingGuardAlert, value);
    }

    /// <summary>Gets or sets whether the player's current HP is at or below 10% of MaxHp.</summary>
    public bool IsPlayerLowHp
    {
        get => (flags & CombatRuntimeFlags.PlayerLowHp) != 0;
        set => SetFlag(CombatRuntimeFlags.PlayerLowHp, value);
    }

    /// <summary>Gets or sets whether blood effect stepping is deferred to the renderer.</summary>
    public bool DeferBloodSteppingToRenderer
    {
        get => (flags & CombatRuntimeFlags.DeferBloodStepping) != 0;
        set => SetFlag(CombatRuntimeFlags.DeferBloodStepping, value);
    }

    /// <summary>Gets or sets the handler raised when a creature triggers a special on-hit affliction.</summary>
    public Action<int, CreatureSpecialAttackOutcome, int>? SpecialAttackTriggered
    {
        get => specialAttackTriggered;
        set => specialAttackTriggered = value;
    }

    /// <summary>Gets or sets the pending quest target surrender message queued during combat.</summary>
    public string? PendingSurrenderMessage
    {
        get => pendingSurrenderMessage;
        set => pendingSurrenderMessage = value;
    }

    /// <summary>Gets whether a quest target surrender modal message is queued for presentation.</summary>
    public bool HasPendingSurrenderMessage => !string.IsNullOrEmpty(pendingSurrenderMessage);

    /// <summary>Gets a mutable reference to active combat cooldown counters.</summary>
    public ref CombatCooldowns Cooldowns => ref cooldowns;

    /// <summary>Gets a mutable reference to hit roll and weapon swing telemetry.</summary>
    public ref CombatHitTelemetry Telemetry => ref telemetry;

    /// <summary>Schedules a guard alert with the standard call-sound delay.</summary>
    public void ScheduleGuardAlert() => ScheduleGuardAlert(false);

    /// <summary>Schedules a guard alert with the standard call-sound delay, optionally flagged as murder.</summary>
    public void ScheduleGuardAlert(bool isMurder)
    {
        PendingGuardAlert = true;

        if (isMurder)
            SetFlag(CombatRuntimeFlags.PendingGuardAlertIsMurder, true);

        cooldowns.GuardDelayTicks = LevelCombatRules.GuardDelayTicks;
    }

    /// <summary>Gets and clears whether a crime or murder triggered a city guard alert.</summary>
    public bool ConsumePendingGuardAlert() => ConsumePendingGuardAlert(out _);

    /// <summary>Gets and clears whether a crime or murder triggered a city guard alert and whether it was murder.</summary>
    public bool ConsumePendingGuardAlert(out bool isMurder)
    {
        var alerted = PendingGuardAlert;
        isMurder = (flags & CombatRuntimeFlags.PendingGuardAlertIsMurder) != 0;
        PendingGuardAlert = false;
        SetFlag(CombatRuntimeFlags.PendingGuardAlertIsMurder, false);
        return alerted;
    }

    /// <summary>Gets and clears any pending quest target surrender message queued during combat.</summary>
    public string? ConsumePendingSurrenderMessage()
    {
        var msg = pendingSurrenderMessage;
        pendingSurrenderMessage = null;
        return msg;
    }

    /// <summary>Raises <see cref="SpecialAttackTriggered"/> if any subscriber is attached.</summary>
    public void NotifySpecialAttack(int creatureType, CreatureSpecialAttackOutcome outcome, int diseaseId) =>
        specialAttackTriggered?.Invoke(creatureType, outcome, diseaseId);

    private void SetFlag(CombatRuntimeFlags flag, bool value)
    {
        if (value)
            flags |= flag;
        else
            flags &= ~flag;
    }
}
