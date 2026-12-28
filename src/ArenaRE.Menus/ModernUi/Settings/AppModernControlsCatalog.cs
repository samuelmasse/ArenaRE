namespace ArenaRE;

/// <summary>Device-pure action filtering, category mapping, prompt formatting, and reset operations for Modern Controls.</summary>
public static class AppModernControlsCatalog
{
    /// <summary>Display labels for the five KBM category tabs.</summary>
    public static readonly string[] KbmCategoryLabels = ["ALL", "GAMEPLAY", "AUTOMAP", "MENU", "SYSTEM"];

    private static readonly InputActionId[] KbmExcludedModern =
    [
        new("ModernGameplay", "LookStick"),
        new("ModernGameplay", "MapJournal"),
        new("ModernMenu", "Scroll"),
        new("ModernMenu", "Start"),
    ];

    private static readonly InputActionId[] PadExcludedModern =
    [
        new("ModernGameplay", "MouseLook"),
        new("ModernGameplay", "CharacterSheet"),
        new("ModernGameplay", "StatusBox"),
        new("ModernGameplay", "ToggleCompass"),
        new("ModernMenu", "CloseSheet"),
    ];

    private static readonly InputActionId[] PadPriorityOrder =
    [
        new("ModernGameplay", "Move"),
        new("ModernGameplay", "LookStick"),
        new("ModernGameplay", "Attack"),
        new("ModernGameplay", "CastSpell"),
        new("ModernGameplay", "SpellPicker"),
        new("ModernGameplay", "Interact"),
        new("ModernGameplay", "DrawWeapon"),
        new("ModernGameplay", "Jump"),
        new("ModernGameplay", "QuickMenu"),
        new("ModernGameplay", "Automap"),
        new("ModernGameplay", "WorldMap"),
        new("ModernGameplay", "Logbook"),
        new("ModernGameplay", "UseItem"),
        new("ModernGameplay", "CampRest"),
    ];

    /// <summary>Populates <paramref name="rows"/> with KBM action rows and expanded directional sub-rows.</summary>
    public static void BuildKbmRows(
        ControlsMenuState controlsMenu,
        bool isModernProfile,
        int categoryIndex,
        bool onlyModified,
        string searchQuery,
        HashSet<InputActionId> expanded,
        List<AppModernControlsListRow> rows)
    {
        rows.Clear();
        var ordered = CollectKbmDefinitions(controlsMenu.Actions.Definitions, isModernProfile, categoryIndex);

        for (var i = 0; i < ordered.Count; i++)
        {
            var def = ordered[i];

            if (onlyModified && !controlsMenu.IsActionModified(def.Id))
                continue;

            if (searchQuery.Length > 0 && !MatchesSearch(controlsMenu, def, searchQuery))
                continue;

            var expandable = IsExpandableComposite(def);
            var isExpanded = expandable && expanded.Contains(def.Id);
            rows.Add(new(def, -1, string.Empty, expandable, isExpanded));

            if (isExpanded)
                AppendCompositeSubRows(def, rows);
        }
    }

    /// <summary>Populates <paramref name="actions"/> with device-pure Modern Controller actions in couch-readable order.</summary>
    public static void BuildControllerActions(ControlsMenuState controlsMenu, List<InputActionDefinition> actions)
    {
        actions.Clear();
        var defs = controlsMenu.Actions.Definitions;

        for (var p = 0; p < PadPriorityOrder.Length; p++)
        {
            if (controlsMenu.Actions.TryGetDefinition(PadPriorityOrder[p], out var priorityDef))
                actions.Add(priorityDef);
        }

        for (var i = 0; i < defs.Count; i++)
        {
            var def = defs[i];

            if (!def.Id.Context.StartsWith("Modern", StringComparison.Ordinal) || actions.Contains(def))
                continue;

            if (ContainsAction(PadExcludedModern, def.Id) && !HasDeviceBinding(def, true))
                continue;

            actions.Add(def);
        }
    }

