namespace ArenaRE;

/// <summary>High-level UI overlay or gameplay action triggered by HUD buttons, mouse right-clicks, or classic hotkeys.</summary>
public enum LevelUiAction
{
    /// <summary>No UI or hotkey action triggered this tick.</summary>
    None = 0,
    /// <summary>Open character sheet or resolve pending self-touch cast.</summary>
    CharacterSheet = 1,
    /// <summary>Open the 2D local automap.</summary>
    Automap = 2,
    /// <summary>Open the camp and rest modal.</summary>
    CampRest = 3,
    /// <summary>Open the status detail modal.</summary>
    StatusBox = 4,
    /// <summary>Open the HUD spellbook picker.</summary>
    CastSpell = 5,
    /// <summary>Open the player logbook.</summary>
    Logbook = 6,
    /// <summary>Open the usable item picker.</summary>
    UseItem = 7,
    /// <summary>Open the options menu.</summary>
    OptionsMenu = 8,
    /// <summary>Open the Tamriel world and travel map.</summary>
    WorldMap = 9,
    /// <summary>Execute a directional melee weapon swing from right-button drag.</summary>
    AttackSwing = 10,
    /// <summary>Toggle top compass visibility.</summary>
    ToggleCompass = 11,
    /// <summary>Toggle General MIDI vs YM3812 OPL2 FM music backend.</summary>
    ToggleMusicBackend = 12,
    /// <summary>Arm pilfering and lockpicking mode.</summary>
    Pilfer = 13,
    /// <summary>Immediately recast the last cast spell slot.</summary>
    RecastLastSpell = 14,
    /// <summary>Cycle 3D detail rings and display player tile coordinates.</summary>
    DetailCycle = 15,
    /// <summary>Decrease 3D detail ring radius.</summary>
    DetailDecrease = 16,
    /// <summary>Increase 3D detail ring radius.</summary>
    DetailIncrease = 17,
    /// <summary>Cycle F3 hurt-display mode.</summary>
    CycleHurtMode = 18,
    /// <summary>Toggle F4 pixel detail flag.</summary>
    ToggleF4Mode = 19,
    /// <summary>Initiate dialogue with a nearby townsfolk NPC.</summary>
    Talk = 20,
    /// <summary>Display brief stat or button summary for a right-clicked HUD button.</summary>
    HudRightClickInfo = 21,
    /// <summary>Inspect the tile, doorway, loot pile, or actor under a 3D viewport right-click.</summary>
    InspectViewport = 22,
    /// <summary>Draw or sheathe the equipped weapon.</summary>
    ToggleWeapon = 23,
}
