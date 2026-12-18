namespace ArenaRE;

/// <summary>Aggregated encounter and status message emitted by advancing the world clock.</summary>
public readonly record struct ClockTickResult(
    RolledEncounterInfo? TriggeredEncounter,
    string? StatusMessage);