    /// <summary>Returns whether <paramref name="def"/> supports expandable directional sub-rows on KBM.</summary>
    public static bool IsExpandableComposite(InputActionDefinition def) =>
        def.Kind == InputActionKind.Axis
        || (def.Kind == InputActionKind.Vector2 && def.Options.Vector2Mode != InputVector2Mode.Delta);

    /// <summary>Returns whether <paramref name="id"/> is a hold-style digital action where Hold/Toggle is prominent.</summary>
    public static bool IsHoldStyleAction(InputActionId id) =>
        id.Name is "QuickMenu" or "StrafeOn" or "RunModifier" or "Attack" or "Jump";

    /// <summary>Returns a concise plain-English direction label for composite step <paramref name="step"/>.</summary>
    public static string GetDirectionLabel(InputActionDefinition def, int step)
    {
        if (def.Kind == InputActionKind.Axis)
        {
            var raw = step == 0 ? (def.NegativeLabel ?? "Negative") : (def.PositiveLabel ?? "Positive");
            return char.ToUpperInvariant(raw[0]) + raw[1..];
        }

        if (def.Id.Name.Equals("Move", StringComparison.Ordinal))
            return step switch { 0 => "Move Forward", 1 => "Move Backward", 2 => "Strafe Left", _ => "Strafe Right" };

        if (def.Id.Name.Equals("Pan", StringComparison.Ordinal))
            return step switch { 0 => "Pan Up", 1 => "Pan Down", 2 => "Pan Left", _ => "Pan Right" };

        return step switch { 0 => "Up", 1 => "Down", 2 => "Left", _ => "Right" };
    }

    /// <summary>Applies the requested reset scope across bindings or global input settings.</summary>
    public static void ExecuteReset(ControlsMenuState controlsMenu, AppModernControlsResetKind kind, bool isModernProfile)
    {
        var actions = controlsMenu.Actions;

        switch (kind)
        {
            case AppModernControlsResetKind.KbmBindings:
                ResetByContextFilter(controlsMenu, isModernProfile, false);
                break;
            case AppModernControlsResetKind.ControllerBindings:
                ResetByContextFilter(controlsMenu, true, true);
                break;
            case AppModernControlsResetKind.KbmSettings:
                actions.Settings = actions.Settings with { Mouse = InputMouseSettings.Default };
                break;
            case AppModernControlsResetKind.KbmAdvanced:
                actions.Settings = actions.Settings with
                {
                    Mouse = actions.Settings.Mouse with { Sensitivity = Vec2.One },
                    Timing = InputTimingSettings.Default
                };
                break;
            case AppModernControlsResetKind.ControllerSettings:
                actions.Settings = actions.Settings with
                {
                    Gamepad = InputGamepadSettings.Default,
                    Timing = actions.Settings.Timing with
                    {
                        GamepadLookCurve = InputTimingSettings.Default.GamepadLookCurve,
                        GamepadLookSpeed = InputTimingSettings.Default.GamepadLookSpeed
                    }
                };
                break;
            case AppModernControlsResetKind.ControllerAdvanced:
                actions.Settings = actions.Settings with
                {
                    Gamepad = InputGamepadSettings.Default with { GlyphPreference = actions.Settings.Gamepad.GlyphPreference },
                    Timing = InputTimingSettings.Default
                };
                break;
        }
    }

    /// <summary>Formats the capture modal header title for whole bindings, composite steps, or sequence steps.</summary>
    public static string FormatCaptureTitle(ControlsMenuState menu)
    {
        var name = menu.Actions.TryGetDefinition(menu.PendingAction, out var def)
            ? def.DisplayName.ToUpperInvariant()
            : "INPUT";

        if (menu.IsCapturingSequenceStep)
            return $"ADD SEQUENCE STEP: {name}";

        if (menu.PendingCompositeStep >= 0 && def != null)
            return $"REBIND {GetDirectionLabel(def, menu.PendingCompositeStep).ToUpperInvariant()}";

        return $"REBIND: {name}";
    }

