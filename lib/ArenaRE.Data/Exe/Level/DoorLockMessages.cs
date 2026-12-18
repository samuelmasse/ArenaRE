namespace ArenaRE;

/// <summary>Palace closure and locked-door difficulty messages unpacked from the Arena executable.</summary>
public readonly record struct DoorLockMessages(
    string EmperorBusy,
    string PalaceClosed,
    string[] LockedSkillMessages,
    string LockedMagicMessage);
