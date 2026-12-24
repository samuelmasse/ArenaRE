namespace ArenaRE;

/// <summary>Active modal overlay displayed on top of 3D gameplay in <see cref="LevelPlayState"/>.</summary>
public enum ActivePlayModal
{
    /// <summary>No modal overlay active.</summary>
    None = 0,

    /// <summary>Classic <c>OP.IMG</c> options and volume menu.</summary>
    Options = 1,

    /// <summary>Camp and rest duration selector.</summary>
    CampRest = 2,

    /// <summary>Floor corpse or treasure pile loot window.</summary>
    LootWindow = 3,

    /// <summary>HUD corner spell selection bar-list.</summary>
    SpellPicker = 4,

    /// <summary>Location, date, carry weight, and health status popup.</summary>
    StatusDetail = 5,

    /// <summary>Player death notice leading to the defeat sequence.</summary>
    DeathScreen = 6,

    /// <summary>HUD corner usable potion or item picker bar-list.</summary>
    UseItemPicker = 7,

    /// <summary>Inline riddle text-entry prompt over the 3D viewport.</summary>
    RiddlePrompt = 8,

    /// <summary>Exit confirmation dialog over the options menu.</summary>
    QuitConfirm = 9,

    /// <summary>Live numeric camp/rest hours prompt (1..24).</summary>
    CampHoursPrompt = 10,

    /// <summary>Blocking marble message box with classic pixel dissolve IN/OUT.</summary>
    MessageBox = 11,

    /// <summary>Stacked Yes/No Main Quest audience prompt.</summary>
    MainQuestPrompt = 12,

    /// <summary>Stacked Yes/No confirmation when requested tavern rest hours exceed remaining room hours.</summary>
    CampRoomHoursConfirm = 13,
}
