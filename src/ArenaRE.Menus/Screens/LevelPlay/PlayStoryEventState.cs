namespace ArenaRE;

/// <summary>Pending dream/Jagar return hooks, victory ending flag, and paginated main-quest prompt state.</summary>
public struct PlayStoryEventState
{
    /// <summary>Wake-up or enemies-nearby message box queued after returning from a vision cutscene.</summary>
    public string? PendingAfterDreamWakeMessage;

    /// <summary>Whether the pending vision return restores a saved Jagar warning ambush view.</summary>
    public bool PendingAfterJagarWarningRestore;

    /// <summary>Deferred Jagar ambush encounter table row (<c>-1</c> when none).</summary>
    public int PendingJagarEncounterTableRow;

    /// <summary>Whether the pre-physics viewport cursor was suppressed when the Jagar warning began.</summary>
    public bool PendingJagarSuppressViewportCursor;

    /// <summary>Whether a victory ending fade-out is queued for post-tick handling.</summary>
    public bool PendingVictoryEnding;

    /// <summary>Paginated main-quest and palace audience prompt state.</summary>
    public PlayMainQuestPromptState MainQuestPrompt;
}
