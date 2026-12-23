namespace ArenaRE;

/// <summary>Native Windows WinMM General MIDI sequencer streaming Arena .XMI tracks through Microsoft GS Wavetable Synth.</summary>
public partial class WinMmMidiPlayer : IDisposable
{
    private const uint MidiMapperDeviceId = 0xFFFFFFFFu;

    private readonly object midiLock = new();
    private readonly ManualResetEventSlim wakeEvent = new(false);
    private readonly byte[] channelBaseVolume = new byte[16];
    private readonly Thread workerThread;
    private WinMmPlaybackState state;

    private WinMmMidiPlayer(nint midiHandle)
    {
        state.Handle = midiHandle;
        state.MasterVolume = 0.85f;
        channelBaseVolume.AsSpan().Fill(100);
        workerThread = new(PlaybackLoop)
        {
            IsBackground = true,
            Name = "ArenaRE-WinMM-MIDI",
        };
        workerThread.Start();
    }

    /// <summary>Attempts to open the default Windows General MIDI output synthesizer.</summary>
    public static bool TryCreate([NotNullWhen(true)] out WinMmMidiPlayer? player)
    {
        player = null;

        if (!OperatingSystem.IsWindows())
            return false;

        if (MidiOutGetNumDevs() == 0)
            return false;

        if (MidiOutOpen(out var handle, MidiMapperDeviceId, 0, 0, 0) != 0 && MidiOutOpen(out handle, 0, 0, 0, 0) != 0)
            return false;

        player = new(handle);
        return true;
    }

    /// <summary>Starts playing <paramref name="sequence"/> on the General MIDI output device, looping when <paramref name="loop"/> is true.</summary>
    public void Play(XmiSequence sequence, bool loop)
    {
        if (Volatile.Read(ref state.Disposed))
            return;

        lock (midiLock)
        {
            state.ActiveSequence = sequence;
            state.Loop = loop;
            state.SequenceGeneration++;
            SilenceAllChannelsLocked();
        }

        wakeEvent.Set();
    }

    /// <summary>Stops music playback and silences all MIDI channels immediately.</summary>
    public void Stop()
    {
        if (Volatile.Read(ref state.Disposed))
            return;

        lock (midiLock)
        {
            state.ActiveSequence = null;
            state.SequenceGeneration++;
            SilenceAllChannelsLocked();
        }

        wakeEvent.Set();
    }

    /// <summary>Updates master music volume scaling (0..1) and pushes live CC 7 volume to all 16 MIDI channels.</summary>
    public void SetVolume(float volume)
    {
        var clamped = Math.Clamp(volume, 0f, 1f);

        lock (midiLock)
        {
            state.MasterVolume = clamped;

            if (state.Handle == 0)
                return;

            for (var ch = 0; ch < 16; ch++)
                SendScaledVolumeLocked(ch, channelBaseVolume[ch]);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Volatile.Read(ref state.Disposed))
            return;

        Volatile.Write(ref state.Disposed, true);

        lock (midiLock)
        {
            state.ActiveSequence = null;
            state.SequenceGeneration++;
        }

        wakeEvent.Set();

        if (workerThread.IsAlive)
            workerThread.Join(500);

        lock (midiLock)
        {
            if (state.Handle != 0)
            {
                SilenceAllChannelsLocked();
                MidiOutClose(state.Handle);
                state.Handle = 0;
            }
        }

        wakeEvent.Dispose();
    }

    private void PlaybackLoop()
    {
        while (!Volatile.Read(ref state.Disposed))
        {
            XmiSequence? seq;
            int gen;
            bool loop;

            lock (midiLock)
            {
                seq = state.ActiveSequence;
                gen = state.SequenceGeneration;
                loop = state.Loop;
            }

            if (seq == null)
            {
                wakeEvent.Wait(100);
                wakeEvent.Reset();
                continue;
            }

            RunSequenceLoop(seq, gen, loop);
        }
    }

    private void RunSequenceLoop(XmiSequence seq, int gen, bool loop)
    {
        var events = seq.Events;
        var totalTicks = Math.Max(120, seq.TotalTicks);
        var ticksPerSec = (double)XmiSequence.TicksPerSecond;
        var swFreq = (double)Stopwatch.Frequency;
        var loopStart = Stopwatch.GetTimestamp();
        var eventIdx = 0;

        lock (midiLock)
            ResetControllersLocked();

        while (!Volatile.Read(ref state.Disposed))
        {
            if (Volatile.Read(ref state.SequenceGeneration) != gen)
                return;

            var elapsedSec = (Stopwatch.GetTimestamp() - loopStart) / swFreq;
            var currentTick = (int)(elapsedSec * ticksPerSec);

            if (currentTick >= totalTicks)
            {
                if (!loop)
                {
                    FinishOneShotLocked(gen);
                    return;
                }

                if (!TryRestartLoopLocked(gen))
                    return;

                loopStart = Stopwatch.GetTimestamp();
                eventIdx = 0;
                continue;
            }

            if (!TryDispatchDueEvents(events, currentTick, gen, ref eventIdx, out var sentAny))
                return;

            if (!sentAny)
                Thread.Sleep(3);
        }
    }

