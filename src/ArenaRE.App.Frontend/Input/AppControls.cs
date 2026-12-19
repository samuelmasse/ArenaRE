namespace ArenaRE;

/// <summary>Registers all ArenaRE input contexts, classic keyboard bindings, and cached shortcut labels.</summary>
[App]
public class AppControls(RootInputActions actions, RootInputPrompts prompts)
{
    private static readonly InputActionId PerfOverlayId = new("Engine", "PerfOverlay");
    private static readonly InputActionId FullscreenId = new("Engine", "ToggleFullscreen");
    private static readonly InputActionId VSyncId = new("Engine", "ToggleVSync");

    private readonly InputContext[] contexts = DefineContexts(actions);
    private readonly DigitalAction[] digitals = DefineDigitals(actions);
    private readonly AxisAction[] axes = DefineAxes(actions);
    private readonly Vector2Action[] vectors = DefineVectors(actions);
    private readonly Dictionary<(InputActionId, string), string> promptCache = [];
    private CacheState cache = new() { Revision = -1, Footer = "" };

    /// <summary>Gets the underlying root input action registry.</summary>
    public RootInputActions Actions => actions;

    /// <summary>Gets the active 3D gameplay context.</summary>
    public InputContext GameplayContext => contexts[0];
    /// <summary>Gets the classic Automap context.</summary>
    public InputContext AutomapContext => contexts[1];
    /// <summary>Gets the classic screen and in-game modal menu context.</summary>
    public InputContext MenuContext => contexts[2];
    /// <summary>Gets the global overlay hotkey context.</summary>
    public InputContext OverlayContext => contexts[3];
    /// <summary>Gets the Display &amp; Rendering Settings modal context.</summary>
    public InputContext OverlayModalContext => contexts[4];

    /// <summary>Gets the gameplay strafe modifier hold action.</summary>
    public DigitalAction StrafeOn => digitals[0];
    /// <summary>Gets the gameplay run / Shift modifier hold action.</summary>
    public DigitalAction RunModifier => digitals[1];
    /// <summary>Gets the gameplay jump action.</summary>
    public DigitalAction Jump => digitals[2];
    /// <summary>Gets the gameplay keyboard interact action.</summary>
    public DigitalAction Interact => digitals[3];
    /// <summary>Gets the gameplay options menu action.</summary>
    public DigitalAction OptionsMenu => digitals[4];
    /// <summary>Gets the draw/sheathe weapon action.</summary>
    public DigitalAction ToggleWeapon => digitals[5];
    /// <summary>Gets the cast spell action.</summary>
    public DigitalAction CastSpell => digitals[6];
    /// <summary>Gets the recast last spell action.</summary>
    public DigitalAction RecastLastSpell => digitals[7];
    /// <summary>Gets the open automap action.</summary>
    public DigitalAction Automap => digitals[8];
    /// <summary>Gets the open world travel map action.</summary>
    public DigitalAction WorldMap => digitals[9];
    /// <summary>Gets the pilfer/steal action.</summary>
    public DigitalAction Pilfer => digitals[10];
    /// <summary>Gets the status summary popup action.</summary>
    public DigitalAction StatusBox => digitals[11];
    /// <summary>Gets the use item popup action.</summary>
    public DigitalAction UseItem => digitals[12];
    /// <summary>Gets the open character sheet action.</summary>
    public DigitalAction CharacterSheet => digitals[13];
    /// <summary>Gets the cycle classic 3D detail preset action.</summary>
    public DigitalAction DetailCycle => digitals[14];
    /// <summary>Gets the cycle hurt/damage flash mode action.</summary>
    public DigitalAction CycleHurtMode => digitals[15];
    /// <summary>Gets the F4 classic pixel-mode toggle action.</summary>
    public DigitalAction ToggleF4Mode => digitals[16];
    /// <summary>Gets the toggle compass HUD action.</summary>
    public DigitalAction ToggleCompass => digitals[17];
    /// <summary>Gets the open logbook action.</summary>
    public DigitalAction Logbook => digitals[18];
    /// <summary>Gets the camp/rest action.</summary>
    public DigitalAction CampRest => digitals[19];
    /// <summary>Gets the NPC talk action.</summary>
    public DigitalAction Talk => digitals[20];

    /// <summary>Gets the automap recenter action.</summary>
    public DigitalAction AutomapCenter => digitals[21];
    /// <summary>Gets the automap new note action.</summary>
    public DigitalAction AutomapAddNote => digitals[22];
    /// <summary>Gets the automap close action.</summary>
    public DigitalAction AutomapClose => digitals[23];

