namespace ArenaRE;

/// <summary>Boolean runtime flags shared across level combat services.</summary>
[Flags]
public enum CombatRuntimeFlags : byte
{
    /// <summary>No flags set.</summary>
    None = 0,
    /// <summary>A witnessed crime or murder has alerted city guards.</summary>
    PendingGuardAlert = 0b0000_0001,
    /// <summary>The player's current HP is at or below 10% of MaxHp.</summary>
    PlayerLowHp = 0b0000_0010,
    /// <summary>Blood effect stepping is deferred to the renderer rather than stepped in tick updates.</summary>
    DeferBloodStepping = 0b0000_0100,
    /// <summary>Whether the pending guard alert was triggered by murdering a townsperson.</summary>
    PendingGuardAlertIsMurder = 0b0000_1000,
}
