namespace ArenaRE;

/// <summary>Haggle parameters for an Artifact Quest tavern informant negotiation.</summary>
/// <param name="Mode">Haggle mode byte (5 first meeting, 6 repeat meeting).</param>
/// <param name="Quality">Informant haggle quality byte.</param>
/// <param name="Mood">Informant haggle mood byte.</param>
/// <param name="PersonalityPercent">Signed personality percentage for haggling.</param>
public readonly record struct InformantHaggleParams(
    byte Mode,
    byte Quality,
    byte Mood,
    short PersonalityPercent);
