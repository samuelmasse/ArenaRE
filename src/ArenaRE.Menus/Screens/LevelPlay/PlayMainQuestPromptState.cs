namespace ArenaRE;

/// <summary>Paginated audience text, cursor region, and post-dialogue shop handoff for main-quest prompts.</summary>
public struct PlayMainQuestPromptState
{
    /// <summary>Paginated wrapped text slices for a multi-page main-quest audience offer.</summary>
    public string[]? PendingPages;

    /// <summary>Index of the next main-quest audience page to present.</summary>
    public int PendingPageIndex;

    /// <summary>Cursor region preserved across a stacked main-quest Yes/No prompt (<c>-1</c> when unset).</summary>
    public int SavedCursorRegion;

    /// <summary>Prompt body shown on the final stacked Yes/No main-quest page.</summary>
    public string? ActivePromptText;

    /// <summary>Follow-up guild or temple service screen queued after an in-view main-quest dialogue finishes.</summary>
    public ArenaShopKind PendingPostShopKind;
}
