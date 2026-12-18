namespace ArenaRE;

/// <summary>Static tavern drink or room option.</summary>
/// <param name="Name">Display name of the room or drink.</param>
/// <param name="BasePrice">Base gold price before haggling or charisma adjustment.</param>
public readonly record struct TavernOptionDef(string Name, int BasePrice);
