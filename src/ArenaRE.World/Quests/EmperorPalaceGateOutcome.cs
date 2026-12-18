namespace ArenaRE;

/// <summary>Imperial Palace gate evaluation outcome for Province 8.</summary>
public enum EmperorPalaceGateOutcome
{
    /// <summary>Fewer than 8 Staff of Chaos pieces collected: Emperor is busy.</summary>
    Busy,

    /// <summary>All 8 Staff of Chaos pieces collected: begin Emperor audience and load finale dungeon.</summary>
    BeginAudience,

    /// <summary>Jagar Tharn already defeated: post-victory audience.</summary>
    PostVictory,
}
