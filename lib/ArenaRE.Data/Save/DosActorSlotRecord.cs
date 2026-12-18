namespace ArenaRE;

/// <summary>Exact 28-byte DOS actor slot entry stored in SAVEENGN (DGROUP:0x0AB3..0x0D36, 15 townsfolk + 8 creatures).</summary>
public readonly record struct DosActorSlotRecord(
    DosActorSlotPose Pose,
    DosActorSlotVisual Visual,
    ushort RecordOffset,
    ushort LateralShift,
    byte Sounded)
{
    /// <summary>Serialized byte length of one DOS actor slot record (0x1C = 28 bytes).</summary>
    public const int DosRecordBytes = 0x1C;
    /// <summary>Number of townsfolk actor slots (indices 0..14).</summary>
    public const int TownsfolkSlotCount = 15;
    /// <summary>Number of creature/combatant actor slots (indices 15..22).</summary>
    public const int CreatureSlotCount = 8;
    /// <summary>Total actor slots in the DOS table (23).</summary>
    public const int TotalSlotCount = TownsfolkSlotCount + CreatureSlotCount;

    /// <summary>Flag bit indicating actor is busy / talking (0x0001).</summary>
    public const ushort FlagBusy = 0x0001;
    /// <summary>Flag bit indicating horizontal sprite mirror (0x0002).</summary>
    public const ushort FlagMirror = 0x0002;
    /// <summary>Flag bit indicating hostile combatant (0x0004).</summary>
    public const ushort FlagHostile = 0x0004;
    /// <summary>Flag bit set on standing/active world actors (0x0008).</summary>
    public const ushort FlagActiveWorld = 0x0008;
    /// <summary>Flag bit indicating active melee/spell attack state (0x0010).</summary>
    public const ushort FlagAttacking = 0x0010;
    /// <summary>Flag bit indicating translucent sprite rendering (0x0020).</summary>
    public const ushort FlagTranslucent = 0x0020;
    /// <summary>Flag bit indicating clear line of sight to the player (0x0800).</summary>
    public const ushort FlagSeesPlayer = 0x0800;
    /// <summary>Flag bit indicating female townsfolk sprite bank (0x1000).</summary>
    public const ushort FlagFemaleTownsfolk = 0x1000;
    /// <summary>Flag bit indicating a street townsfolk actor (0x2000).</summary>
    public const ushort FlagTownsfolk = 0x2000;
    /// <summary>Flag bit marking an unused/inactive actor slot (0x4000).</summary>
    public const ushort FlagInactive = 0x4000;
    /// <summary>Flag bit marking a creature/monster slot (0x8000).</summary>
    public const ushort FlagCreature = 0x8000;

    /// <summary>Standing/walking actor sprite base value (0xC0).</summary>
    public const byte SpriteStandingBase = 0xC0;
    /// <summary>Dying/corpse actor sprite value (0xC5).</summary>
    public const byte SpriteDying = 0xC5;
    /// <summary>Sentinel frame limit indicating unrestricted animation playback (0xFF).</summary>
    public const byte NoFrameLimit = 0xFF;
    /// <summary>Default half-bank graphics base for male townsfolk and creatures (0x34).</summary>
    public const byte DefaultGraphicsBase = 0x34;
    /// <summary>Half-bank graphics base for female townsfolk (0x39).</summary>
    public const byte FemaleTownsfolkGraphicsBase = 0x39;

    /// <summary>Gets whether this actor slot represents a live/present actor (not marked inactive).</summary>
    public bool IsActive => (Visual.Flags & FlagInactive) == 0;

    /// <summary>Creates an inactive sentinel actor slot for either a townsfolk or creature slot index.</summary>
    public static DosActorSlotRecord CreateInactive(bool isCreatureSlot)
    {
        var flags = isCreatureSlot ? (ushort)(FlagInactive | FlagCreature) : FlagInactive;
        return new(
            default,
            new(0, 0, NoFrameLimit, flags, DefaultGraphicsBase),
            0,
            0,
            0);
    }

    /// <summary>Reads a 28-byte DOS actor slot record from <paramref name="src"/>.</summary>
    public static DosActorSlotRecord Read(ReadOnlySpan<byte> src)
    {
        if (src.Length < DosRecordBytes)
            return CreateInactive(false);

        var pose = new DosActorSlotPose(
            BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x00, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x04, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x02, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x08, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x0A, 2)));
        var visual = new DosActorSlotVisual(
            src[0x0C],
            src[0x0D],
            src[0x0E],
            BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x0F, 2)),
            src[0x11]);
        return new(
            pose,
            visual,
            BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x12, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0x14, 2)),
            src[0x18]);
    }

    /// <summary>Writes this 28-byte DOS actor slot record into <paramref name="dst"/>.</summary>
    public void Write(Span<byte> dst)
    {
        dst[..DosRecordBytes].Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x00, 2), Pose.X);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x02, 2), Pose.Z);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x04, 2), Pose.Y);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x08, 2), Pose.Speed);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x0A, 2), Pose.Heading);
        dst[0x0C] = Visual.Sprite;
        dst[0x0D] = Visual.Frame;
        dst[0x0E] = Visual.FrameLimit;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x0F, 2), Visual.Flags);
        dst[0x11] = Visual.GraphicsBase;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x12, 2), RecordOffset);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0x14, 2), LateralShift);
        dst[0x18] = Sounded;
    }
}
