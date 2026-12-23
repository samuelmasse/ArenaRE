namespace ArenaRE;

/// <summary>Application-scoped soundtrack sequencing, 800 ms fade-out, combat hold, and arrival jingle controller.</summary>
[App]
public class AppAudioMusicController(AppArenaContent content, AppAudioState state, AppAudioDevice device)
{
    private const double FadeRecoveryDurationSeconds = 0.25;

    private AudioCatalog AudioTables => content.Catalog.Tables.Domains.Media.Audio;

    /// <summary>Restores the active song name silently when resuming from a mid-gameplay checkpoint.</summary>
    public void RestoreActiveSongSilent(string? songName)
    {
        ref var song = ref state.Song;
        song.ActiveSong = string.IsNullOrWhiteSpace(songName) ? null : AppAudioSelector.NormalizeTrackKey(songName);
        var isTownJingle = song.ActiveSong != null && content.IsLoaded
            && AppAudioSelector.IsTownArrivalTrack(song.ActiveSong, AudioTables);
        song.IsTownArrivalSongActive = false;

        if (string.IsNullOrEmpty(song.ActiveSong))
            song.SequenceStatus = AilMusicStatus.Stopped;
        else if (isTownJingle && (device.IsHeadlessOutput || device.IsSilentMixer))
            song.SequenceStatus = AilMusicStatus.Done;
        else song.SequenceStatus = AilMusicStatus.Playing;
    }

    /// <summary>Toggles between General MIDI (when available) and YM3812 OPL2 FM synthesis.</summary>
    public ArenaMusicBackend ToggleMusicBackend()
    {
        if (!device.HasGeneralMidi)
            return ArenaMusicBackend.Opl2;

        ref var song = ref state.Song;
        ref var fade = ref state.Fade;
        song.Backend = song.Backend == ArenaMusicBackend.GeneralMidi
            ? ArenaMusicBackend.Opl2
            : ArenaMusicBackend.GeneralMidi;
        var active = fade.PendingSong ?? song.ActiveSong;
        var loop = fade.IsFadingOut ? fade.PendingSongLoop : song.ActiveSongLoop;
        StopMusic();

        if (!string.IsNullOrEmpty(active))
            StartMusicImmediate(active, loop);

        return song.Backend;
    }

    /// <summary>Starts looping an Arena soundtrack immediately, canceling any in-flight fade-out.</summary>
    public void PlayMusic(string xmiName)
    {
        if (string.IsNullOrWhiteSpace(xmiName))
            return;

        var key = AppAudioSelector.NormalizeTrackKey(xmiName);
        state.EnsureLevelsInitialized();

        if (!content.IsLoaded)
            return;

        if (state.Song.ActiveSong == key && !state.Fade.IsFadingOut && state.Song.SequenceStatus == AilMusicStatus.Playing)
            return;

        state.ClearFadeState();
        state.Song.IsTownArrivalSongActive = false;
        StartMusicImmediate(key, true);
    }

    /// <summary>Switches music tracks using a linear fade-out driven by <see cref="StepAudio(double)"/>.</summary>
    public void FadeOutAndPlayMusic(string xmiName, bool loop, double fadeOutSeconds)
    {
        if (string.IsNullOrWhiteSpace(xmiName) || !content.IsLoaded)
            return;

        var key = AppAudioSelector.NormalizeTrackKey(xmiName);
        state.EnsureLevelsInitialized();
        ref var song = ref state.Song;
        ref var fade = ref state.Fade;

        if (song.ActiveSong == key && song.SequenceStatus == AilMusicStatus.Playing)
        {
            if (fade.IsFadingOut)
            {
                song.ActiveSongLoop = loop;
                BeginFadeRecovery();
            }

            return;
        }

        if (fade.IsFadingOut && fade.PendingSong == key)
        {
            fade.PendingSongLoop = loop;
            return;
        }

        if (string.IsNullOrEmpty(song.ActiveSong) || song.SequenceStatus != AilMusicStatus.Playing || fadeOutSeconds <= 0.0)
        {
            state.ClearFadeState();
            StartMusicImmediate(key, loop);
            return;
        }

        BeginFadeOut(key, loop, fadeOutSeconds);
    }

    /// <summary>Begins a linear fade-out of the currently playing music track without queuing a replacement.</summary>
    public void FadeOutMusic(double fadeOutSeconds)
    {
        state.EnsureLevelsInitialized();
        ref var song = ref state.Song;

        if (string.IsNullOrEmpty(song.ActiveSong) || song.SequenceStatus != AilMusicStatus.Playing || fadeOutSeconds <= 0.0)
        {
            StopMusic();
            return;
        }

        BeginFadeOut(null, true, fadeOutSeconds);
    }

