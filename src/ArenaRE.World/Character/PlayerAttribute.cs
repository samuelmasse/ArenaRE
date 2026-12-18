namespace ArenaRE;

/// <summary>Eight primary character attributes in Arena's canonical order.</summary>
public enum PlayerAttribute
{
    /// <summary>Strength (melee damage bonus and carry capacity).</summary>
    Strength = 0,
    /// <summary>Intelligence (spell points and magical affinity).</summary>
    Intelligence = 1,
    /// <summary>Willpower (magic defense and spell resistance).</summary>
    Willpower = 2,
    /// <summary>Agility (to-hit attack bonus and armor class modifier).</summary>
    Agility = 3,
    /// <summary>Speed (movement speed and combat recovery).</summary>
    Speed = 4,
    /// <summary>Endurance (HP per level, healing bonus, and stamina).</summary>
    Endurance = 5,
    /// <summary>Personality (shop haggling and NPC reactions).</summary>
    Personality = 6,
    /// <summary>Luck (general saving throws and combat tie-breaking).</summary>
    Luck = 7,
}
