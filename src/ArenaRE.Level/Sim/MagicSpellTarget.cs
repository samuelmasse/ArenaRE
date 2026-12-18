namespace ArenaRE;

/// <summary>Unified target handle addressing either the player or a live creature Ent in <see cref="LevelEntArena"/>.</summary>
/// <param name="IsPlayer">Whether the target is the player character.</param>
/// <param name="Actor">Target creature Ent handle when <paramref name="IsPlayer"/> is <c>false</c>.</param>
public readonly record struct MagicSpellTarget(bool IsPlayer, EntMutIdx Actor)
{
    /// <summary>Target handle representing the player character.</summary>
    public static MagicSpellTarget Player => new(true, default);

    /// <summary>Creates a target handle for a live creature Ent.</summary>
    public static MagicSpellTarget ForActor(EntMutIdx actor) => new(false, actor);
}