    /// <summary>Advances active music fade-out ramps and one-shot sequence completion timers.</summary>
    public void StepAudio(double deltaSeconds)
    {
        state.EnsureLevelsInitialized();
        var dt = Math.Max(0.0, deltaSeconds);
        state.Volumes.AudioClockSeconds += dt;
        ref var fade = ref state.Fade;

        if (fade.HeadlessSpeechRemainingSeconds > 0.0)
            fade.HeadlessSpeechRemainingSeconds = Math.Max(0.0, fade.HeadlessSpeechRemainingSeconds - dt);

        StepActiveSongCompletion(dt);

        if (fade.IsFadingIn || fade.IsFadingOut)
            StepMusicFade(dt);
    }

    /// <summary>Plays <paramref name="xmiName"/> honoring the 30-frame combat music hold counter.</summary>
    public void PlayMusicWithHold(string xmiName, bool fadeOut)
    {
        if (string.IsNullOrWhiteSpace(xmiName) || !content.IsLoaded)
            return;

        var key = AppAudioSelector.NormalizeTrackKey(xmiName);

        if (state.Song.ActiveSong == key && !state.Fade.IsFadingOut)
            return;

        if (state.Song.CombatHoldFramesRemaining > 0)
            return;

        var combatTrack = AppAudioSelector.NormalizeTrackKey(AudioTables.SequenceSongs.Combat);

        if (key.Equals(combatTrack, StringComparison.OrdinalIgnoreCase))
            state.Song.CombatHoldFramesRemaining = AppAudio.CombatMusicHoldFrames;

        if (fadeOut)
            FadeOutAndPlayMusic(key, true, AppAudio.MusicFadeOutDurationSeconds);
        else PlayMusic(key);
    }

    /// <summary>Plays the one-shot city, town, or village arrival jingle.</summary>
    public void PlayTownArrivalJingle(int locationKind, bool isDesertClimate, bool fadeOutPrevious)
    {
        var track = AppAudioSelector.SelectTownArrivalTrack(locationKind, isDesertClimate, AudioTables);
        state.Song.IsTownArrivalSongActive = true;

        if (fadeOutPrevious)
            FadeOutAndPlayMusic(track, false, AppAudio.MusicFadeOutDurationSeconds);
        else
        {
            state.ClearFadeState();
            StartMusicImmediate(track, false);
        }
    }

    /// <summary>Stops scene music and resumes either the building interior track or the saved previous track.</summary>
    public void ResumeSceneMusic(bool isInterior, string? interiorSong, string? previousSong, bool fadeOut)
    {
        var target = isInterior && !string.IsNullOrWhiteSpace(interiorSong) ? interiorSong : previousSong;

        if (string.IsNullOrWhiteSpace(target))
        {
            if (fadeOut)
                FadeOutMusic(AppAudio.MusicFadeOutDurationSeconds);
            else StopMusic();

            return;
        }

        if (fadeOut)
            FadeOutAndPlayMusic(target, true, AppAudio.MusicFadeOutDurationSeconds);
        else PlayMusic(target);
    }

    /// <summary>Stops background music immediately and clears any active fade-out or pending track.</summary>
    public void StopMusic()
    {
        device.StopMusicOutputs();
        ref var song = ref state.Song;
        song.ActiveSong = null;
        song.ActiveSongLoop = true;
        song.ActiveSongElapsedSeconds = 0.0;
        song.ActiveSongDurationSeconds = 0.0;
        song.SequenceStatus = AilMusicStatus.Stopped;
        song.IsTownArrivalSongActive = false;
        state.ClearFadeState();
        device.ApplyVolumes();
        state.Emit(new("music_stop", string.Empty));
    }

    private void BeginFadeOut(string? pendingSong, bool pendingLoop, double fadeOutSeconds)
    {
        ref var fade = ref state.Fade;
        fade.PendingSong = pendingSong;
        fade.PendingSongLoop = pendingLoop;

        if (fade.IsFadingOut)
            return;

        fade.IsFadingIn = false;
        fade.IsFadingOut = true;
        fade.FadeElapsedSeconds = 0.0;
        fade.FadeDurationSeconds = fadeOutSeconds;
        fade.MusicFadeGain = 1f;
        device.ApplyVolumes();
    }

