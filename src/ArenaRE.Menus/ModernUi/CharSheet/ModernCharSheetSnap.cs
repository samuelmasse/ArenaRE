namespace ArenaRE;

/// <summary>Cached per-frame display snapshot for <see cref="ModernCharSheetData"/>.</summary>
internal struct ModernCharSheetSnap
{
    public CharSheetState? Sheet;
    public ModernCharSheetTab ActiveTab;
    public Texture2D? PaperdollTex;
    public string Name;
    public string RaceClass;
    public string LevelLine;
    public string HpText;
    public string FatigueText;
    public string SpText;
    public string GoldText;
    public string XpText;
    public string WeightText;
    public string ModLine1;
    public string ModLine2;
    public string FeedbackText;
    public string ModalText;
    public string QuestSummary;
    public int SelectedAttr;
    public int VisibleRowCount;
    public int SelectedSlot;
    public int ScrollOffset;
    public bool IsGamepadActive;
    public bool InLevelUpMode;
    public bool CanCastSpells;
    public bool HasModal;
    public bool IsConfirmModal;

    public static ModernCharSheetSnap CreateEmpty() => new()
    {
        Name = string.Empty,
        RaceClass = string.Empty,
        LevelLine = string.Empty,
        HpText = string.Empty,
        FatigueText = string.Empty,
        SpText = string.Empty,
        GoldText = string.Empty,
        XpText = string.Empty,
        WeightText = string.Empty,
        ModLine1 = string.Empty,
        ModLine2 = string.Empty,
        FeedbackText = string.Empty,
        ModalText = string.Empty,
        QuestSummary = string.Empty,
    };
}
