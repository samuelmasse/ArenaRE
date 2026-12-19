namespace ArenaRE;

/// <summary>
/// Retro-2D stone Title Menu mounted over the classic <c>STARTGAM.MNU</c> backdrop when Modern UI is active,
/// offering Start New Game, Load Saved Game, independent Controls, Display &amp; Audio Settings, and Exit.
/// </summary>
[App]
public class ModernTitleView(
    ArenaRetroStyle style,
    ArenaRetroSprites sprites,
    AppModernControls modernControls,
    RootUiCursor uiCursor,
    ModernOverlayCoordinator overlays)
{
    private const int ButtonCount = 5;

    private TitleSnap snap = new() { LowDiskText = string.Empty };

    /// <summary>Polls gamepad/keyboard navigation and synchronizes title state from <paramref name="title"/>.</summary>
    public void Update(TitleMenuState title)
    {
        snap.State = title;
        snap.IsGamepad = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        snap.ShowLowDisk = title.IsLowDiskWarningShown;
        snap.LowDiskText = title.LowDiskMessage;

        if (snap.ShowLowDisk)
        {
            if (modernControls.MenuConfirm.WasPressed || modernControls.MenuCancel.WasPressed)
                title.ModernDismissLowDiskWarning();

            return;
        }

        var stepY = modernControls.MenuNavigate.DigitalStep.Y;

        if (stepY < 0)
            snap.SelectedIndex = (snap.SelectedIndex + ButtonCount - 1) % ButtonCount;
        else if (stepY > 0)
            snap.SelectedIndex = (snap.SelectedIndex + 1) % ButtonCount;

        if (modernControls.MenuConfirm.WasPressed)
            Activate(snap.SelectedIndex);
        else if (modernControls.MenuCancel.WasPressed)
            title.ModernExecuteAction(MainMenuAction.ExitGame);
    }

    /// <summary>Mounts the Modern Title Menu under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var dim)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            BuildMainSlab(dim);
            BuildLowDiskModal(dim);
        }

        return dim;
    }

    private void BuildMainSlab(EntMut dim)
    {
        Node(dim, out var slab)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((580f, 580f))
            .PaddingV((36f, 22f, 36f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(12f);
        style.GranitePanel(slab, addRivets: true);
        {
            BuildLogoHeader(slab);
            BuildMenuButtons(slab);
            BuildFooter(slab);
        }
    }

    private void BuildLogoHeader(EntMut slab)
    {
        Node(slab, out var box)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 134f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(6f);
        {
            Node(box)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((420f, 98f))
                .TextureF(() => sprites.ArenaLogo);

            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 24f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextV("THE ELDER SCROLLS: ARENA");
        }
    }

    private void BuildMenuButtons(EntMut slab)
    {
        Node(slab, out var list)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .PaddingV((24f, 6f, 24f, 4f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(10f);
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
            .SizeV((0f, 58f))
            .TextV(label)
            .OnClickF(() => Activate(index));
        style.StoneButton(btn, index, () => snap.SelectedIndex == index, isDanger: isDanger);
        btn.Mutate().FontSizeV(22);
    }

    private void BuildFooter(EntMut slab)
    {
        Node(slab, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(18f);
        {
            Node(footer, out var kbm)
                .IsDisabledF(() => snap.IsGamepad)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.AddKeycapPrompt(kbm, "F5", "3D Mode");
                style.AddKeycapPrompt(kbm, "F6", "Classic UI");
                style.AddKeycapPrompt(kbm, "F10", "Settings");
            }

            Node(footer, out var pad)
                .IsDisabledF(() => !snap.IsGamepad)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(18f);
            {
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, ArenaRetroPalette.FocusText, "Select");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, ArenaRetroPalette.FocusText, "Exit");
            }
        }
    }

    private void BuildLowDiskModal(EntMut dim)
    {
        Node(dim, out var box)
            .IsFloatingV(true)
            .IsDisabledF(() => !snap.ShowLowDisk)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((560f, 240f))
            .PaddingV((24f, 20f, 24f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(14f);
        style.GranitePanel(box, addRivets: true);
        {
            Node(box)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(20)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextV("DISK SPACE NOTICE");

            Node(box)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Body)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(() => snap.LowDiskText);

            Node(box, out var ok)
                .SizeWeightTypeV(SizeWeightType.Self)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((190f, 44f))
                .TextV("CONTINUE")
                .OnClickF(() => snap.State?.ModernDismissLowDiskWarning());
            style.StoneButton(ok, 1, () => true, isDanger: false);
            ok.Mutate().FontSizeV(18);
        }
    }

    private void Activate(int index)
    {
        snap.SelectedIndex = index;

        switch (index)
        {
            case 0:
                snap.State?.ModernExecuteAction(MainMenuAction.StartNewGame);
                break;
            case 1:
                snap.State?.ModernExecuteAction(MainMenuAction.LoadGame);
                break;
            case 2:
                overlays.Open(ModernOverlayKind.Controls);
                break;
            case 3:
                overlays.Open(ModernOverlayKind.DisplayAudio);
                break;
            case 4:
                snap.State?.ModernExecuteAction(MainMenuAction.ExitGame);
                break;
        }
    }

    private struct TitleSnap
    {
        public TitleMenuState? State;
        public int SelectedIndex;
        public bool IsGamepad;
        public bool ShowLowDisk;
        public string LowDiskText;
    }
}
