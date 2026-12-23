namespace ArenaRE;

/// <summary>Active haggle interaction phase, counter-offer permission, and pending confirmation step.</summary>
public struct ShopHaggleFlowState
{
    /// <summary>Whether the player is permitted to enter a numeric counter-offer.</summary>
    public bool CanCounterOffer;

    /// <summary>When true in repair haggling, numeric entry edits desired repair days rather than gold.</summary>
    public bool RepairDaysMode;

    /// <summary>Current classic haggle interaction phase.</summary>
    public ShopHagglePhase Phase;

    /// <summary>Accepted step awaiting YES/NO/CANCEL confirmation in standard classic haggling.</summary>
    public HaggleStepResult PendingConfirmStep;

    /// <summary>Whether dismissing a press-any-key refusal exits the haggle session.</summary>
    public bool PressKeyExits;

    /// <summary>Paginated three-line chunks of the active merchant dialogue.</summary>
    public IReadOnlyList<string>? DialoguePages;

    /// <summary>Zero-based index of the currently displayed dialogue page.</summary>
    public int PageIndex;

    /// <summary>Optional continuation invoked once a tavern-entry informant encounter concludes.</summary>
    public Action? OnEntryInformantComplete;

    /// <summary>Gets whether additional dialogue pages follow the currently displayed page.</summary>
    public readonly bool HasMorePages => DialoguePages != null && PageIndex + 1 < DialoguePages.Count;
}
