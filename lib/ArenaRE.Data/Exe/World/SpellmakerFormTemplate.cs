namespace ArenaRE;

/// <summary>Visual Spellmaker form layout, cost evaluator address, and controls unpacked from the executable.</summary>
public readonly record struct SpellmakerFormTemplate(
    ushort CostFnAddress,
    Vec2u16 CostRelativePos,
    Box2i DoneButtonRect,
    SpellmakerControlSpec[] Controls);
