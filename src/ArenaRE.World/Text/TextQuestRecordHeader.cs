namespace ArenaRE;

/// <summary>Quest record header fields: monster seed word, flags, sub-value, timestamps, gold awards, and remaining days.</summary>
public class TextQuestRecordHeader
{
    private uint recordWord0;
    private ushort flags;
    private ushort subValue;
    private uint startMinutes;
    private uint deadlineMinutes;
    private uint rewardGold;
    private ushort bonusGold;
    private int? daysLeft;

    /// <summary>Gets a reference to quest record word 0 used as monster name seed.</summary>
    public ref uint RecordWord0 => ref recordWord0;
    /// <summary>Gets a reference to quest record flags (goal kind, stage, and quest kind bits).</summary>
    public ref ushort Flags => ref flags;
    /// <summary>Gets a reference to quest record sub-value word.</summary>
    public ref ushort SubValue => ref subValue;
    /// <summary>Gets a reference to quest start timestamp in total Tamriel minutes.</summary>
    public ref uint StartMinutes => ref startMinutes;
    /// <summary>Gets a reference to quest deadline timestamp in total Tamriel minutes.</summary>
    public ref uint DeadlineMinutes => ref deadlineMinutes;
    /// <summary>Gets a reference to the primary quest gold reward.</summary>
    public ref uint RewardGold => ref rewardGold;
    /// <summary>Gets a reference to the quest bonus gold award.</summary>
    public ref ushort BonusGold => ref bonusGold;
    /// <summary>Gets a reference to an explicit remaining or allowed quest days override.</summary>
    public ref int? DaysLeft => ref daysLeft;
}
