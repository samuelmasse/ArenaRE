namespace ArenaRE;

/// <summary>Rolled humanoid or guard armor rating, damage bonus, and equipment component.</summary>
/// <param name="ArmorRating">Aggregate armor rating stored on the Ent.</param>
/// <param name="DamageBonus">Flat melee weapon damage bonus.</param>
/// <param name="Equipment">Populated actor equipment component.</param>
public readonly record struct HumanoidEquipRoll(
    int ArmorRating,
    int DamageBonus,
    ActorEquipment Equipment);
