namespace ArenaRE;

/// <summary>Complete rolled template for a humanoid opponent combining stats, attributes, and XP value.</summary>
/// <param name="Stats">Rolled class, level, race, sex, portrait, HP, and SP.</param>
/// <param name="Attributes">Rolled 256-scale Strength, Intel, Willpower, Agility, and Speed attributes.</param>
/// <param name="XpValue">Computed XP award granted on defeat.</param>
public readonly record struct HumanoidTemplate(
    HumanoidTemplateStats Stats,
    ActorAttributes Attributes,
    uint XpValue);
