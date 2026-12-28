namespace ArenaRE;

/// <summary>Headless verifier auditing all 76 Arena .VOC SFX, 33 .XMI tracks, SAMPLE.OPL, and offline AudioMixer PCM.</summary>
public static class Program
{
    /// <summary>Entry point for ArenaRE.AudioVerify.</summary>
    public static int Main(string[] args)
    {
        var config = new ConfigBuilder()
            .WithDescription("Audits Arena .VOC SFX, .XMI/.XFM tracks, SAMPLE.OPL, and offline AudioMixer PCM.")
            .WithEnvPrefix("ARENARE")
            .Add<RootGameDataConfig>()
            .Build(args);

        if (config.ErrorMessage != null)
        {
            Console.Error.WriteLine(config.ErrorMessage);
            return config.ExitCode;
        }

        if (config.Handled)
        {
            if (!string.IsNullOrEmpty(config.OutputText))
                Console.WriteLine(config.OutputText);

            return config.ExitCode;
        }

        if (!AppInstallation.TryResolve(
            config.Get<RootGameDataConfig>().GameData,
            new GameUserPaths("ArenaRE"),
            out var gameDir,
            out var resolveError))
        {
            Console.Error.WriteLine(resolveError);
            return 1;
        }

        var exePath = ArenaArchive.FindFileCaseInsensitive(gameDir, "ACD.EXE");

        if (exePath == null)
        {
            Console.Error.WriteLine($"ACD.EXE not found in '{gameDir}'.");
            return 1;
        }

        var image = PkLiteUnpacker.LoadVerified(exePath);
        var catalog = ExeDataExtractor.Extract(image);
        var archive = ArenaArchive.Mount(gameDir, catalog);
        var bank = OplTimbreBank.Parse(archive.ReadAllBytes("SAMPLE.OPL"));
        Console.WriteLine($"SAMPLE.OPL loaded: {bank.MelodicCount} melodic patches, {bank.PercussionCount} percussion patches.");

        var vocCount = 0;
        var vocFail = 0;
        var xmiCount = 0;
        var xmiFail = 0;
        var xfmCount = 0;
        var xfmFail = 0;
        DecodedVocSound? sampleVoc = null;
        XmiSequence? sampleXfm = null;
        var sampleXfmName = string.Empty;

        foreach (var entry in archive.Entries)
        {
            if (entry.Name.EndsWith(".VOC", StringComparison.OrdinalIgnoreCase))
            {
                if (VocDecoder.TryDecode(archive.ReadAllBytes(entry.Name), out var decoded) && decoded.FrameCount > 0)
                {
                    vocCount++;
                    sampleVoc ??= decoded;
                }
                else
                {
                    vocFail++;
                    Console.Error.WriteLine($"FAIL .VOC: {entry.Name}");
                }
            }
            else if (entry.Name.EndsWith(".XMI", StringComparison.OrdinalIgnoreCase))
            {
                if (XmiParser.TryParse(archive.ReadAllBytes(entry.Name), out var seq) && seq.Events.Count > 0)
                    xmiCount++;
                else
                {
                    xmiFail++;
                    Console.Error.WriteLine($"FAIL .XMI: {entry.Name}");
                }
            }
            else if (entry.Name.EndsWith(".XFM", StringComparison.OrdinalIgnoreCase))
            {
                if (XmiParser.TryParse(archive.ReadAllBytes(entry.Name), out var seq) && seq.Events.Count > 0)
                {
                    xfmCount++;

                    if (sampleXfm == null && entry.Name.Equals("EVLINTRO.XFM", StringComparison.OrdinalIgnoreCase))
                    {
                        sampleXfm = seq;
                        sampleXfmName = entry.Name;
                    }
                }
                else
                {
                    xfmFail++;
                    Console.Error.WriteLine($"FAIL .XFM: {entry.Name}");
                }
            }
        }

        var hasRiaSpeech = archive.Contains("SPEECH/1400_00A.VOC") && archive.Contains("SPEECH/1400_10A.VOC");
        Console.WriteLine($"VOC audit: {vocCount} ok, {vocFail} failed (Ria Silmane CD-ROM speech present={hasRiaSpeech}).");
        Console.WriteLine($"XMI audit: {xmiCount} ok, {xmiFail} failed | XFM audit: {xfmCount} ok, {xfmFail} failed.");

        if (vocFail > 0 || xmiFail > 0 || xfmFail > 0 || sampleVoc == null || sampleXfm == null || !hasRiaSpeech)
            return 2;

        var (musicRms, musicPeak, musicDc) = VerifyOfflineMusic(bank, sampleXfm);
        var (mixRms, mixPeak, mixDc) = VerifyOfflineMix(bank, sampleXfm, sampleVoc.Value);
        Console.WriteLine(
            $"Offline YM3812 OPL2 ('{sampleXfmName}' @ 49.7kHz->44.1kHz): RMS={musicRms:F4}, Peak={musicPeak:F4}, "
            + $"Crest={musicPeak / Math.Max(0.0001f, musicRms):F2}, DC={musicDc:F5}");

        foreach (var track in new[] { "PERCNTRO.XFM", "DUNGEON1.XFM", "SQUARE.XFM", "VISION.XFM" })
        {
            if (archive.TryReadAllBytes(track, out var raw) && XmiParser.TryParse(raw, out var extraSeq))
            {
                var (tRms, tPeak, tDc) = VerifyOfflineMusic(bank, extraSeq);
                Console.WriteLine(
                    $"Offline YM3812 OPL2 ('{track}' @ 49.7kHz->44.1kHz): RMS={tRms:F4}, Peak={tPeak:F4}, "
                    + $"Crest={tPeak / Math.Max(0.0001f, tRms):F2}, DC={tDc:F5}");
            }
        }

        Console.WriteLine($"Offline AudioMixer mix ('{sampleXfmName}' + VOC @ 44.1kHz): RMS={mixRms:F4}, Peak={mixPeak:F4}, DC={mixDc:F5}");
        var cleanDc = MathF.Abs(musicDc) < 0.002f && MathF.Abs(mixDc) < 0.002f;
        var cleanHeadroom = musicPeak > 0.35f && musicPeak < 0.99f && mixPeak < 0.99f;
        return musicRms >= 0.08f && mixRms >= 0.08f && cleanDc && cleanHeadroom && float.IsFinite(mixRms) ? 0 : 3;
    }

