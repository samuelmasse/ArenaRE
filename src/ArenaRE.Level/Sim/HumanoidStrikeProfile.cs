namespace ArenaRE;

/// <summary>Humanoid attacker combat modifiers and equipped weapon bounds passed to player defense resolution.</summary>
/// <param name="AgilityMod">Signed Agility modifier (<c>agility - 128</c>).</param>
/// <param name="RaceIndex">Attacker 0..7 race index for racial hit and weapon bonuses.</param>
/// <param name="DamageMod">Signed Strength damage modifier.</param>
/// <param name="WeaponType">Equipped weapon type index.</param>
/// <param name="WeaponMinDmg">Exact equipped weapon minimum damage, or <c>null</c> to fall back to catalog bounds.</param>
/// <param name="WeaponMaxDmg">Exact equipped weapon maximum damage, or <c>null</c> to fall back to catalog bounds.</param>
public readonly record struct HumanoidStrikeProfile(
    int AgilityMod,
    int RaceIndex,
    int DamageMod,
    int WeaponType,
    int? WeaponMinDmg,
    int? WeaponMaxDmg);
