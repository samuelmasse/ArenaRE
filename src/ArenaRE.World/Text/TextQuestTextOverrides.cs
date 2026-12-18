namespace ArenaRE;

/// <summary>Explicit string overrides for quest giver, recipient, item, monster, dungeon, town, and target area.</summary>
public class TextQuestTextOverrides
{
    private string? questGiverName;
    private string? questRecipientName;
    private string? questItemName;
    private string? questMonsterName;
    private string? questDungeonName;
    private string? questTownName;
    private string? questProvinceName;
    private string? targetAreaName;

    /// <summary>Gets a reference to an explicit quest giver name override.</summary>
    public ref string? QuestGiverName => ref questGiverName;
    /// <summary>Gets a reference to an explicit quest recipient or relation name override.</summary>
    public ref string? QuestRecipientName => ref questRecipientName;
    /// <summary>Gets a reference to an explicit quest item name override.</summary>
    public ref string? QuestItemName => ref questItemName;
    /// <summary>Gets a reference to an explicit quest monster name override.</summary>
    public ref string? QuestMonsterName => ref questMonsterName;
    /// <summary>Gets a reference to an explicit quest dungeon or target area name override.</summary>
    public ref string? QuestDungeonName => ref questDungeonName;
    /// <summary>Gets a reference to an explicit quest town or target location name override.</summary>
    public ref string? QuestTownName => ref questTownName;
    /// <summary>Gets a reference to an explicit quest province name override.</summary>
    public ref string? QuestProvinceName => ref questProvinceName;
    /// <summary>Gets a reference to the expanded target area or dungeon name buffer.</summary>
    public ref string? TargetAreaName => ref targetAreaName;
}
