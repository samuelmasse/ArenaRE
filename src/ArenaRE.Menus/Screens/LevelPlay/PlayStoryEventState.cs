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

    /// <summary>Whether a victory ending fade-out is queued for post-tick handling.</summary>
    public bool PendingVictoryEnding;

    /// <summary>Paginated wrapped text slices for a multi-page main-quest audience offer.</summary>
    public string[]? PendingMainQuestPages;

    /// <summary>Index of the next main-quest audience page to present.</summary>
    public int PendingMainQuestPageIndex;

    /// <summary>Cursor region preserved across a stacked main-quest Yes/No prompt (<c>-1</c> when unset).</summary>
    public int PendingMainQuestCursorRegion;

    /// <summary>Prompt body shown on the final stacked Yes/No main-quest page.</summary>
    public string? ActiveMainQuestPromptText;

    /// <summary>Follow-up guild or temple service screen queued after an in-view main-quest dialogue finishes.</summary>
    public ArenaShopKind PendingPostMainQuestShopKind;
}
