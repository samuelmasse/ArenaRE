namespace ArenaRE;

/// <summary>Executes Title Menu audio, logging, exit, load, and new-game transitions.</summary>
[App]
public class AppTitleMenuActions(
    Log log,
    RootScreen screen,
    RootState rootState,
    AppScope app,
    AppAudio audio,
    AppWorldLifecycle lifecycle)
{
    /// <summary>Starts title menu background music and logs entry.</summary>
    public void OnEntered(string songName, int initialFrameDelay)
    {
        audio.PlayMusic(songName);
        log.Info(initialFrameDelay > 0
            ? $"Entered ArenaRE Title Menu (frame delay {initialFrameDelay})."
            : "Entered ArenaRE Title Menu.");
    }

    /// <summary>Toggles the active music synthesizer backend.</summary>
    public void ToggleMusicBackend() => audio.ToggleMusicBackend();

    /// <summary>Logs the selected title menu action before exit fade begins.</summary>
    public void LogSelection(MainMenuAction action) => log.Info($"Title Menu action selected: {action}");

    /// <summary>Dispatches the selected title menu action once exit fade completes.</summary>
    public void ExecuteAction(MainMenuAction action)
    {
        if (action == MainMenuAction.ExitGame)
        {
            audio.StopMusic();
            screen.Close();
        }
        else if (action == MainMenuAction.LoadGame)
        {
            audio.StopMusic();
            lifecycle.OpenLoadScreen(true);
        }
        else if (action == MainMenuAction.StartNewGame)
        {
            if (app != null)
                rootState.Current = app.New<OpeningStoryState>();
        }
    }
}
