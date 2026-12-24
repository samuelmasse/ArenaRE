namespace ArenaRE;

/// <summary>Coordinates Victory and Defeat ending slide transitions, entry/exit fades, and completion handoffs.</summary>
[World]
public class WorldEndingPlaybackController(
    AppAudio audio,
    AppMenuHost host,
    AppCutsceneSlideLoader slideLoader,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    WorldAreaTransitions transitions)
{
    private const int VictoryEntryBlackHoldRetraces = 4;
    private const int VictoryPostHouseExitBlackRetraces = 78;
    private const int DefeatPreMusicBlackHoldRetraces = 3;
    private const int DefeatFadeToBlackRetraces =
        ClassicPaletteFade.ReadPaletteLeadRetraces + ClassicPaletteFade.DefaultFadeOutSteps * ClassicPaletteFade.FastFadeRetraces;

    /// <summary>Initializes the ending slide list, music, and initial classic black hold.</summary>
    public void Load(EndingRuntime runtime)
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
            StartVictoryEntry(runtime);
        else StartDefeatEntry(runtime);

        slideLoader.LogEndingStarted(runtime.Flags.IsVictory, runtime.Slides.Count);
    }

    /// <summary>Stops speech and owned ending music on state unload.</summary>
    public void Unload(EndingRuntime runtime)
    {
        audio.StopSpeech();

        if (runtime.Flags.StartedMusic)
        {
            audio.StopMusic();
            runtime.Flags.StartedMusic = false;
        }
    }

    /// <summary>Renders and presents the active ending frame.</summary>
    public void RenderFrame(EndingRuntime runtime) => slideLoader.RenderEndingFrame(runtime);

    /// <summary>Advances to the next ending slide with classic hold/fade pacing or finishes the sequence.</summary>
    public void AdvanceSlide(EndingRuntime runtime)
    {
        audio.StopSpeech();

        if (runtime.Flags.SlideIndex + 1 >= runtime.Slides.Count)
        {
            FinishEnding(runtime);
            return;
        }

        if (host.IsModernUiActive)
        {
            AdvanceSlideImmediate(runtime);
            return;
        }

        var fadeBetween = (uint)runtime.Flags.SlideIndex < (uint)runtime.Slides.Count
            && runtime.Slides[runtime.Flags.SlideIndex].FadeOutAfter;
        var fade = runtime.Buffers.Fade;

        if (fadeBetween)
        {
            if (runtime.Slides[runtime.Flags.SlideIndex + 1].IsVision)
            {
                fade.StartFullHold(
                    ClassicPaletteFade.ReadPaletteLeadRetraces,
                    () => fade.StartFadeOut(() => AdvanceSlideImmediate(runtime)));
            }
            else fade.StartFadeOut(() => AdvanceSlideImmediate(runtime));
        }
        else fade.StartFullHold(1, () => AdvanceSlideImmediate(runtime));
    }

    /// <summary>Runs the classic victory exit direct palette upload/black hold or finishes immediately.</summary>
    public void FinishEnding(EndingRuntime runtime)
    {
        if (host.IsModernUiActive)
        {
            FinishEndingImmediate(runtime);
            return;
        }

        audio.StopSpeech();
        var fade = runtime.Buffers.Fade;

        if (!runtime.Flags.IsVictory)
        {
            FinishEndingImmediate(runtime);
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

    /// <summary>Immediately completes the ending and transitions to Imperial City or the Title sequence.</summary>
    public void FinishEndingImmediate(EndingRuntime runtime)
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

    private void StartVictoryEntry(EndingRuntime runtime)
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

                if (session.State.Flags.PendingUnconsumedKeyInBuffer)
                {
                    session.State.Flags.PendingUnconsumedKeyInBuffer = false;
                    runtime.Flags.SlideIndex = 0;
                }

                AdvanceSlideImmediate(runtime);
            });
        }
        else AdvanceSlideImmediate(runtime);
    }

    private void StartDefeatEntry(EndingRuntime runtime)
    {
        if (!host.IsModernUiActive)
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
                    AdvanceSlideImmediate(runtime);
                });
            });
            return;
        }

        audio.PlayMusic(VisionCatalog.DefaultSongName);
        runtime.Flags.StartedMusic = true;
        AdvanceSlideImmediate(runtime);
    }

    private void AdvanceSlideImmediate(EndingRuntime runtime)
    {
        audio.StopSpeech();

        while (true)
        {
            runtime.Flags.SlideIndex++;

            if (runtime.Flags.SlideIndex >= runtime.Slides.Count)
            {
                FinishEndingImmediate(runtime);
                return;
            }

            var slide = runtime.Slides[runtime.Flags.SlideIndex];
            ResetSlideRuntime(runtime, slide);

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

    private static void ResetSlideRuntime(EndingRuntime runtime, EndingSlide slide)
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
}
