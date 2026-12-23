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
    /// <summary>Display current player tile coordinates on the HUD banner.</summary>
    ShowCoords = 15,
    /// <summary>Increase classic frame delay (slower game speed).</summary>
    FrameDelaySlower = 16,
    /// <summary>Decrease classic frame delay (faster game speed).</summary>
    FrameDelayFaster = 17,
    /// <summary>Cycle F3 hurt-display mode.</summary>
    CycleHurtMode = 18,
    /// <summary>Toggle F4 pixel detail flag.</summary>
    ToggleF4Mode = 19,
    /// <summary>Cancel armed spell/pilfer mode and inspect outdoor building sign under a classic viewport right-click.</summary>
    InspectViewport = 20,
    /// <summary>Inspect the actor, loot pile, building, door, or flat under the Modern UI center crosshair.</summary>
    ModernInspect = 21,
    /// <summary>Draw or sheathe the equipped weapon.</summary>
    ToggleWeapon = 22,
}
