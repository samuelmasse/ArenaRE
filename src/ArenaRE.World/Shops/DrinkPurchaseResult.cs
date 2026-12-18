namespace ArenaRE;

/// <summary>Tavern drink purchase outcome.</summary>
/// <param name="Succeeded">Whether the drink was purchased and served.</param>
/// <param name="Reason">Failure reason when <paramref name="Succeeded"/> is false.</param>
/// <param name="GoldPaid">Gold deducted.</param>
/// <param name="NewDrinkCount">Updated <see cref="PlayerHudAndDrinkState.DrinkCount"/>.</param>
/// <param name="BecameDrunk">Whether this drink exceeded player endurance tolerance and applied the drunk effect.</param>
public readonly record struct DrinkPurchaseResult(
    bool Succeeded,
    string Reason,
    uint GoldPaid,
    int NewDrinkCount,
    bool BecameDrunk);
