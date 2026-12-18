namespace ArenaRE;

/// <summary>Decoded indexed sprite frame used for flats, creatures, weapons, and spell effects.</summary>
public readonly record struct LevelSpriteFrame(Vec2i Size, byte[] Pixels);