    /// <summary>Gets the classic menu confirm (Enter) action.</summary>
    public DigitalAction MenuConfirm => digitals[24];
    /// <summary>Gets the classic menu advance / continue (Space) action.</summary>
    public DigitalAction MenuAdvance => digitals[25];
    /// <summary>Gets the classic menu cancel / back (Escape) action.</summary>
    public DigitalAction MenuCancel => digitals[26];
    /// <summary>Gets the list jump-to-start (Home) action.</summary>
    public DigitalAction MenuHome => digitals[27];
    /// <summary>Gets the list jump-to-end (End) action.</summary>
    public DigitalAction MenuEnd => digitals[28];
    /// <summary>Gets the dialog explicit Yes action.</summary>
    public DigitalAction MenuYes => digitals[29];
    /// <summary>Gets the dialog explicit No action.</summary>
    public DigitalAction MenuNo => digitals[30];
    /// <summary>Gets the character-sheet toggle / alternate button action (Tab).</summary>
    public DigitalAction MenuTab => digitals[31];
    /// <summary>Gets the logbook close / leave action (L).</summary>
    public DigitalAction MenuCloseLogbook => digitals[32];
    /// <summary>Gets the rescan / camp-interrupt / reroll action (R).</summary>
    public DigitalAction MenuRescan => digitals[33];
    /// <summary>Gets the travel-map Find / portrait-cycle action (F).</summary>
    public DigitalAction MenuFind => digitals[34];
    /// <summary>Gets the travel-map Travel action (T).</summary>
    public DigitalAction MenuTravel => digitals[35];

    /// <summary>Gets the global Classic/Modern renderer toggle action.</summary>
    public DigitalAction ToggleRenderer => digitals[36];
    /// <summary>Gets the global Classic/Modern UI toggle action.</summary>
    public DigitalAction ToggleUiMode => digitals[37];
    /// <summary>Gets the global General MIDI / OPL2 music backend toggle action.</summary>
    public DigitalAction ToggleMusicBackend => digitals[38];
    /// <summary>Gets the global Display &amp; Rendering Settings modal toggle action.</summary>
    public DigitalAction ToggleDisplaySettings => digitals[39];
    /// <summary>Gets the Display Settings modal Escape close action.</summary>
    public DigitalAction CloseModal => digitals[40];
    /// <summary>Gets the Display Settings fine-step Shift modifier hold action.</summary>
    public DigitalAction FineStep => digitals[41];

    /// <summary>Gets the gameplay forward/backward movement axis.</summary>
    public AxisAction MoveForward => axes[0];
    /// <summary>Gets the gameplay left/right turn (or strafe with StrafeOn) axis.</summary>
    public AxisAction Turn => axes[1];
    /// <summary>Gets the gameplay 3D detail-distance adjustment axis.</summary>
    public AxisAction DetailLevel => axes[2];
    /// <summary>Gets the classic menu PageUp/PageDown axis.</summary>
    public AxisAction MenuPage => axes[3];
    /// <summary>Gets the classic menu Minus/Plus value adjustment axis.</summary>
    public AxisAction MenuAdjust => axes[4];

    /// <summary>Gets the automap 2D pan vector.</summary>
    public Vector2Action AutomapPan => vectors[0];
    /// <summary>Gets the classic menu 2D navigation vector.</summary>
    public Vector2Action MenuNavigate => vectors[1];

    /// <summary>Formats the active key label for <paramref name="id"/> without per-frame allocations.</summary>
    public string FormatPrompt(InputActionId id, string fallback)
    {
        EnsureCacheCurrent();
        var key = (id, fallback);

        if (promptCache.TryGetValue(key, out var cached))
            return cached;

        var raw = prompts.FormatPrimary(id);
        var text = raw.Length > 0 ? raw : fallback;
        promptCache[key] = text;
        return text;
    }

    /// <summary>Formats the Display &amp; Rendering Settings shortcut footer bar using live bindings.</summary>
    public string FormatOverlayFooter()
    {
        EnsureCacheCurrent();
        return cache.Footer;
    }

    private void EnsureCacheCurrent()
    {
        var rev = actions.Revision;

        if (rev == cache.Revision)
            return;

        cache.Revision = rev;
        promptCache.Clear();
        var f5 = ResolvePrompt(ToggleRenderer.Id, "F5");
        var f6 = ResolvePrompt(ToggleUiMode.Id, "F6");
        var f7 = ResolvePrompt(ToggleMusicBackend.Id, "F7");
        var f9 = ResolvePrompt(PerfOverlayId, "F9");
        var f10 = ResolvePrompt(ToggleDisplaySettings.Id, "F10");
        var f11 = ResolvePrompt(FullscreenId, "F11");
        var f12 = ResolvePrompt(VSyncId, "F12");
        cache.Footer = $"{f5} Renderer  ·  {f6} UI  ·  {f7} Music  ·  {f9} Perf"
            + $"  ·  {f10} Settings  ·  {f11} Fullscreen  ·  {f12} VSync";
    }

