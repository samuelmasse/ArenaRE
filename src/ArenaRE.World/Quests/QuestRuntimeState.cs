namespace ArenaRE;

/// <summary>Auxiliary runtime quest counters, informant dialogue flags, and temporary dungeon placement state.</summary>
public class QuestRuntimeState
{
    private bool hasCompletedPalaceQuest;
    private byte ambushCountdown;
    private byte informantActiveFlag = QuestRules.NoQuestItem;
    private byte informantDialogueDaysByte;
    private ushort questAuxCounter;
    private string targetAreaName = string.Empty;
    private Vec2i lastPlacedFlatTile;
    private int? pendingDungeonIndex;

    /// <summary>Gets a writable reference to whether a completed Palace quest record is populated.</summary>
    public ref bool HasCompletedPalaceQuest => ref hasCompletedPalaceQuest;

    /// <summary>Gets a writable reference to the hourly ambush countdown counter.</summary>
    public ref byte AmbushCountdown => ref ambushCountdown;

    /// <summary>Gets a writable reference to the informant dialogue active flag (0 active, 0xFF inactive).</summary>
    public ref byte InformantActiveFlag => ref informantActiveFlag;

    /// <summary>Gets a writable reference to the informant days-left byte written during paid dialog.</summary>
    public ref byte InformantDialogueDaysByte => ref informantDialogueDaysByte;

    /// <summary>Gets a writable reference to the auxiliary quest counter reset on place cleanup.</summary>
    public ref ushort QuestAuxCounter => ref questAuxCounter;

    /// <summary>Gets a writable reference to the last expanded person/dungeon target area name.</summary>
    public ref string TargetAreaName => ref targetAreaName;

    /// <summary>Gets a writable reference to the last placed quest flat tile coordinate.</summary>
    public ref Vec2i LastPlacedFlatTile => ref lastPlacedFlatTile;

    /// <summary>Gets a writable reference to the pending procedural dungeon index reserved before acceptance.</summary>
    public ref int? PendingDungeonIndex => ref pendingDungeonIndex;

    /// <summary>Resets all auxiliary quest runtime flags and counters to initial values.</summary>
    public void Reset()
    {
        hasCompletedPalaceQuest = false;
        ambushCountdown = 0;
        informantActiveFlag = QuestRules.NoQuestItem;
        informantDialogueDaysByte = 0;
        questAuxCounter = 0;
        targetAreaName = string.Empty;
        lastPlacedFlatTile = default;
        pendingDungeonIndex = null;
    }
}
