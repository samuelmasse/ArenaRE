namespace ArenaRE;

/// <summary>Loads, initializes, and renders vision segments and ending slides onto <see cref="ClassicFramebuffer"/>.</summary>
[App]
public class AppCutsceneSlideLoader(Log log, AppMenuHost host, AppCutsceneMediaPlayer media)
{
    /// <summary>Cancels a held non-looping pre-movie on entry and preserves its clipped frame 0 backdrop.</summary>
    public bool TryCancelHeldPreMovie(VisionRuntime runtime, WorldSession session)
    {
        var segments = runtime.Segments;

        if (segments.Count <= 1 || segments[0].TextId > 0 || segments[0].LoopMovie)
            return false;

        var hasPendingKey = session.State.Flags.PendingUnconsumedKeyInBuffer;

        if (!host.Mouse.IsMainDown() && !hasPendingKey)
            return false;

        if (hasPendingKey)
            session.State.Flags.PendingUnconsumedKeyInBuffer = false;

        var preMovie = host.Assets.TryLoadMovie(segments[0].MovieName);

        if (preMovie != null)
        {
            var preDecoder = new FlcDecoder(preMovie);

            if (preDecoder.DecodeNextFrame())
            {
                runtime.Buffers.CancelledBackdrop = new byte[ClassicFramebuffer.PixelCount];
                AppCutsceneMediaPlayer.BlitFlicFrameToBuffer(
                    preMovie, preDecoder, runtime.Buffers.CancelledBackdrop, LevelClassicHudRenderer.HudTopY, true);
            }
        }

        runtime.Flags.SegmentIndex = 0;
        return true;
    }

    /// <summary>Initializes movie decoding, subtitle text, palette, logbook, and speech for a vision segment.</summary>
    public void InitializeVisionSegment(
        WorldSession session, VisionRuntime runtime, VisionSegment segment, FlcMovie? movie, bool deferSpeechStart)
    {
        var decoder = movie != null ? new FlcDecoder(movie) : null;
        runtime.Lines.Clear();

        if (segment.TextId > 0)
        {
            var expanded = session.TextEngine.GetRandomExpandedText(segment.TextId, session.Rng);
            runtime.Lines.AddRange(VisionCatalog.BuildWrappedLines(host.Ui.ArenaFont ?? host.Assets.DefaultFont, expanded));
        }

        runtime.Flic = new() { Movie = movie, Decoder = decoder };
        runtime.Subtitles = new()
        {
            TemplateId = segment.TextId,
            TextColorIndex = segment.TextColorIndex != 0
                ? segment.TextColorIndex
                : VisionCatalog.ResolveCanonicalTextColor(segment.TextId, segment.MovieName),
        };
        runtime.Flags.LoopMovie = segment.LoopMovie;
        runtime.Flags.HasSubtitles = runtime.Lines.Count > 0;
        runtime.Buffers.VramPixels.AsSpan().Clear();
        DecodeInitialVisionFrame(runtime, segment, decoder);

        if (host.IsModernUiActive
            && segment.RecordLogbookEntry
            && WorldLogbookJournal.TryBuildMainQuestDreamSummary(session, segment.TextId, out var summary))
        {
            WorldLogbookJournal.AppendEntryIfMissing(session, summary);
        }

        if (!deferSpeechStart)
            media.StartSegmentSpeech(ref runtime.Subtitles);

        var pageCount = (runtime.Lines.Count + VisionCatalog.LinesPerPage - 1) / VisionCatalog.LinesPerPage;
        var speechMode = runtime.Subtitles.HasSpeech ? "CD-ROM VOC" : "text-only";
        log.Info($"Started vision segment #{segment.TextId} [{segment.MovieName}] ({pageCount} pages, speech={speechMode}).");
    }

    private void DecodeInitialVisionFrame(VisionRuntime runtime, VisionSegment segment, FlcDecoder? decoder)
    {
        if (decoder != null && decoder.DecodeNextFrame())
        {
            var clipBottom = segment.TextId == 0 ? LevelClassicHudRenderer.HudTopY : VisionCatalog.MovieClipBottom + 1;
            AppCutsceneMediaPlayer.BlitCurrentFrame(in runtime.Flic, runtime.Buffers.VramPixels, clipBottom, true);
            host.Screen.SetPaletteRgb6(decoder.PaletteRgb6);
            runtime.Flic.HasNativePalette = true;
        }
        else if (host.Assets.WorldPalette != null)
            host.Screen.SetPalette(host.Assets.WorldPalette);
    }

    /// <summary>Renders and presents the active vision frame and subtitle overlay.</summary>
    public void RenderVisionFrame(VisionRuntime runtime)
    {
        var screen = host.Screen;
        screen.Clear(0);

        if (runtime.Flags.PrePresentStage == 2)
        {
            host.Presenter.Present(screen, runtime.Buffers.Fade);
            return;
        }

        if (runtime.Flags.PrePresentStage == 3)
        {
            if (runtime.Buffers.CancelledBackdrop != null)
                runtime.Buffers.CancelledBackdrop.AsSpan().CopyTo(screen.Pixels);

            host.Presenter.Present(screen, runtime.Buffers.Fade);
            return;
        }

        if (runtime.Flic.Movie != null && runtime.Flic.Decoder != null)
            runtime.Buffers.VramPixels.AsSpan().CopyTo(screen.Pixels);

        if (runtime.Flags.PrePresentStage == 0 && runtime.Flags.HasSubtitles && !host.Overlay.IsModernUiOwningScreen)
            media.DrawTextOverlay(runtime.Subtitles, runtime.Lines, runtime.Flic.HasNativePalette);

        host.Presenter.Present(screen, runtime.Buffers.Fade);
    }