    private static (float Rms, float Peak, float Dc) VerifyOfflineMusic(OplTimbreBank bank, XmiSequence song)
    {
        const int rate = 44100;
        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()), rate, 2);
        mixer.Open();
        using var musicBus = mixer.CreateBus();
        using var musicVoice = mixer.CreateVoice();
        var synth = new Opl2Synth(bank, song);

        bool OpenMusic([NotNullWhen(true)] out IPcmStream? stream, out string error)
        {
            stream = new ArenaOpl2WavStream(synth);
            error = string.Empty;
            return true;
        }

        musicVoice.Play(OpenMusic, new(0.90f, 0f, 1f, true, 0, 0, null, musicBus));
        var samples = new float[rate * 2 * 4];
        mixer.Render(samples);
        return ComputeStats(samples);
    }

    private static (float Rms, float Peak, float Dc) VerifyOfflineMix(OplTimbreBank bank, XmiSequence song, DecodedVocSound sfx)
    {
        const int rate = 44100;
        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()), rate, 2);
        mixer.Open();
        using var musicBus = mixer.CreateBus();
        using var sfxBus = mixer.CreateBus();
        using var musicVoice = mixer.CreateVoice();
        using var sfxVoice = mixer.CreateVoice();
        var synth = new Opl2Synth(bank, song);

        bool OpenMusic([NotNullWhen(true)] out IPcmStream? stream, out string error)
        {
            stream = new ArenaOpl2WavStream(synth);
            error = string.Empty;
            return true;
        }

        bool OpenSfx([NotNullWhen(true)] out IPcmStream? stream, out string error)
        {
            stream = new ArenaMemoryWavStream(sfx.WavBytes);
            error = string.Empty;
            return true;
        }

        musicVoice.Play(OpenMusic, new(0.90f, 0f, 1f, true, 0, 0, null, musicBus));
        sfxVoice.Play(OpenSfx, new(0.9f, -0.2f, 1f, false, 0, sfx.FrameCount, null, sfxBus));

        var samples = new float[rate * 2 * 2];
        mixer.Render(samples);
        return ComputeStats(samples);
    }

    private static (float Rms, float Peak, float Dc) ComputeStats(ReadOnlySpan<float> samples)
    {
        double sumSq = 0.0;
        double sum = 0.0;
        float peak = 0f;

        for (var i = 0; i < samples.Length; i++)
        {
            var v = samples[i];
            sum += v;
            sumSq += v * v;
            var a = MathF.Abs(v);

            if (a > peak)
                peak = a;
        }

        return ((float)Math.Sqrt(sumSq / samples.Length), peak, (float)(sum / samples.Length));
    }
}
