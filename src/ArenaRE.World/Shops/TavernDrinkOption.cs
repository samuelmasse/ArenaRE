namespace ArenaRE;

/// <summary>Single Tavern drink entry from the 16-drink pool.</summary>
/// <param name="DrinkIndex">0..15 drink index.</param>
/// <param name="Name">Unpacked drink display name.</param>
/// <param name="BasePrice">Pre-holiday base gold price.</param>
/// <param name="Price">Holiday-scaled gold price.</param>
public readonly record struct TavernDrinkOption(
    byte DrinkIndex,
    string Name,
    byte BasePrice,
    uint Price);
