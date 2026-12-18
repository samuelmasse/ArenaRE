namespace ArenaRE;

/// <summary>Hardware-accurate 18-voice YM3812 OPL2 FM synthesizer streaming 49,716 Hz stereo 16-bit PCM.</summary>
public class Opl2Synth
{
    public const int DefaultSampleRate = Opl2Channel.HardwareSampleRate;
    private const int VoiceCount = 18;
    private const int ChannelCount = 16;

    private readonly OplTimbreBank bank;
    private readonly XmiSequence sequence;
    private readonly Opl2Channel[] hwChannels = new Opl2Channel[VoiceCount];
    private readonly Opl2VoiceBinding[] bindings = new Opl2VoiceBinding[VoiceCount];
    private readonly Opl2VoiceToneMeta[] tones = new Opl2VoiceToneMeta[VoiceCount];
    private readonly Opl2MidiChannelState[] midiChannels = new Opl2MidiChannelState[ChannelCount];
    private readonly int totalFrames;
    private SynthState state;

    /// <summary>Gets the native YM3812 output sample rate (49,716 Hz).</summary>
    public int SampleRate => DefaultSampleRate;
    /// <summary>Gets total PCM frames for one full song loop.</summary>
    public int TotalFrames => totalFrames;

    /// <summary>Creates a hardware-accurate YM3812 OPL2 synthesizer for <paramref name="sequence"/>.</summary>
    public Opl2Synth(OplTimbreBank bank, XmiSequence sequence)
    {
        this.bank = bank;
        this.sequence = sequence;
        var frames = (long)sequence.TotalTicks * DefaultSampleRate / XmiSequence.TicksPerSecond;
        totalFrames = Math.Max(DefaultSampleRate, (int)frames);
        Reset();
    }

    /// <summary>Resets song playback position and clears all active YM3812 voices and MIDI controllers.</summary>
    public void Reset()
    {
        hwChannels.AsSpan().Clear();
        bindings.AsSpan().Clear();
        tones.AsSpan().Clear();

        for (var i = 0; i < ChannelCount; i++)
        {
            midiChannels[i] = new()
            {
                Program = 0,
                Bank = 0,
                Volume = 100,
                Expression = 127,
                Pan = 64,
                BendSemitones = 0f,
                SustainPedal = false,
            };
        }

        state = default;
    }

    /// <summary>Synthesizes interleaved 16-bit stereo PCM frames at 49,716 Hz into <paramref name="dstBytes"/>.</summary>
    public void RenderFrames(Span<byte> dstBytes)
    {
        var frameCount = dstBytes.Length / 4;
        var samplesPerTick = (double)DefaultSampleRate / XmiSequence.TicksPerSecond;

        for (var f = 0; f < frameCount; f++)
        {
            var targetTick = (int)(state.FrameIndex / samplesPerTick);

            if (targetTick >= sequence.TotalTicks)
            {
                state.FrameIndex = 0;
                state.EventIndex = 0;
                targetTick = 0;
            }

            DispatchEventsUpTo(targetTick);

            var egClock = state.EgClock++;
            var amPhase = (int)((egClock >> 6) % 210u);
            var amAtten = (amPhase < 105 ? amPhase : 210 - amPhase) >> 4;
            var vibStep = (int)((egClock >> 10) & 7u);

            MixStereoSample(egClock, amAtten, vibStep, out var left, out var right);
            var outL = Opl2SynthMath.SoftLimit(Opl2SynthMath.StepDcBlocker(ref state.DcLeftX, ref state.DcLeftY, left * 0.42f));
            var outR = Opl2SynthMath.SoftLimit(Opl2SynthMath.StepDcBlocker(ref state.DcRightX, ref state.DcRightY, right * 0.42f));
            var l16 = (short)Math.Clamp((int)(outL * 32000f), -32767, 32767);
            var r16 = (short)Math.Clamp((int)(outR * 32000f), -32767, 32767);
            BinaryPrimitives.WriteInt16LittleEndian(dstBytes.Slice(f * 4, 2), l16);
            BinaryPrimitives.WriteInt16LittleEndian(dstBytes.Slice(f * 4 + 2, 2), r16);
            state.FrameIndex++;
        }
    }

    private void DispatchEventsUpTo(int targetTick)
    {
        var evs = sequence.Events;

        while (state.EventIndex < evs.Count && evs[state.EventIndex].Tick <= targetTick)
        {
            ApplyMidiEvent(evs[state.EventIndex]);
            state.EventIndex++;
        }
    }

    private void ApplyMidiEvent(XmiMidiEvent ev)
    {
        var cmd = ev.Status & 0xF0;
        var ch = ev.Status & 0x0F;

        switch (cmd)
        {
            case 0x90 when ev.Data2 > 0:
                StartVoice((byte)ch, ev.Data1, ev.Data2);
                break;

            case 0x80:
            case 0x90:
                ReleaseNote((byte)ch, ev.Data1);
                break;

            case 0xC0:
                midiChannels[ch].Program = (byte)(ev.Data1 & 0x7F);
                break;

            case 0xE0:
                var rawBend = (ev.Data1 | (ev.Data2 << 7)) - 8192;
                midiChannels[ch].BendSemitones = rawBend * (2f / 8192f);
                UpdateChannelPitch((byte)ch);
                break;

            case 0xB0:
                ApplyController((byte)ch, ev.Data1, ev.Data2);
                break;
        }
    }

