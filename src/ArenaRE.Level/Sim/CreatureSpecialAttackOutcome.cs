namespace ArenaRE;

/// <summary>Outcome of a creature's special on-hit affliction roll.</summary>
public enum CreatureSpecialAttackOutcome
{
    /// <summary>No special affliction triggered or the player resisted/was immune.</summary>
    None = 0,
    /// <summary>Player was paralyzed by a Lizard Man or Spider strike.</summary>
    Paralyzed = 1,
    /// <summary>Player contracted a disease from a Rat, Ghoul, Zombie, or Vampire strike.</summary>
    Infected = 2,
    /// <summary>Disease roll succeeded, but the player already carried an active disease.</summary>
    AlreadyDiseased = 3,
}
