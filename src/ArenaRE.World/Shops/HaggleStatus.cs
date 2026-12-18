namespace ArenaRE;

/// <summary>Read-only status snapshot of the active <see cref="WorldHaggle"/> negotiation.</summary>
/// <param name="IsActive">Whether a negotiation session is open and awaiting input.</param>
/// <param name="Mode">Active negotiation mode.</param>
/// <param name="DisplayPrice">Current merchant asking or offer price in display gold.</param>
/// <param name="RepairDays">Current negotiated repair duration in days for repair sessions.</param>
/// <param name="RoundsLeft">Remaining merchant patience rounds.</param>
/// <param name="RoundNumber">Current haggle offer round count.</param>
/// <param name="QuestPriceNamed">Whether the informant/merchant price-named quest flag is set.</param>
/// <param name="QuestPrice">Last recorded informant or quest price word.</param>
public readonly record struct HaggleStatus(
    bool IsActive,
    HaggleMode Mode,
    uint DisplayPrice,
    int RepairDays,
    byte RoundsLeft,
    byte RoundNumber,
    bool QuestPriceNamed,
    ushort QuestPrice);
