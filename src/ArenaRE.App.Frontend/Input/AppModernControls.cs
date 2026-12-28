namespace ArenaRE;

/// <summary>
/// Registers independent Modern UI input contexts and KBM + Controller action bindings,
/// completely separate from Classic <see cref="AppControls"/> bindings in <c>Controls.toml</c>.
/// </summary>
[App]
public class AppModernControls(RootInputActions actions, RootInputPrompts prompts)
{
    private readonly InputContext[] contexts = DefineContexts(actions);
    private readonly DigitalAction[] digitals = DefineDigitals(actions);
    private readonly AxisAction[] axes = DefineAxes(actions);
    private readonly Vector2Action[] vectors = DefineVectors(actions);
    private readonly Dictionary<(InputActionId, bool, string), string> promptCache = [];
    private CacheState cache = new() { Revision = -1 };

    /// <summary>Gets the underlying root input action registry.</summary>
    public RootInputActions Actions => actions;

    /// <summary>Gets the Modern 3D first-person gameplay input context.</summary>
    public InputContext GameplayContext => contexts[0];
    /// <summary>Gets the Modern Automap scroll input context.</summary>
    public InputContext AutomapContext => contexts[1];
    /// <summary>Gets the Modern UI menu and modal input context.</summary>
    public InputContext MenuContext => contexts[2];

    /// <summary>Gets the Modern directional melee / bow attack action (<c>LMB</c> / <c>RT</c>).</summary>
    public DigitalAction Attack => digitals[0];
    /// <summary>Gets the Modern instant cast / recast active spell action (<c>RMB</c> / <c>LT</c>).</summary>
    public DigitalAction CastSpell => digitals[1];
    /// <summary>Gets the Modern spell picker action (<c>C</c>, <c>Q</c> / <c>RB</c>).</summary>
    public DigitalAction SpellPicker => digitals[2];
    /// <summary>Gets the Modern context-sensitive interact / talk / loot action (<c>E</c> / <c>A</c>).</summary>
    public DigitalAction Interact => digitals[3];
    /// <summary>Gets the Modern draw / sheathe weapon action (<c>R</c> / <c>X</c>).</summary>
    public DigitalAction DrawWeapon => digitals[4];
    /// <summary>Gets the Modern jump action (<c>Space</c> / <c>Y</c>).</summary>
    public DigitalAction Jump => digitals[5];
    /// <summary>Gets the Modern crosshair inspect / examine action (<c>F</c> / <c>R3</c>).</summary>
    public DigitalAction Inspect => digitals[6];
    /// <summary>Gets the Modern pilfer / lockpick action (<c>P</c> / <c>L3</c>).</summary>
    public DigitalAction Pilfer => digitals[7];
    /// <summary>Gets the Modern hold-to-open radial Quick Menu (<c>Tab</c> / <c>B</c>, <c>LB</c>).</summary>
    public DigitalAction QuickMenu => digitals[8];
    /// <summary>Gets the Modern Character Sheet / Inventory direct shortcut (<c>I</c>).</summary>
    public DigitalAction CharacterSheet => digitals[9];
    /// <summary>Gets the Modern Local Automap shortcut (<c>M</c> / <c>D-Pad Right</c>).</summary>
    public DigitalAction Automap => digitals[10];
    /// <summary>Gets the Modern World Travel Map shortcut (<c>Shift+M</c>).</summary>
    public DigitalAction WorldMap => digitals[11];
    /// <summary>Gets the Modern Quest Logbook / Journal shortcut (<c>J</c>, <c>L</c> / <c>D-Pad Up</c>).</summary>
    public DigitalAction Logbook => digitals[12];
    /// <summary>Gets the Modern unified Map &amp; Journal scroll shortcut (<c>View / Back</c>).</summary>
    public DigitalAction MapJournal => digitals[13];
    /// <summary>Gets the Modern Use Magic Item / Potion shortcut (<c>U</c> / <c>D-Pad Down</c>).</summary>
    public DigitalAction UseItem => digitals[14];
    /// <summary>Gets the Modern Camp / Rest shortcut (<c>T</c> / <c>D-Pad Left</c>).</summary>
    public DigitalAction CampRest => digitals[15];
    /// <summary>Gets the Modern Status summary shortcut (<c>K</c>).</summary>
    public DigitalAction StatusBox => digitals[16];
    /// <summary>Gets the Modern Escape / Pause Menu action (<c>Esc</c> / <c>Start</c>).</summary>
    public DigitalAction Pause => digitals[17];
    /// <summary>Gets the Modern toggle compass HUD shortcut (<c>F8</c>).</summary>
    public DigitalAction ToggleCompass => digitals[18];

