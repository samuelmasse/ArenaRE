namespace ArenaRE;

/// <summary>
/// Renders crisp atmospheric serif subtitles and epilogue scrolls over Ria Silmane visions and
/// Victory/Defeat cutscenes when Modern UI (<c>F6</c>) is active, replacing jagged low-res bitmap text.
/// </summary>
[App]
public class ModernCutsceneView(
    ArenaRetroStyle style,
    ArenaRetroScrollText scrollText,
    AppModernControls modernControls,
    RootUiCursor uiCursor)
{
    private readonly ModernTextScroll epilogueScroll = new();
    private CutsceneSnap snap = new() { Text = string.Empty };

    /// <summary>Refreshes subtitle text and polls Modern confirm/cancel controls for <paramref name="vision"/>.</summary>
    public void UpdateVision(VisionState vision) => UpdateVision(vision, true);

    /// <summary>Refreshes subtitle text and optionally polls Modern confirm/cancel controls for <paramref name="vision"/>.</summary>
    public void UpdateVision(VisionState vision, bool pollInput)
    {
        snap.Text = vision.ModernGetSubtitleText();
        snap.IsRiaBlue = vision.IsRiaBlueSubtitle;
        snap.IsFullScreen = false;
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;

        if (!pollInput)
            return;

        if (modernControls.MenuConfirm.WasPressed)
            vision.ModernAdvanceOrSkip();
        else if (modernControls.MenuCancel.WasPressed)
            vision.ModernCancel();
    }

    /// <summary>Refreshes subtitle or epilogue text and polls Modern controls for <paramref name="ending"/>.</summary>
    public void UpdateEnding(EndingSequenceState ending) => UpdateEnding(ending, true);

    /// <summary>Refreshes subtitle or epilogue text and optionally polls Modern controls for <paramref name="ending"/>.</summary>
    public void UpdateEnding(EndingSequenceState ending, bool pollInput)
    {
        snap.Text = ending.ModernGetSubtitleText();
        snap.IsRiaBlue = !ending.IsVictory && !ending.IsFullScreenEpilogue;
        snap.IsFullScreen = ending.IsFullScreenEpilogue;
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;

        if (!pollInput)
            return;

        if (modernControls.MenuConfirm.WasPressed || modernControls.MenuCancel.WasPressed)
            ending.ModernAdvanceOrFinish();
    }

    /// <summary>Clears cached cutscene subtitle text on unmount.</summary>
    public void Reset()
    {
        snap = new() { Text = string.Empty };
        epilogueScroll.Reset();
    }

    /// <summary>Mounts the Modern cutscene subtitle overlay under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .SizeRelativeV((1f, 1f))
            .InnerSizingV(InnerSizing.None);
        {
            Node(root)
                .IsFloatingV(true)
                .IsDisabledF(() => snap.IsFullScreen || snap.Text.Length == 0)
                .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
                .OffsetV((0f, -26f))
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitWidth(root, 940f, 0f, 36f))
                .SizeTextRelativeV((0f, 1f))
                .TextPaddingV((12f, 6f, 12f, 6f))
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(22)
                .TextAlignmentV(Alignment.Center)
                .TextColorF(() => snap.IsRiaBlue ? ArenaRetroPalette.VisionBlue : ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => snap.Text);

            Node(root, out var epilogue)
                .IsFloatingV(true)
                .IsDisabledF(() => !snap.IsFullScreen || snap.Text.Length == 0)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitSize(root, 880f, 520f, 36f, 64f))
                .PaddingV((42f, 32f, 34f, 32f));
            style.Parchment.ParchmentFrame(epilogue);
            {
                scrollText.Add(epilogue, epilogueScroll, new(
                    () => snap.Text,
                    style.Fonts.Body,
                    22,
                    () => ArenaRetroPalette.DarkInk,
                    () => Alignment.Left | Alignment.Top,
                    true,
                    true,
                    0f));
            }

            Node(root)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Bottom | Alignment.Right)
                .OffsetV((-18f, -6f))
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 20f))
                .FontV(style.Fonts.Glyph)
                .FontSizeV(12)
                .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.DimLogGold)
                .TextShadowOffsetV((1f, 1f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => snap.IsGamepadActive ? "(A) Continue   (B) Skip" : "[Enter] Continue   [Esc] Skip");
        }

        return root;
    }

    private struct CutsceneSnap
    {
        public string Text;
        public bool IsRiaBlue;
        public bool IsFullScreen;
        public bool IsGamepadActive;
    }
}
