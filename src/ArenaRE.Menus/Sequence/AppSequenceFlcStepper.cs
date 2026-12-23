namespace ArenaRE;

/// <summary>Decodes and steps PIT-paced FLIC animation frames onto <see cref="ClassicFramebuffer"/>.</summary>
[App]
public class AppSequenceFlcStepper(AppAssetCache assets, AppFramebuffer appFramebuffer)
{
    private const double RetraceDurationSeconds = 1.0 / ClassicPaletteFade.VgaRetraceHz;
    private const double DefaultFlcFrameSeconds = 0.07;

    private uint elapsedPitTicks;

    /// <summary>Returns and clears the accumulated PIT ticks waited across played FLIC movie frames.</summary>
    public uint ConsumeElapsedPitTicks()
    {
        var count = elapsedPitTicks;
        elapsedPitTicks = 0;
        return count;
    }

    /// <summary>Starts decoding <paramref name="assetName"/> into <paramref name="state"/>, returning false if unavailable.</summary>
    public bool TryBegin(string assetName, ref SequencePlaybackState state)
    {
        var movie = assets.TryLoadMovie(assetName);

        if (movie == null || movie.Frames.Count == 0)
            return false;

        var decoder = new FlcDecoder(movie);
        state.Flc = new()
        {
            Decoder = decoder,
            FramesDecoded = 0,
            TotalFrames = Math.Min(movie.FrameCount, movie.Frames.Count),
            FrameDelayTicks = ClassicFlicTiming.ComputeFrameDelayTicks(movie.SpeedMs),
            FrameDelay = movie.SpeedMs > 0
                ? ClassicFlicTiming.ComputeFrameDelaySeconds(movie.SpeedMs)
                : DefaultFlcFrameSeconds,
        };
        state.Timer = 0.0;

        if (!decoder.DecodeNextFrame())
            return false;

        state.Phase = SequenceStepPhase.FlcFirstPresentWait;
        return true;
    }

    /// <summary>Waits one VGA retrace before presenting frame 0 and returns any carried excess seconds.</summary>
    public double UpdateFirstPresentWait(double delta, ref SequencePlaybackState state, out bool completedMovie)
    {
        completedMovie = false;
        var decoder = state.Flc.Decoder;

        if (decoder == null)
        {
            completedMovie = true;
            return 0.0;
        }

        state.Timer += delta;

        if (state.Timer + 1e-9 < RetraceDurationSeconds)
            return 0.0;

        var excess = Math.Max(0.0, state.Timer - RetraceDurationSeconds);
        state.Timer = 0.0;

        if (!state.PreserveFlcBackdrop)
            appFramebuffer.Screen.Clear(0);

        ApplyDecodedFrame(decoder, state.PreserveFlcBackdrop);
        state.Flc.FramesDecoded = 1;

        if (state.Flc.FramesDecoded >= state.Flc.TotalFrames)
            completedMovie = true;
        else state.Phase = SequenceStepPhase.FlcPlaying;

        return excess;
    }

    /// <summary>Steps PIT-paced FLIC frames and returns any carried excess seconds upon movie completion.</summary>
    public double UpdatePlaying(double delta, ref SequencePlaybackState state, out bool completedMovie)
    {
        completedMovie = false;
        var decoder = state.Flc.Decoder;

        if (decoder == null)
        {
            completedMovie = true;
            return 0.0;
        }

        state.Timer += delta;

        while (state.Timer + 1e-9 >= state.Flc.FrameDelay)
        {
            state.Timer = Math.Max(0.0, state.Timer - state.Flc.FrameDelay);
            elapsedPitTicks += (uint)Math.Max(1, state.Flc.FrameDelayTicks);

            if (decoder.DecodeNextFrame())
            {
                ApplyDecodedFrame(decoder, state.PreserveFlcBackdrop);
                state.Flc.FramesDecoded++;

                if (state.Flc.FramesDecoded < state.Flc.TotalFrames)
                    continue;
            }

            completedMovie = true;
            return state.Timer;
        }

        return 0.0;
    }

    /// <summary>Decodes all remaining FLIC frames immediately so final pixels and palette remain intact.</summary>
    public void SkipToEnd(ref SequencePlaybackState state)
    {
        var decoder = state.Flc.Decoder;

        if (decoder == null)
            return;

        if (state.Phase == SequenceStepPhase.FlcFirstPresentWait)
        {
            if (!state.PreserveFlcBackdrop)
                appFramebuffer.Screen.Clear(0);

            ApplyDecodedFrame(decoder, state.PreserveFlcBackdrop);
            state.Flc.FramesDecoded = 1;
        }

        while (decoder.DecodeNextFrame())
            ApplyDecodedFrame(decoder, state.PreserveFlcBackdrop);
    }

    private void ApplyDecodedFrame(FlcDecoder decoder, bool preserveBackdrop)
    {
        var screen = appFramebuffer.Screen;
        screen.DrawBufferAt(decoder.FrameBuffer, decoder.Movie.Size, decoder.Movie.Origin, preserveBackdrop);

        if (decoder.PaletteDirty)
            screen.SetPaletteRgb6(decoder.PaletteRgb6);
    }
}