    /// <summary>Gets the Modern Automap recenter action (<c>C</c> / <c>X</c>).</summary>
    public DigitalAction AutomapCenter => digitals[19];
    /// <summary>Gets the Modern Automap add-note action (<c>N</c> / <c>Y</c>).</summary>
    public DigitalAction AutomapAddNote => digitals[20];
    /// <summary>Gets the Modern Automap close action (<c>Esc</c>, <c>M</c> / <c>B</c>, <c>View</c>).</summary>
    public DigitalAction AutomapClose => digitals[21];

    /// <summary>Gets the Modern Menu confirm / accept action (<c>Enter</c> / <c>A</c>).</summary>
    public DigitalAction MenuConfirm => digitals[22];
    /// <summary>Gets the Modern Menu back / cancel action (<c>Esc</c> / <c>B</c>).</summary>
    public DigitalAction MenuCancel => digitals[23];
    /// <summary>Gets the Modern Menu secondary action (<c>X</c>).</summary>
    public DigitalAction MenuSecondary => digitals[24];
    /// <summary>Gets the Modern Menu tertiary action (<c>Y</c>).</summary>
    public DigitalAction MenuTertiary => digitals[25];
    /// <summary>Gets the Modern Menu previous major tab action (<c>Q</c> / <c>LB</c>).</summary>
    public DigitalAction MenuTabPrev => digitals[26];
    /// <summary>Gets the Modern Menu next major tab action (<c>E</c> / <c>RB</c>).</summary>
    public DigitalAction MenuTabNext => digitals[27];
    /// <summary>Gets the Modern Menu previous sub-tab action (<c>[</c> / <c>LT</c>).</summary>
    public DigitalAction MenuSubTabPrev => digitals[28];
    /// <summary>Gets the Modern Menu next sub-tab action (<c>]</c> / <c>RT</c>).</summary>
    public DigitalAction MenuSubTabNext => digitals[29];
    /// <summary>Gets the Modern Menu close-character-sheet toggle (<c>Tab</c>, <c>I</c>).</summary>
    public DigitalAction MenuCloseSheet => digitals[30];
    /// <summary>Gets the Modern Menu Start/Pause toggle (<c>Start</c>).</summary>
    public DigitalAction MenuStart => digitals[31];
    /// <summary>Gets the Modern Menu inspect / examine action (<c>F</c> / <c>R3</c>).</summary>
    public DigitalAction MenuInspect => digitals[32];

    /// <summary>Gets the Modern Menu decrease/increase adjustment axis (<c>-</c>/<c>=</c> or <c>LT</c>/<c>RT</c>).</summary>
    public AxisAction MenuAdjust => axes[0];

    /// <summary>Gets the Modern 2D movement vector (<c>WASD</c> + <c>Left Stick</c>).</summary>
    public Vector2Action Move => vectors[0];
    /// <summary>Gets the Modern gamepad camera look vector (<c>Right Stick</c>).</summary>
    public Vector2Action LookStick => vectors[1];
    /// <summary>Gets the Modern mouse-look relative delta vector.</summary>
    public Vector2Action MouseLook => vectors[2];
    /// <summary>Gets the Modern Automap 2D pan vector (<c>WASD</c>, <c>Arrows</c>, <c>Left Stick</c>).</summary>
    public Vector2Action AutomapPan => vectors[3];
    /// <summary>Gets the Modern Menu 2D navigation vector (<c>Arrows</c>, <c>WASD</c>, <c>D-Pad</c>, <c>Left Stick</c>).</summary>
    public Vector2Action MenuNavigate => vectors[4];
    /// <summary>Gets the Modern Menu secondary scroll vector (<c>Right Stick</c>).</summary>
    public Vector2Action MenuScroll => vectors[5];

