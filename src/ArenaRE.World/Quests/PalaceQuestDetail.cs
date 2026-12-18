namespace ArenaRE;

/// <summary>Extended dungeon and enemy metadata present in 52-byte Palace radiant quest records.</summary>
public struct PalaceQuestDetail
{
    /// <summary>Near-distance flag rolled against player level.</summary>
    public byte NearFlag;

    /// <summary>Reserved 4-byte padding preserved for binary save round-trip.</summary>
    public uint Reserved2A;

    /// <summary>Quest size index (0..7) or target organization kind.</summary>
    public byte TargetKind;

    /// <summary>Stage 4 target NPC class key (0x18 + classIndex).</summary>
    public byte TargetClass;

    /// <summary>Monster species type or Fetch/Rescue item kind byte.</summary>
    public byte MonsterType;

    /// <summary>Dungeon/area sub-type byte rolled in 0..7.</summary>
    public byte AreaSubType;

    /// <summary>Person/dungeon template variant index (0/1 for Fetch/Rescue, 2 for Guard).</summary>
    public ushort PersonVariant;
}