    private void ApplyController(byte ch, byte ctrl, byte val)
    {
        switch (ctrl)
        {
            case 0:
            case 114:
                midiChannels[ch].Bank = val;
                break;

            case 7:
                midiChannels[ch].Volume = val;
                UpdateChannelVolume(ch);
                break;

            case 10:
                midiChannels[ch].Pan = val;
                break;

            case 11:
                midiChannels[ch].Expression = val;
                UpdateChannelVolume(ch);
                break;

            case 64:
                midiChannels[ch].SustainPedal = val >= 64;

                if (!midiChannels[ch].SustainPedal)
                    ReleaseSustained(ch);

                break;

            case 120:
            case 123:
                ReleaseChannel(ch);
                break;

            case 121:
                midiChannels[ch].Volume = 100;
                midiChannels[ch].Expression = 127;
                midiChannels[ch].Pan = 64;
                midiChannels[ch].BendSemitones = 0f;
                midiChannels[ch].SustainPedal = false;
                UpdateChannelVolume(ch);
                break;
        }
    }

    private void StartVoice(byte ch, byte midiNote, byte velocity)
    {
        var isPerc = ch == 9;
        var timbre = isPerc ? bank.GetPercussion(midiNote) : bank.GetMelodic(midiChannels[ch].Program, midiChannels[ch].Bank);
        var computedNote = Opl2SynthMath.ComputeEffectiveNote(isPerc, timbre, midiNote);
        var slot = Opl2SynthMath.AllocateVoice(bindings);
        var bend = isPerc ? 0f : midiChannels[ch].BendSemitones;
        var (fnum, block) = Opl2SynthMath.ComputeConcertPitch(computedNote, bend);
        var carBase = timbre.Carrier.Level & 0x3F;
        var modBase = timbre.Modulator.Level & 0x3F;
        var (carTl, modTl) = Opl2SynthMath.ComputeLevels(
            midiChannels[ch].Volume,
            midiChannels[ch].Expression,
            velocity,
            carBase,
            modBase,
            (timbre.FeedbackConn & 1) != 0);

        hwChannels[slot].KeyOn(timbre, fnum, block, carTl, modTl);
        bindings[slot] = new()
        {
            Active = true,
            Released = false,
            SustainHeld = false,
            FixedPitch = isPerc,
            Channel = ch,
            MidiNote = midiNote,
            Age = ++state.VoiceAge,
        };
        tones[slot] = new()
        {
            ComputedNote = (byte)computedNote,
            Velocity = velocity,
            CarBaseTl = (byte)carBase,
            ModBaseTl = (byte)modBase,
        };
    }

    private void ReleaseNote(byte ch, byte midiNote)
    {
        for (var i = 0; i < VoiceCount; i++)
        {
            if (!bindings[i].Active || bindings[i].Channel != ch || bindings[i].MidiNote != midiNote)
                continue;

            if (midiChannels[ch].SustainPedal)
                bindings[i].SustainHeld = true;
            else
            {
                bindings[i].Released = true;
                hwChannels[i].KeyOff();
            }
        }
    }

    private void ReleaseSustained(byte ch)
    {
        for (var i = 0; i < VoiceCount; i++)
        {
            if (bindings[i].Active && bindings[i].Channel == ch && bindings[i].SustainHeld)
            {
                bindings[i].SustainHeld = false;
                bindings[i].Released = true;
                hwChannels[i].KeyOff();
            }
        }
    }

    private void ReleaseChannel(byte ch)
    {
        for (var i = 0; i < VoiceCount; i++)
        {
            if (bindings[i].Active && bindings[i].Channel == ch)
            {
                bindings[i].Released = true;
                hwChannels[i].KeyOff();
            }
        }
    }

    private void UpdateChannelPitch(byte ch)
    {
        var bend = midiChannels[ch].BendSemitones;

        for (var i = 0; i < VoiceCount; i++)
        {
            if (!bindings[i].Active || bindings[i].Channel != ch || bindings[i].FixedPitch)
                continue;

            var (fnum, block) = Opl2SynthMath.ComputeConcertPitch(tones[i].ComputedNote, bend);
            hwChannels[i].SetPitch(fnum, block);
        }
    }

    private void UpdateChannelVolume(byte ch)
    {
        for (var i = 0; i < VoiceCount; i++)
        {
            if (!bindings[i].Active || bindings[i].Channel != ch)
                continue;

            var (carTl, modTl) = Opl2SynthMath.ComputeLevels(
                midiChannels[ch].Volume,
                midiChannels[ch].Expression,
                tones[i].Velocity,
                tones[i].CarBaseTl,
                tones[i].ModBaseTl,
                hwChannels[i].Additive);
            hwChannels[i].SetAttenuation(carTl, modTl);
        }
    }

    private void MixStereoSample(uint egClock, int amAtten, int vibStep, out float left, out float right)
    {
        left = 0f;
        right = 0f;

        for (var v = 0; v < VoiceCount; v++)
        {
            if (!bindings[v].Active)
                continue;

            var raw = hwChannels[v].Sample(egClock, amAtten, vibStep);

            if (!hwChannels[v].IsAudible)
            {
                bindings[v].Active = false;
                continue;
            }

            var sample = raw * (1f / 4096f);
            var pan = midiChannels[bindings[v].Channel].Pan / 127f;
            left += sample * (1f - pan * 0.4f);
            right += sample * (0.6f + pan * 0.4f);
        }
    }

    private struct SynthState
    {
        public int FrameIndex;
        public int EventIndex;
        public uint EgClock;
        public int VoiceAge;
        public float DcLeftX;
        public float DcLeftY;
        public float DcRightX;
        public float DcRightY;
    }
}
