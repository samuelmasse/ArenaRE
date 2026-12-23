namespace ArenaRE;

/// <summary>
/// Live data model and KBM/Controller input controller for the Modern Escape Menu (<c>OP.IMG</c>)
/// and Quit Confirmation dialog.
/// </summary>
[App]
public class ModernEscapeData(
    AppAudio audio,
    AppRenderSettings renderSettings,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus,
    ModernOverlayCoordinator overlays)
{
    /// <summary>Total stacked menu buttons in the left granite column.</summary>
    public const int ButtonCount = 7;
    /// <summary>Total quick option rows in the right granite column.</summary>
    public const int QuickOptionCount = 6;

    private static readonly string[] MenuLabels =
    [
        "RESUME GAME",
        "SAVE GAME",
        "LOAD GAME",
        "CONTROLS",
        "DISPLAY & AUDIO",
        "NEW GAME",
        "EXIT GAME",
    ];

    private EscapeSnap snap = new()
    {
        SfxText = "10",
        MusicText = "10",
        DetailText = "16",
        RendererText = "MODERN",
        UiModeText = "MODERN",
        SynthText = "MIDI",
    };

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets whether Quit Confirmation is currently active instead of the main Escape menu.</summary>
    public bool IsQuitConfirm => snap.IsQuitConfirm;
    /// <summary>Gets the currently highlighted main menu button index (0..6).</summary>
    public int SelectedIndex => snap.SelectedIndex;
    /// <summary>Gets whether keyboard/gamepad focus is currently on the right Quick Options column.</summary>
    public bool IsQuickOptionsFocused => snap.FocusCol == 1;
    /// <summary>Gets the currently highlighted Quick Option row (0..5) when <see cref="IsQuickOptionsFocused"/>.</summary>
    public int QuickOptionIndex => snap.QuickIndex;
    /// <summary>Gets the formatted classic green SFX volume numeral (0..10).</summary>
    public string SfxText => snap.SfxText;
    /// <summary>Gets the formatted classic green Music volume numeral (0..10).</summary>
    public string MusicText => snap.MusicText;
    /// <summary>Gets the formatted classic 3D Detail Rings value.</summary>
    public string DetailText => snap.DetailText;
    /// <summary>Gets the active detail ring segment count (0..10) for the flat 2D green bar.</summary>
    public int DetailSegments => snap.DetailSegments;
    /// <summary>Gets the current renderer toggle label.</summary>
    public string RendererText => snap.RendererText;
    /// <summary>Gets the current UI mode toggle label.</summary>
    public string UiModeText => snap.UiModeText;
    /// <summary>Gets the current music synthesizer label.</summary>
    public string SynthText => snap.SynthText;

    /// <summary>Gets the label for Escape menu button <paramref name="index"/>.</summary>
    public static string GetLabel(int index) => (uint)index < (uint)MenuLabels.Length ? MenuLabels[index] : string.Empty;

    /// <summary>Refreshes audio/detail/mode readouts and optionally polls Modern controls.</summary>
    public void Update(LevelPlayState play, bool pollInput = true)
    {
        snap.Play = play;
        snap.IsGamepadActive = menuFocus.IsGamepadActive;
        snap.IsQuitConfirm = play.CurrentModal == ActivePlayModal.QuitConfirm;
        snap.SfxText = ((audio.SfxVolumeLevel + 5) / 10).ToString(CultureInfo.InvariantCulture);
        snap.MusicText = ((audio.MusicVolumeLevel + 5) / 10).ToString(CultureInfo.InvariantCulture);

        var rings = play.RenderHelper.RenderHub.Renderer3D.DetailRings;
        snap.DetailText = rings.ToString(CultureInfo.InvariantCulture);
        var span = Math.Max(1, LevelClassic3DRenderer.MaxDetailRings - LevelClassic3DRenderer.MinDetailRings);
        snap.DetailSegments = Math.Clamp((int)MathF.Round((rings - LevelClassic3DRenderer.MinDetailRings) / (float)span * 10f), 1, 10);
        snap.RendererText = renderSettings.IsModern
            ? (snap.IsGamepadActive ? "MODERN" : "MODERN [F5]")
            : (snap.IsGamepadActive ? "CLASSIC" : "CLASSIC [F5]");
        snap.UiModeText = renderSettings.IsModernUiActive
            ? (snap.IsGamepadActive ? "MODERN" : "MODERN [F6]")
            : (snap.IsGamepadActive ? "CLASSIC" : "CLASSIC [F6]");
        snap.SynthText = audio.MusicBackend == ArenaMusicBackend.GeneralMidi
            ? (snap.IsGamepadActive ? "MIDI" : "MIDI [F7]")
            : (snap.IsGamepadActive ? "OPL2" : "OPL2 [F7]");

        if (pollInput)
            PollControls(play);
    }

    /// <summary>Executes Escape menu button <paramref name="index"/>.</summary>
    public void ActivateButton(int index)
    {
        if (snap.Play == null)
            return;

        snap.SelectedIndex = Math.Clamp(index, 0, ButtonCount - 1);
        var opts = snap.Play.ModalDispatcher.OptionsSave;

        switch (snap.SelectedIndex)
        {
            case 0: opts.ModernResume(); break;
            case 1: opts.ModernOpenSave(); break;
            case 2: opts.ModernOpenLoad(); break;
            case 3: overlays.Open(ModernOverlayKind.Controls); break;
            case 4: overlays.Open(ModernOverlayKind.DisplayAudio); break;
            case 5: opts.ModernNewGame(); break;
            case 6: opts.ModernRequestQuit(); break;
        }
    }

    /// <summary>Confirms or cancels exiting to desktop from the Quit Confirmation dialog.</summary>
    public void ConfirmQuit(bool quit) => snap.Play?.ModalDispatcher.OptionsSave.ModernConfirmQuit(quit);

    /// <summary>Steps SFX volume by +/-10% with sound preview.</summary>
    public void StepSfx(int dir) => snap.Play?.ModalDispatcher.OptionsSave.ModernAdjustSfx(dir * 10);

    /// <summary>Steps Music volume by +/-10%.</summary>
    public void StepMusic(int dir) => snap.Play?.ModalDispatcher.OptionsSave.ModernAdjustMusic(dir * 10);

    /// <summary>Steps 3D detail rings by +/-2.</summary>
    public void StepDetail(int dir)
    {
        if (snap.Play == null)
            return;

        var cur = snap.Play.RenderHelper.RenderHub.Renderer3D.DetailRings;
        snap.Play.ModalDispatcher.OptionsSave.ModernSetDetailRings(cur + dir * 2);
    }

    /// <summary>Toggles Renderer (0), UI Mode (1), or Music Synth (2).</summary>
    public void ToggleQuickOption(int kind)
    {
        if (kind == 0)
            renderSettings.ToggleRenderMode();
        else if (kind == 1)
            renderSettings.ToggleUiMode();
        else audio.ToggleMusicBackend();
    }

    /// <summary>Clears cached state on unmount.</summary>
    public void Reset()
    {
        snap.Play = null;
        snap.SelectedIndex = 0;
        snap.FocusCol = 0;
        snap.QuickIndex = 0;
    }

    private void PollControls(LevelPlayState play)
    {
        if (snap.IsQuitConfirm)
        {
            if (modernControls.MenuConfirm.WasPressed)
                ConfirmQuit(true);
            else if (modernControls.MenuCancel.WasPressed)
                ConfirmQuit(false);

            return;
        }

        if (modernControls.MenuCancel.WasPressed || modernControls.MenuStart.WasPressed)
        {
            play.ModalDispatcher.OptionsSave.ModernResume();
            return;
        }

        if (modernControls.MenuTabPrev.WasPressed || modernControls.MenuTabNext.WasPressed)
        {
            snap.FocusCol = menuFocus.ShowFocusHighlight && snap.FocusCol == 1 ? 0 : 1;
            menuFocus.ActivateKeyboardNavigation();
        }

        var nav = modernControls.MenuNavigate.DigitalStep;
        var adj = modernControls.MenuAdjust.DigitalStep;

        if (snap.FocusCol == 0)
        {
            if (nav.X > 0) { snap.FocusCol = 1; return; }
            if (nav.Y != 0) snap.SelectedIndex = menuFocus.StepWrapping(snap.SelectedIndex, nav.Y, ButtonCount);
            if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight) ActivateButton(snap.SelectedIndex);
            return;
        }

        if (nav.Y != 0)
            snap.QuickIndex = menuFocus.StepWrapping(snap.QuickIndex, nav.Y, QuickOptionCount);

        if (nav.X < 0 && snap.QuickIndex >= 3)
        {
            snap.FocusCol = 0;
            return;
        }

        var step = adj != 0 ? adj : nav.X;

        if (step != 0)
            AdjustQuickOption(step);
        else if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight)
            AdjustQuickOption(1);
    }

    private void AdjustQuickOption(int dir)
    {
        switch (snap.QuickIndex)
        {
            case 0: StepSfx(dir); break;
            case 1: StepMusic(dir); break;
            case 2: StepDetail(dir); break;
            case 3: ToggleQuickOption(0); break;
            case 4: ToggleQuickOption(1); break;
            case 5: ToggleQuickOption(2); break;
        }
    }

    private struct EscapeSnap
    {
        public LevelPlayState? Play;
        public string SfxText;
        public string MusicText;
        public string DetailText;
        public string RendererText;
        public string UiModeText;
        public string SynthText;
        public int SelectedIndex;
        public int FocusCol;
        public int QuickIndex;
        public int DetailSegments;
        public bool IsGamepadActive;
        public bool IsQuitConfirm;
    }
}
