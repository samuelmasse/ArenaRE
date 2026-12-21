namespace ArenaRE;

/// <summary>Identifies a mounted base or floating overlay Modern UI screen inside <see cref="AppModernUiHost"/>.</summary>
public enum ModernScreenKind
{
    /// <summary>No Modern UI view mounted on this layer.</summary>
    None = 0,
    /// <summary>Live 3D gameplay HUD and hold-Tab radial Quick Menu.</summary>
    GameplayHud = 1,
    /// <summary>Unified Parchment Scroll (Automap, Travel Map, Logbook).</summary>
    ParchmentScroll = 2,
    /// <summary>Three-column Character Sheet, Paperdoll, and Equipment/Spells/Quests.</summary>
    CharSheet = 3,
    /// <summary>Floating bottom-docked NPC Dialogue overlay.</summary>
    NpcTalk = 4,
    /// <summary>Ornate City Shop, Tavern, Temple, Mages Guild, or Palace screen.</summary>
    Shop = 5,
    /// <summary>Escape / Pause Options and Quit Confirmation overlay.</summary>
    EscapeMenu = 6,
    /// <summary>Save / Load Game screen.</summary>
    SaveLoad = 7,
    /// <summary>Compact Camp Options, Rest Hours, and Status Detail modal.</summary>
    CampStatus = 8,
    /// <summary>Gameplay Spell Picker, Use Item, Loot, MessageBox, Riddle, and Palace dialogs.</summary>
    PlayModals = 9,
    /// <summary>Modern Controls rebinding settings overlay.</summary>
    Controls = 10,
    /// <summary>Modern Display &amp; Audio settings overlay.</summary>
    DisplayAudio = 11,
    /// <summary>Illuminated parchment scroll Title Menu.</summary>
    TitleMenu = 12,
    /// <summary>Character Creation wizard.</summary>
    CharGen = 13,
    /// <summary>Ria Silmane vision and Victory/Defeat cutscene subtitles.</summary>
    Cutscene = 14,
    /// <summary>Mages Guild Spellmaker parchment workbench.</summary>
    Spellmaker = 15,
}
