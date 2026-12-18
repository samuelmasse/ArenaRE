namespace ArenaRE;

/// <summary>Position, speed, and heading fields of a 28-byte DOS actor slot record.</summary>
public readonly record struct DosActorSlotPose(
    ushort X,
    ushort Y,
    ushort Z,
    ushort Speed,
    ushort Heading);
