namespace ArenaRE;

/// <summary>Plays Ria Silmane dreams, Staff Piece visions, Jagar Tharn warnings, and the Imperial Palace audience reveal.</summary>
[World]
public class VisionState(
    AppAudio audio,
    AppMenuHost host,
    AppCutsceneMediaPlayer media,
    AppCutsceneSlideLoader slideLoader,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    WorldAreaTransitions transitions) : State
{
    private readonly VisionRuntime runtime = new();

    private bool IsCurrentPreMovie =>
        (uint)runtime.Flags.SegmentIndex < (uint)runtime.Segments.Count
        && runtime.Segments[runtime.Flags.SegmentIndex].TextId == 0;

    private int ActiveClipBottom => IsCurrentPreMovie ? LevelClassicHudRenderer.HudTopY : VisionCatalog.MovieClipBottom + 1;

    /// <summary>Gets whether the vision sequence (including exit fade) has completed.</summary>
    public bool IsCompleted => runtime.Flags.IsCompleted;

    /// <summary>Gets whether a vision pre-present hold or exit fade is currently running.</summary>
    public bool IsFading => runtime.Buffers.Fade.IsFading || runtime.Buffers.Fade.IsFadingOut;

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
            AdvanceSegment();
    }

    /// <summary>Skips the active vision segment immediately for Modern UI/gamepad cancel controls.</summary>
    public void ModernCancel()
    {
        if (runtime.Buffers.Fade.IsFading || runtime.Buffers.Fade.IsFadingOut)
            return;

        AdvanceSegment();
    }

    /// <inheritdoc />
    public override void Load()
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

        if (!deferIntroMusicAndSpeech && !req.Flags.KeepCurrentSong && !string.IsNullOrWhiteSpace(req.Assets.SongName))
        {
            var expectedKey = AppAudioSelector.NormalizeTrackKey(req.Assets.SongName);

            if (!req.Flags.ReturnToActiveLevel
                || host.IsModernUiActive
                || !string.Equals(audio.ActiveSongName, expectedKey, StringComparison.OrdinalIgnoreCase))
            {
                if (req.Flags.ReturnToActiveLevel)
                    audio.SavePreVisionSong();

                audio.PlayMusic(req.Assets.SongName);
            }

            runtime.Flags.StartedOwnMusic = true;
        }

        var preMovieCancelled = slideLoader.TryCancelHeldPreMovie(runtime);
        StartNextSegmentImmediate(preMovieCancelled || deferIntroMusicAndSpeech);

        if (runtime.Flags.SegmentIndex < runtime.Segments.Count)
            StartEntryPrePresentHold(req, preMovieCancelled);
    }

    /// <inheritdoc />
    public override void Unload()
    {
        runtime.Flags.IsCompleted = true;
        audio.StopSpeech();

        if (runtime.Flags.StartedOwnMusic)
            audio.StopMusic();
    }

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
                AdvanceSegment();
            }

            return;
        }

        if (!host.IsOverlayCapturingInput && controls.MenuCancel.WasPressed)
        {
            AdvanceSegment();
            return;
        }

        var finishedMovie = media.AdvanceMovieFrame(
            delta, ref runtime.Flic, runtime.Buffers.VramPixels, ActiveClipBottom, true, runtime.Flags.LoopMovie);

        if (media.LastAdvancedPitTicks > 0)
        {
            session.Clock.AdvanceBiosTicks(media.LastAdvancedPitTicks);
            session.Clock.ResetPitTicksOnly();
        }

        var reachedPreMovieLastFrame = !finishedMovie
            && IsCurrentPreMovie
            && !runtime.Flags.LoopMovie
            && runtime.Flic.Movie != null
            && runtime.Flic.Decoder != null
            && runtime.Flic.Decoder.CurrentFrame >= Math.Min(runtime.Flic.Movie.FrameCount, runtime.Flic.Movie.Frames.Count) - 1;

        if (finishedMovie || reachedPreMovieLastFrame)
        {
            AdvanceSegment();
            return;
        }

        HandlePlaybackInput();
    }

    /// <inheritdoc />
    public override void Render() => slideLoader.RenderVisionFrame(runtime);

    private void HandlePlaybackInput()
    {
        var controls = host.Controls;

        if (!host.IsOverlayCapturingInput && (controls.MenuAdvance.WasPressed || controls.MenuConfirm.WasPressed))
        {
            if (!host.IsModernUiActive && (controls.MenuAdvance.IsDown || controls.MenuConfirm.IsDown))
                runtime.Flags.WaitingCancelKeyRelease = true;
            else AdvanceSegment();

            return;
        }

        if (host.CanAcceptRawClick && host.Mouse.IsMainPressed())
        {
            if (!media.TryAdvancePageManually(ref runtime.Subtitles, runtime.Lines.Count))
                AdvanceSegment();

            return;
        }

        if (runtime.Subtitles.HasSpeech && !audio.IsSpeechPlaying)
        {
            if (media.AdvanceSpeechHalf(ref runtime.Subtitles, runtime.Lines.Count, runtime.Flags.LoopMovie))
                AdvanceSegment();
        }
    }

    private void StartEntryPrePresentHold(VisionRequest req, bool preMovieCancelled)
    {
        if (host.IsModernUiActive)
        {
            if (preMovieCancelled)
                media.StartSegmentSpeech(ref runtime.Subtitles);

            PresentFrame1();
            return;
        }

        if (!preMovieCancelled
            && req.TextId == VisionCatalog.IntroVisionTemplateId
            && !req.Flags.ReturnToActiveLevel)
        {
            runtime.Flags.PrePresentStage = 2;
            runtime.Buffers.Fade.StartBlackHold(30, () =>
            {
                StartVisionMusicIfOwned(req);
                runtime.Buffers.Fade.StartBlackHold(27, () =>
                {
                    media.StartSegmentSpeech(ref runtime.Subtitles);
                    StartFrame1BlackHold();
                });
            });
            return;
        }

        var preBlackRetraces = preMovieCancelled
            ? 33
            : req.Flags.ReturnToActiveLevel
                ? 0
                : 3;

        if (preBlackRetraces > 0)
        {
            runtime.Flags.PrePresentStage = 2;
            runtime.Buffers.Fade.StartBlackHold(preBlackRetraces, () =>
            {
                if (preMovieCancelled)
                    media.StartSegmentSpeech(ref runtime.Subtitles);

                StartFrame1BlackHold();
            });
        }
        else StartFrame1BlackHold();
    }

    private void StartFrame1BlackHold()
    {
        runtime.Flags.PrePresentStage = 1;
        runtime.Buffers.Fade.StartBlackHold(1, PresentFrame1);
    }

    private void PresentFrame1()
    {
        runtime.Flags.PrePresentStage = 0;
        runtime.Buffers.Fade.Reset();

        if (!IsCurrentPreMovie)
            media.DecodeAndPresentNextFrame(ref runtime.Flic, runtime.Buffers.VramPixels, ActiveClipBottom, true);
    }

    private void StartNextSegmentImmediate(bool deferSpeechStart)
    {
        audio.StopSpeech();

        while (true)
        {
            runtime.Flags.SegmentIndex++;

            if (runtime.Flags.SegmentIndex >= runtime.Segments.Count)
            {
                CompleteVisionImmediate();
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

    private void AdvanceSegment()
    {
        audio.StopSpeech();

        if (runtime.Flags.SegmentIndex + 1 >= runtime.Segments.Count)
        {
            FinishVision();
            return;
        }

        if (host.IsModernUiActive)
        {
            StartNextSegmentImmediate(false);

            if (runtime.Flags.SegmentIndex < runtime.Segments.Count)
                PresentFrame1();

            return;
        }

        var isPreMovie = IsCurrentPreMovie;
        var fadeBetween = (uint)runtime.Flags.SegmentIndex < (uint)runtime.Segments.Count
            && runtime.Segments[runtime.Flags.SegmentIndex].FadeOutAfter;

        if (isPreMovie && fadeBetween)
        {
            runtime.Buffers.CancelledBackdrop = [.. runtime.Buffers.VramPixels];
            runtime.Buffers.Fade.StartFullHold(
                ClassicPaletteFade.ReadPaletteLeadRetraces,
                () => runtime.Buffers.Fade.StartFadeOut(() =>
                {
                    StartNextSegmentImmediate(false);

                    if (runtime.Flags.SegmentIndex < runtime.Segments.Count)
                        StartFrame1BlackHold();
                }));
        }
        else if (fadeBetween)
        {
            if (runtime.Flags.StartedOwnMusic)
            {
                audio.StopMusic();

                if (runtime.Flags.ReturnToActiveLevel)
                    ResumePreVisionMusic(audio.SavedPreVisionSong);
            }

            runtime.Buffers.Fade.StartFadeOut(() =>
            {
                StartNextSegmentImmediate(true);

                if (runtime.Flags.SegmentIndex < runtime.Segments.Count)
                {
                    runtime.Flags.PrePresentStage = 2;
                    runtime.Buffers.Fade.StartBlackHold(3, () =>
                    {
                        StartVisionMusicIfOwned(runtime.ConfiguredRequest);
                        runtime.Buffers.Fade.StartBlackHold(27, () =>
                        {
                            media.StartSegmentSpeech(ref runtime.Subtitles);
                            StartFrame1BlackHold();
                        });
                    });
                }
            });
        }
        else StartNextSegmentImmediate(false);
    }

    private void FinishVision()
    {
        if (host.IsModernUiActive)
        {
            CompleteVisionImmediate();
            return;
        }

        RecordPendingLogbookEntries();
        audio.StopSpeech();
        var fade = runtime.Buffers.Fade;

        if (runtime.Flags.ReturnToActiveLevel)
        {
            if (runtime.Flags.StartedOwnMusic)
            {
                audio.StopMusic();
                runtime.Flags.StartedOwnMusic = false;
                ResumePreVisionMusic(audio.ConsumePreVisionSong());
            }

            Span<byte> blackPal = stackalloc byte[ArenaPalette.RawByteCount];
            fade.StartDirectUpload(host.Screen.PaletteRgb6, blackPal, CompleteVisionImmediate);
            return;
        }

        if (runtime.ConfiguredRequest.TextId == VisionCatalog.EmperorAudienceTemplateId)
        {
            StartEmperorAudienceExitFade(fade);
            return;
        }

        if (runtime.Flags.StartedOwnMusic)
        {
            audio.StopMusic();
            runtime.Flags.StartedOwnMusic = false;
        }

        fade.StartFadeOut(CompleteVisionImmediate);
    }

    private void StartVisionMusicIfOwned(VisionRequest req)
    {
        if (req.Flags.KeepCurrentSong || string.IsNullOrWhiteSpace(req.Assets.SongName))
            return;

        audio.StopMusic();
        audio.PlayMusic(req.Assets.SongName);
        runtime.Flags.StartedOwnMusic = true;
    }

    private void ResumePreVisionMusic(string? savedSong)
    {
        var areaKind = session.Geography.Location.AreaKind;

        if (areaKind == ArenaAreaKind.Interior && !string.IsNullOrWhiteSpace(lifecycle.ActiveInteriorMusicTrack))
        {
            audio.PlayMusic(lifecycle.ActiveInteriorMusicTrack);
            return;
        }

        if (areaKind is ArenaAreaKind.StartDungeon or ArenaAreaKind.Dungeon
            && IsDungeonMusicTrack(savedSong)
            && !string.IsNullOrWhiteSpace(lifecycle.ActiveDungeonMusicTrack))
        {
            audio.PlayMusic(lifecycle.ActiveDungeonMusicTrack);
            return;
        }

        if (!string.IsNullOrWhiteSpace(savedSong))
            audio.PlayMusic(savedSong);
    }

    private static bool IsDungeonMusicTrack(string? trackName) =>
        trackName is { Length: 12 }
        && trackName.StartsWith("DUNGEON", StringComparison.OrdinalIgnoreCase)
        && trackName[7] is >= '1' and <= '5'
        && trackName.EndsWith(".XMI", StringComparison.OrdinalIgnoreCase);

    private void StartEmperorAudienceExitFade(ClassicPaletteFade fade) => fade.StartFadeOut(() =>
    {
        if (runtime.Flags.StartedOwnMusic)
        {
            audio.StopMusic();
            runtime.Flags.StartedOwnMusic = false;
        }

        runtime.Flags.PrePresentStage = 2;
        fade.StartBlackHold(3, () =>
        {
            runtime.Flags.PrePresentStage = runtime.Buffers.CancelledBackdrop != null ? 3 : 2;
            fade.StartBlackHold(39, () =>
            {
                runtime.Flags.PrePresentStage = 2;
                fade.StartBlackHold(39, CompleteVisionImmediate);
            });
        });
    });

    private void CompleteVisionImmediate()
    {
        runtime.Flags.IsCompleted = true;
        RecordPendingLogbookEntries();
        audio.StopSpeech();

        if (runtime.Flags.StartedOwnMusic)
        {
            audio.StopMusic();
            runtime.Flags.StartedOwnMusic = false;
        }

        if (runtime.Flags.ReturnToActiveLevel)
        {
            session.Clock.ResetPitTicksOnly();
            lifecycle.ResumeCurrentLevel();
        }
        else if (runtime.ConfiguredRequest.TextId == VisionCatalog.EmperorAudienceTemplateId)
        {
            transitions.ApplyEmperorAudienceCompletion();
            lifecycle.EnterActiveLevel();
        }
        else
        {
            transitions.ApplyIntroVisionCompletion();
            lifecycle.EnterActiveLevel();
        }
    }

    private void RecordPendingLogbookEntries()
    {
        if (!host.IsModernUiActive)
            return;

        for (var i = 0; i < runtime.Segments.Count; i++)
        {
            if (runtime.Segments[i].RecordLogbookEntry
                && WorldLogbookJournal.TryBuildMainQuestDreamSummary(session, runtime.Segments[i].TextId, out var summary))
            {
                WorldLogbookJournal.AppendEntryIfMissing(session, summary);
            }
        }
    }
}
