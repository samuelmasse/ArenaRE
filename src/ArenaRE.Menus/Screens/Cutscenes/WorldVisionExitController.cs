namespace ArenaRE;

/// <summary>Manages vision music handoffs, exit fades, logbook recording, and post-vision world transitions.</summary>
[World]
public class WorldVisionExitController(
    AppAudio audio,
    AppMenuHost host,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    WorldAreaTransitions transitions)
{
    /// <summary>Starts the initial vision music track on load unless deferred or inherited.</summary>
    public void StartInitialMusic(VisionRuntime runtime, VisionRequest req, bool deferIntroMusicAndSpeech)
    {
        if (deferIntroMusicAndSpeech || req.Flags.KeepCurrentSong || string.IsNullOrWhiteSpace(req.Assets.SongName))
            return;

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

    /// <summary>Starts the vision's owned music track if configured and not inheriting the active song.</summary>
    public void StartVisionMusicIfOwned(VisionRuntime runtime, VisionRequest req)
    {
        if (req.Flags.KeepCurrentSong || string.IsNullOrWhiteSpace(req.Assets.SongName))
            return;

        audio.StopMusic();
        audio.PlayMusic(req.Assets.SongName);
        runtime.Flags.StartedOwnMusic = true;
    }

    /// <summary>Restores the music track that was active before entering an in-level vision.</summary>
    public void ResumePreVisionMusic(string? savedSong)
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

    /// <summary>Runs the classic exit fade/direct palette upload or completes immediately in Modern UI.</summary>
    public void FinishVision(VisionRuntime runtime)
    {
        if (host.IsModernUiActive)
        {
            CompleteVisionImmediate(runtime);
            return;
        }

        RecordPendingLogbookEntries(runtime);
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
            fade.StartDirectUpload(host.Screen.PaletteRgb6, blackPal, () => CompleteVisionImmediate(runtime));
            return;
        }

        if (runtime.ConfiguredRequest.TextId == VisionCatalog.EmperorAudienceTemplateId)
        {
            StartEmperorAudienceExitFade(runtime, fade);
            return;
        }

        if (runtime.Flags.StartedOwnMusic)
        {
            audio.StopMusic();
            runtime.Flags.StartedOwnMusic = false;
        }

        fade.StartFadeOut(() => CompleteVisionImmediate(runtime));
    }

    /// <summary>Completes the vision immediately and resumes or enters the target level.</summary>
    public void CompleteVisionImmediate(VisionRuntime runtime)
    {
        runtime.Flags.IsCompleted = true;
        RecordPendingLogbookEntries(runtime);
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

    private void StartEmperorAudienceExitFade(VisionRuntime runtime, ClassicPaletteFade fade) => fade.StartFadeOut(() =>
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
                fade.StartBlackHold(39, () => CompleteVisionImmediate(runtime));
            });
        });
    });

    private void RecordPendingLogbookEntries(VisionRuntime runtime)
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

    private static bool IsDungeonMusicTrack(string? trackName) =>
        trackName is { Length: 12 }
        && trackName.StartsWith("DUNGEON", StringComparison.OrdinalIgnoreCase)
        && trackName[7] is >= '1' and <= '5'
        && trackName.EndsWith(".XMI", StringComparison.OrdinalIgnoreCase);
}
