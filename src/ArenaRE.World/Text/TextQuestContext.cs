namespace ArenaRE;

/// <summary>Grouped quest overrides and active quest record parameters for macro expansion.</summary>
public class TextQuestContext
{
    private readonly TextQuestTextOverrides text = new();
    private readonly TextQuestExtraOverrides extra = new();
    private readonly TextQuestRecordHeader header = new();
    private readonly TextQuestRecordPayload payload = new();
    private readonly TextQuestRecordActors actors = new();

    /// <summary>Gets primary explicit string overrides for quest giver, recipient, item, monster, dungeon, town, and province.</summary>
    public TextQuestTextOverrides Text => text;
    /// <summary>Gets secondary explicit overrides for artifact, main-quest contact, clue, escort, opponent, and title.</summary>
    public TextQuestExtraOverrides Extra => extra;
    /// <summary>Gets quest header fields (monster seed word, flags, sub-value, timestamps, gold rewards, remaining days).</summary>
    public TextQuestRecordHeader Header => header;
    /// <summary>Gets quest seed, modifier, packed location words, goal tile, place kind, and location IDs.</summary>
    public TextQuestRecordPayload Payload => payload;
    /// <summary>Gets quest relation, gender, target kind/class, monster species, area subtype, and record mode bytes.</summary>
    public TextQuestRecordActors Actors => actors;
}
