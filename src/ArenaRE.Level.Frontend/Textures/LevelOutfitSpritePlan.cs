namespace ArenaRE;

/// <summary>Complete layered humanoid combat sprite plan resolved from actor class, gender, and equipment.</summary>
public readonly record struct LevelOutfitSpritePlan(
    OutfitLook Look,
    OutfitShieldVariant Shield,
    ushort WeaponIndex,
    byte WeaponClass,
    bool HasDrawnWeapon,
    bool HasDrawnShield,
    LevelOutfitSpriteTemplates Templates)
{
    /// <summary>Gets the directional walk sprite template.</summary>
    public string WalkTemplate => Templates.WalkTemplate;

    /// <summary>Gets the attack sprite template.</summary>
    public string AttackTemplate => Templates.AttackTemplate;

    /// <summary>Gets the optional weapon overlay sprite template.</summary>
    public string? WeaponTemplate => Templates.WeaponTemplate;

    /// <summary>Gets the optional shield overlay sprite template.</summary>
    public string? ShieldTemplate => Templates.ShieldTemplate;

    /// <summary>Gets the ordered list of outfit sprite templates.</summary>
    public IReadOnlyList<string> SpriteTemplates => Templates.SpriteTemplates;
}
