namespace ArenaRE;

/// <summary>Save/load screen and logbook notice strings unpacked from the executable.</summary>
public readonly record struct SaveAndLogMessages(
    string SaveRefused,
    string MissingSave,
    string LoadingBanner,
    string LogMoreLabel,
    string LogEmpty);
