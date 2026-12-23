namespace ArenaRE;

/// <summary>Application-scoped audio mixer, voice pool, General MIDI, and OPL2 playback backend.</summary>
[App]
public class AppAudioDevice(
    Log log,
    Ma ma,
    AppArenaContent content,
    AppAudioState state,
    AppRenderSettings renderSettings,
    AppOpl2SongCache opl2Cache)
{
    private const int SampleRate = 44100;
    private const int SfxVoiceCount = 12;

    private readonly Dictionary<string, DecodedVocSound> vocCache = [];
    private readonly AudioVoice?[] sfxVoices = new AudioVoice?[SfxVoiceCount];
    private readonly ModernSfxVoicePool modernPool = new(SfxVoiceCount);
    private AudioDeviceHandles handles;

    /// <summary>Gets whether the audio mixer is open.</summary>
    public bool IsOpen => handles.Mixer != null;

    /// <summary>Gets whether native General MIDI output is available on this platform.</summary>
    public bool HasGeneralMidi => handles.MidiPlayer != null;

    /// <summary>Gets whether audio playback is running without live mixer output.</summary>
    public bool IsHeadlessOutput => handles.Mixer == null || handles.MusicBus == null || handles.MusicVoice == null;

    /// <summary>Gets whether the open audio mixer is running in device-free offline mode.</summary>
    public bool IsSilentMixer => handles.Mixer != null && handles.Mixer.Silent;

    /// <summary>Gets whether Modern UI audio enhancements (multi-voice, stereo pan, smooth rolloff) are active.</summary>
    public bool IsModernAudioActive => renderSettings.IsModernUiActive;

    /// <summary>Gets whether the hardware speech voice is currently playing.</summary>
    public bool IsSpeechVoicePlaying => handles.SpeechVoice != null && handles.SpeechVoice.IsPlaying;

    /// <summary>Opens the miniaudio mixer, buses, voices, General MIDI output (on Windows), and SAMPLE.OPL timbres.</summary>
    public void Open()
    {
        if (handles.Mixer != null)
            return;

        LoadTimbres();
        handles.Mixer = new(ma, SampleRate, 2);

        if (!handles.Mixer.TryOpen(out var error))
        {
            log.Warn($"Audio disabled: {error}");
            handles.Mixer.Dispose();
            handles.Mixer = null;
            return;
        }

        handles.SfxBus = handles.Mixer.CreateBus();
        handles.MusicBus = handles.Mixer.CreateBus();
        handles.MusicVoice = handles.Mixer.CreateVoice();
        handles.SpeechVoice = handles.Mixer.CreateVoice();
        handles.FootstepVoice = handles.Mixer.CreateVoice();

        for (var i = 0; i < SfxVoiceCount; i++)
            sfxVoices[i] = handles.Mixer.CreateVoice();

        state.EnsureLevelsInitialized();

        if (!handles.Mixer.Silent && WinMmMidiPlayer.TryCreate(out var midiPlayer))
        {
            handles.MidiPlayer = midiPlayer;
            state.Song.Backend = ArenaMusicBackend.GeneralMidi;
            log.Info("Audio music backend: General MIDI (Microsoft GS Wavetable Synth) with YM3812 OPL2 fallback (F6 to toggle).");
        }
        else
        {
            state.Song.Backend = ArenaMusicBackend.Opl2;
            log.Info("Audio music backend: YM3812 OPL2 FM (49,716 Hz).");
        }

        ApplyVolumes();
    }

    /// <summary>Stops all voices and disposes the mixer cleanly.</summary>
    public void Close()
    {
        handles.MidiPlayer?.Dispose();
        handles.SpeechVoice?.Stop();
        handles.SpeechVoice?.Dispose();
        handles.FootstepVoice?.Stop();
        handles.FootstepVoice?.Dispose();
        handles.MusicVoice?.Stop();
        handles.MusicVoice?.Dispose();

        for (var i = 0; i < SfxVoiceCount; i++)
        {
            sfxVoices[i]?.Stop();
            sfxVoices[i]?.Dispose();
            sfxVoices[i] = null;
        }

        handles.SfxBus?.Dispose();
        handles.MusicBus?.Dispose();
        handles.Mixer?.Dispose();
        handles = default;
        modernPool.Clear();
        vocCache.Clear();
        state.Reset();
    }

    /// <summary>Applies current SFX, Music, and fade gains to all active output buses and MIDI channels.</summary>
    public void ApplyVolumes()
    {
        var initialized = state.Volumes.Initialized;
        var sfxLevel = initialized ? state.Volumes.SfxLevel : AppAudio.MaxVolumePercent;
        var musicLevel = initialized ? state.Volumes.MusicLevel : AppAudio.MaxVolumePercent;
        var fadeScale = initialized ? Math.Clamp(state.Fade.MusicFadeGain, 0f, 1f) : 1f;
        handles.SfxBus?.SetVolume(sfxLevel / 100f * 0.90f);
        handles.MusicBus?.SetVolume(musicLevel / 100f * 0.72f * fadeScale);
        handles.MidiPlayer?.SetVolume(musicLevel / 100f * 0.80f * fadeScale);
    }

    /// <summary>Registers or clears an offline PCM sink on the silent miniaudio mixer.</summary>
    public void SetOfflineSink(IPcmAudioSink? sink) => handles.Mixer?.SetOfflineSink(sink);

    /// <summary>Advances the silent offline miniaudio mixer by <paramref name="seconds"/>.</summary>
    public void AdvanceOfflineMixer(double seconds) => handles.Mixer?.Advance(seconds);

    /// <summary>Plays a Creative .VOC sound effect from the mounted Arena archive.</summary>
    public void PlaySfx(string vocName, float volume, float pan, int dosSoundId, int dosTilePos)
    {
        if (string.IsNullOrEmpty(vocName))
            return;

        var upperVoc = vocName.ToUpperInvariant();
        var sfxPct = ClampVolumePercent(state.Volumes.SfxLevel);
        var musicPct = ClampVolumePercent(state.Volumes.MusicLevel);
        var isDirectVoc = dosSoundId < 0;
        var dosVol = isDirectVoc ? (byte)127 : (byte)Math.Clamp((int)Math.Round(volume * 127f * sfxPct / 100f), 0, 127);
        state.Emit(new(isDirectVoc ? "voc" : "sfx", upperVoc, dosSoundId, dosTilePos, dosVol, sfxPct, musicPct));

        if (handles.Mixer == null || handles.SfxBus == null || !content.IsLoaded)
            return;

        if (!TrySelectSfxVoice(upperVoc, dosSoundId, pan, out var voice, out var effectivePan) || !TryGetVoc(vocName, out var decoded))
            return;

        var playVolume = !renderSettings.IsModernUiActive && isDirectVoc ? 1f : volume;
        var opts = new AudioPlayOptions(playVolume, effectivePan, 1f, false, 0, decoded.FrameCount, false, handles.SfxBus);
        PlayWavOnVoice(voice, decoded.WavBytes, opts);
    }

    /// <summary>Plays a narration or vision .VOC clip on the dedicated speech voice.</summary>
    public bool TryPlaySpeech(string vocName, float volume)
    {
        if (!content.IsLoaded || string.IsNullOrEmpty(vocName))
            return false;

        if (handles.Mixer == null || handles.SfxBus == null || handles.SpeechVoice == null)
            return TryPlayHeadlessSpeech(vocName);

        if (!TryGetVoc(vocName, out var decoded))
            return false;

        if (!renderSettings.IsModernUiActive)
            sfxVoices[0]?.Stop();

        if (handles.Mixer.Silent)
            state.Fade.HeadlessSpeechRemainingSeconds = double.PositiveInfinity;

        state.Emit(new("speech", vocName.ToUpperInvariant()));
        var opts = new AudioPlayOptions(volume, 0f, 1f, false, 0, decoded.FrameCount, false, handles.SfxBus);
        return PlayWavOnVoice(handles.SpeechVoice, decoded.WavBytes, opts);
    }

    /// <summary>Stops any active speech playback immediately.</summary>
    public void StopSpeech()
    {
        var wasPlaying = (handles.SpeechVoice != null && handles.SpeechVoice.IsPlaying)
            || state.Fade.HeadlessSpeechRemainingSeconds > 0.0;
        state.Fade.HeadlessSpeechRemainingSeconds = 0.0;
        handles.SpeechVoice?.Stop();

        if (wasPlaying)
            state.Emit(new("speech_stop", string.Empty));
    }

    /// <summary>Holds headless speech state active indefinitely so silent playback waits for manual advance.</summary>
    public void HoldHeadlessSpeechIndefinitely() =>
        state.Fade.HeadlessSpeechRemainingSeconds = double.PositiveInfinity;

    /// <summary>Stops both General MIDI and OPL2 music outputs immediately.</summary>
    public void StopMusicOutputs()
    {
        handles.MidiPlayer?.Stop();
        handles.MusicVoice?.Stop();
    }

    /// <summary>Starts <paramref name="sequence"/> on the active Windows General MIDI player.</summary>
    public bool TryStartMidi(XmiSequence sequence, bool loop)
    {
        if (handles.MidiPlayer == null)
            return false;

        handles.MusicVoice?.Stop();
        state.Fade.MusicFadeGain = 1f;
        ApplyVolumes();
        handles.MidiPlayer.Play(sequence, loop);
        return true;
    }

    /// <summary>Starts <paramref name="sequence"/> through YM3812 OPL2 synthesis on the music voice.</summary>
    public bool TryStartOpl2(string songKey, XmiSequence sequence, bool loop)
    {
        if (handles.MusicBus == null || handles.MusicVoice == null)
            return false;

        handles.MidiPlayer?.Stop();
        state.Fade.MusicFadeGain = 1f;
        ApplyVolumes();
        var bank = handles.TimbreBank ?? new([], []);
        var opts = new AudioPlayOptions(0.85f, 0f, 1f, loop, 0, 0, false, handles.MusicBus);

        bool OpenMusic([NotNullWhen(true)] out IPcmStream? stream, out string error)
        {
            stream = opl2Cache.OpenStream(songKey, bank, sequence);
            error = string.Empty;
            return true;
        }

        return handles.MusicVoice.TryPlay(OpenMusic, opts, out _);
    }

    /// <summary>Loads and parses an .XMI or .XFM song sequence from the mounted archive.</summary>
    public bool TryLoadSongSequence(string xmiKey, bool preferXfm, [NotNullWhen(true)] out XmiSequence? sequence)
    {
        sequence = null;

        if (preferXfm && xmiKey.EndsWith(".XMI", StringComparison.Ordinal))
        {
            var xfmKey = AppAudioSelector.ResolveSongFileName(xmiKey, ArenaMusicBackend.Opl2);

            if (content.Archive.TryReadAllBytes(xfmKey, out var xfmRaw) && XmiParser.TryParse(xfmRaw, out sequence))
                return true;
        }

        return content.Archive.TryReadAllBytes(xmiKey, out var raw) && XmiParser.TryParse(raw, out sequence);
    }

    private bool TrySelectSfxVoice(
        string upperVoc,
        int dosSoundId,
        float pan,
        [NotNullWhen(true)] out AudioVoice? voice,
        out float effectivePan)
    {
        voice = null;
        effectivePan = 0f;

        if (!renderSettings.IsModernUiActive)
        {
            var classicVoice = sfxVoices[0];

            if (classicVoice == null)
                return false;

            if (dosSoundId < 0)
            {
                classicVoice.Stop();
                handles.SpeechVoice?.Stop();
                voice = classicVoice;
                return true;
            }

            if (classicVoice.IsPlaying || IsSpeechVoicePlaying)
                return false;

            voice = classicVoice;
            return true;
        }

        if (AppAudio.IsFootstepSoundId(dosSoundId) && handles.FootstepVoice != null)
        {
            if (handles.FootstepVoice.IsPlaying)
                return false;

            voice = handles.FootstepVoice;
            return true;
        }

        if (!modernPool.TryAcquire(
                sfxVoices, upperVoc, dosSoundId, state.Volumes.AudioClockSeconds, ref state.Volumes.NextSfxSlot, out voice))
            return false;

        effectivePan = pan;
        return true;
    }

    private bool TryPlayHeadlessSpeech(string vocName)
    {
        if (!TryGetVoc(vocName, out var headlessVoc))
            return false;

        var duration = headlessVoc.FrameCount / (double)Math.Max(1, headlessVoc.SampleRate);
        state.Fade.HeadlessSpeechRemainingSeconds = Math.Max(0.25, duration);
        state.Emit(new("speech", vocName.ToUpperInvariant()));
        return true;
    }

    private void LoadTimbres()
    {
        if (!content.IsLoaded)
            return;

        if (content.Archive.TryReadAllBytes("SAMPLE.OPL", out var raw))
            handles.TimbreBank = OplTimbreBank.Parse(raw);
    }

    private bool TryGetVoc(string name, out DecodedVocSound sound)
    {
        var key = name.Replace('\\', '/').TrimStart('/').ToUpperInvariant();

        if (vocCache.TryGetValue(key, out sound))
            return true;

        if (!content.Archive.TryReadAllBytes(key, out var raw) || !VocDecoder.TryDecode(raw, out sound))
            return false;

        vocCache[key] = sound;
        return true;
    }

    private byte ClampVolumePercent(int level) => (byte)Math.Clamp(
        state.Volumes.Initialized ? level : AppAudio.MaxVolumePercent,
        AppAudio.MinVolumePercent,
        AppAudio.MaxVolumePercent);

    private static bool PlayWavOnVoice(AudioVoice voice, byte[] wavBytes, AudioPlayOptions opts)
    {
        bool Open([NotNullWhen(true)] out IPcmStream? stream, out string error)
        {
            stream = new ArenaMemoryWavStream(wavBytes);
            error = string.Empty;
            return true;
        }

        return voice.TryPlay(Open, opts, out _);
    }
}
