namespace ArenaRE;

/// <summary>First-person weapon hand filenames and humanoid weapon/shield outfit tables unpacked from the executable.</summary>
public readonly record struct WeaponTextures(
    string[] HandsNames,
    byte[] DrawnWeaponClasses,
    string[] OutfitWeaponTemplates,
    string[] OutfitShieldTemplates);
