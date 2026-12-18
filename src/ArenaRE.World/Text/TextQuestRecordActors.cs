namespace ArenaRE;

/// <summary>Quest record actor, relation, target organization/class, monster species, area subtype, and selector mode bytes.</summary>
public class TextQuestRecordActors
{
    private ushort word26;
    private byte relationIndex;
    private byte personSex;
    private byte targetKind;
    private byte targetClass = 0x18;
    private byte monsterType = 1;
    private byte areaSubType;
    private byte recordMode;

    /// <summary>Gets a reference to the quest extra seed word used by escort/other NPC macros.</summary>
    public ref ushort Word26 => ref word26;
    /// <summary>Gets a reference to the quest relation string index.</summary>
    public ref byte RelationIndex => ref relationIndex;
    /// <summary>Gets a reference to the quest person gender byte (0=male, 1=female).</summary>
    public ref byte PersonSex => ref personSex;
    /// <summary>Gets a reference to the quest target organization kind byte.</summary>
    public ref byte TargetKind => ref targetKind;
    /// <summary>Gets a reference to the quest target NPC class byte (0x18 + classIndex).</summary>
    public ref byte TargetClass => ref targetClass;
    /// <summary>Gets a reference to the quest monster species type byte.</summary>
    public ref byte MonsterType => ref monsterType;
    /// <summary>Gets a reference to the quest dungeon or area sub-type byte.</summary>
    public ref byte AreaSubType => ref areaSubType;
    /// <summary>Gets a reference to the active quest record selector mode (0 or 1).</summary>
    public ref byte RecordMode => ref recordMode;
}
