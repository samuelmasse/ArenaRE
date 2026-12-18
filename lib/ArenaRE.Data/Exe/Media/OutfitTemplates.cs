namespace ArenaRE;

/// <summary>Humanoid armor look tags and action sprite templates unpacked from the Arena executable.</summary>
public readonly record struct OutfitTemplates(
    string[] LookTags,
    string Walk,
    string Attack,
    string Bow,
    string[] MageAttack,
    string MonkKick);