    /// <summary>Formats the live binding label for <paramref name="id"/> with zero per-frame allocations.</summary>
    public string FormatPrompt(InputActionId id, bool preferGamepad, string fallback)
    {
        EnsureCacheCurrent();
        var key = (id, preferGamepad, fallback);

        if (promptCache.TryGetValue(key, out var cached))
            return cached;

        var device = preferGamepad ? InputDeviceKind.Gamepad : InputDeviceKind.KeyboardMouse;
        var text = prompts.TryGetPrimaryToken(id, device, out var token) && token.Label.Length > 0 ? token.Label : fallback;
        promptCache[key] = text;
        return text;
    }

    private void EnsureCacheCurrent()
    {
        var rev = actions.Revision;

        if (rev == cache.Revision)
            return;

        cache.Revision = rev;
        promptCache.Clear();
    }

    private static InputContext[] DefineContexts(RootInputActions actions) =>
    [
        actions.DefineContext("ModernGameplay", InputPriority.Gameplay, InputBlockPolicy.PassThrough, false),
        actions.DefineContext("ModernAutomap", InputPriority.PauseMenu + 10, InputBlockPolicy.PassThrough, false),
        actions.DefineContext("ModernMenu", InputPriority.PauseMenu, InputBlockPolicy.PassThrough, false),
    ];

    private static DigitalAction[] DefineDigitals(RootInputActions actions) =>
    [
        .. DefineGameplayActionDigitals(actions),
        .. DefineGameplayScreenDigitals(actions),
        .. DefineAutomapDigitals(actions),
        .. DefineMenuDigitals(actions),
    ];

