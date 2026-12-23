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

    private EscapeNavState nav;
    private EscapeLabels labels = new()
    {
        SfxText = "10",
        MusicText = "10",
        DetailText = "16",
        RendererText = "MODERN",
        UiModeText = "MODERN",
        SynthText = "MIDI",
    };

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => nav.IsGamepadActive;
    /// <summary>Gets whether Quit Confirmation is currently active instead of the main Escape menu.</summary>
    public bool IsQuitConfirm => nav.IsQuitConfirm;
    /// <summary>Gets the currently highlighted main menu button index (0..6).</summary>
    public int SelectedIndex => nav.SelectedIndex;
    /// <summary>Gets whether keyboard/gamepad focus is currently on the right Quick Options column.</summary>
    public bool IsQuickOptionsFocused => nav.FocusCol == 1;
    /// <summary>Gets the currently highlighted Quick Option row (0..5) when <see cref="IsQuickOptionsFocused"/>.</summary>
    public int QuickOptionIndex => nav.QuickIndex;
    /// <summary>Gets the formatted classic green SFX volume numeral (0..10).</summary>
    public string SfxText => labels.SfxText;
    /// <summary>Gets the formatted classic green Music volume numeral (0..10).</summary>
    public string MusicText => labels.MusicText;
    /// <summary>Gets the formatted classic 3D Detail Rings value.</summary>
    public string DetailText => labels.DetailText;
    /// <summary>Gets the active detail ring segment count (0..10) for the flat 2D green bar.</summary>
    public int DetailSegments => labels.DetailSegments;
    /// <summary>Gets the current renderer toggle label.</summary>
    public string RendererText => labels.RendererText;
    /// <summary>Gets the current UI mode toggle label.</summary>
    public string UiModeText => labels.UiModeText;
    /// <summary>Gets the current music synthesizer label.</summary>
    public string SynthText => labels.SynthText;

    /// <summary>Gets the label for Escape menu button <paramref name="index"/>.</summary>
    public static string GetLabel(int index) => (uint)index < (uint)MenuLabels.Length ? MenuLabels[index] : string.Empty;

    /// <summary>Refreshes audio/detail/mode readouts and polls Modern controls.</summary>
    public void Update(LevelPlayState play) => Update(play, true);

    /// <summary>Refreshes audio/detail/mode readouts and optionally polls Modern controls.</summary>
    public void Update(LevelPlayState play, bool pollInput)
    {
        nav.Play = play;
        nav.IsGamepadActive = menuFocus.IsGamepadActive;
        nav.IsQuitConfirm = play.CurrentModal == ActivePlayModal.QuitConfirm;
        labels.SfxText = ((audio.SfxVolumeLevel + 5) / 10).ToString(CultureInfo.InvariantCulture);
        labels.MusicText = ((audio.MusicVolumeLevel + 5) / 10).ToString(CultureInfo.InvariantCulture);

        var rings = play.RenderHelper.RenderHub.Renderer3D.DetailRings;
        labels.DetailText = rings.ToString(CultureInfo.InvariantCulture);
        var span = Math.Max(1, LevelClassic3DRenderer.MaxDetailRings - LevelClassic3DRenderer.MinDetailRings);
        labels.DetailSegments = Math.Clamp((int)MathF.Round((rings - LevelClassic3DRenderer.MinDetailRings) / (float)span * 10f), 1, 10);
        labels.RendererText = renderSettings.IsModern
            ? (nav.IsGamepadActive ? "MODERN" : "MODERN [F5]")
            : (nav.IsGamepadActive ? "CLASSIC" : "CLASSIC [F5]");
        labels.UiModeText = renderSettings.IsModernUiActive
            ? (nav.IsGamepadActive ? "MODERN" : "MODERN [F6]")
            : (nav.IsGamepadActive ? "CLASSIC" : "CLASSIC [F6]");
        labels.SynthText = audio.MusicBackend == ArenaMusicBackend.GeneralMidi
            ? (nav.IsGamepadActive ? "MIDI" : "MIDI [F7]")
            : (nav.IsGamepadActive ? "OPL2" : "OPL2 [F7]");

        if (pollInput)
            PollControls(play);
    }

    /// <summary>Executes Escape menu button <paramref name="index"/>.</summary>
    public void ActivateButton(int index)
    {
        if (nav.Play == null)
            return;

        nav.SelectedIndex = Math.Clamp(index, 0, ButtonCount - 1);
        var opts = nav.Play.ModalDispatcher.OptionsSave;

        switch (nav.SelectedIndex)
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
    public void ConfirmQuit(bool quit) => nav.Play?.ModalDispatcher.OptionsSave.ModernConfirmQuit(quit);

    /// <summary>Steps SFX volume by +/-10% with sound preview.</summary>
    public void StepSfx(int dir) => nav.Play?.ModalDispatcher.OptionsSave.ModernAdjustSfx(dir * 10);

    /// <summary>Steps Music volume by +/-10%.</summary>
    public void StepMusic(int dir) => nav.Play?.ModalDispatcher.OptionsSave.ModernAdjustMusic(dir * 10);

    /// <summary>Steps 3D detail rings by +/-2.</summary>
    public void StepDetail(int dir)
    {
        if (nav.Play == null)
            return;

        var cur = nav.Play.RenderHelper.RenderHub.Renderer3D.DetailRings;
        nav.Play.ModalDispatcher.OptionsSave.ModernSetDetailRings(cur + dir * 2);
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
        nav.Play = null;
        nav.SelectedIndex = 0;
        nav.FocusCol = 0;
        nav.QuickIndex = 0;
    }

    private void PollControls(LevelPlayState play)
    {
        if (nav.IsQuitConfirm)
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
            nav.FocusCol = menuFocus.ShowFocusHighlight && nav.FocusCol == 1 ? 0 : 1;
            menuFocus.ActivateKeyboardNavigation();
        }

        var step = modernControls.MenuNavigate.DigitalStep;

        if (nav.FocusCol == 0)
            PollLeftColumn(step);
        else PollRightColumn(step, modernControls.MenuAdjust.DigitalStep);
    }

    private void PollLeftColumn(Vec2i step)
    {
        if (step.X > 0)
        {
            nav.FocusCol = 1;
            return;
        }

        if (step.Y != 0)
            nav.SelectedIndex = menuFocus.StepWrapping(nav.SelectedIndex, step.Y, ButtonCount);

        if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight)
            ActivateButton(nav.SelectedIndex);
    }

    private void PollRightColumn(Vec2i step, int adj)
    {
        if (step.Y != 0)
            nav.QuickIndex = menuFocus.StepWrapping(nav.QuickIndex, step.Y, QuickOptionCount);

        if (step.X < 0 && nav.QuickIndex >= 3)
        {
            nav.FocusCol = 0;
            return;
        }

        var dir = adj != 0 ? adj : step.X;

        if (dir != 0)
            AdjustQuickOption(dir);
        else if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight)
            AdjustQuickOption(1);
    }

    private void AdjustQuickOption(int dir)
    {
        switch (nav.QuickIndex)
        {
            case 0: StepSfx(dir); break;
            case 1: StepMusic(dir); break;
            case 2: StepDetail(dir); break;
            case 3: ToggleQuickOption(0); break;
            case 4: ToggleQuickOption(1); break;
            case 5: ToggleQuickOption(2); break;
        }
    }

    private struct EscapeNavState
    {
        public LevelPlayState? Play;
        public int SelectedIndex;
        public int FocusCol;
        public int QuickIndex;
        public bool IsGamepadActive;
        public bool IsQuitConfirm;
    }

    private struct EscapeLabels
    {
        public string SfxText;
        public string MusicText;
        public string DetailText;
        public string RendererText;
        public string UiModeText;
        public string SynthText;
        public int DetailSegments;
    }
}
