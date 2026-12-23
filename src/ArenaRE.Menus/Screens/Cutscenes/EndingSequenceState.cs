namespace ArenaRE;

/// <summary>Plays Arena's Victory Finale cutscene sequence and post-victory epilogue, or the Defeat vision.</summary>
[World]
public class EndingSequenceState(
    AppAudio audio,
    AppMenuHost host,
    AppCutsceneMediaPlayer media,
    AppCutsceneSlideLoader slideLoader,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    WorldAreaTransitions transitions) : State
{
    private const int VictoryEntryBlackHoldRetraces = 4;
    private const int VictoryPostHouseExitBlackRetraces = 78;
    private const int DefeatPreMusicBlackHoldRetraces = 3;
    private const int DefeatFadeToBlackRetraces =
        ClassicPaletteFade.ReadPaletteLeadRetraces + ClassicPaletteFade.DefaultFadeOutSteps * ClassicPaletteFade.FastFadeRetraces;

    private readonly EndingRuntime runtime = new();

    /// <summary>Gets whether this sequence is configured for Victory (true) or Defeat (false).</summary>
    public bool IsVictory => runtime.ConfiguredVictory;

    /// <summary>Gets whether a palette fade, black hold, or split-DAC upload is running.</summary>
    public bool IsFading => runtime.Buffers.Fade.IsFading || runtime.Buffers.Fade.IsFadingOut;

    /// <summary>Gets the 0-based index of the active ending slide.</summary>
    public int SlideIndex => runtime.Flags.SlideIndex;

    /// <summary>Gets whether the current slide is waiting for Space/Enter release before advancing.</summary>
    public bool IsWaitingCancelKeyRelease => runtime.Flags.WaitingCancelKeyRelease;

    /// <summary>Gets whether post-victory exit is waiting for the final game-frame tick before entering Imperial City.</summary>
    public bool IsWaitingExitPitTick => runtime.Flags.WaitingExitPitTick;

    /// <summary>Gets whether the active ending slide has subtitle or epilogue text ready to display in Modern UI.</summary>
    public bool HasActiveSubtitles => runtime.Flags.PrePresentStage == 0 && runtime.Lines.Count > 0;

    /// <summary>Gets whether the active ending slide displays the full-screen victory epilogue overlay.</summary>
    public bool IsFullScreenEpilogue => runtime.Subtitles.IsFullScreenOverlay;

    /// <summary>Gets whether the active looping FLIC is holding frame 1 for a single vertical retrace.</summary>
    public bool IsPendingShortHold => runtime.Flic.PendingPostLoopFrame1ShortHold;

    /// <summary>Gets the PIT tick delay per FLIC frame for the active ending slide movie.</summary>
    public int CurrentFrameDelayTicks => runtime.Flic.Movie != null
        ? ClassicFlicTiming.ComputeFrameDelayTicks(runtime.Flic.Movie.SpeedMs)
        : 2;

    /// <summary>Formats the currently visible ending subtitle or epilogue text for crisp Modern UI rendering.</summary>
    public string ModernGetSubtitleText()
    {
        if (!HasActiveSubtitles)
            return string.Empty;

        if (runtime.Subtitles.IsFullScreenOverlay)
            return string.Join('\n', runtime.Lines);

        if (runtime.Subtitles.LineOffset >= runtime.Lines.Count)
            return string.Empty;

        var count = Math.Min(VisionCatalog.LinesPerPage, runtime.Lines.Count - runtime.Subtitles.LineOffset);
        return string.Join('\n', runtime.Lines.GetRange(runtime.Subtitles.LineOffset, count));
    }

    /// <summary>Configures victory vs defeat sequence before entering this state.</summary>
    public void Configure(bool isVictory) => runtime.ConfiguredVictory = isVictory;

    /// <summary>Advances the active ending slide or finishes the full-screen epilogue for Modern UI/gamepad controls.</summary>
    public void ModernAdvanceOrFinish()
    {
        if (runtime.Buffers.Fade.IsFading || runtime.Buffers.Fade.IsFadingOut || runtime.Flags.WaitingExitPitTick)
            return;

        if (runtime.Subtitles.IsFullScreenOverlay)
            FinishEnding();
        else AdvanceSlide();
    }

    /// <inheritdoc />
    public override void Load()
    {
        runtime.Lines.Clear();
        runtime.Buffers.VramPixels.AsSpan().Clear();
        runtime.Flags = new()
        {
            IsVictory = runtime.ConfiguredVictory,
            SlideIndex = -1,
        };
        CutsceneScriptBuilder.BuildEndingSlides(runtime.Flags.IsVictory, session.Quests.StaffPiecesCollected, runtime.Slides);

        if (runtime.Flags.IsVictory)
        {
            audio.PlayMusic(VisionCatalog.EmperorAudienceSongName);
            runtime.Flags.StartedMusic = true;

            if (!host.IsModernUiActive)
            {
                runtime.Flags.PrePresentStage = 2;
                runtime.Buffers.Fade.StartBlackHold(VictoryEntryBlackHoldRetraces, () =>
                {
                    runtime.Flags.PrePresentStage = 0;
                    runtime.Buffers.Fade.Reset();
                    AdvanceSlideImmediate();
                });
            }
            else AdvanceSlideImmediate();
        }
        else if (!host.IsModernUiActive)
        {
            audio.StopMusic();
            runtime.Flags.PrePresentStage = 2;
            runtime.Buffers.Fade.StartBlackHold(DefeatPreMusicBlackHoldRetraces, () =>
            {
                audio.PlayMusic(VisionCatalog.DefaultSongName);
                runtime.Flags.StartedMusic = true;
                runtime.Buffers.Fade.StartBlackHold(DefeatFadeToBlackRetraces, () =>
                {
                    runtime.Flags.PrePresentStage = 0;
                    runtime.Buffers.Fade.Reset();
                    AdvanceSlideImmediate();
                });
            });
        }
        else
        {
            audio.PlayMusic(VisionCatalog.DefaultSongName);
            runtime.Flags.StartedMusic = true;
            AdvanceSlideImmediate();
        }

        slideLoader.LogEndingStarted(runtime.Flags.IsVictory, runtime.Slides.Count);
    }

    /// <inheritdoc />
    public override void Unload()
    {
        audio.StopSpeech();

        if (runtime.Flags.StartedMusic)
        {
            audio.StopMusic();
            runtime.Flags.StartedMusic = false;
        }
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        audio.StepAudio(delta);

        var fade = runtime.Buffers.Fade;
        fade.Update(delta);

        if (fade.IsFading || fade.IsFadingOut)
            return;

        if (UpdateDeferredExits(delta))
            return;

        if (!host.IsOverlayCapturingInput && host.Controls.MenuCancel.WasPressed)
        {
            if (runtime.Subtitles.IsFullScreenOverlay)
                FinishEnding();
            else AdvanceSlide();

            return;
        }

        var clipBottom = runtime.Flags.IsVision ? VisionCatalog.MovieClipBottom + 1 : ClassicFramebuffer.Height;
        var finishedMovie = media.AdvanceMovieFrame(
            delta, ref runtime.Flic, runtime.Buffers.VramPixels, clipBottom, runtime.Flags.IsVision, runtime.Flags.LoopMovie);

        if (finishedMovie)
        {
            AdvanceSlide();
            return;
        }

        HandlePlaybackInput();
    }

    /// <inheritdoc />
    public override void Render() => slideLoader.RenderEndingFrame(runtime);

    private bool UpdateDeferredExits(double delta)
    {
        if (runtime.Flags.WaitingExitPitTick)
        {
            runtime.Flic.FrameTimer += Math.Max(0.0, delta);

            if (runtime.Flic.FrameTimer + 1e-9 >= LevelSimulation.SecondsPerGameFrame)
            {
                runtime.Flags.WaitingExitPitTick = false;
                FinishEndingImmediate();
            }

            return true;
        }

        if (runtime.Flags.WaitingCancelKeyRelease)
        {
            if (!host.Controls.MenuAdvance.IsDown && !host.Controls.MenuConfirm.IsDown)
            {
                runtime.Flags.WaitingCancelKeyRelease = false;
                AdvanceSlide();
            }

            return true;
        }

        return false;
    }

    private void HandlePlaybackInput()
    {
        var controls = host.Controls;

        if (!host.IsOverlayCapturingInput && (controls.MenuAdvance.WasPressed || controls.MenuConfirm.WasPressed))
        {
            if (runtime.Subtitles.IsFullScreenOverlay)
            {
                FinishEnding();
                return;
            }

            if (!host.IsModernUiActive && (controls.MenuAdvance.IsDown || controls.MenuConfirm.IsDown))
                runtime.Flags.WaitingCancelKeyRelease = true;
            else AdvanceSlide();

            return;
        }

        if (host.CanAcceptRawClick && host.Mouse.IsMainPressed())
        {
            if (runtime.Subtitles.IsFullScreenOverlay)
                FinishEnding();
            else if (!media.TryAdvancePageManually(ref runtime.Subtitles, runtime.Lines.Count))
                AdvanceSlide();

            return;
        }

        if (runtime.Subtitles.HasSpeech && !audio.IsSpeechPlaying)
        {
            if (media.AdvanceSpeechHalf(ref runtime.Subtitles, runtime.Lines.Count, runtime.Flags.LoopMovie))
                AdvanceSlide();
        }
    }

    private void AdvanceSlide()
    {
        audio.StopSpeech();

        if (runtime.Flags.SlideIndex + 1 >= runtime.Slides.Count)
        {
            FinishEnding();
            return;
        }

        if (host.IsModernUiActive)
        {
            AdvanceSlideImmediate();
            return;
        }

        var fadeBetween = (uint)runtime.Flags.SlideIndex < (uint)runtime.Slides.Count
            && runtime.Slides[runtime.Flags.SlideIndex].FadeOutAfter;
        var fade = runtime.Buffers.Fade;

        if (fadeBetween)
        {
            if (runtime.Slides[runtime.Flags.SlideIndex + 1].IsVision)
                fade.StartFullHold(ClassicPaletteFade.ReadPaletteLeadRetraces, () => fade.StartFadeOut(AdvanceSlideImmediate));
            else fade.StartFadeOut(AdvanceSlideImmediate);
        }
        else fade.StartFullHold(1, AdvanceSlideImmediate);
    }

    private void AdvanceSlideImmediate()
    {
        audio.StopSpeech();

        while (true)
        {
            runtime.Flags.SlideIndex++;

            if (runtime.Flags.SlideIndex >= runtime.Slides.Count)
            {
                FinishEndingImmediate();
                return;
            }

            var slide = runtime.Slides[runtime.Flags.SlideIndex];
            ResetSlideRuntime(slide);

            if (slide.TemplateId > 0)
            {
                var font = host.Ui.ArenaFont ?? host.Assets.DefaultFont;
                var expanded = session.TextEngine.GetRandomExpandedText(slide.TemplateId, session.Rng);
                runtime.Lines.AddRange(VisionCatalog.BuildWrappedLines(font, expanded));
            }

            if (slide.IsFlc)
            {
                if (!slideLoader.TryStartEndingFlcSlide(runtime, slide))
                    continue;

                return;
            }

            slideLoader.StartEndingImageSlide(runtime, slide);
            return;
        }
    }

    private void ResetSlideRuntime(EndingSlide slide)
    {
        runtime.Flic = default;
        runtime.Image = null;
        runtime.Flags.PrePresentStage = 0;
        runtime.Flags.IsVision = slide.IsVision;
        runtime.Flags.LoopMovie = slide.LoopMovie;
        runtime.Subtitles = new()
        {
            TemplateId = slide.TemplateId,
            TextColorIndex = slide.TextColorIndex,
            IsFullScreenOverlay = slide.IsFullScreenOverlayText,
        };
        runtime.Lines.Clear();
        runtime.Buffers.VramPixels.AsSpan().Clear();
    }

    private void FinishEnding()
    {
        if (host.IsModernUiActive)
        {
            FinishEndingImmediate();
            return;
        }

        audio.StopSpeech();
        var fade = runtime.Buffers.Fade;

        if (!runtime.Flags.IsVictory)
        {
            FinishEndingImmediate();
            return;
        }

        if (runtime.Flags.StartedMusic)
        {
            audio.StopMusic();
            runtime.Flags.StartedMusic = false;
        }

        Span<byte> blackPal = stackalloc byte[ArenaPalette.RawByteCount];
        fade.StartDirectUpload(host.Screen.PaletteRgb6, blackPal, () =>
        {
            runtime.Flags.PrePresentStage = 2;
            host.Screen.SetPaletteBlack();
            fade.StartBlackHold(VictoryPostHouseExitBlackRetraces, () =>
            {
                host.Screen.SetPaletteBlack();
                fade.Reset();
                runtime.Flags.WaitingExitPitTick = true;
                runtime.Flic.FrameTimer = 0.0;
            });
        });
    }

    private void FinishEndingImmediate()
    {
        audio.StopSpeech();

        if (runtime.Flags.StartedMusic)
        {
            audio.StopMusic();
            runtime.Flags.StartedMusic = false;
        }

        if (runtime.Flags.IsVictory)
        {
            transitions.ApplyVictoryEndingCompletion();
            lifecycle.EnterActiveLevel();
        }
        else if (host.IsModernUiActive)
            lifecycle.ReturnToTitleMenu();
        else lifecycle.ReturnToTitleIntro();
    }
}
