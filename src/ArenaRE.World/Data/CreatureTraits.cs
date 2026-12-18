namespace ArenaRE;

/// <summary>Monster audio, sprite animation template, death behavior, undead/vision traits, regeneration, and spells.</summary>
public readonly record struct CreatureTraits(
    string SoundName,
    string AnimTemplate,
    bool NoCorpse,
    bool IsUndead,
    bool SeeInvisible,
    int RegenPerMin,
    int[] SpecialSpells);
