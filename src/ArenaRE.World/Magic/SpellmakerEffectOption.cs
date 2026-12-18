namespace ArenaRE;

/// <summary>Effect catalog entry exposed to Spellmaker UI menus.</summary>
/// <param name="EffectId">0..24 effect type index.</param>
/// <param name="Name">Unpacked effect display name.</param>
/// <param name="IsCraftable">Whether this effect is craftable in the Spellmaker.</param>
/// <param name="IsCompatibleWithDraft">Whether this effect can be added to the current draft.</param>
/// <param name="RequiresElement">Whether adding this effect requires an elemental school.</param>
/// <param name="KindNames">Selectable kind sub-options for this effect.</param>
public readonly record struct SpellmakerEffectOption(
    int EffectId,
    string Name,
    bool IsCraftable,
    bool IsCompatibleWithDraft,
    bool RequiresElement,
    IReadOnlyList<string> KindNames);
