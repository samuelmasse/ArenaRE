namespace ArenaRE;

/// <summary>Result of a 0..255 combat to-hit roll.</summary>
/// <param name="Hit">Whether the attack connected.</param>
/// <param name="Roll">Rolled value in <c>[0, 256)</c>.</param>
/// <param name="FinalHitChance">Final clamped hit chance after bonuses, Monk/Acrobat scaling, and player-level floor.</param>
/// <param name="HitLocation">Rolled body hit location (<c>0..6</c>).</param>
public readonly record struct CombatHitRollResult(bool Hit, ushort Roll, ushort FinalHitChance, int HitLocation);
