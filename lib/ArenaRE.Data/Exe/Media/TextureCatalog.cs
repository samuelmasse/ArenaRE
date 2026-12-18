namespace ArenaRE;

/// <summary>Sprite, outfit, weapon-hand, and climate palette tables unpacked from the Arena executable.</summary>
public readonly record struct TextureCatalog(
    WorldFlatTextures WorldFlats,
    TownsfolkTextures Townsfolk,
    WeaponTextures Weapons,
    OutfitTemplates Outfits);