    private void FinishOneShotLocked(int gen)
    {
        lock (midiLock)
        {
            if (state.SequenceGeneration != gen)
                return;

            state.ActiveSequence = null;
            SilenceAllChannelsLocked();
        }
    }

    private bool TryRestartLoopLocked(int gen)
    {
        lock (midiLock)
        {
            if (state.SequenceGeneration != gen)
                return false;

            SilenceAllChannelsLocked();
            ResetControllersLocked();
            return true;
        }
    }

    private bool TryDispatchDueEvents(
        IReadOnlyList<XmiMidiEvent> events,
        int currentTick,
        int gen,
        ref int eventIdx,
        out bool sentAny)
    {
        sentAny = false;

        lock (midiLock)
        {
            if (state.SequenceGeneration != gen || state.Handle == 0)
                return false;

            while (eventIdx < events.Count && events[eventIdx].Tick <= currentTick)
            {
                SendMidiEventLocked(events[eventIdx]);
                eventIdx++;
                sentAny = true;
            }
        }

        return true;
    }

    private void SendMidiEventLocked(XmiMidiEvent ev)
    {
        var cmd = ev.Status & 0xF0;
        var ch = ev.Status & 0x0F;

        if (cmd == 0xB0)
        {
            if (ev.Data1 == 7)
            {
                channelBaseVolume[ch] = ev.Data2;
                SendScaledVolumeLocked(ch, ev.Data2);
                return;
            }

            if (ev.Data1 == 121)
            {
                channelBaseVolume[ch] = 100;
                SendShortMsgLocked(ev.Status, ev.Data1, ev.Data2);
                SendScaledVolumeLocked(ch, 100);
                return;
            }

            if (ev.Data1 is >= 110 and <= 119)
                return;
        }

        SendShortMsgLocked(ev.Status, ev.Data1, ev.Data2);
    }

    private void ResetControllersLocked()
    {
        channelBaseVolume.AsSpan().Fill(100);

        for (var ch = 0; ch < 16; ch++)
        {
            SendShortMsgLocked((byte)(0xB0 | ch), 121, 0);
            SendScaledVolumeLocked(ch, 100);
        }
    }

    private void SilenceAllChannelsLocked()
    {
        if (state.Handle == 0)
            return;

        for (var ch = 0; ch < 16; ch++)
        {
            SendShortMsgLocked((byte)(0xB0 | ch), 64, 0);
            SendShortMsgLocked((byte)(0xB0 | ch), 120, 0);
            SendShortMsgLocked((byte)(0xB0 | ch), 123, 0);
        }

        MidiOutReset(state.Handle);
    }

    private void SendScaledVolumeLocked(int ch, byte baseVol)
    {
        var scaled = (byte)Math.Clamp((int)MathF.Round(baseVol * state.MasterVolume), 0, 127);
        SendShortMsgLocked((byte)(0xB0 | (ch & 0x0F)), 7, scaled);
    }

    private void SendShortMsgLocked(byte status, byte d1, byte d2)
    {
        if (state.Handle == 0)
            return;

        var msg = (uint)(status | (d1 << 8) | (d2 << 16));
        MidiOutShortMsg(state.Handle, msg);
    }

    [LibraryImport("winmm.dll", EntryPoint = "midiOutGetNumDevs")]
    private static partial uint MidiOutGetNumDevs();

    [LibraryImport("winmm.dll", EntryPoint = "midiOutOpen")]
    private static partial uint MidiOutOpen(
        out nint lphmo,
        uint uDeviceID,
        nint dwCallback,
        nint dwInstance,
        uint dwFlags);

    [LibraryImport("winmm.dll", EntryPoint = "midiOutShortMsg")]
    private static partial uint MidiOutShortMsg(nint hmo, uint dwMsg);

    [LibraryImport("winmm.dll", EntryPoint = "midiOutReset")]
    private static partial uint MidiOutReset(nint hmo);

    [LibraryImport("winmm.dll", EntryPoint = "midiOutClose")]
    private static partial uint MidiOutClose(nint hmo);
}
