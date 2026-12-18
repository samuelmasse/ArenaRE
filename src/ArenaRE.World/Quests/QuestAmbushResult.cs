namespace ArenaRE;

/// <summary>Result of resolving an active Palace quest ambush encounter.</summary>
/// <param name="CreatureType">Ambush creature type byte.</param>
/// <param name="CreatureCount">Number of ambush creatures.</param>
/// <param name="CreatureLevel">Ambush creature or NPC level byte.</param>
/// <param name="Triggered">Whether the ambush encounter should spawn and display its message.</param>
/// <param name="SkippedDaytime">Whether the ambush was skipped because the creature is night-only during daytime.</param>
/// <param name="SkippedSameType">Whether the ambush was skipped because the same creature type is already active.</param>
/// <param name="NextCountdown">Next ambush countdown rolled in 10..29.</param>
/// <param name="AmbushTextId">TEMPLATE.DAT ambush message ID.</param>
public readonly record struct QuestAmbushResult(
    byte CreatureType,
    byte CreatureCount,
    byte CreatureLevel,
    bool Triggered,
    bool SkippedDaytime,
    bool SkippedSameType,
    byte NextCountdown,
    ushort AmbushTextId);
