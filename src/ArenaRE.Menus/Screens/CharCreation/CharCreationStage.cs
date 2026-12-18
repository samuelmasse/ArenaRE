namespace ArenaRE;

/// <summary>Stages of the classic New Character Creation wizard.</summary>
public enum CharCreationStage
{
    /// <summary>Choose between generating a class via the 10-question quiz or picking from the 18-class list.</summary>
    ChooseMode,
    /// <summary>10-question archetype quiz on <c>STARTGAM.MNU</c> with animated scroll roller and figure movies.</summary>
    Quiz,
    /// <summary>Direct 18-class scrollable list window on <c>POPUP2.IMG</c>.</summary>
    SelectClass,
    /// <summary>Parchment character name entry prompt.</summary>
    EnterName,
    /// <summary>Male / Female selection stacked parchment menu.</summary>
    SelectGender,
    /// <summary>Tamriel province homeland map with unroll animation and province selection.</summary>
    SelectProvince,
    /// <summary>4-step province acceptance bio, racial lore, class traits, and blessing.</summary>
    RaceBio,
    /// <summary>Character sheet stat rolling, bonus-point allocation/undo, inline rename, and Keep/Reroll prompt.</summary>
    AllocateStats,
    /// <summary>10-face portrait carousel and final confirmation.</summary>
    SelectPortrait,
}
