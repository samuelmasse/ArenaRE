namespace ArenaRE;

/// <summary>
/// Renders crisp atmospheric serif subtitles and epilogue scrolls over Ria Silmane visions and
/// Victory/Defeat cutscenes when Modern UI (<c>F6</c>) is active, replacing jagged low-res bitmap text.
/// </summary>
[App]
public class ModernCutsceneView(ArenaRetroStyle style, AppModernControls modernControls)
{
    private CutsceneSnap snap = new() { Text = string.Empty };

    /// <summary>Refreshes subtitle text and optionally polls Modern confirm/cancel controls for <paramref name="vision"/>.</summary>
    public void UpdateVision(VisionState vision, bool pollInput = true)
    {
        snap.Text = vision.ModernGetSubtitleText();
        snap.IsRiaBlue = vision.IsRiaBlueSubtitle;
        snap.IsFullScreen = false;

        if (!pollInput)
            return;

        if (modernControls.MenuConfirm.WasPressed)
            vision.ModernAdvanceOrSkip();
        else if (modernControls.MenuCancel.WasPressed)
            vision.ModernCancel();
    }

    /// <summary>Refreshes subtitle or epilogue text and optionally polls Modern controls for <paramref name="ending"/>.</summary>
    public void UpdateEnding(EndingSequenceState ending, bool pollInput = true)
    {
        snap.Text = ending.ModernGetSubtitleText();
        snap.IsRiaBlue = !ending.IsVictory && !ending.IsFullScreenEpilogue;
        snap.IsFullScreen = ending.IsFullScreenEpilogue;

        if (!pollInput)
            return;

        if (modernControls.MenuConfirm.WasPressed || modernControls.MenuCancel.WasPressed)
            ending.ModernAdvanceOrFinish();
    }

    /// <summary>Clears cached cutscene subtitle text on unmount.</summary>
    public void Reset() => snap = new() { Text = string.Empty };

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
                .OffsetV((0f, -6f))
                .SizeRelativeV(Vec2.Zero)
                .SizeV((940f, 94f))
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
                .SizeV((880f, 520f))
                .PaddingV((42f, 32f, 42f, 32f));
            style.Parchment.ParchmentFrame(epilogue);
            {
                Node(epilogue)
                    .SizeRelativeV((1f, 1f))
                    .TextWrapV(true)
                    .FontV(style.Fonts.Body)
                    .FontSizeV(22)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextShadowOffsetV((1f, 1f))
                    .TextShadowColorV(ArenaRetroPalette.ParchmentBevelLight)
                    .TextF(() => snap.Text);
            }
        }

        return root;
    }

    private struct CutsceneSnap
    {
        public string Text;
        public bool IsRiaBlue;
        public bool IsFullScreen;
    }
}
