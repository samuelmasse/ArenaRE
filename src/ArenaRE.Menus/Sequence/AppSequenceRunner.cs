namespace ArenaRE;

/// <summary>Shared interactive input, throttling, fade-out, and presentation controller for intro and story sequences.</summary>
[App]
public class AppSequenceRunner(
    AppAudio audio,
    AppLaunchOptions options,
    AppMenuHost host,
    AppSequencePlayer player)
{
    private readonly ClassicPaletteFade exitFade = new();
    private SequenceInputState state;
    private Action? onComplete;

    /// <summary>Gets the underlying sequence player.</summary>
    public AppSequencePlayer Player => player;

    /// <summary>Gets whether the active sequence (including any exit fade) has completed.</summary>
    public bool IsCompleted => state.IsCompleted;

    /// <summary>Starts playing <paramref name="steps"/> with background <paramref name="songName"/>.</summary>
    /// <param name="steps">Ordered sequence steps to execute.</param>
    /// <param name="songName">Background XMI track name.</param>
    /// <param name="stopMusicOnExit">Whether pressing Escape or completing the sequence stops active music.</param>
    /// <param name="completeAction">Callback invoked once playback or exit fade finishes.</param>
    public void Start(IReadOnlyList<SequenceStep> steps, string songName, bool stopMusicOnExit, Action completeAction)
    {
        exitFade.Reset();
        onComplete = completeAction;
        state = new()
        {
            AwaitingMouseRelease = host.Mouse.IsMainDown(),
            FrameDelayInterval = options.InitialFrameDelay > 0
                ? options.InitialFrameDelay * WorldClock.SecondsPerPitTick
                : 0.0,
            StopMusicOnExit = stopMusicOnExit,
        };

        audio.StopMusic();
        player.Start(steps);
        audio.PlayMusic(songName);
    }

    /// <summary>Handles skip/cancel input and advances the active sequence by <paramref name="delta"/> seconds.</summary>
    public void Update(double delta)
    {
        if (!host.IsOverlayCapturingInput && host.Keyboard.IsKeyPressed(Keys.F6))
            audio.ToggleMusicBackend();

        exitFade.Update(delta);

        if (exitFade.IsFadingOut)
            return;

        if (state.AwaitingMouseRelease && !host.Mouse.IsMainDown() && !host.Mouse.IsSecondaryDown())
            state.AwaitingMouseRelease = false;

        if (!host.IsOverlayCapturingInput && host.Keyboard.IsKeyPressed(Keys.Escape))
        {
            if (state.StopMusicOnExit)
                audio.StopMusic();

            exitFade.StartFadeOut(Complete);
            return;
        }

        var mouseClicked = host.CanAcceptRawClick && !state.AwaitingMouseRelease && host.Mouse.IsMainPressed();
        var keySkip = !host.IsOverlayCapturingInput
            && (host.Keyboard.IsKeyPressed(Keys.Space) || host.Keyboard.IsKeyPressed(Keys.Enter));

        if (keySkip || mouseClicked)
        {
            if (mouseClicked)
                state.AwaitingMouseRelease = true;

            player.SkipCurrentStep();
        }
        else AdvancePlayback(delta);

        if (player.IsFinished)
            Complete();
    }

    /// <summary>Presents the live classic framebuffer through the active exit fade.</summary>
    public void Render() => host.Presenter.Present(host.Screen, exitFade);

    private void AdvancePlayback(double delta)
    {
        if (state.FrameDelayInterval <= 0.0)
        {
            player.Update(delta);
            return;
        }

        state.DelayAccumulator += Math.Max(0.0, delta);

        if (state.DelayAccumulator < state.FrameDelayInterval)
            return;

        var stepDelta = state.DelayAccumulator;
        state.DelayAccumulator = 0.0;
        player.Update(stepDelta);
    }

    private void Complete()
    {
        state.IsCompleted = true;

        if (state.StopMusicOnExit)
            audio.StopMusic();

        onComplete?.Invoke();
    }
}
