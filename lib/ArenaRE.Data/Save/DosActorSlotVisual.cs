namespace ArenaRE;

/// <summary>Sprite, animation frame, flag bitmask, and EMS graphics bank base of a DOS actor slot record.</summary>
public readonly record struct DosActorSlotVisual(
    byte Sprite,
    byte Frame,
    byte FrameLimit,
    ushort Flags,
    byte GraphicsBase);
