namespace ArenaRE;

/// <summary>Result of attempting to purchase and inscribe a crafted spell via <see cref="WorldSpellmaker.CommitCraftedSpell()"/>.</summary>
/// <param name="Status">Purchase status code.</param>
/// <param name="Succeeded">Whether the spell was inscribed.</param>
/// <param name="Message">Unpacked status message or concise reason.</param>
/// <param name="CraftedSpell">Committed <see cref="SpellDefinition"/> when <paramref name="Succeeded"/> is true.</param>
/// <param name="CustomSlotIndex">0..31 destination slot in <see cref="WorldSessionArchive.CustomSpells"/>, or -1.</param>
/// <param name="KnownSpellId">Registered known-spell ID (128 + CustomSlotIndex), or -1.</param>
/// <param name="GoldPaid">Gold deducted from <see cref="PlayerStatusState.Gold"/>.</param>
public readonly record struct SpellmakerPurchaseResult(
    SpellmakerPurchaseStatus Status,
    bool Succeeded,
    string Message,
    SpellDefinition? CraftedSpell,
    int CustomSlotIndex,
    int KnownSpellId,
    uint GoldPaid);
