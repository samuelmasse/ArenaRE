namespace ArenaRE;

/// <summary>
/// Top-level Retro-2D Controls screen shell hosting separated Keyboard &amp; Mouse and Controller views
/// (smart initial open, never auto-flipping), 3-layer progressive options modals, and full <c>Controls.toml</c> tuning.
/// </summary>
[App]
public class AppModernControlsView(
    ArenaRetroStyle style,
    AppModernControlsData data,
    AppModernControlsNavDriver nav,
    AppModernControlsBodyViews bodyViews,
    AppModernControlsModalViews modalViews)
{
    /// <summary>Refreshes bindings, advances press-to-bind capture, and polls navigation.</summary>
    public void Update() => nav.Update(true);

    /// <summary>Refreshes bindings, advances press-to-bind capture, and optionally polls navigation.</summary>
    public void Update(bool pollInput) => nav.Update(pollInput);

    /// <summary>Cancels any active capture and clears transient view state.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Retro-2D Controls screen root under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var dim)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var panel)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitSize(dim, 1140f, 646f, 28f, 28f))
                .PaddingV((22f, 16f, 22f, 14f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(10f);
            style.GranitePanel(panel, true);
            {
                BuildKbmHeader(panel);
                BuildPadHeader(panel);
                BuildAdvancedHeader(panel);

                Node(panel, out var body)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f);
                bodyViews.Build(body);

                BuildFooterBar(panel);
            }

            modalViews.Build(dim);
        }

        return dim;
    }

    private void BuildKbmHeader(EntMut panel)
    {
        Node(panel, out var bar)
            .IsDisabledF(() => data.IsControllerScreen || data.IsAdvancedSettingsOpen)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            AddMainTab(bar, "KEYBINDINGS", 174f, 0, () => !data.IsSettingsTab, () => data.SetSettingsTab(false));
            AddMainTab(bar, "SETTINGS", 142f, 1, () => data.IsSettingsTab, () => data.SetSettingsTab(true));

            Node(bar).SizeRelativeV((0f, 1f)).SizeWeightV(1f);

            BuildProfileSwitcher(bar);
            AddHeaderBtn(bar, "CONTROLLER", 140f, 2, () => data.SetControllerScreen(true),
                "Switch to the Controller screen (manual toggle; mouse remains usable).");
            AddDynamicHeaderBtn(bar, () => AppGamepadGlyphs.FormatBackButton(data.IsGamepadHintActive, style.ActiveGlyphStyle),
                140f, 3, data.Close, "Return to the previous menu.");
        }
    }

    private void BuildProfileSwitcher(EntMut bar)
    {
        Node(bar, out var grp)
            .IsDisabledF(() => data.IsSettingsTab)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 42f))
            .PaddingV((8f, 5f, 8f, 5f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(6f)
            .TooltipV("Modern and Classic DOS keybindings are stored separately in Controls.toml.");
        style.GoldFramedBox(grp, () => false);
        {
            Node(grp)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((66f, 30f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(12)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextV("PROFILE");

            AddProfileBtn(grp, "MODERN", true, 4);
            AddProfileBtn(grp, "CLASSIC", false, 5);
        }
    }

    private void AddProfileBtn(EntMut grp, string label, bool modern, int stagger)
    {
        Node(grp, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((82f, 30f))
            .TextV(label)
            .OnClickF(() => data.SetModernProfile(modern));
        style.RetroTab(btn, stagger, () => data.IsModernProfile == modern);
        btn.Mutate().FontSizeV(12);
    }

    private void BuildPadHeader(EntMut panel)
    {
        Node(panel, out var bar)
            .IsDisabledF(() => !data.IsControllerScreen || data.IsAdvancedSettingsOpen)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            AddConditionalBumper(bar, "LB");
            AddMainTab(bar, "BUTTONS & STICKS", 214f, 0, () => !data.IsSettingsTab, () => data.SetSettingsTab(false));
            AddMainTab(bar, "SETTINGS", 142f, 1, () => data.IsSettingsTab, () => data.SetSettingsTab(true));
            AddConditionalBumper(bar, "RB");

            Node(bar).SizeRelativeV((0f, 1f)).SizeWeightV(1f);

            AddHeaderBtn(bar, "KEYBOARD & MOUSE", 184f, 2, () => data.SetControllerScreen(false),
                "Switch to the Keyboard & Mouse screen.");
            AddDynamicHeaderBtn(bar, () => AppGamepadGlyphs.FormatBackButton(data.IsGamepadHintActive, style.ActiveGlyphStyle),
                140f, 3, data.Close, "Return to the previous menu.");
        }
    }

    private void AddConditionalBumper(EntMut bar, string glyph)
    {
        Node(bar, out var wrap)
            .IsDisabledF(() => !data.IsGamepadHintActive)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 42f))
            .AlignmentV(Alignment.Vertical)
            .InnerLayoutV(InnerLayout.HorizontalList);
        style.AddGamepadPrompt(wrap, glyph, ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, string.Empty);
    }

    private void BuildAdvancedHeader(EntMut panel)
    {
        Node(panel, out var bar)
            .IsDisabledF(() => !data.IsAdvancedSettingsOpen)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(bar)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(21)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.IsControllerScreen ? "ADVANCED CONTROLLER TUNING" : "ADVANCED KEYBOARD & MOUSE");

            AddDynamicHeaderBtn(bar, () => AppGamepadGlyphs.FormatBackButton(data.IsGamepadHintActive, style.ActiveGlyphStyle),
                142f, 0, () => data.SetAdvancedSettingsOpen(false), "Return to Settings.");
        }
    }

    private void AddMainTab(EntMut bar, string label, float width, int stagger, Func<bool> active, Action onClick)
    {
        Node(bar, out var tab)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, 42f))
            .TextV(label)
            .OnClickF(onClick);
        style.RetroTab(tab, stagger, active);
        tab.Mutate().FontSizeV(16);
    }

    private void AddHeaderBtn(EntMut bar, string label, float width, int stagger, Action onClick, string tooltip) =>
        AddDynamicHeaderBtn(bar, () => label, width, stagger, onClick, tooltip);

    private void AddDynamicHeaderBtn(
        EntMut bar, Func<string> label, float width, int stagger, Action onClick, string tooltip)
    {
        Node(bar, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, 42f))
            .TextF(() => label())
            .TooltipV(tooltip)
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, false);
        btn.Mutate().FontSizeV(14);
    }

    private void BuildFooterBar(EntMut panel)
    {
        Node(panel, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 34f))
            .PaddingV((12f, 4f, 12f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        style.GranitePanel(footer, false);
        BuildKbmFooters(footer);
        BuildPadFooters(footer);
    }

    private void BuildKbmFooters(EntMut footer)
    {
        Node(footer, out var kbmBind)
            .IsDisabledF(() => data.IsGamepadHintActive || data.IsSettingsTab || data.IsControllerScreen)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        {
            style.AddKeycapPrompt(kbmBind, "Click", "Rebind");
            style.AddKeycapPrompt(kbmBind, "+", "Add Alt");
            style.AddKeycapPrompt(kbmBind, "x", "Unbind");
            style.AddKeycapPrompt(kbmBind, "Gear / R-Click", "Options");
            style.AddKeycapPrompt(kbmBind, "Esc", "Back");
        }

        Node(footer, out var padBindKbm)
            .IsDisabledF(() => data.IsGamepadHintActive || data.IsSettingsTab || !data.IsControllerScreen)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        {
            style.AddKeycapPrompt(padBindKbm, "Click", "Rebind");
            style.AddKeycapPrompt(padBindKbm, "Gear / R-Click", "Options");
            style.AddKeycapPrompt(padBindKbm, "Esc", "Back");
        }

        Node(footer, out var kbmSet)
            .IsDisabledF(() => data.IsGamepadHintActive || !data.IsSettingsTab)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        {
            style.AddKeycapPrompt(kbmSet, "Drag / Click", "Adjust");
            style.AddKeycapPrompt(kbmSet, "Esc", "Back");
        }
    }

    private void BuildPadFooters(EntMut footer)
    {
        Node(footer, out var padBind)
            .IsDisabledF(() => !data.IsGamepadHintActive || data.IsSettingsTab || !data.IsControllerScreen)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        {
            style.AddGamepadPrompt(padBind, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Rebind");
            style.AddGamepadPrompt(padBind, "X", ArenaRetroPalette.PadXBlue, Vec4.One, "Add Alt");
            style.AddGamepadPrompt(padBind, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk, "Unbind");
            style.AddGamepadPrompt(padBind, "Start", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Options");
            style.AddGamepadPrompt(padBind, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Settings");
            style.AddGamepadPrompt(padBind, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back");
        }

        Node(footer, out var kbmBindPad)
            .IsDisabledF(() => !data.IsGamepadHintActive || data.IsSettingsTab || data.IsControllerScreen)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        {
            style.AddGamepadPrompt(kbmBindPad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Select");
            style.AddGamepadPrompt(kbmBindPad, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Settings");
            style.AddGamepadPrompt(kbmBindPad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back");
        }

        Node(footer, out var padSet)
            .IsDisabledF(() => !data.IsGamepadHintActive || !data.IsSettingsTab)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        {
            style.AddGamepadPrompt(padSet, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Toggle / Adjust");
            style.AddGamepadPrompt(padSet, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Buttons");
            style.AddGamepadPrompt(padSet, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back");
        }
    }
}