    private void BeginFadeRecovery()
    {
        ref var fade = ref state.Fade;
        fade.IsFadingOut = false;
        fade.PendingSong = null;
        fade.PendingSongLoop = true;
        fade.IsFadingIn = fade.MusicFadeGain < 0.99f;
        fade.FadeDurationSeconds = FadeRecoveryDurationSeconds;
        fade.FadeElapsedSeconds = Math.Clamp(fade.MusicFadeGain, 0f, 1f) * FadeRecoveryDurationSeconds;

        if (!fade.IsFadingIn)
            fade.MusicFadeGain = 1f;

        device.ApplyVolumes();
    }

    private void StepMusicFade(double dt)
    {
        ref var fade = ref state.Fade;
        fade.FadeElapsedSeconds += dt;
        var progress = fade.FadeDurationSeconds > 0.0 ? Math.Clamp(fade.FadeElapsedSeconds / fade.FadeDurationSeconds, 0.0, 1.0) : 1.0;

        if (fade.IsFadingIn)
        {
            fade.MusicFadeGain = progress + 1e-9 >= 1.0 ? 1f : (float)progress;
            fade.IsFadingIn = progress + 1e-9 < 1.0;
            device.ApplyVolumes();
            return;
        }

        fade.MusicFadeGain = (float)(1.0 - progress);
        device.ApplyVolumes();

        if (progress + 1e-9 < 1.0)
            return;

        var nextSong = fade.PendingSong;
        var nextLoop = fade.PendingSongLoop;
        StopMusic();

        if (!string.IsNullOrEmpty(nextSong))
            StartMusicImmediate(nextSong, nextLoop);
    }

    private void StepActiveSongCompletion(double dt)
    {
        ref var song = ref state.Song;

        if (song.SequenceStatus != AilMusicStatus.Playing || string.IsNullOrEmpty(song.ActiveSong))
            return;

        song.ActiveSongElapsedSeconds += dt;
        var hasDuration = song.ActiveSongDurationSeconds > 0.0;

        if (!song.ActiveSongLoop && hasDuration && song.ActiveSongElapsedSeconds + 1e-9 >= song.ActiveSongDurationSeconds)
        {
            device.StopMusicOutputs();
            song.SequenceStatus = AilMusicStatus.Done;
            song.IsTownArrivalSongActive = false;
        }
    }

    private bool StartMusicImmediate(string key, bool loop)
    {
        if (!content.IsLoaded)
            return false;

        if (device.IsHeadlessOutput)
            return TryStartHeadlessMusic(key, loop);

        if (device.IsSilentMixer)
        {
            if (!device.TryLoadSongSequence(key, true, out var silentSeq) || !device.TryStartOpl2(key, silentSeq, loop))
                return false;

            RecordStartedSong(key, loop, silentSeq, !loop);
            return true;
        }

        if (state.Song.Backend == ArenaMusicBackend.GeneralMidi && device.HasGeneralMidi)
        {
            if (device.TryLoadSongSequence(key, false, out var gmSeq) && device.TryStartMidi(gmSeq, loop))
            {
                RecordStartedSong(key, loop, gmSeq, false);
                return true;
            }
        }

        if (!device.TryLoadSongSequence(key, true, out var fmSeq) || !device.TryStartOpl2(key, fmSeq, loop))
            return false;

        RecordStartedSong(key, loop, fmSeq, false);
        return true;
    }

    private bool TryStartHeadlessMusic(string key, bool loop)
    {
        if (!device.TryLoadSongSequence(key, state.Song.Backend == ArenaMusicBackend.Opl2, out var headlessSeq))
            return false;

        state.Fade.MusicFadeGain = 1f;
        RecordStartedSong(key, loop, headlessSeq, !loop);
        return true;
    }

    private void RecordStartedSong(string key, bool loop, XmiSequence sequence, bool completeImmediately)
    {
        ref var song = ref state.Song;
        song.ActiveSong = key;
        song.ActiveSongLoop = loop;
        song.ActiveSongElapsedSeconds = 0.0;
        song.ActiveSongDurationSeconds = Math.Max(120, sequence.TotalTicks) / (double)XmiSequence.TicksPerSecond;
        state.Emit(new("music", key));

        if (completeImmediately)
            song.SequenceStatus = AilMusicStatus.Done;
        else song.SequenceStatus = AilMusicStatus.Playing;

        song.IsTownArrivalSongActive = !loop && !completeImmediately && AppAudioSelector.IsTownArrivalTrack(key, AudioTables);
    }
}
