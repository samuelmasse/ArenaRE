namespace ArenaRE;

/// <summary>Plays Ria Silmane dreams, Staff Piece visions, Jagar Tharn warnings, and the Imperial Palace audience reveal.</summary>
[World]
public class VisionState(
    AppAudio audio,
    AppMenuHost host,
    AppCutsceneMediaPlayer media,
    WorldSession session,
    WorldVisionPlaybackController playback) : State
{
    private readonly VisionRuntime runtime = new();

    /// <summary>Gets whether the vision sequence (including exit fade) has completed.</summary>
    public bool IsCompleted => runtime.Flags.IsCompleted;

    /// <summary>Gets whether a vision pre-present hold or exit fade is currently running.</summary>
    public bool IsFading => runtime.Buffers.Fade.IsFading || runtime.Buffers.Fade.IsFadingOut;

    /// <summary>Gets whether a held input cancelled a non-looping pre-movie on entry.</summary>
    public bool WasPreMovieCancelled => runtime.Buffers.CancelledBackdrop != null;

    /// <summary>Gets whether this vision returns to the active 3D level when finished.</summary>
    public bool IsReturnToActiveLevel => runtime.Flags.ReturnToActiveLevel;

    /// <summary>Gets the PIT tick delay per FLIC frame for the active vision segment movie.</summary>
    public int CurrentFrameDelayTicks => runtime.Flic.Movie != null
        ? ClassicFlicTiming.ComputeFrameDelayTicks(runtime.Flic.Movie.SpeedMs)
        : 2;

    /// <summary>Gets whether the active looping FLIC is holding frame 1 for a single vertical retrace.</summary>
    public bool IsPendingShortHold => runtime.Flic.PendingPostLoopFrame1ShortHold;

    /// <summary>Gets whether the current vision segment has active subtitle lines ready to display in Modern UI.</summary>
    public bool HasActiveSubtitles => runtime.Flags.PrePresentStage == 0 && runtime.Flags.HasSubtitles && runtime.Lines.Count > 0;

    /// <summary>Gets whether the active vision uses Ria Silmane's ethereal blue subtitle tint.</summary>
    public bool IsRiaBlueSubtitle => runtime.Subtitles.TextColorIndex == VisionCatalog.RiaVisionTextColor;

    /// <summary>Formats the currently visible subtitle page text for crisp Modern UI rendering.</summary>
    public string ModernGetSubtitleText()
    {
        if (!HasActiveSubtitles || runtime.Subtitles.LineOffset >= runtime.Lines.Count)
            return string.Empty;

        var count = Math.Min(VisionCatalog.LinesPerPage, runtime.Lines.Count - runtime.Subtitles.LineOffset);
        return string.Join('\n', runtime.Lines.GetRange(runtime.Subtitles.LineOffset, count));
    }

    /// <summary>Configures this state with an explicit <see cref="VisionRequest"/> before entering it.</summary>
    public void Configure(VisionRequest request) => runtime.ConfiguredRequest = request;

    /// <summary>Advances subtitle page or skips the active vision segment for Modern UI/gamepad controls.</summary>
    public void ModernAdvanceOrSkip()
    {
        if (runtime.Buffers.Fade.IsFading || runtime.Buffers.Fade.IsFadingOut)
            return;

        if (!media.TryAdvancePageManually(ref runtime.Subtitles, runtime.Lines.Count))
            playback.AdvanceSegment(runtime);
    }

    /// <summary>Skips the active vision segment immediately for Modern UI/gamepad cancel controls.</summary>
    public void ModernCancel()
    {
        if (runtime.Buffers.Fade.IsFading || runtime.Buffers.Fade.IsFadingOut)
            return;

        playback.AdvanceSegment(runtime);
    }

    /// <inheritdoc />
    public override void Load() => playback.Load(runtime);

    /// <inheritdoc />
    public override void Unload() => playback.Unload(runtime);

    /// <inheritdoc />
    public override void Update(double delta)
    {
        audio.StepAudio(delta);

        var fade = runtime.Buffers.Fade;
        fade.Update(delta);

        if (fade.IsFading || fade.IsFadingOut || runtime.Flags.IsCompleted)
            return;

        var controls = host.Controls;

        if (runtime.Flags.WaitingCancelKeyRelease)
        {
            if (!controls.MenuAdvance.IsDown && !controls.MenuConfirm.IsDown)
            {
                runtime.Flags.WaitingCancelKeyRelease = false;
                playback.AdvanceSegment(runtime);
            }

            return;
        }

        if (!host.IsOverlayCapturingInput && controls.MenuCancel.WasPressed)
        {
            playback.AdvanceSegment(runtime);
            return;
        }

        if (AdvanceMovieAndCheckFinished(delta))
        {
            playback.AdvanceSegment(runtime);
            return;
        }

        HandlePlaybackInput();
    }

    /// <inheritdoc />
    public override void Render() => playback.RenderFrame(runtime);

    private bool AdvanceMovieAndCheckFinished(double delta)
    {
        var clipBottom = WorldVisionPlaybackController.GetActiveClipBottom(runtime);
        var finishedMovie = media.AdvanceMovieFrame(
            delta, ref runtime.Flic, runtime.Buffers.VramPixels, clipBottom, true, runtime.Flags.LoopMovie);

        if (media.LastAdvancedPitTicks > 0)
        {
            session.Clock.AdvanceBiosTicks(media.LastAdvancedPitTicks);
            session.Clock.ResetPitTicksOnly();
        }

        if (finishedMovie)
            return true;

        return WorldVisionPlaybackController.IsCurrentPreMovie(runtime)
            && !runtime.Flags.LoopMovie
            && runtime.Flic.Movie != null
            && runtime.Flic.Decoder != null
            && runtime.Flic.Decoder.CurrentFrame >= Math.Min(runtime.Flic.Movie.FrameCount, runtime.Flic.Movie.Frames.Count) - 1;
    }

    private void HandlePlaybackInput()
    {
        var controls = host.Controls;

        if (!host.IsOverlayCapturingInput && (controls.MenuAdvance.WasPressed || controls.MenuConfirm.WasPressed))
        {
            if (!host.IsModernUiActive && (controls.MenuAdvance.IsDown || controls.MenuConfirm.IsDown))
                runtime.Flags.WaitingCancelKeyRelease = true;
            else playback.AdvanceSegment(runtime);

            return;
        }

        if (host.CanAcceptRawClick && host.Mouse.IsMainPressed())
        {
            if (!media.TryAdvancePageManually(ref runtime.Subtitles, runtime.Lines.Count))
                playback.AdvanceSegment(runtime);

            return;
        }

        if (runtime.Subtitles.HasSpeech && !audio.IsSpeechPlaying)
        {
            if (media.AdvanceSpeechHalf(ref runtime.Subtitles, runtime.Lines.Count, runtime.Flags.LoopMovie))
                playback.AdvanceSegment(runtime);
        }
    }
}