    private static DigitalAction[] DefineGameplayActionDigitals(RootInputActions actions)
    {
        var hold = InputActionOptions.DefaultHold;
        var exact = InputActionOptions.DefaultDigital;
        const int any = InputPlayerRouting.AnyPlayer;

        return
        [
            actions.DefineDigital("ModernGameplay", "Attack", "Melee Swing / Fire Bow", "Modern Gameplay", any, hold,
                InputBinding.Mouse(MouseButton.Left), InputBinding.GamepadAxis(GamepadAxis.RightTrigger)),
            actions.DefineDigital("ModernGameplay", "CastSpell", "Cast / Recast Active Spell", "Modern Gameplay", any, exact,
                InputBinding.Mouse(MouseButton.Right), InputBinding.GamepadAxis(GamepadAxis.LeftTrigger)),
            actions.DefineDigital("ModernGameplay", "SpellPicker", "Open Spell Picker", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.C), InputBinding.Key(Keys.Q), InputBinding.Gamepad(GamepadButtons.RightBumper)),
            actions.DefineDigital("ModernGameplay", "Interact", "Interact / Talk / Loot", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.E), InputBinding.Gamepad(GamepadButtons.A)),
            actions.DefineDigital("ModernGameplay", "DrawWeapon", "Draw / Sheathe Weapon", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.R), InputBinding.Gamepad(GamepadButtons.X)),
            actions.DefineDigital("ModernGameplay", "Jump", "Jump / Running Jump", "Modern Gameplay", any, hold,
                InputBinding.Key(Keys.Space), InputBinding.Gamepad(GamepadButtons.Y)),
            actions.DefineDigital("ModernGameplay", "Inspect", "Inspect / Examine Ahead", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.F), InputBinding.Gamepad(GamepadButtons.RightThumb)),
            actions.DefineDigital("ModernGameplay", "Pilfer", "Pilfer / Lockpick", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.P), InputBinding.Gamepad(GamepadButtons.LeftThumb)),
            actions.DefineDigital("ModernGameplay", "QuickMenu", "Hold Quick Menu", "Modern Gameplay", any, hold,
                InputBinding.Key(Keys.Tab), InputBinding.Gamepad(GamepadButtons.B), InputBinding.Gamepad(GamepadButtons.LeftBumper)),
            actions.DefineDigital("ModernGameplay", "CharacterSheet", "Character Sheet & Equipment", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.I)),
        ];
    }

    private static DigitalAction[] DefineGameplayScreenDigitals(RootInputActions actions)
    {
        var exact = InputActionOptions.DefaultDigital;
        const int any = InputPlayerRouting.AnyPlayer;

        return
        [
            actions.DefineDigital("ModernGameplay", "Automap", "Local Automap", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.M), InputBinding.Gamepad(GamepadButtons.DPadRight)),
            actions.DefineDigital("ModernGameplay", "WorldMap", "World Travel Map", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.M, InputModifierMask.Shift),
                InputBinding.Gamepad(GamepadButtons.DPadRight, GamepadButtons.LeftBumper)),
            actions.DefineDigital("ModernGameplay", "Logbook", "Quest Logbook / Journal", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.J), InputBinding.Key(Keys.L), InputBinding.Gamepad(GamepadButtons.DPadUp)),
            actions.DefineDigital("ModernGameplay", "MapJournal", "Map & Journal Scroll", "Modern Gameplay", any, exact,
                InputBinding.Gamepad(GamepadButtons.Back)),
            actions.DefineDigital("ModernGameplay", "UseItem", "Use Magic Item / Potion", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.U), InputBinding.Gamepad(GamepadButtons.DPadDown)),
            actions.DefineDigital("ModernGameplay", "CampRest", "Camp / Rest", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.T), InputBinding.Gamepad(GamepadButtons.DPadLeft)),
            actions.DefineDigital("ModernGameplay", "StatusBox", "Status Summary", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.K)),
            actions.DefineDigital("ModernGameplay", "Pause", "Pause / Options Menu", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.Escape), InputBinding.Gamepad(GamepadButtons.Start)),
            actions.DefineDigital("ModernGameplay", "ToggleCompass", "Toggle Compass HUD", "Modern Gameplay", any, exact,
                InputBinding.Key(Keys.F8)),
        ];
    }

    private static DigitalAction[] DefineAutomapDigitals(RootInputActions actions)
    {
        var exact = InputActionOptions.DefaultDigital;
        const int any = InputPlayerRouting.AnyPlayer;

        return
        [
            actions.DefineDigital("ModernAutomap", "Center", "Center Automap", "Modern Automap", any, exact,
                InputBinding.Key(Keys.C), InputBinding.Gamepad(GamepadButtons.X)),
            actions.DefineDigital("ModernAutomap", "AddNote", "Add Map Note", "Modern Automap", any, exact,
                InputBinding.Key(Keys.N), InputBinding.Gamepad(GamepadButtons.Y)),
            actions.DefineDigital("ModernAutomap", "Close", "Close Map Scroll", "Modern Automap", any, exact,
                InputBinding.Key(Keys.Escape), InputBinding.Key(Keys.M),
                InputBinding.Gamepad(GamepadButtons.B), InputBinding.Gamepad(GamepadButtons.Back)),
        ];
    }

    private static DigitalAction[] DefineMenuDigitals(RootInputActions actions)
    {
        var exact = InputActionOptions.DefaultDigital;
        const int any = InputPlayerRouting.AnyPlayer;

        return
        [
            actions.DefineDigital("ModernMenu", "Confirm", "Confirm / Select", "Modern Menu", any, exact,
                InputBinding.Key(Keys.Enter), InputBinding.Key(Keys.KeypadEnter), InputBinding.Gamepad(GamepadButtons.A)),
            actions.DefineDigital("ModernMenu", "Cancel", "Back / Cancel", "Modern Menu", any, exact,
                InputBinding.Key(Keys.Escape), InputBinding.Gamepad(GamepadButtons.B)),
            actions.DefineDigital("ModernMenu", "Secondary", "Secondary Action", "Modern Menu", any, exact,
                InputBinding.Key(Keys.X), InputBinding.Gamepad(GamepadButtons.X)),
            actions.DefineDigital("ModernMenu", "Tertiary", "Tertiary Action", "Modern Menu", any, exact,
                InputBinding.Key(Keys.Y), InputBinding.Gamepad(GamepadButtons.Y)),
            actions.DefineDigital("ModernMenu", "TabPrev", "Previous Tab", "Modern Menu", any, exact,
                InputBinding.Key(Keys.Q), InputBinding.Gamepad(GamepadButtons.LeftBumper)),
            actions.DefineDigital("ModernMenu", "TabNext", "Next Tab", "Modern Menu", any, exact,
                InputBinding.Key(Keys.E), InputBinding.Gamepad(GamepadButtons.RightBumper)),
            actions.DefineDigital("ModernMenu", "SubTabPrev", "Previous Sub-Tab", "Modern Menu", any, exact,
                InputBinding.Key(Keys.LeftBracket), InputBinding.GamepadAxis(GamepadAxis.LeftTrigger)),
            actions.DefineDigital("ModernMenu", "SubTabNext", "Next Sub-Tab", "Modern Menu", any, exact,
                InputBinding.Key(Keys.RightBracket), InputBinding.GamepadAxis(GamepadAxis.RightTrigger)),
            actions.DefineDigital("ModernMenu", "CloseSheet", "Close Character Sheet", "Modern Menu", any, exact,
                InputBinding.Key(Keys.Tab), InputBinding.Key(Keys.I)),
            actions.DefineDigital("ModernMenu", "Start", "Pause / Close Menu", "Modern Menu", any, exact,
                InputBinding.Gamepad(GamepadButtons.Start)),
            actions.DefineDigital("ModernMenu", "Inspect", "Inspect / Examine", "Modern Menu", any, exact,
                InputBinding.Key(Keys.F), InputBinding.Gamepad(GamepadButtons.RightThumb)),
        ];
    }

    private static AxisAction[] DefineAxes(RootInputActions actions) =>
    [
        actions.DefineAxis("ModernMenu", "Adjust", "Adjust Value / Haggle",
            InputBinding.Axis(Keys.Minus, Keys.Equal),
            InputBinding.Axis(InputStep.GamepadAxis(GamepadAxis.LeftTrigger), InputStep.GamepadAxis(GamepadAxis.RightTrigger)))
            .WithLabels("decrease", "increase"),
    ];

    private static Vector2Action[] DefineVectors(RootInputActions actions) =>
    [
        actions.DefineVector2("ModernGameplay", "Move", "Move / Strafe",
            InputBinding.Wasd(), InputBinding.Stick(GamepadStick.Left)),
        actions.DefineVector2("ModernGameplay", "LookStick", "Turn Camera (Controller)",
            InputBinding.Stick(GamepadStick.Right)),
        actions.DefineVector2("ModernGameplay", "MouseLook", "Mouse Look", "Modern Gameplay",
            InputPlayerRouting.AnyPlayer, InputActionOptions.DefaultLook, InputBinding.MouseDelta()),
        actions.DefineVector2("ModernAutomap", "Pan", "Pan Local Map",
            InputBinding.Wasd(), InputBinding.Arrows(), InputBinding.Stick(GamepadStick.Left)),
        actions.DefineVector2("ModernMenu", "Navigate", "Navigate Modern Menus",
            InputBinding.Arrows(), InputBinding.Wasd(), InputBinding.DPad(), InputBinding.Stick(GamepadStick.Left)),
        actions.DefineVector2("ModernMenu", "Scroll", "Scroll Lists & Text",
            InputBinding.Stick(GamepadStick.Right)),
    ];

    private struct CacheState
    {
        public long Revision;
    }
}
