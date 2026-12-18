namespace ArenaRE;

/// <summary>Cost formula selector and factor triple for a Spellmaker effect form.</summary>
/// <param name="CostFunctionId">Classic cost formula selector word.</param>
/// <param name="Factor0">First active cost factor word.</param>
/// <param name="Factor1">Second active cost factor word.</param>
/// <param name="Factor2">Third active cost factor word.</param>
public readonly record struct SpellmakerFormCostSpec(
    ushort CostFunctionId,
    ushort Factor0,
    ushort Factor1,
    ushort Factor2);
