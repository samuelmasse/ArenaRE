namespace ArenaRE;

/// <summary>
/// Full-screen retro-2D Unified Parchment Scroll framed by authentic <c>AUTOMAP.IMG</c> wooden rollers,
/// hammered-gold <c>LOCAL MAP | TAMRIEL | JOURNAL</c> tabs, and adaptive KBM/Controller footer prompts.
/// </summary>
[App]
public class ModernScrollView(
    ArenaRetroStyle style,
    ModernScrollData data,
    ModernScrollTabsView tabsView)
{
    /// <summary>Refreshes scroll data and optionally polls Modern controls for <paramref name="activeState"/>.</summary>
    public void Update(State activeState, double delta, bool pollInput = true) => data.Update(activeState, delta, pollInput);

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
                .TextV("CLOSE [Esc]")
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
            Node(footer, out var kbmRow)
                .IsDisabledF(() => data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.Parchment.AddParchmentKeycapPrompt(kbmRow, "Q / E", "Switch Tab");
                style.Parchment.AddParchmentKeycapPrompt(kbmRow, "R-Drag", "Pan Map");
                style.Parchment.AddParchmentKeycapPrompt(kbmRow, "Click", "Place Note");
                style.Parchment.AddParchmentKeycapPrompt(kbmRow, "Esc", "Return");
            }

            Node(footer, out var padRow)
                .IsDisabledF(() => !data.IsGamepadActive)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.AddGamepadPrompt(padRow, "LB/RB", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Tabs");
                style.AddGamepadPrompt(padRow, "LS", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Pan");
                style.AddGamepadPrompt(padRow, "X", ArenaRetroPalette.PadXBlue, Vec4.One, "Center / Find");
                style.AddGamepadPrompt(padRow, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk, "Note / Travel");
                style.AddGamepadPrompt(padRow, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Close");
            }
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
                .SizeV((560f, 0f))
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

                Node(dialog)
                    .SizeRelativeV((1f, 0f))
                    .SizeTextRelativeV((0f, 1f))
                    .TextWrapV(true)
                    .FontV(style.Fonts.Body)
                    .FontSizeV(20)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextF(() => travel.ModalBody);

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
                        .TextV("CONFIRM [Enter]")
                        .OnClickF(() => travel.TriggerAction(3));
                    style.Parchment.ParchmentButton(okBtn, 0, () => true, isDanger: false);

                    Node(btnRow, out var backBtn)
                        .SizeRelativeV((0f, 1f))
                        .SizeWeightV(1f)
                        .TextF(() => travel.ModalCanConfirm ? "CANCEL [Esc]" : "CONTINUE [Esc]")
                        .OnClickF(() => travel.TriggerAction(4));
                    style.Parchment.ParchmentButton(backBtn, 1, () => !travel.ModalCanConfirm, isDanger: false);
                }
            }
        }
    }
}
