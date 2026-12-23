namespace ArenaRE;

/// <summary>
/// Faithful illuminated parchment scroll Title Menu when Modern UI (<c>F6</c>) is active,
/// rendering directly onto the seamless <c>MENU.IMG</c> parchment scroll with wooden rollers,
/// ornate ruby-and-vine frame, and botanical flourish while providing Start New Game, Load Saved Game,
/// Controls, Display &amp; Audio, and Exit.
/// </summary>
[App]
public class ModernTitleView(
    ArenaRetroStyle style,
    ArenaRetroSprites sprites,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus,
    ModernOverlayCoordinator overlays)
{
    private const int ButtonCount = 5;

    private static readonly Vec4 NightBackdrop = new(0.028f, 0.024f, 0.036f, 1f);

    private TitleSnap snap = new() { LowDiskText = string.Empty };

    /// <summary>Synchronizes title state from <paramref name="title"/> and polls navigation.</summary>
    public void Update(TitleMenuState title) => Update(title, true);

    /// <summary>Synchronizes title state from <paramref name="title"/> and optionally polls navigation.</summary>
    public void Update(TitleMenuState title, bool pollInput)
    {
        snap.State = title;
        snap.IsGamepad = menuFocus.IsGamepadActive;
        snap.ShowLowDisk = title.IsLowDiskWarningShown;
        snap.LowDiskText = title.LowDiskMessage;

        if (!pollInput)
            return;

        if (snap.ShowLowDisk)
        {
            if (modernControls.MenuConfirm.WasPressed || modernControls.MenuCancel.WasPressed)
                title.ModernDismissLowDiskWarning();

            return;
        }

        if (snap.ShowExitConfirm)
        {
            if (modernControls.MenuConfirm.WasPressed)
            {
                snap.ShowExitConfirm = false;
                title.ModernExecuteAction(MainMenuAction.ExitGame);
            }
            else if (modernControls.MenuCancel.WasPressed)
                snap.ShowExitConfirm = false;

            return;
        }

        var stepY = modernControls.MenuNavigate.DigitalStep.Y;

        if (stepY != 0)
            snap.SelectedIndex = menuFocus.StepWrapping(snap.SelectedIndex, stepY, ButtonCount);

        if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight)
            Activate(snap.SelectedIndex);
        else if (modernControls.MenuCancel.WasPressed)
            snap.ShowExitConfirm = true;
    }

    /// <summary>Mounts the illuminated parchment scroll Title Menu under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .SizeRelativeV((1f, 1f))
            .ColorV(NightBackdrop);
        {
            BuildParchmentScroll(root);
            BuildFooter(root);
            BuildLowDiskModal(root);
            BuildExitConfirmModal(root);
        }

        return root;
    }

    private void BuildParchmentScroll(EntMut root)
    {
        var basePad = new Vec4(194f, 124f, 168f, 118f);
        Node(root, out var scroll)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .OffsetV((0f, -12f))
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitAspectCapped(root, 880f, 648f, 24f, 56f))
            .TextureF(() => sprites.MenuBlankScroll)
            .PaddingF(() => ModernResponsiveLayout.ScalePadding(root, 880f, 648f, 24f, 56f, basePad))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(6f);
        {
            BuildTitleHeader(scroll);
            BuildMenuButtons(scroll);
        }
    }

    private void BuildTitleHeader(EntMut scroll)
    {
        Node(scroll, out var box)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 100f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(4f);
        {
            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 42f))
                .FontV(style.Fonts.Signboard)
                .FontSizeV(34)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextShadowOffsetV((1f, 1f))
                .TextShadowColorV(ArenaRetroPalette.ParchmentBevelLight)
                .TextV("The Elder Scrolls: Arena");

            Node(box)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((290f, 54f))
                .TextureF(() => sprites.ScrollFlourish);
        }
    }

    private void BuildMenuButtons(EntMut scroll)
    {
        Node(scroll, out var list)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .PaddingV((64f, 6f, 64f, 0f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(7f);
        {
            AddTitleButton(list, 0, "START NEW GAME", false);
            AddTitleButton(list, 1, "LOAD SAVED GAME", false);
            AddTitleButton(list, 2, "CONTROLS", false);
            AddTitleButton(list, 3, "DISPLAY & AUDIO", false);
            AddTitleButton(list, 4, "EXIT GAME", true);
        }
    }

    private void AddTitleButton(EntMut list, int index, string label, bool isDanger)
    {
        Node(list, out var btn)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .TextV(label)
            .OnClickF(() => Activate(index));
        style.Parchment.ParchmentButton(btn, index, () => snap.SelectedIndex == index, isDanger: isDanger);
        btn.Mutate().FontSizeV(19);
    }

    private void BuildFooter(EntMut root)
    {
        Node(root, out var footer)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
            .OffsetV((0f, -6f))
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 32f))
            .PaddingV((14f, 3f, 14f, 3f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(14f);
        style.Parchment.ParchmentFooterStrip(footer);
        {
            Node(footer, out var kbm)
                .IsDisabledF(() => snap.IsGamepad)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeInnerSumRelativeV((1f, 0f))
                .SizeV((0f, 26f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(14f);
            {
                style.Parchment.AddParchmentKeycapPrompt(kbm, "F5", "3D Mode");
                style.Parchment.AddParchmentKeycapPrompt(kbm, "F6", "Classic UI");
                style.Parchment.AddParchmentKeycapPrompt(kbm, "F10", "Settings");
            }

            Node(footer, out var pad)
                .IsDisabledF(() => !snap.IsGamepad)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeInnerSumRelativeV((1f, 0f))
                .SizeV((0f, 26f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(18f);
            {
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, ArenaRetroPalette.FocusText, "Select");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, ArenaRetroPalette.FocusText, "Exit");
            }
        }
    }

    private void BuildLowDiskModal(EntMut root)
    {
        Node(root, out var box)
            .IsFloatingV(true)
            .IsDisabledF(() => !snap.ShowLowDisk)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitSize(root, 560f, 240f, 32f, 32f))
            .PaddingV((28f, 22f, 28f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(14f);
        style.Parchment.ParchmentFrame(box);
        {
            Node(box)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(20)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextV("DISK SPACE NOTICE");

            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.DarkInk)
                .TextF(() => snap.LowDiskText);

            Node(box, out var ok)
                .SizeWeightTypeV(SizeWeightType.Self)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((220f, 46f))
                .TextF(() => snap.IsGamepad ? "CONTINUE (A)" : "CONTINUE [Enter]")
                .OnClickF(() => snap.State?.ModernDismissLowDiskWarning());
            style.Parchment.ParchmentButton(ok, 0, () => true, isDanger: false);
            ok.Mutate().FontSizeV(19);
        }
    }

    private void BuildExitConfirmModal(EntMut root)
    {
        Node(root, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => !snap.ShowExitConfirm)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitSize(dim, 480f, 224f, 32f, 32f))
                .PaddingV((28f, 22f, 28f, 18f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(14f);
            style.Parchment.ParchmentFrame(box);
            {
                Node(box).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 30f))
                    .FontV(style.Fonts.Heading).FontSizeV(21).TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.ParchmentHeading).TextV("EXIT ARENA?");

                Node(box).SizeRelativeV((1f, 0f)).SizeWeightV(1f).TextWrapV(true)
                    .FontV(style.Fonts.Body).FontSizeV(19).TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.DarkInk).TextV("Return to desktop?");

                Node(box, out var row).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 44f))
                    .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(12f);
                {
                    Node(row, out var yesBtn).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                        .TextF(() => snap.IsGamepad ? "EXIT (A)" : "EXIT [Enter]")
                        .OnClickF(() =>
                        {
                            snap.ShowExitConfirm = false;
                            snap.State?.ModernExecuteAction(MainMenuAction.ExitGame);
                        });
                    style.Parchment.ParchmentButton(yesBtn, 0, () => true, isDanger: true);

                    Node(row, out var noBtn).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                        .TextF(() => snap.IsGamepad ? "CANCEL (B)" : "CANCEL [Esc]")
                        .OnClickF(() => snap.ShowExitConfirm = false);
                    style.Parchment.ParchmentButton(noBtn, 1, () => false, isDanger: false);
                }
            }
        }
    }

    private void Activate(int index)
    {
        snap.SelectedIndex = index;

        if (snap.State == null)
            return;

        switch (index)
        {
            case 0: snap.State.ModernExecuteAction(MainMenuAction.StartNewGame); break;
            case 1: snap.State.ModernExecuteAction(MainMenuAction.LoadGame); break;
            case 2: overlays.Open(ModernOverlayKind.Controls); break;
            case 3: overlays.Open(ModernOverlayKind.DisplayAudio); break;
            case 4: snap.State.ModernExecuteAction(MainMenuAction.ExitGame); break;
        }
    }

    private struct TitleSnap
    {
        public TitleMenuState? State;
        public int SelectedIndex;
        public bool IsGamepad;
        public bool ShowLowDisk;
        public bool ShowExitConfirm;
        public string LowDiskText;
    }
}
