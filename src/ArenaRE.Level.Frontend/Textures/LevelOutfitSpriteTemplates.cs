namespace ArenaRE;

/// <summary>Resolved sprite asset template filenames for a layered humanoid outfit.</summary>
public readonly record struct LevelOutfitSpriteTemplates(
    string WalkTemplate,
    string AttackTemplate,
    string? WeaponTemplate,
    string? ShieldTemplate,
    IReadOnlyList<string> SpriteTemplates);
