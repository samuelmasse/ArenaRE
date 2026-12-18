namespace ArenaRE;

/// <summary>Playthrough-scoped Main Quest, Artifact Quest, Palace Quest, and Tavern Errand state container.</summary>
[World]
public class WorldQuests
{
    /// <summary>Total number of Staff of Chaos pieces to recover before the Imperial Palace finale (8).</summary>
    public const int TotalStaffPieces = QuestRules.TotalStaffPieces;

    /// <summary>Staff stage sentinel indicating Jagar Tharn has been defeated and the game is won (9).</summary>
    public const byte GameCompletedStageSentinel = QuestRules.GameCompletedStageSentinel;

    private readonly QuestSlotTables slots = new();
    private readonly QuestRuntimeState runtime = new();
    private MainQuestState mainQuest;
    private ArtifactQuestState artifactQuest;
    private int staffPiecesCollected;
    private byte staffPieceMask;
    private bool escapedStartDungeon;
    private bool gameCompleted;

    /// <summary>Gets the Palace quest, Tavern errand, failed history, face, and talk queue tables.</summary>
    public QuestSlotTables Slots => slots;

    /// <summary>Gets the auxiliary runtime quest flags, ambush timer, and pending placement state.</summary>
    public QuestRuntimeState Runtime => runtime;

    /// <summary>Gets the bitmask of recovered Staff of Chaos dungeon pieces (bits 0..7).</summary>
    public byte StaffPieceMask => staffPieceMask;

    /// <summary>Gets or sets how many Staff of Chaos pieces (0..8) have been recovered.</summary>
    public int StaffPiecesCollected
    {
        get => staffPiecesCollected;
        set
        {
            var clamped = Math.Clamp(value, 0, TotalStaffPieces);
            staffPiecesCollected = clamped;

            if (!gameCompleted)
                mainQuest.Stage = (byte)clamped;
        }
    }

    /// <summary>Gets or sets whether Jagar Tharn has been defeated and the game won.</summary>
    public bool GameCompleted
    {
        get => gameCompleted;
        set
        {
            gameCompleted = value;

            if (value)
                mainQuest.Stage = GameCompletedStageSentinel;
            else if (mainQuest.Stage >= GameCompletedStageSentinel)
                mainQuest.Stage = (byte)staffPiecesCollected;
        }
    }

    /// <summary>Gets a writable reference to whether the player has escaped the Imperial Dungeons.</summary>
    public ref bool EscapedStartDungeon => ref escapedStartDungeon;

    /// <summary>Gets a mutable reference to the 11-byte Staff of Chaos Main Quest state block.</summary>
    public ref MainQuestState MainQuest => ref mainQuest;

    /// <summary>Gets a mutable reference to the 19-byte Artifact Quest chain state block.</summary>
    public ref ArtifactQuestState ArtifactQuest => ref artifactQuest;

    /// <summary>Initializes a new playthrough quest state tracker.</summary>
    public WorldQuests() => Reset();

    /// <summary>Resets all quest progress, slots, failed history, active faces, and queues for a new playthrough.</summary>
    public void Reset()
    {
        slots.Reset();
        runtime.Reset();
        mainQuest = default;
        artifactQuest = new()
        {
            Primary = new() { Local = ArtifactQuestState.UnsetByte, Province = ArtifactQuestState.UnsetByte },
            Second = new() { Local = ArtifactQuestState.UnsetByte, Province = ArtifactQuestState.UnsetByte },
        };
        staffPiecesCollected = 0;
        staffPieceMask = 0;
        escapedStartDungeon = false;
        gameCompleted = false;
    }

    /// <summary>Marks Staff of Chaos piece <paramref name="pieceIndex"/> (0..7) as collected.</summary>
    public bool CollectStaffPiece(int pieceIndex)
    {
        if ((uint)pieceIndex >= TotalStaffPieces)
            return false;

        var bit = (byte)(1 << pieceIndex);

        if ((staffPieceMask & bit) != 0)
            return false;

        staffPieceMask |= bit;
        staffPiecesCollected++;

        if (!gameCompleted && mainQuest.Stage < staffPiecesCollected)
            mainQuest.Stage = (byte)staffPiecesCollected;

        return true;
    }

    /// <summary>Records completion of a Staff piece stage during <see cref="WorldMainQuestFlow.CompleteStaffPiece(bool)"/>.</summary>
    internal void ApplyStaffPieceCompleted(byte oldPieces)
    {
        staffPieceMask |= (byte)(1 << oldPieces);
        staffPiecesCollected = Math.Min(TotalStaffPieces, Math.Max(staffPiecesCollected + 1, mainQuest.Stage));
    }

    /// <summary>Marks the endgame victory state across main quest stage, mask, and completion flag.</summary>
    internal void ApplyGameCompleted()
    {
        mainQuest.Stage = GameCompletedStageSentinel;
        mainQuest.Active = false;
        gameCompleted = true;
        staffPiecesCollected = TotalStaffPieces;
        staffPieceMask = 0xFF;
    }

    /// <summary>Returns the next uncollected Staff of Chaos piece index (0..7), or 8 when ready for Imperial Palace.</summary>
    public int GetNextMainQuestStage()
    {
        for (var i = 0; i < TotalStaffPieces; i++)
        {
            if ((staffPieceMask & (1 << i)) == 0)
                return i;
        }

        return TotalStaffPieces;
    }

    /// <summary>Ticks down active timed sidequests by <paramref name="hours"/> game hours.</summary>
    public void AdvanceHours(int hours) => slots.AdvanceHours(hours);

    /// <summary>Marks the current stage's Ria Silmane dream as shown.</summary>
    public void MarkDreamShown() => mainQuest.DreamShown = true;

    /// <summary>Updates Main Quest interior-leave flags when exiting the contact's city.</summary>
    public void OnLeaveMainQuestCity()
    {
        if (!mainQuest.Active)
            return;

        mainQuest.PiecePickedUp = true;

        if (mainQuest.Accepted)
            mainQuest.Ready = true;
    }

    /// <summary>Records recovery of the Part 1 clue item and returns the pickup BSA text ID.</summary>
    public ushort PickupMainQuestClueItem()
    {
        var stage = Math.Clamp((int)mainQuest.Stage, 0, TotalStaffPieces - 1);
        mainQuest.ClueRecovered = true;
        mainQuest.ClueItemCarried = true;
        mainQuest.Spoken = false;
        return MainQuestCatalog.GetStaffCluePickupTextId(stage);
    }

    /// <summary>Evaluates the Imperial Palace entry gate based on Staff pieces collected.</summary>
    public EmperorPalaceGateOutcome EvaluateEmperorPalaceGate()
    {
        if (mainQuest.Stage >= GameCompletedStageSentinel || gameCompleted)
            return EmperorPalaceGateOutcome.PostVictory;

        if (mainQuest.Stage >= TotalStaffPieces || staffPiecesCollected >= TotalStaffPieces)
            return EmperorPalaceGateOutcome.BeginAudience;

        return EmperorPalaceGateOutcome.Busy;
    }
}