    private string ResolvePrompt(InputActionId id, string fallback)
    {
        var raw = prompts.FormatPrimary(id);
        return raw.Length > 0 ? raw : fallback;
    }

    private static InputContext[] DefineContexts(RootInputActions actions) =>
    [
        actions.DefineContext("Gameplay", InputPriority.Gameplay, InputBlockPolicy.PassThrough, false),
        actions.DefineContext("Automap", InputPriority.ActiveTool, InputBlockPolicy.PassThrough, false),
        actions.DefineContext("Menu", InputPriority.PauseMenu, InputBlockPolicy.PassThrough, false),
        actions.DefineContext("Overlay", InputPriority.Modal - 10, InputBlockPolicy.PassThrough, true),
        actions.DefineContext("OverlayModal", InputPriority.Modal, InputBlockPolicy.PassThrough, false),
    ];

    private static DigitalAction[] DefineDigitals(RootInputActions actions)
    {
        var hold = InputActionOptions.DefaultHold;
        var exact = InputActionOptions.DefaultDigital;
        const int any = InputPlayerRouting.AnyPlayer;

        return
        [
            actions.DefineDigital("Gameplay", "StrafeOn", "Strafe Modifier Hold", "Gameplay", any, hold,
                InputBinding.Modifier(InputModifierMask.Control)),
            actions.DefineDigital("Gameplay", "RunModifier", "Run / Running Jump Hold", "Gameplay", any, hold,
                InputBinding.Modifier(InputModifierMask.Shift)),
            actions.DefineDigital("Gameplay", "Jump", "Jump", "Gameplay", any, hold, InputBinding.Key(Keys.J)),
            actions.DefineDigital("Gameplay", "Interact", "Interact / Activate", "Gameplay", any, hold, InputBinding.Key(Keys.Space)),
            actions.DefineDigital("Gameplay", "OptionsMenu", "Open Options Menu", "Gameplay", any, hold, InputBinding.Key(Keys.Escape)),
            actions.DefineDigital("Gameplay", "ToggleWeapon", "Draw / Sheathe Weapon", "Gameplay", any, hold, InputBinding.Key(Keys.A)),
            actions.DefineDigital("Gameplay", "CastSpell", "Cast Spell", "Gameplay", any, exact, InputBinding.Key(Keys.C)),
            actions.DefineDigital("Gameplay", "RecastLastSpell", "Recast Last Spell", "Gameplay", any, exact,
                InputBinding.Key(Keys.C, InputModifierMask.Shift)),
            actions.DefineDigital("Gameplay", "Automap", "Open Automap", "Gameplay", any, exact, InputBinding.Key(Keys.M)),
            actions.DefineDigital("Gameplay", "WorldMap", "Open World Map", "Gameplay", any, exact,
                InputBinding.Key(Keys.W), InputBinding.Key(Keys.M, InputModifierMask.Shift)),
            actions.DefineDigital("Gameplay", "Pilfer", "Pilfer / Steal", "Gameplay", any, hold, InputBinding.Key(Keys.P)),
            actions.DefineDigital("Gameplay", "StatusBox", "Show Status", "Gameplay", any, hold, InputBinding.Key(Keys.S)),
            actions.DefineDigital("Gameplay", "UseItem", "Use Item", "Gameplay", any, hold, InputBinding.Key(Keys.U)),
            actions.DefineDigital("Gameplay", "CharacterSheet", "Character Sheet", "Gameplay", any, hold, InputBinding.Key(Keys.F1)),
            actions.DefineDigital("Gameplay", "DetailCycle", "Cycle 3D Detail", "Gameplay", any, hold, InputBinding.Key(Keys.F2)),
            actions.DefineDigital("Gameplay", "CycleHurtMode", "Cycle Hurt Feedback Mode", "Gameplay", any, hold,
                InputBinding.Key(Keys.F3)),
            actions.DefineDigital("Gameplay", "ToggleF4Mode", "Toggle Classic Pixel Mode", "Gameplay", any, hold,
                InputBinding.Key(Keys.F4)),
            actions.DefineDigital("Gameplay", "ToggleCompass", "Toggle Compass HUD", "Gameplay", any, hold, InputBinding.Key(Keys.F8)),
            actions.DefineDigital("Gameplay", "Logbook", "Open Logbook", "Gameplay", any, hold, InputBinding.Key(Keys.L)),
            actions.DefineDigital("Gameplay", "CampRest", "Camp / Rest", "Gameplay", any, hold, InputBinding.Key(Keys.R)),
            actions.DefineDigital("Gameplay", "Talk", "Talk to NPC", "Gameplay", any, hold, InputBinding.Key(Keys.T)),

            actions.DefineDigital("Automap", "Center", "Center Automap", InputBinding.Key(Keys.C)),
            actions.DefineDigital("Automap", "AddNote", "Add Automap Note", InputBinding.Key(Keys.N)),
            actions.DefineDigital("Automap", "Close", "Close Automap", InputBinding.Key(Keys.Escape), InputBinding.Key(Keys.M)),

            actions.DefineDigital("Menu", "Confirm", "Confirm / Select", InputBinding.Key(Keys.Enter), InputBinding.Key(Keys.KeypadEnter)),
            actions.DefineDigital("Menu", "Advance", "Continue / Next Page", InputBinding.Key(Keys.Space)),
            actions.DefineDigital("Menu", "Cancel", "Cancel / Back", InputBinding.Key(Keys.Escape)),
            actions.DefineDigital("Menu", "Home", "Jump to First Item", InputBinding.Key(Keys.Home)),
            actions.DefineDigital("Menu", "End", "Jump to Last Item", InputBinding.Key(Keys.End)),
            actions.DefineDigital("Menu", "Yes", "Confirm Yes", InputBinding.Key(Keys.Y)),
            actions.DefineDigital("Menu", "No", "Confirm No", InputBinding.Key(Keys.N)),
            actions.DefineDigital("Menu", "Tab", "Close Character Sheet / Alternate", InputBinding.Key(Keys.Tab)),
            actions.DefineDigital("Menu", "CloseLogbook", "Close Logbook / Leave", InputBinding.Key(Keys.L)),
            actions.DefineDigital("Menu", "Rescan", "Rescan / Rest Interrupt / Reroll", InputBinding.Key(Keys.R)),
            actions.DefineDigital("Menu", "Find", "Travel Map Find / Portrait Next", InputBinding.Key(Keys.F)),
            actions.DefineDigital("Menu", "Travel", "Travel Map Go", InputBinding.Key(Keys.T)),

            actions.DefineDigital("Overlay", "ToggleRenderer", "Toggle Classic / Modern Renderer", InputBinding.Key(Keys.F5)),
            actions.DefineDigital("Overlay", "ToggleUiMode", "Toggle Classic / Modern UI", InputBinding.Key(Keys.F6)),
            actions.DefineDigital("Overlay", "ToggleMusicBackend", "Toggle MIDI / OPL2 Music", InputBinding.Key(Keys.F7)),
            actions.DefineDigital("Overlay", "ToggleDisplaySettings", "Open Display & Rendering Settings", InputBinding.Key(Keys.F10)),

            actions.DefineDigital("OverlayModal", "CloseModal", "Close Display Settings", InputBinding.Key(Keys.Escape)),
            actions.DefineDigital("OverlayModal", "FineStep", "Step FPS Cap by 10", "OverlayModal", any, hold,
                InputBinding.Modifier(InputModifierMask.Shift)),
        ];
    }

