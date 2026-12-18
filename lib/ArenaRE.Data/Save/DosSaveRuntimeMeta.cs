namespace ArenaRE;

/// <summary>Runtime engine settings, weapon class, interior music, pile count, and 23 actor slots in DOS SAVEENGN.</summary>
public readonly record struct DosSaveRuntimeMeta(
    ushort DetailReach,
    byte MusicVolume,
    byte SoundVolume,
    byte WeaponClass,
    ushort ClimateBand,
    ushort BuildingSongOffset,
    byte LevelPileCount,
    DosActorSlotRecord[] ActorSlots)
{
    /// <summary>Default DOS detail reach in tile rings (10).</summary>
    public const ushort DefaultDetailReach = 10;
    /// <summary>Default DOS audio volume percentage (100).</summary>
    public const byte DefaultVolume = 100;
    /// <summary>Default unarmed weapon class (9 = fists).</summary>
    public const byte UnarmedWeaponClass = 9;
    /// <summary>Sentinel song offset when no interior track is selected (0xFFFF).</summary>
    public const ushort NoSongOffset = 0xFFFF;

    /// <summary>Creates default runtime metadata with 23 inactive actor slots.</summary>
    public static DosSaveRuntimeMeta CreateDefault() => new(
        DefaultDetailReach,
        DefaultVolume,
        DefaultVolume,
        UnarmedWeaponClass,
        0,
        0,
        0,
        CreateInactiveActorSlots());

    /// <summary>Creates a 23-slot actor array with all townsfolk and creature slots marked inactive.</summary>
    public static DosActorSlotRecord[] CreateInactiveActorSlots()
    {
        var slots = new DosActorSlotRecord[DosActorSlotRecord.TotalSlotCount];

        for (var i = 0; i < slots.Length; i++)
            slots[i] = DosActorSlotRecord.CreateInactive(i >= DosActorSlotRecord.TownsfolkSlotCount);

        return slots;
    }
}
