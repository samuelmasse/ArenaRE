namespace ArenaRE;

/// <summary>Active speaker, grammatical gender register, and NPC name-generation seeds for text expansion.</summary>
public class TextNpcContext
{
    private SubjectGender subjectGender = SubjectGender.Male;
    private string? npcName;
    private bool npcIsFemale;
    private int? npcRaceIndex;
    private int npcClassIndex;
    private ushort npcSeed;
    private ushort clickedActorSlotOffset;
    private ushort npcOccupationRollSeed = 1;

    /// <summary>Gets a reference to the active grammatical gender updated dynamically by subject macros.</summary>
    public ref SubjectGender SubjectGender => ref subjectGender;
    /// <summary>Gets a reference to an explicit override for the active NPC's full name.</summary>
    public ref string? NpcName => ref npcName;
    /// <summary>Gets a reference to whether the active NPC is female.</summary>
    public ref bool NpcIsFemale => ref npcIsFemale;
    /// <summary>Gets a reference to the active NPC's 0..7 race index (defaults to current province when null).</summary>
    public ref int? NpcRaceIndex => ref npcRaceIndex;
    /// <summary>Gets a reference to the active NPC's 0..17 class index.</summary>
    public ref int NpcClassIndex => ref npcClassIndex;
    /// <summary>Gets a reference to the 16-bit NPC name seed (0xFFFF falls back to target coordinates).</summary>
    public ref ushort NpcSeed => ref npcSeed;
    /// <summary>Gets a reference to the clicked actor slot offset read by occupation, serpent, and temple macros.</summary>
    public ref ushort ClickedActorSlotOffset => ref clickedActorSlotOffset;
    /// <summary>Gets a reference to the secondary seed word used by occupation description and joke macros.</summary>
    public ref ushort NpcOccupationRollSeed => ref npcOccupationRollSeed;

    /// <summary>Resets transient speaker fields for a new conversation.</summary>
    public void ResetForDialogue(bool playerIsFemale)
    {
        subjectGender = playerIsFemale ? SubjectGender.Female : SubjectGender.Male;
        npcName = null;
        npcIsFemale = false;
        npcRaceIndex = null;
        npcClassIndex = 0;
        npcSeed = 0;
        clickedActorSlotOffset = 0;
    }
}
