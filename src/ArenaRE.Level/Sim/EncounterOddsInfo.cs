namespace ArenaRE;

/// <summary>Result of computing random encounter odds and encounter matrix row.</summary>
/// <param name="Chance">Percentage chance in 0..100 (<c>d100 &lt; Chance</c> triggers an encounter).</param>
/// <param name="TableRow">Base 0..13 encounter matrix row before optional night +7 shift.</param>
/// <param name="NextNight">Updated night flag state carried into the night-row offset check.</param>
public readonly record struct EncounterOddsInfo(int Chance, int TableRow, bool NextNight);