    /// <summary>Formats the conflict modal explanation including composite step details when applicable.</summary>
    public static string FormatConflictBody(ControlsMenuState menu)
    {
        if (!menu.HasPendingConflict)
            return string.Empty;

        var c = menu.PendingConflicts[0];
        var bind = menu.PendingBinding != null ? menu.Prompts.FormatBinding(menu.PendingBinding) : "Input";
        var stepNote = c.StepIndex >= 0 && menu.Actions.TryGetDefinition(c.ActionId, out var cDef)
            ? $" ({GetDirectionLabel(cDef, c.StepIndex)})"
            : string.Empty;
        return $"{bind} is already bound to '{c.DisplayName}'{stepNote}.\nChoose how to resolve this conflict:";
    }

    private static void ResetByContextFilter(ControlsMenuState controlsMenu, bool isModern, bool controllerOnly)
    {
        var defs = controlsMenu.Actions.Definitions;

        for (var i = 0; i < defs.Count; i++)
        {
            var ctx = defs[i].Id.Context;
            var match = controllerOnly
                ? ctx.StartsWith("Modern", StringComparison.Ordinal)
                : isModern
                    ? ctx is "ModernGameplay" or "ModernAutomap" or "ModernMenu" or "Engine" or "Overlay"
                    : ctx is "Gameplay" or "Automap" or "Menu" or "Engine" or "Overlay";

            if (match)
                controlsMenu.ResetAction(defs[i].Id);
        }
    }

    private static List<InputActionDefinition> CollectKbmDefinitions(
        IReadOnlyList<InputActionDefinition> defs, bool isModernProfile, int categoryIndex)
    {
        var list = new List<InputActionDefinition>(defs.Count);

        if (isModernProfile && categoryIndex is 0 or 1)
        {
            for (var i = 0; i < defs.Count; i++)
            {
                if (defs[i].Id == new InputActionId("ModernGameplay", "Move")) { list.Add(defs[i]); break; }
            }
        }

        var minCat = categoryIndex == 0 ? 1 : categoryIndex;
        var maxCat = categoryIndex == 0 ? 4 : categoryIndex;

        for (var cat = minCat; cat <= maxCat; cat++)
        {
            for (var i = 0; i < defs.Count; i++)
            {
                var def = defs[i];

                if (!list.Contains(def) && GetKbmCategorySlot(def, isModernProfile) == cat)
                    list.Add(def);
            }
        }

        return list;
    }

    private static int GetKbmCategorySlot(InputActionDefinition def, bool isModern)
    {
        var ctx = def.Id.Context;

        if (ctx == "Ui")
            return -1;

        if (isModern && ContainsAction(KbmExcludedModern, def.Id) && !HasDeviceBinding(def, false))
            return -1;

        return ctx switch
        {
            "ModernGameplay" when isModern => 1,
            "ModernAutomap" when isModern => 2,
            "ModernMenu" when isModern => 3,
            "Gameplay" when !isModern => 1,
            "Automap" when !isModern => 2,
            "Menu" when !isModern => 3,
            "Engine" or "Overlay" => 4,
            _ => -1,
        };
    }

    private static void AppendCompositeSubRows(InputActionDefinition def, List<AppModernControlsListRow> rows)
    {
        var count = def.Kind == InputActionKind.Axis ? 2 : 4;

        for (var step = 0; step < count; step++)
            rows.Add(new(def, step, GetDirectionLabel(def, step), false, false));
    }

    private static bool MatchesSearch(ControlsMenuState controlsMenu, InputActionDefinition def, string query)
    {
        if (def.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
            || def.Id.FullName.Contains(query, StringComparison.OrdinalIgnoreCase))
            return true;

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (controlsMenu.Prompts.FormatBinding(def.Bindings[i]).Contains(query, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool ContainsAction(InputActionId[] ids, InputActionId target)
    {
        for (var i = 0; i < ids.Length; i++)
        {
            if (ids[i] == target)
                return true;
        }

        return false;
    }

    private static bool HasDeviceBinding(InputActionDefinition def, bool gamepad)
    {
        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (def.Bindings[i].IsGamepad == gamepad)
                return true;
        }

        return false;
    }
}
