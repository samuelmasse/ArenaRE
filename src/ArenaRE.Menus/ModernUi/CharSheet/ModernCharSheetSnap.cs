namespace ArenaRE;

/// <summary>Cached per-frame display snapshot for <see cref="ModernCharSheetData"/>.</summary>
public struct ModernCharSheetSnap
{
    public SheetBindState Bind;
    public SheetModeState Mode;
    public SheetStatsText Stats;
    public SheetInfoText Info;

    public static ModernCharSheetSnap CreateEmpty() => new()
    {
        Stats = new()
        {
            Name = string.Empty,
            RaceClass = string.Empty,
            LevelLine = string.Empty,
            HpText = string.Empty,
            FatigueText = string.Empty,
            SpText = string.Empty,
            GoldText = string.Empty,
            XpText = string.Empty,
        },
        Info = new()
        {
            WeightText = string.Empty,
            ModLine1 = string.Empty,
            ModLine2 = string.Empty,
            FeedbackText = string.Empty,
            ModalText = string.Empty,
            QuestSummary = string.Empty,
        },
    };

    public struct SheetBindState
    {
        public CharSheetState? Sheet;
        public ModernCharSheetTab ActiveTab;
        public Texture2D? PaperdollTex;
        public int SelectedAttr;
        public ModernListScroll ListScroll;
        public bool IsGamepadActive;
    }

    public struct SheetModeState
    {
        public bool InLevelUpMode;
        public bool CanCastSpells;
        public bool HasModal;
        public bool IsConfirmModal;
    }

    public struct SheetStatsText
    {
        public string Name;
        public string RaceClass;
        public string LevelLine;
        public string HpText;
        public string FatigueText;
        public string SpText;
        public string GoldText;
        public string XpText;
    }

    public struct SheetInfoText
    {
        public string WeightText;
        public string ModLine1;
        public string ModLine2;
        public string FeedbackText;
        public string ModalText;
        public string QuestSummary;
    }
}
