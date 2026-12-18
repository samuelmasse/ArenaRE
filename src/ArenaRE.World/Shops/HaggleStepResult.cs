namespace ArenaRE;

/// <summary>Result returned by each <see cref="WorldHaggle"/> state transition.</summary>
/// <param name="Outcome">Negotiation outcome after this step.</param>
/// <param name="DealClosed">Whether the negotiation session has terminated.</param>
/// <param name="DealAccepted">Whether a deal was successfully struck.</param>
/// <param name="Pricing">Pricing, patience, repair duration, and quest price metrics.</param>
/// <param name="MerchantLine">Formatted, wrapped merchant dialogue text for display.</param>
/// <param name="DialoguePages">Paginated lines grouped into fixed-height dialog pages.</param>
public readonly record struct HaggleStepResult(
    HaggleOutcome Outcome,
    bool DealClosed,
    bool DealAccepted,
    HaggleStepPricing Pricing,
    string MerchantLine,
    IReadOnlyList<string> DialoguePages);
