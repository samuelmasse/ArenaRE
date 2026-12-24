namespace ArenaRE;

/// <summary>Coordinates vision segment loading, pre-present black holds, and inter-segment fade transitions.</summary>
[World]
public class WorldVisionPlaybackController(
    AppAudio audio,
    AppMenuHost host,
    AppCutsceneMediaPlayer media,
    AppCutsceneSlideLoader slideLoader,
    WorldSession session,
    WorldVisionExitController exitController)
{
    /// <summary>Returns whether the active segment in <paramref name="runtime"/> is a pre-movie without subtitle text.</summary>
    public static bool IsCurrentPreMovie(VisionRuntime runtime) =>
        (uint)runtime.Flags.SegmentIndex < (uint)runtime.Segments.Count
        && runtime.Segments[runtime.Flags.SegmentIndex].TextId == 0;

    /// <summary>Returns the vertical clip limit in classic pixels for the active segment.</summary>
    public static int GetActiveClipBottom(VisionRuntime runtime) =>
        IsCurrentPreMovie(runtime) ? LevelClassicHudRenderer.HudTopY : VisionCatalog.MovieClipBottom + 1;

    /// <summary>Initializes vision segments, music handoff, pre-movie cancellation, and entry hold.</summary>
    public void Load(VisionRuntime runtime)
    {
        runtime.Lines.Clear();
        runtime.Buffers.CancelledBackdrop = null;
        var req = runtime.ConfiguredRequest;

        if (req.Flags.ReturnToActiveLevel)
            session.State.Carryover.Render.ClearScratchTierWindow();

        CutsceneScriptBuilder.BuildVisionSegments(req, runtime.Segments);
        runtime.Flags = new()
        {
            SegmentIndex = -1,
            ReturnToActiveLevel = req.Flags.ReturnToActiveLevel,
        };

        var deferIntroMusicAndSpeech = !host.IsModernUiActive
            && !req.Flags.ReturnToActiveLevel
            && req.TextId == VisionCatalog.IntroVisionTemplateId;
        exitController.StartInitialMusic(runtime, req, deferIntroMusicAndSpeech);

        var preMovieCancelled = slideLoader.TryCancelHeldPreMovie(runtime, session);
        StartNextSegmentImmediate(runtime, preMovieCancelled || deferIntroMusicAndSpeech);

        if (runtime.Flags.SegmentIndex < runtime.Segments.Count)
            StartEntryPrePresentHold(runtime, req, preMovieCancelled);
    }

    /// <summary>Stops speech and owned vision music when leaving the vision state.</summary>
    public void Unload(VisionRuntime runtime)
    {
        runtime.Flags.IsCompleted = true;
        audio.StopSpeech();

        if (runtime.Flags.StartedOwnMusic)
            audio.StopMusic();
    }

    /// <summary>Renders and presents the active vision frame.</summary>
    public void RenderFrame(VisionRuntime runtime) => slideLoader.RenderVisionFrame(runtime);

    /// <summary>Advances to the next vision segment with classic fade/hold sequencing or completes the vision.</summary>
    public void AdvanceSegment(VisionRuntime runtime)
    {
        audio.StopSpeech();

        if (runtime.Flags.SegmentIndex + 1 >= runtime.Segments.Count)
        {
            exitController.FinishVision(runtime);
            return;
        }

        if (host.IsModernUiActive)
        {
            StartNextSegmentImmediate(runtime, false);

            if (runtime.Flags.SegmentIndex < runtime.Segments.Count)
                PresentFrame1(runtime);

            return;
        }

        var isPreMovie = IsCurrentPreMovie(runtime);
        var fadeBetween = (uint)runtime.Flags.SegmentIndex < (uint)runtime.Segments.Count
            && runtime.Segments[runtime.Flags.SegmentIndex].FadeOutAfter;

        if (isPreMovie && fadeBetween)
            StartPreMovieFadeTransition(runtime);
        else if (fadeBetween)
            StartVisionFadeTransition(runtime);
        else StartNextSegmentImmediate(runtime, false);
    }

    private void StartEntryPrePresentHold(VisionRuntime runtime, VisionRequest req, bool preMovieCancelled)
    {
        if (host.IsModernUiActive)
        {
            if (preMovieCancelled)
                media.StartSegmentSpeech(ref runtime.Subtitles);

            PresentFrame1(runtime);
            return;
        }

        if (!preMovieCancelled
            && req.TextId == VisionCatalog.IntroVisionTemplateId
            && !req.Flags.ReturnToActiveLevel)
        {
            runtime.Flags.PrePresentStage = 2;
            runtime.Buffers.Fade.StartBlackHold(30, () =>
            {
                exitController.StartVisionMusicIfOwned(runtime, req);
                runtime.Buffers.Fade.StartBlackHold(27, () =>
                {
                    media.StartSegmentSpeech(ref runtime.Subtitles);
                    StartFrame1BlackHold(runtime);
                });
            });
            return;
        }

        var preBlackRetraces = preMovieCancelled ? 33 : req.Flags.ReturnToActiveLevel ? 0 : 3;

        if (preBlackRetraces > 0)
        {
            runtime.Flags.PrePresentStage = 2;
            runtime.Buffers.Fade.StartBlackHold(preBlackRetraces, () =>
            {
                if (preMovieCancelled)
                    media.StartSegmentSpeech(ref runtime.Subtitles);

                StartFrame1BlackHold(runtime);
            });
        }
        else StartFrame1BlackHold(runtime);
    }

    private void StartPreMovieFadeTransition(VisionRuntime runtime)
    {
        runtime.Buffers.CancelledBackdrop = [.. runtime.Buffers.VramPixels];
        runtime.Buffers.Fade.StartFullHold(
            ClassicPaletteFade.ReadPaletteLeadRetraces,
            () => runtime.Buffers.Fade.StartFadeOut(() =>
            {
                StartNextSegmentImmediate(runtime, false);

                if (runtime.Flags.SegmentIndex < runtime.Segments.Count)
                    StartFrame1BlackHold(runtime);
            }));
    }

    private void StartVisionFadeTransition(VisionRuntime runtime)
    {
        if (runtime.Flags.StartedOwnMusic)
        {
            audio.StopMusic();

            if (runtime.Flags.ReturnToActiveLevel)
                exitController.ResumePreVisionMusic(audio.SavedPreVisionSong);
        }

        runtime.Buffers.Fade.StartFadeOut(() =>
        {
            StartNextSegmentImmediate(runtime, true);

            if (runtime.Flags.SegmentIndex < runtime.Segments.Count)
            {
                runtime.Flags.PrePresentStage = 2;
                runtime.Buffers.Fade.StartBlackHold(3, () =>
                {
                    exitController.StartVisionMusicIfOwned(runtime, runtime.ConfiguredRequest);
                    runtime.Buffers.Fade.StartBlackHold(27, () =>
                    {
                        media.StartSegmentSpeech(ref runtime.Subtitles);
                        StartFrame1BlackHold(runtime);
                    });
                });
            }
        });
    }

    private void StartFrame1BlackHold(VisionRuntime runtime)
    {
        runtime.Flags.PrePresentStage = 1;
        runtime.Buffers.Fade.StartBlackHold(1, () => PresentFrame1(runtime));
    }

    private void PresentFrame1(VisionRuntime runtime)
    {
        runtime.Flags.PrePresentStage = 0;
        runtime.Buffers.Fade.Reset();

        if (!IsCurrentPreMovie(runtime))
            media.DecodeAndPresentNextFrame(ref runtime.Flic, runtime.Buffers.VramPixels, GetActiveClipBottom(runtime), true);
    }

    private void StartNextSegmentImmediate(VisionRuntime runtime, bool deferSpeechStart)
    {
        audio.StopSpeech();

        while (true)
        {
            runtime.Flags.SegmentIndex++;

            if (runtime.Flags.SegmentIndex >= runtime.Segments.Count)
            {
                exitController.CompleteVisionImmediate(runtime);
                return;
            }

            var segment = runtime.Segments[runtime.Flags.SegmentIndex];
            var movie = host.Assets.TryLoadMovie(segment.MovieName);

            if (movie == null && segment.TextId <= 0)
                continue;

            slideLoader.InitializeVisionSegment(session, runtime, segment, movie, deferSpeechStart);
            return;
        }
    }
}
