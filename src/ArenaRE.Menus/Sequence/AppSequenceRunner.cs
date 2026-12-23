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

    /// <summary>Returns and clears accumulated PIT ticks waited across played FLIC movie frames.</summary>
    public uint ConsumeElapsedFlcPitTicks() => player.ConsumeElapsedFlcPitTicks();

    /// <summary>Starts playing <paramref name="steps"/> with background <paramref name="songName"/>.</summary>
    /// <param name="steps">Ordered sequence steps to execute.</param>
    /// <param name="songName">Background XMI track name.</param>
    /// <param name="stopMusicOnExit">Whether pressing Escape or completing the sequence stops active music.</param>
    /// <param name="completeAction">Callback invoked once playback or exit fade finishes.</param>
    public void Start(IReadOnlyList<SequenceStep> steps, string songName, bool stopMusicOnExit, Action completeAction) =>
        Start(steps, songName, stopMusicOnExit, false, completeAction);

    /// <summary>Starts playing <paramref name="steps"/> with background <paramref name="songName"/> and FLIC blit mode.</summary>
    /// <param name="steps">Ordered sequence steps to execute.</param>
    /// <param name="songName">Background XMI track name.</param>
    /// <param name="stopMusicOnExit">Whether pressing Escape or completing the sequence stops active music.</param>
    /// <param name="preserveFlcBackdrop">Whether FLIC movie frames preserve the existing backdrop via transparent zeros.</param>
    /// <param name="completeAction">Callback invoked once playback or exit fade finishes.</param>
    public void Start(
        IReadOnlyList<SequenceStep> steps,
        string songName,
        bool stopMusicOnExit,
        bool preserveFlcBackdrop,
        Action completeAction)
    {
        exitFade.Reset();
        onComplete = completeAction;
        state = new()
        {
            AwaitingMouseRelease = host.Mouse.IsMainDown(),
            FrameDelayInterval = !host.IsModernUiActive && options.InitialFrameDelay > 0
                ? options.InitialFrameDelay * WorldClock.SecondsPerPitTick
                : 0.0,
            StopMusicOnExit = stopMusicOnExit,
        };

        audio.StopMusic();
        player.Start(steps, preserveFlcBackdrop);
        audio.PlayMusic(songName);
    }

    /// <summary>Skips the current movie/slide step when driven by Modern UI controls.</summary>
    public void ModernSkipCurrentStep()
    {
        if (exitFade.IsFadingOut || state.IsCompleted)
            return;

        player.SkipCurrentStep(host.IsModernUiActive);
        StopMusicIfFinalStepFadingOut();

        if (player.IsFinished)
            Complete();
    }

    /// <summary>Cancels and fades out the active sequence when driven by Modern UI controls.</summary>
    public void ModernCancelSequence()
    {
        if (exitFade.IsFadingOut || state.IsCompleted)
            return;

        if (host.IsModernUiActive)
        {
            Complete();
            return;
        }

        if (state.StopMusicOnExit)
            audio.StopMusic();

        exitFade.StartFadeOut(Complete);
    }

    /// <summary>Handles skip/cancel input and advances the active sequence by <paramref name="delta"/> seconds.</summary>
    public void Update(double delta)
    {
        exitFade.Update(delta);

        if (exitFade.IsFadingOut)
            return;

        if (state.AwaitingMouseRelease && !host.Mouse.IsMainDown() && !host.Mouse.IsSecondaryDown())
            state.AwaitingMouseRelease = false;

        if (!host.IsOverlayCapturingInput && host.Controls.MenuCancel.WasPressed)
        {
            if (host.IsModernUiActive)
            {
                Complete();
                return;
            }

            if (state.StopMusicOnExit)
                audio.StopMusic();

            exitFade.StartFadeOut(Complete);
            return;
        }

        var mouseClicked = host.CanAcceptRawClick && !state.AwaitingMouseRelease && host.Mouse.IsMainPressed();
        var keySkip = !host.IsOverlayCapturingInput
            && (host.Controls.MenuAdvance.WasPressed || host.Controls.MenuConfirm.WasPressed);

        if (keySkip || mouseClicked)
        {
            if (mouseClicked)
                state.AwaitingMouseRelease = true;

            player.SkipCurrentStep(host.IsModernUiActive);
        }
        else AdvancePlayback(delta);

        StopMusicIfFinalStepFadingOut();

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

    private void StopMusicIfFinalStepFadingOut()
    {
        if (state.StopMusicOnExit && player.IsFadingOutFinalStep && audio.ActiveSongName != null)
            audio.StopMusic();
    }

    private void Complete()
    {
        state.IsCompleted = true;

        if (state.StopMusicOnExit)
            audio.StopMusic();

        onComplete?.Invoke();
    }
}
