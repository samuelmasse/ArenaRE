namespace ArenaRE;

/// <summary>Result of computing carry weight and encumbrance scaling against Strength limits.</summary>
/// <param name="TooHeavy">Whether total weight exceeds 200% of Strength (<see cref="PlayerVitalModifiers.MaxWeightKg"/>).</param>
/// <param name="EncumbranceByte">Updated 0..255 walk-speed penalty byte.</param>
/// <param name="CarriedWeightKg">Current carried inventory weight in integer kilograms.</param>
/// <param name="TotalWeightKg">Total weight including any prospective extra item.</param>
/// <param name="UnencumberedLimitKg">150% Strength threshold above which encumbrance begins.</param>
/// <param name="MaxWeightKg">200% Strength absolute carry ceiling.</param>
public readonly record struct EncumbranceCheckResult(
    bool TooHeavy,
    byte EncumbranceByte,
    int CarriedWeightKg,
    int TotalWeightKg,
    int UnencumberedLimitKg,
    int MaxWeightKg);
