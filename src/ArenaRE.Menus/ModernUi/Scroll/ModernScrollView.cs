namespace ArenaRE;

/// <summary>
/// Full-screen retro-2D Unified Parchment Scroll framed by authentic <c>AUTOMAP.IMG</c> wooden rollers,
/// hammered-gold <c>LOCAL MAP | TAMRIEL | JOURNAL</c> tabs, and adaptive KBM/Controller footer prompts.
/// </summary>
[App]
public class ModernScrollView(
    ArenaRetroStyle style,
    ArenaRetroScrollText scrollText,
    ModernScrollData data,
    ModernScrollTabsView tabsView)
{
    private readonly ModernTextScroll modalBodyScroll = new();

    /// <summary>Refreshes scroll data and polls Modern controls for <paramref name="activeState"/>.</summary>
    public void Update(State activeState, double delta) => data.Update(activeState, delta, true);

    /// <summary>Refreshes scroll data and optionally polls Modern controls for <paramref name="activeState"/>.</summary>
    public void Update(State activeState, double delta, bool pollInput) => data.Update(activeState, delta, pollInput);

    /// <summary>Clears cached scroll references when leaving Automap/TravelMap/Logbook.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Unified Parchment Scroll root under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .SizeRelativeV((1f, 1f))
            .ColorV(new(0.035f, 0.035f, 0.045f, 1f));
        {
            Node(root, out var scroll)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV((0.92f, 0.92f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(0f);
            {
                BuildRoller(scroll, isTop: true);
                BuildParchmentSheet(scroll);
                BuildRoller(scroll, isTop: false);
            }

            BuildTravelModalOverlay(root);
        }

        return root;
    }

    private void BuildRoller(EntMut scroll, bool isTop) =>
        Node(scroll)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 30f))
            .TextureF(() => isTop ? style.Sprites.ScrollRollerTop : style.Sprites.ScrollRollerBottom);

    private void BuildParchmentSheet(EntMut scroll)
    {
        Node(scroll, out var sheet)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .PaddingV((28f, 14f, 28f, 12f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(12f);
        style.ParchmentPanel(sheet);
        ArenaRetroStyle.AddSolidBorder(sheet, ArenaRetroPalette.ParchmentBorder, 3f);
        {
            BuildTabHeader(sheet);

            Node(sheet, out var body)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f);
            {
                tabsView.BuildLocalMapBody(body);
                tabsView.BuildTamrielBody(body);
                tabsView.BuildJournalBody(body);
            }

            BuildFooterBar(sheet);
        }
    }

    private void BuildTabHeader(EntMut sheet)
    {
        Node(sheet, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            AddTabButton(bar, "LOCAL MAP", ModernScrollTab.LocalMap, 0);
            AddTabButton(bar, "TAMRIEL", ModernScrollTab.Tamriel, 1);
            AddTabButton(bar, "JOURNAL", ModernScrollTab.Journal, 2);

            Node(bar, out var meta)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(0f);
            {
                Node(meta)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 24f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(18)
                    .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.ParchmentHeading)
                    .TextF(() => data.LocationTitle);

                Node(meta)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 18f))
                    .FontV(style.Fonts.Body)
                    .FontSizeV(15)
                    .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextF(() => data.DateSubtitle);
            }

            Node(bar, out var closeBtn)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((126f, 40f))
                .TextF(() => data.IsGamepadActive ? "CLOSE (B)" : "CLOSE [Esc]")
                .OnClickF(data.CloseActive);
            style.Parchment.ParchmentButton(closeBtn, 4, () => false, isDanger: false);
            closeBtn.Mutate().FontSizeV(15);
        }
    }

    private void AddTabButton(EntMut bar, string label, ModernScrollTab tab, int stagger)
    {
        Node(bar, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((154f, 42f))
            .TextV(label)
            .OnClickF(() => data.SwitchTab(tab));
        style.Parchment.ParchmentTab(btn, stagger, () => data.ActiveTab == tab);
    }

    private void BuildFooterBar(EntMut sheet)
    {
        Node(sheet, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((12f, 5f, 12f, 5f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        style.Parchment.ParchmentFooterStrip(footer);
        {
            BuildLocalFooter(footer);
            BuildTamrielFooter(footer);
            BuildJournalFooter(footer);
        }
    }

    private void BuildLocalFooter(EntMut footer)
    {
        Node(footer, out var kbm)
            .IsDisabledF(() => data.IsGamepadActive || data.ActiveTab != ModernScrollTab.LocalMap)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.Parchment.AddParchmentKeycapPrompt(kbm, "Q / E", "Switch Tab");
            style.Parchment.AddParchmentKeycapPrompt(kbm, "R-Drag", "Pan Map");
            style.Parchment.AddParchmentKeycapPrompt(kbm, "Click / N", "Note");
            style.Parchment.AddParchmentKeycapPrompt(kbm, "Esc", "Return");
        }

        Node(footer, out var pad)
            .IsDisabledF(() => !data.IsGamepadActive || data.ActiveTab != ModernScrollTab.LocalMap)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.AddGamepadPrompt(pad, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Tabs");
            style.AddGamepadPrompt(pad, "LS", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Pan");
            style.AddGamepadPrompt(pad, "X", ArenaRetroPalette.PadXBlue, Vec4.One, "Center");
            style.AddGamepadPrompt(pad, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk, "Add Note");
            style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Close");
        }
    }

    private void BuildTamrielFooter(EntMut footer)
    {
        Node(footer, out var kbm)
            .IsDisabledF(() => data.IsGamepadActive || data.ActiveTab != ModernScrollTab.Tamriel)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.Parchment.AddParchmentKeycapPrompt(kbm, "Q / E", "Switch Tab");
            style.Parchment.AddParchmentKeycapPrompt(kbm, "Click / Enter", "Select");
            style.Parchment.AddParchmentKeycapPrompt(kbm, "X / Y", "Find / Travel");
            style.Parchment.AddParchmentKeycapPrompt(kbm, "Esc", "Back");
        }

        Node(footer, out var pad)
            .IsDisabledF(() => !data.IsGamepadActive || data.ActiveTab != ModernScrollTab.Tamriel)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.AddGamepadPrompt(pad, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Tabs");
            style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Select");
            style.AddGamepadPrompt(pad, "X", ArenaRetroPalette.PadXBlue, Vec4.One, "Find");
            style.AddGamepadPrompt(pad, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk, "Travel");
            style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back");
        }
    }

    private void BuildJournalFooter(EntMut footer)
    {
        Node(footer, out var kbm)
            .IsDisabledF(() => data.IsGamepadActive || data.ActiveTab != ModernScrollTab.Journal)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.Parchment.AddParchmentKeycapPrompt(kbm, "Q / E", "Switch Tab");
            style.Parchment.AddParchmentKeycapPrompt(kbm, "Left / Right / Wheel", "Turn Page");
            style.Parchment.AddParchmentKeycapPrompt(kbm, "Esc", "Close");
        }

        Node(footer, out var pad)
            .IsDisabledF(() => !data.IsGamepadActive || data.ActiveTab != ModernScrollTab.Journal)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.AddGamepadPrompt(pad, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Tabs");
            style.AddGamepadPrompt(pad, "LT/RT", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Turn Page");
            style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Close");
        }
    }

    private void BuildTravelModalOverlay(EntMut root)
    {
        var travel = data.Travel;
        Node(root, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => !travel.HasModal)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var dialog)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitWidth(dim, 560f, 0f, 36f))
                .SizeInnerSumRelativeV((0f, 1f))
                .PaddingV((28f, 22f, 28f, 20f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(14f);
            style.Parchment.ParchmentFrame(dialog);
            {
                Node(dialog)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 40f))
                    .TextWrapV(true)
                    .FontV(style.Fonts.Signboard)
                    .FontSizeV(26)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.ParchmentHeading)
                    .TextF(() => travel.ModalTitle);

                scrollText.Add(dialog, modalBodyScroll, new(
                    () => travel.ModalBody,
                    style.Fonts.Body,
                    20,
                    () => ArenaRetroPalette.DarkInk,
                    () => Alignment.Center,
                    true,
                    false,
                    360f));

                Node(dialog, out var btnRow)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 44f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(14f);
                {
                    Node(btnRow, out var okBtn)
                        .IsDisabledF(() => !travel.ModalCanConfirm)
                        .SizeRelativeV((0f, 1f))
                        .SizeWeightV(1f)
                        .TextF(() => data.IsGamepadActive ? "CONFIRM (A)" : "CONFIRM [Enter]")
                        .OnClickF(() => travel.TriggerAction(3));
                    style.Parchment.ParchmentButton(okBtn, 0, () => true, isDanger: false);

                    Node(btnRow, out var backBtn)
                        .SizeRelativeV((0f, 1f))
                        .SizeWeightV(1f)
                        .TextF(() => travel.ModalCanConfirm
                            ? (data.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]")
                            : (data.IsGamepadActive ? "CONTINUE (B)" : "CONTINUE [Esc]"))
                        .OnClickF(() => travel.TriggerAction(4));
                    style.Parchment.ParchmentButton(backBtn, 1, () => !travel.ModalCanConfirm, isDanger: false);
                }
            }
        }
    }
}
