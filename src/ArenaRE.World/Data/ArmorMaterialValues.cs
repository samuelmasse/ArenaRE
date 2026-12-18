namespace ArenaRE;

/// <summary>Armor price or weight values across leather, chain, and plate tiers.</summary>
/// <param name="Leather">Value for leather armor tier.</param>
/// <param name="Chain">Value for chain armor tier.</param>
/// <param name="Plate">Value for plate armor tier.</param>
public readonly record struct ArmorMaterialValues(int Leather, int Chain, int Plate);
