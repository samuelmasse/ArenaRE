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
    RootUiCursor uiCursor,
    ModernOverlayCoordinator overlays)
{
    /// <summary>Total stacked menu buttons in the left granite column.</summary>
    public const int ButtonCount = 7;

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
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        snap.IsQuitConfirm = play.CurrentModal == ActivePlayModal.QuitConfirm;
        snap.SfxText = ((audio.SfxVolumeLevel + 5) / 10).ToString(CultureInfo.InvariantCulture);
        snap.MusicText = ((audio.MusicVolumeLevel + 5) / 10).ToString(CultureInfo.InvariantCulture);

        var rings = play.RenderHelper.RenderHub.Renderer3D.DetailRings;
        snap.DetailText = rings.ToString(CultureInfo.InvariantCulture);
        var span = Math.Max(1, LevelClassic3DRenderer.MaxDetailRings - LevelClassic3DRenderer.MinDetailRings);
        snap.DetailSegments = Math.Clamp((int)MathF.Round((rings - LevelClassic3DRenderer.MinDetailRings) / (float)span * 10f), 1, 10);
        snap.RendererText = renderSettings.IsModern ? "MODERN [F5]" : "CLASSIC [F5]";
        snap.UiModeText = renderSettings.IsModernUiActive ? "MODERN [F6]" : "CLASSIC [F6]";
        snap.SynthText = audio.MusicBackend == ArenaMusicBackend.GeneralMidi ? "MIDI [F7]" : "OPL2 [F7]";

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

        var navY = modernControls.MenuNavigate.DigitalStep.Y;

        if (navY != 0)
            snap.SelectedIndex = (snap.SelectedIndex + navY + ButtonCount) % ButtonCount;

        if (modernControls.MenuConfirm.WasPressed)
            ActivateButton(snap.SelectedIndex);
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
        public int DetailSegments;
        public bool IsGamepadActive;
        public bool IsQuitConfirm;
    }
}