    private static AxisAction[] DefineAxes(RootInputActions actions) =>
    [
        actions.DefineAxis("Gameplay", "MoveForward", "Move Forward / Backward",
            InputBinding.Axis(Keys.Down, Keys.Up), InputBinding.Axis(Keys.Keypad2, Keys.Keypad8))
            .WithLabels("backward", "forward"),
        actions.DefineAxis("Gameplay", "Turn", "Turn Left / Right (Hold StrafeOn to Strafe)",
            InputBinding.Axis(Keys.Left, Keys.Right), InputBinding.Axis(Keys.Keypad4, Keys.Keypad6))
            .WithLabels("left", "right"),
        actions.DefineAxis("Gameplay", "DetailLevel", "Adjust 3D View Distance",
            InputBinding.Axis(Keys.Minus, Keys.Equal), InputBinding.Axis(Keys.KeypadSubtract, Keys.KeypadAdd))
            .WithLabels("lower", "higher"),
        actions.DefineAxis("Menu", "Page", "Scroll Page Up / Down",
            InputBinding.Axis(Keys.PageUp, Keys.PageDown))
            .WithLabels("previous", "next"),
        actions.DefineAxis("Menu", "Adjust", "Adjust Value Down / Up",
            InputBinding.Axis(Keys.Minus, Keys.Equal), InputBinding.Axis(Keys.KeypadSubtract, Keys.KeypadAdd))
            .WithLabels("decrease", "increase"),
    ];

    private static Vector2Action[] DefineVectors(RootInputActions actions) =>
    [
        actions.DefineVector2("Automap", "Pan", "Pan Automap", InputBinding.Arrows(), InputBinding.Wasd()),
        actions.DefineVector2("Menu", "Navigate", "Navigate Menu", InputBinding.Arrows()),
    ];

    private struct CacheState
    {
        public long Revision;
        public string Footer;
    }
}
