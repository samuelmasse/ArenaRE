namespace ArenaRE;

/// <summary>HUD status, debug, and disk-space notice strings unpacked from the executable.</summary>
public readonly record struct PlayHudMessages(
    string DebugCoordsFormat,
    string F4ToggleMessage,
    string DetailDownMessage,
    string DetailUpMessage,
    string LevelNoticeText,
    string LookMagesGuildName,
    string RestNoNeedMessage,
    string LowDiskSpaceMessage);