    /// <summary>Logs the start of a Victory or Defeat ending sequence.</summary>
    public void LogEndingStarted(bool isVictory, int sceneCount) =>
        log.Info($"Started {(isVictory ? "Victory" : "Defeat")} ending sequence ({sceneCount} scenes).");

    /// <summary>Loads an ending FLIC slide, blits frame 0, starts speech, and configures any pre-present hold.</summary>
    public bool TryStartEndingFlcSlide(EndingRuntime runtime, EndingSlide slide)
    {
        var movie = host.Assets.TryLoadMovie(slide.AssetName);

        if (movie == null && slide.TemplateId <= 0)
            return false;

        var clipBottom = slide.IsVision ? VisionCatalog.MovieClipBottom + 1 : ClassicFramebuffer.Height;
        runtime.Flic.Movie = movie;

        if (movie != null)
        {
            runtime.Flic.Decoder = new(movie);

            if (runtime.Flic.Decoder.DecodeNextFrame())
            {
                AppCutsceneMediaPlayer.BlitCurrentFrame(in runtime.Flic, runtime.Buffers.VramPixels, clipBottom, slide.IsVision);
                host.Screen.SetPaletteRgb6(runtime.Flic.Decoder.PaletteRgb6);
                runtime.Flic.HasNativePalette = true;
            }
        }

        if (!runtime.Flic.HasNativePalette && host.Assets.WorldPalette != null)
            host.Screen.SetPalette(host.Assets.WorldPalette);

        media.StartSegmentSpeech(ref runtime.Subtitles);
        StartEndingFlcHold(runtime, slide, clipBottom);
        return true;
    }

    /// <summary>Loads an ending still image slide and starts its 3-retrace palette upload.</summary>
    public void StartEndingImageSlide(EndingRuntime runtime, EndingSlide slide)
    {
        runtime.Image = host.Assets.TryGetImage(slide.AssetName);
        var screen = host.Screen;

        if (runtime.Image?.Palette != null)
        {
            screen.SetPalette(runtime.Image.Palette);
            runtime.Flic.HasNativePalette = true;
        }
        else if (host.Assets.WorldPalette != null)
            screen.SetPalette(host.Assets.WorldPalette);
        else screen.SetPaletteBlack();

        if (host.IsModernUiActive)
        {
            runtime.Flags.PrePresentStage = 0;
            runtime.Buffers.Fade.Reset();
            return;
        }

        Span<byte> blackPal = stackalloc byte[ArenaPalette.RawByteCount];
        var targetPal = new byte[ArenaPalette.RawByteCount];
        screen.CopyCurrentPaletteRgb6(targetPal);

        runtime.Flags.PrePresentStage = 2;
        runtime.Buffers.Fade.StartDirectUpload(blackPal, targetPal, () =>
        {
            runtime.Flags.PrePresentStage = 0;
            runtime.Buffers.Fade.Reset();
        });
    }

    /// <summary>Renders and presents the active ending frame, movie or epilogue image, and subtitle text.</summary>
    public void RenderEndingFrame(EndingRuntime runtime)
    {
        var screen = host.Screen;
        screen.Clear(0);

        if (runtime.Flags.PrePresentStage == 2)
        {
            host.Presenter.Present(screen, runtime.Buffers.Fade);
            return;
        }

        if (runtime.Flic.Movie != null && runtime.Flic.Decoder != null)
        {
            runtime.Buffers.VramPixels.AsSpan().CopyTo(screen.Pixels);

            if (runtime.Flags.PrePresentStage == 0
                && runtime.Flags.IsVision
                && runtime.Lines.Count > 0
                && !host.Overlay.IsModernUiOwningScreen)
            {
                media.DrawTextOverlay(runtime.Subtitles, runtime.Lines, runtime.Flic.HasNativePalette);
            }
        }
        else if (runtime.Image != null && runtime.Flags.PrePresentStage == 0)
        {
            screen.DrawImage(runtime.Image);

            if (!host.Overlay.IsModernUiOwningScreen)
                media.DrawTextOverlay(runtime.Subtitles, runtime.Lines, runtime.Flic.HasNativePalette);
        }

        host.Presenter.Present(screen, runtime.Buffers.Fade);
    }

    private void StartEndingFlcHold(EndingRuntime runtime, EndingSlide slide, int clipBottom)
    {
        var fade = runtime.Buffers.Fade;

        if (host.IsModernUiActive)
        {
            runtime.Flags.PrePresentStage = 0;
            fade.Reset();

            if (slide.IsVision)
                media.DecodeAndPresentNextFrame(ref runtime.Flic, runtime.Buffers.VramPixels, clipBottom, true);

            return;
        }

        if (slide.IsVision)
        {
            runtime.Flags.PrePresentStage = 1;
            fade.StartBlackHold(1, () =>
            {
                runtime.Flags.PrePresentStage = 0;
                fade.Reset();
                media.DecodeAndPresentNextFrame(ref runtime.Flic, runtime.Buffers.VramPixels, clipBottom, true);
            });
        }
        else if (runtime.Flags.SlideIndex > 0 && runtime.Slides[runtime.Flags.SlideIndex - 1].FadeOutAfter)
        {
            runtime.Flags.PrePresentStage = 2;
            fade.StartBlackHold(1, () =>
            {
                runtime.Flags.PrePresentStage = 0;
                fade.Reset();
            });
        }
        else fade.Reset();
    }
}
