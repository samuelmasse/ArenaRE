namespace ArenaRE;

/// <summary>Immutable view data for one of the 17 interactive classic Spellmaker parameter forms.</summary>
/// <param name="SlotIndex">Active effect slot index (<c>0..2</c>).</param>
/// <param name="EffectTitle">Formatted effect title drawn centered near the top of the form.</param>
/// <param name="Form">Unpacked <see cref="SpellmakerFormDescriptor"/> with control coordinates and bounds.</param>
/// <param name="DisplayedSlotCost">Class-weighted displayed effect cost.</param>
/// <param name="SelectedControlIndex">Keyboard-focused control index inside <paramref name="Form"/>.</param>
/// <param name="CostRelativePos">Cost label offset relative to form origin.</param>
/// <param name="DoneRelativeRect">Done button rectangle relative to form origin.</param>
public readonly record struct ShopSpellmakerFormView(
    int SlotIndex,
    string EffectTitle,
    SpellmakerFormDescriptor Form,
    ushort DisplayedSlotCost,
    int SelectedControlIndex,
    Vec2i CostRelativePos,
    Box2i DoneRelativeRect);
