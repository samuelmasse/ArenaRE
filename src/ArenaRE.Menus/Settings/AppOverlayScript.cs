namespace ArenaRE;

/// <summary>Coordinates perf telemetry, F5 renderer toggling, hotkey suppression, and the F10 Display Settings modal.</summary>
[App]
public class AppOverlayScript(
    RootState rootState,
    RootKeyboard keyboard,
    RootUi ui,
    RootPerf perf,
    RootScripts scripts,
    AppRenderSettings renderSettings,
    AppOverlayInput overlayInput,
    AppPerfSection perfSection,
    AppDisplaySettingsController displaySettings) : Script
{
    /// <inheritdoc />
    public override float Order => 10f;

    /// <summary>Registers this overlay script with the engine root script scheduler.</summary>
    public void Attach() => scripts.Add(this);

    /// <summary>Unregisters this overlay script from the engine root script scheduler.</summary>
    public void Detach() => scripts.Remove(this);

    /// <inheritdoc />
    public override void Load() => perf.AddSection(perfSection);

    /// <inheritdoc />
    public override void Unload()
    {
        displaySettings.Close();
        perf.RemoveSection(perfSection);
        perf.SuppressHotkey = false;
        overlayInput.Reset();
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        var current = rootState.Current;
        var isTextEntry = current is ITextEntryScreen textScreen && textScreen.IsTextEntryActive;
        var canUseHotkeys = !perf.IsCapturingInput && !displaySettings.IsEditing && !isTextEntry;

        if (canUseHotkeys && keyboard.IsKeyPressed(Keys.F5))
            renderSettings.ToggleRenderMode();

        if (canUseHotkeys
            && keyboard.IsKeyPressed(Keys.F10)
            && (displaySettings.IsOpen || CanOpenDisplaySettings(current)))
        {
            displaySettings.Toggle();
        }
        else displaySettings.Update();

        perf.SuppressHotkey = isTextEntry || displaySettings.IsEditing;
        overlayInput.Update(
            perf.IsCapturingInput || displaySettings.IsOpen,
            ui.Mouse.Hovered != default,
            displaySettings.IsOpen);
    }

    private static bool CanOpenDisplaySettings(State state) =>
        state is TitleMenuState or LevelPlayState or MissingGameFilesState;
}
