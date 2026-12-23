namespace ArenaRE;

/// <summary>
/// Application-scoped audio facade providing Arena .VOC SFX and speech, General MIDI and YM3812 OPL2 music,
/// 800 ms linear fade-out, 1-step 0..100 volume controls, and area soundtrack selection.
/// </summary>
[App]
public class AppAudio(
    AppArenaContent content,
    AppAudioState state,
    AppAudioDevice device,
    AppAudioMusicController music)
{
    /// <summary>Classic Miles AIL music fade-out duration in milliseconds (800 ms).</summary>
    public const int MusicFadeOutMs = 800;
    /// <summary>Classic VGA vertical retraces waited while stopping music (70 retraces).</summary>
    public const int MusicFadeOutRetraces = 70;
    /// <summary>Classic smooth linear music fade-out duration in seconds (0.80 s).</summary>
    public const double MusicFadeOutDurationSeconds = MusicFadeOutMs / 1000.0;
    /// <summary>Minimum SFX and Music volume percentage (0).</summary>
    public const int MinVolumePercent = 0;
    /// <summary>Maximum SFX and Music volume percentage (100).</summary>
    public const int MaxVolumePercent = 100;
    /// <summary>Combat music hold countdown frames (30 frames).</summary>
    public const int CombatMusicHoldFrames = 30;
    /// <summary>Sky-clock upper bound for pre-dawn night music.</summary>
    public const int NightEndSkyTime = 0x010C;
    /// <summary>Sky-clock lower bound for dusk and night music.</summary>
    public const int NightStartSkyTime = 0x02F4;
    /// <summary>MIDI channel volume controller number (CC 7).</summary>
    public const int MidiVolumeController = 7;
    /// <summary>Maximum MIDI CC 7 volume value (127).</summary>
    public const int MidiMaxControllerValue = 127;
    /// <summary>Number of General MIDI channels (16).</summary>
    public const int MidiChannelCount = 16;
    /// <summary>Area kind: outdoor city, town, or village.</summary>
    public const int AreaKindCity = 0;
    /// <summary>Area kind: outdoor streaming wilderness.</summary>
    public const int AreaKindWilderness = 1;
    /// <summary>Area kind: Imperial Dungeons start dungeon.</summary>
    public const int AreaKindStartDungeon = 2;
    /// <summary>Area kind: procedural or main-quest dungeon.</summary>
    public const int AreaKindDungeon = 3;
    /// <summary>Area kind: 3D building interior.</summary>
    public const int AreaKindInterior = 4;
    /// <summary>Settlement kind: walled city-state.</summary>
    public const int LocationKindCity = 0;
    /// <summary>Settlement kind: town.</summary>
    public const int LocationKindTown = 1;
    /// <summary>Settlement kind: village.</summary>
    public const int LocationKindVillage = 2;
    /// <summary>Interior building kind: Palace.</summary>
    public const int BuildingKindPalace = 1;
    /// <summary>Interior building kind: House.</summary>
    public const int BuildingKindHouse = 2;
    /// <summary>Interior building kind: Noble House.</summary>
    public const int BuildingKindNobleHouse = 3;
    /// <summary>Interior building kind: Tavern or Inn.</summary>
    public const int BuildingKindTavern = 4;
    /// <summary>Interior building kind: Temple.</summary>
    public const int BuildingKindTemple = 5;
    /// <summary>Interior building kind: Equipment Store.</summary>
    public const int BuildingKindEquipmentStore = 6;
    /// <summary>Interior building kind: Mages Guild.</summary>
    public const int BuildingKindMagesGuild = 7;
    /// <summary>Interior building kind: Wilderness Crypt.</summary>
    public const int BuildingKindCrypt = 8;
    /// <summary>Interior building kind: Wilderness Tower.</summary>
    public const int BuildingKindTower = 11;
    /// <summary>Indexed sound ID for swimming/rowing strokes substituted for footsteps in water (0x16).</summary>
    public const int SwimmingSoundId = 0x16;
    /// <summary>Indexed sound ID for creature ambient/battle vocalizations (0x20).</summary>
    public const int CreatureAmbientSoundId = 0x20;
    /// <summary>Outdoor weather code: clear skies.</summary>
    public const byte DosWeatherClear = 0x00;
    /// <summary>Outdoor weather code: overcast.</summary>
    public const byte DosWeatherOvercast = 0x01;
    /// <summary>Outdoor weather code: dry or light snow.</summary>
    public const byte DosWeatherDrySnow = 0x02;
    /// <summary>Outdoor weather code: rain or storm.</summary>
    public const byte DosWeatherRain = 0x81;
    /// <summary>Outdoor weather code: heavy snow.</summary>
    public const byte DosWeatherHeavySnow = 0x82;

    private AudioCatalog AudioTables => content.Catalog.Tables.Domains.Media.Audio;
    /// <summary>Gets whether the audio mixer is open.</summary>
    public bool IsOpen => device.IsOpen;
    /// <summary>Gets the active .XMI track name, if playing.</summary>
    public string? ActiveSongName => state.Song.ActiveSong;
    /// <summary>Gets the queued .XMI track name waiting to start once a fade-out completes, if any.</summary>
    public string? PendingSongName => state.Fade.PendingSong;
    /// <summary>Gets whether an 800 ms music fade-out is currently in progress.</summary>
    public bool IsMusicFadingOut => state.Fade.IsFadingOut;
    /// <summary>Gets the live linear fade-out gain multiplier in [0..1] applied to music output.</summary>
    public float MusicFadeGain => state.Volumes.Initialized ? state.Fade.MusicFadeGain : 1f;
    /// <summary>Gets the active music sequence playback status.</summary>
    public AilMusicStatus MusicSequenceStatus => state.Song.SequenceStatus;
    /// <summary>Gets whether a one-shot settlement arrival jingle is currently active.</summary>
    public bool IsTownArrivalSongActive => state.Song.IsTownArrivalSongActive;
    /// <summary>Gets whether an FM OPL2 driver is active.</summary>
    public bool IsFmDriverActive => state.Song.Backend == ArenaMusicBackend.Opl2;
    /// <summary>Gets remaining frames in the 30-frame combat music hold counter.</summary>
    public int CombatHoldFramesRemaining => state.Song.CombatHoldFramesRemaining;
    /// <summary>Gets whether a vision or narration speech clip is actively playing.</summary>
    public bool IsSpeechPlaying => device.IsSilentMixer
        ? state.Fade.HeadlessSpeechRemainingSeconds > 0.0
        : (device.IsSpeechVoicePlaying || state.Fade.HeadlessSpeechRemainingSeconds > 0.0);
    /// <summary>Gets whether Modern UI audio enhancements are active.</summary>
    public bool IsModernAudioActive => device.IsModernAudioActive;
    /// <summary>Gets whether the audio mixer is running in device-free offline capture mode.</summary>
    public bool IsSilentMixer => device.IsSilentMixer;
    /// <summary>Gets the currently selected music synthesis backend.</summary>
    public ArenaMusicBackend MusicBackend => state.Song.Backend;
    /// <summary>Gets whether native General MIDI output is available on this platform.</summary>
    public bool HasGeneralMidi => device.HasGeneralMidi;
    /// <summary>Gets the classic Arena SFX volume percentage (0..100).</summary>
    public int SfxVolumeLevel => state.Volumes.Initialized ? state.Volumes.SfxLevel : MaxVolumePercent;
    /// <summary>Gets the classic Arena Music volume percentage (0..100).</summary>
    public int MusicVolumeLevel => state.Volumes.Initialized ? state.Volumes.MusicLevel : MaxVolumePercent;
    /// <summary>Gets the classic Arena 3D detail slider level (10..100).</summary>
    public int DetailLevel => state.Volumes.Initialized ? state.Volumes.DetailLevel : 100;

    /// <summary>Raised whenever a sound effect, speech clip, or music track is triggered.</summary>
    public event Action<ArenaAudioEvent>? OnAudioEvent
    {
        add => state.OnAudioEvent += value;
        remove => state.OnAudioEvent -= value;
    }

    /// <summary>Opens the audio mixer, buses, voices, General MIDI output, and SAMPLE.OPL timbres.</summary>
    public void Open() => device.Open();

    /// <summary>Stops all voices and disposes the mixer cleanly.</summary>
    public void Close() => device.Close();

    /// <summary>Registers or clears an offline PCM sink on the silent mixer.</summary>
    public void SetOfflineSink(IPcmAudioSink? sink) => device.SetOfflineSink(sink);

    /// <summary>Advances the silent offline mixer by <paramref name="seconds"/>.</summary>
    public void AdvanceOfflineMixer(double seconds) => device.AdvanceOfflineMixer(seconds);

    /// <summary>Returns whether <paramref name="dosSoundId"/> is a player footstep or swimming stroke sound.</summary>
    public static bool IsFootstepSoundId(int dosSoundId) => dosSoundId is 0 or 1 or SwimmingSoundId;

    /// <summary>Restores <see cref="ActiveSongName"/> silently when resuming from a mid-gameplay checkpoint.</summary>
    public void RestoreActiveSongSilent(string? songName) => music.RestoreActiveSongSilent(songName);

    /// <summary>Snapshots the active song name so return-to-level visions can resume it when finished.</summary>
    public void SavePreVisionSong() => state.SavedVisionSong = state.Song.ActiveSong;

    /// <summary>Gets the saved pre-vision song name without clearing it.</summary>
    public string? SavedPreVisionSong => state.SavedVisionSong;

    /// <summary>Consumes and clears the saved pre-vision song name, if any.</summary>
    public string? ConsumePreVisionSong()
    {
        var saved = state.SavedVisionSong;
        state.SavedVisionSong = null;
        return saved;
    }

    /// <summary>Adjusts SFX volume level by <paramref name="delta"/> and updates the SFX bus.</summary>
    public void AdjustSfxVolume(int delta)
    {
        state.EnsureLevelsInitialized();
        state.Volumes.SfxLevel = Math.Clamp(state.Volumes.SfxLevel + delta, MinVolumePercent, MaxVolumePercent);
        device.ApplyVolumes();
    }

    /// <summary>Sets the classic Arena SFX volume percentage (0..100) and updates the SFX bus.</summary>
    public void SetSfxVolume(int percent)
    {
        state.EnsureLevelsInitialized();
        state.Volumes.SfxLevel = Math.Clamp(percent, MinVolumePercent, MaxVolumePercent);
        device.ApplyVolumes();
    }

    /// <summary>Adjusts Music volume level by <paramref name="delta"/> and updates active music output.</summary>
    public void AdjustMusicVolume(int delta)
    {
        state.EnsureLevelsInitialized();
        state.Volumes.MusicLevel = Math.Clamp(state.Volumes.MusicLevel + delta, MinVolumePercent, MaxVolumePercent);
        device.ApplyVolumes();
    }

    /// <summary>Sets the classic Arena Music volume percentage (0..100) and updates active music output.</summary>
    public void SetMusicVolume(int percent)
    {
        state.EnsureLevelsInitialized();
        state.Volumes.MusicLevel = Math.Clamp(percent, MinVolumePercent, MaxVolumePercent);
        device.ApplyVolumes();
    }

    /// <summary>Sets the classic Arena 3D detail slider level (10..100).</summary>
    public void SetDetailLevel(int level)
    {
        state.EnsureLevelsInitialized();
        state.Volumes.DetailLevel = Math.Clamp(level, 10, 100);
    }

    /// <summary>Toggles between General MIDI (when available) and YM3812 OPL2 FM synthesis.</summary>
    public ArenaMusicBackend ToggleMusicBackend() => music.ToggleMusicBackend();

    /// <summary>Plays a Creative .VOC sound effect from the mounted Arena archive.</summary>
    public void PlaySfx(string vocName, float volume, float pan) => device.PlaySfx(vocName, volume, pan, -1, 0);

    /// <summary>Plays a Creative .VOC sound effect with indexed sound ID and tile coordinate metadata.</summary>
    public void PlaySfx(string vocName, float volume, float pan, int dosSoundId, int dosTilePos) =>
        device.PlaySfx(vocName, volume, pan, dosSoundId, dosTilePos);

    /// <summary>Plays a narration or vision .VOC clip at full volume.</summary>
    public bool TryPlaySpeech(string vocName) => device.TryPlaySpeech(vocName, 1f);

    /// <summary>Plays a narration or vision .VOC clip at <paramref name="volume"/>.</summary>
    public bool TryPlaySpeech(string vocName, float volume) => device.TryPlaySpeech(vocName, volume);

    /// <summary>Stops any active narration or vision speech clip immediately.</summary>
    public void StopSpeech() => device.StopSpeech();

    /// <summary>Holds headless speech state active indefinitely so silent playback waits for manual advance.</summary>
    public void HoldHeadlessSpeechIndefinitely() => device.HoldHeadlessSpeechIndefinitely();

    /// <summary>Starts looping an Arena soundtrack immediately.</summary>
    public void PlayMusic(string xmiName) => music.PlayMusic(xmiName);

    /// <summary>Switches music tracks using the default 800 ms linear fade-out and looping playback.</summary>
    public void FadeOutAndPlayMusic(string xmiName) =>
        music.FadeOutAndPlayMusic(xmiName, true, MusicFadeOutDurationSeconds);

    /// <summary>Switches music tracks using the default 800 ms linear fade-out.</summary>
    public void FadeOutAndPlayMusic(string xmiName, bool loop) =>
        music.FadeOutAndPlayMusic(xmiName, loop, MusicFadeOutDurationSeconds);

    /// <summary>Switches music tracks using a custom linear fade-out duration.</summary>
    public void FadeOutAndPlayMusic(string xmiName, bool loop, double fadeOutSeconds) =>
        music.FadeOutAndPlayMusic(xmiName, loop, fadeOutSeconds);

    /// <summary>Begins the default 800 ms linear fade-out of the currently playing music track.</summary>
    public void FadeOutMusic() => music.FadeOutMusic(MusicFadeOutDurationSeconds);

    /// <summary>Begins a linear fade-out of the currently playing music track over <paramref name="fadeOutSeconds"/>.</summary>
    public void FadeOutMusic(double fadeOutSeconds) => music.FadeOutMusic(fadeOutSeconds);

    /// <summary>Advances active music fade-out ramps and one-shot sequence completion timers.</summary>
    public void StepAudio(double deltaSeconds) => music.StepAudio(deltaSeconds);

    /// <summary>Plays <paramref name="xmiName"/> with combat hold protection and an 800 ms fade-out.</summary>
    public void PlayMusicWithHold(string xmiName) => music.PlayMusicWithHold(xmiName, true);

    /// <summary>Plays <paramref name="xmiName"/> with combat hold protection.</summary>
    public void PlayMusicWithHold(string xmiName, bool fadeOut) => music.PlayMusicWithHold(xmiName, fadeOut);

    /// <summary>Decrements <see cref="CombatHoldFramesRemaining"/> by one frame if active.</summary>
    public void TickCombatMusicHold()
    {
        if (state.Song.CombatHoldFramesRemaining > 0)
            state.Song.CombatHoldFramesRemaining--;
    }

    /// <summary>Clears <see cref="CombatHoldFramesRemaining"/> immediately.</summary>
    public void ClearCombatMusicHold() => state.Song.CombatHoldFramesRemaining = 0;

    /// <summary>Plays the one-shot settlement arrival jingle after fading out the current track.</summary>
    public void PlayTownArrivalJingle(int locationKind, bool isDesertClimate) =>
        music.PlayTownArrivalJingle(locationKind, isDesertClimate, true);

    /// <summary>Plays the one-shot settlement arrival jingle.</summary>
    public void PlayTownArrivalJingle(int locationKind, bool isDesertClimate, bool fadeOutPrevious) =>
        music.PlayTownArrivalJingle(locationKind, isDesertClimate, fadeOutPrevious);

    /// <summary>Stops scene music and resumes the interior or previous track using an 800 ms fade-out.</summary>
    public void ResumeSceneMusic(bool isInterior, string? interiorSong, string? previousSong) =>
        music.ResumeSceneMusic(isInterior, interiorSong, previousSong, true);

    /// <summary>Stops scene music and resumes the interior or previous track.</summary>
    public void ResumeSceneMusic(bool isInterior, string? interiorSong, string? previousSong, bool fadeOut) =>
        music.ResumeSceneMusic(isInterior, interiorSong, previousSong, fadeOut);

    /// <summary>Stops background music immediately and clears any active fade-out or pending track.</summary>
    public void StopMusic() => music.StopMusic();

    /// <summary>Selects the Arena <c>.XMI</c> soundtrack filename for <paramref name="context"/>.</summary>
    public string SelectAreaMusicTrack(ArenaMusicContext context)
    {
        var flags = context.Flags with { IsFmBackend = context.Flags.IsFmBackend || IsFmDriverActive };
        return AppAudioSelector.SelectAreaMusicTrack(context with { Flags = flags }, AudioTables);
    }

    /// <summary>Selects one of the 6 settlement arrival jingles.</summary>
    public string SelectTownArrivalTrack(int locationKind, bool isDesertClimate) =>
        AppAudioSelector.SelectTownArrivalTrack(locationKind, isDesertClimate, AudioTables);

    /// <summary>Selects the outdoor daytime weather track for <paramref name="dosWeatherCode"/>.</summary>
    public string SelectOutdoorWeatherTrack(byte dosWeatherCode) =>
        AppAudioSelector.SelectOutdoorWeatherTrack(dosWeatherCode, AudioTables);

    /// <summary>Selects the building interior track.</summary>
    public string SelectInteriorMusicTrack(int buildingKind, bool isBrokenIn, int tavernRoll) =>
        AppAudioSelector.SelectInteriorMusicTrack(buildingKind, isBrokenIn, tavernRoll, AudioTables);

    /// <summary>Selects the building interior track with zero tavern roll.</summary>
    public string SelectInteriorMusicTrack(int buildingKind, bool isBrokenIn) =>
        AppAudioSelector.SelectInteriorMusicTrack(buildingKind, isBrokenIn, 0, AudioTables);

    /// <summary>Selects a dungeon track (<c>DUNGEON1..5.XMI</c>).</summary>
    public string SelectDungeonMusicTrack(int randomRoll, bool isFmBackend) =>
        AppAudioSelector.SelectDungeonMusicTrack(randomRoll, isFmBackend, AudioTables);

    /// <summary>Selects a dungeon track (<c>DUNGEON1..5.XMI</c>) for General MIDI.</summary>
    public string SelectDungeonMusicTrack(int randomRoll) =>
        AppAudioSelector.SelectDungeonMusicTrack(randomRoll, false, AudioTables);

    /// <summary>Resolves the archive song filename opened for <paramref name="xmiName"/> under <paramref name="backend"/>.</summary>
    public static string ResolveSongFileName(string xmiName, ArenaMusicBackend backend) =>
        AppAudioSelector.ResolveSongFileName(xmiName, backend);

    /// <summary>Returns whether <paramref name="terrainCode"/> selects the desert climate track table.</summary>
    public static bool IsDesertClimateTerrain(byte terrainCode) =>
        AppAudioSelector.IsDesertClimateTerrain(terrainCode);

    /// <summary>Returns whether 0..1023 sky clock <paramref name="skyTime"/> plays night music.</summary>
    public static bool IsNightSkyTime(int skyTime) => AppAudioSelector.IsNightSkyTime(skyTime);

    /// <summary>Returns the canonical intro song.</summary>
    public string ResolveIntroSong() => AppAudioSelector.NormalizeTrackKey(AudioTables.SequenceSongs.Intro);

    /// <summary>Returns the canonical opening story song.</summary>
    public string ResolveOpeningStorySong() => AppAudioSelector.NormalizeTrackKey(AudioTables.SequenceSongs.OpeningStory);

    /// <summary>Returns the canonical character creation sheet song.</summary>
    public string ResolveCreationSheetSong() => AppAudioSelector.NormalizeTrackKey(AudioTables.SequenceSongs.CreationSheet);

    /// <summary>Returns the canonical dream or vision song.</summary>
    public string ResolveVisionSong() => AppAudioSelector.NormalizeTrackKey(AudioTables.SequenceSongs.Vision);

    /// <summary>Returns the canonical victory or ending song.</summary>
    public string ResolveEndingSong() => AppAudioSelector.NormalizeTrackKey(AudioTables.SequenceSongs.Ending);
}
