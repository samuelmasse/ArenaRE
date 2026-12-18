namespace ArenaRE;

/// <summary>Door, key, lockpicking, and building interior transition tables unpacked from the Arena executable.</summary>
public readonly record struct DoorAndLockCatalog(
    string KeyFoundFormat,
    string KeyOpenDoorFormat,
    string PilferMessage,
    string ActionFailText,
    string ActionSuccessText,
    string InteriorFilenameFormat,
    string[] InteriorPrefixes,
    DoorLockMessages LockMessages);
