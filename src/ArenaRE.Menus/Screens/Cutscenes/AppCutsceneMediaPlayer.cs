namespace ArenaRE;

/// <summary>Shared FLIC looping, frame blitting, CD-ROM speech half-clip pacing, and subtitle rendering for cutscenes.</summary>
[App]
public class AppCutsceneMediaPlayer(AppAudio audio, AppMenuHost host)
{
    private const double RetraceDelaySeconds = 1.0 / ClassicPaletteFade.VgaRetraceHz;

    private uint lastAdvancedPitTicks;

    /// <summary>Gets the PIT tick count advanced during the most recent <see cref="AdvanceMovieFrame"/> call.</summary>
    public uint LastAdvancedPitTicks => lastAdvancedPitTicks;

    /// <summary>Blits the decoded FLIC frame into <paramref name="dst"/> with clipping and optional zero transparency.</summary>
    public static void BlitFlicFrameToBuffer(
        FlcMovie movie,
        FlcDecoder decoder,
        Span<byte> dst,
        int clipBottom,
        bool transparentZero)
    {
        if (decoder.LastFrameSubChunkCount == 0)
            return;

        var src = decoder.FrameBuffer;
        var w = movie.Size.X;
        var h = movie.Size.Y;
        var ox = movie.Origin.X;
        var oy = movie.Origin.Y;
        var maxY = Math.Clamp(clipBottom, 0, ClassicFramebuffer.Height);

        for (var y = 0; y < h; y++)
        {
            var dstY = oy + y;

            if ((uint)dstY >= (uint)maxY)
                continue;

            var srcRow = y * w;
            var dstRow = dstY * ClassicFramebuffer.Width;

            for (var x = 0; x < w; x++)
            {
                var px = src[srcRow + x];

                if (transparentZero && px == 0)
                    continue;

                var dstX = ox + x;

                if ((uint)dstX < ClassicFramebuffer.Width)
                    dst[dstRow + dstX] = px;
            }
        }
    }

    /// <summary>Blits the active FLIC decoder frame in <paramref name="flic"/> into <paramref name="vramPixels"/>.</summary>
    public static void BlitCurrentFrame(in CutsceneFlicState flic, byte[] vramPixels, int clipBottom, bool transparentZero)
    {
        if (flic.Movie == null || flic.Decoder == null || flic.Decoder.LastFrameSubChunkCount == 0)
            return;

        BlitFlicFrameToBuffer(flic.Movie, flic.Decoder, vramPixels, clipBottom, transparentZero);
    }

    /// <summary>Decodes one immediate frame (e.g. frame 1 after pre-present hold) and uploads any updated palette.</summary>
    public void DecodeAndPresentNextFrame(ref CutsceneFlicState flic, byte[] vramPixels, int clipBottom, bool transparentZero)
    {
        if (flic.Decoder == null || !flic.Decoder.DecodeNextFrame())
            return;

        BlitCurrentFrame(in flic, vramPixels, clipBottom, transparentZero);

        if (flic.Decoder.PaletteDirty)
            host.Screen.SetPaletteRgb6(flic.Decoder.PaletteRgb6);
    }

    /// <summary>Advances the active FLIC movie by <paramref name="delta"/> seconds, returning true if non-looping finished.</summary>
    public bool AdvanceMovieFrame(
        double delta,
        ref CutsceneFlicState flic,
        byte[] vramPixels,
        int clipBottom,
        bool transparentZero,
        bool loopMovie)
    {
        lastAdvancedPitTicks = 0;

        if (flic.Movie == null || flic.Decoder == null)
            return false;

        var delayTicks = ClassicFlicTiming.ComputeFrameDelayTicks(flic.Movie.SpeedMs);
        var step = delayTicks * WorldClock.SecondsPerPitTick;
        flic.FrameTimer += Math.Max(0.0, delta);

        if (flic.PendingPostLoopFrame1ShortHold)
            return StepPostLoopShortHold(ref flic, vramPixels, clipBottom, transparentZero);

        if (flic.FrameTimer + 1e-9 < step)
            return false;

        lastAdvancedPitTicks = (uint)delayTicks;
        flic.FrameTimer -= step;

        if (flic.FrameTimer > step * 4.0)
            flic.FrameTimer = 0.0;

        if (TryDecodeNextPlayableFrame(ref flic, vramPixels, clipBottom, transparentZero))
            return false;

        if (loopMovie)
        {
            RestartLoopPass(ref flic, vramPixels, clipBottom, transparentZero);
            return false;
        }

        return true;
    }

    private bool TryDecodeNextPlayableFrame(
        ref CutsceneFlicState flic,
        byte[] vramPixels,
        int clipBottom,
        bool transparentZero)
    {
        var movie = flic.Movie!;
        var decoder = flic.Decoder!;
        var includeRing = flic.LoopPass > 0 && movie.Frames.Count > movie.FrameCount;
        var lastPlayable = includeRing
            ? movie.Frames.Count - 1
            : Math.Min(movie.FrameCount, movie.Frames.Count) - 1;

        if (decoder.CurrentFrame >= lastPlayable || !decoder.DecodeNextFrame(includeRing))
            return false;

        BlitCurrentFrame(in flic, vramPixels, clipBottom, transparentZero);

        if (decoder.PaletteDirty)
            host.Screen.SetPaletteRgb6(decoder.PaletteRgb6);

        return true;
    }

    /// <summary>Starts CD-ROM speech half-clip 0 for <paramref name="sub"/> when a matching voice asset exists.</summary>
    public void StartSegmentSpeech(ref CutsceneSubtitleState sub)
    {
        if (sub.TemplateId > 0 && !sub.IsFullScreenOverlay && TryStartVoiceClip(sub.TemplateId, 0))
        {
            sub.HasSpeech = true;
            sub.NextVoiceHalfIndex = 1;
        }
        else sub.HasSpeech = false;
    }

    /// <summary>Advances to the next A/B speech half-clip or subtitle page, returning true when a looping cutscene should finish.</summary>
    public bool AdvanceSpeechHalf(ref CutsceneSubtitleState sub, int totalLines, bool loopMovie)
    {
        var isHeadlessSpeech = !audio.IsOpen || audio.IsSilentMixer;

        if ((sub.NextVoiceHalfIndex & 1) != 0)
        {
            if (TryStartVoiceClip(sub.TemplateId, sub.NextVoiceHalfIndex))
            {
                sub.NextVoiceHalfIndex++;
                return false;
            }

            if (isHeadlessSpeech)
            {
                audio.HoldHeadlessSpeechIndefinitely();
                return false;
            }

            return CompleteSpeechOrContinue(ref sub, loopMovie);
        }

        if (isHeadlessSpeech)
        {
            if (sub.LineOffset + VisionCatalog.LinesPerPage < totalLines
                && TryStartVoiceClip(sub.TemplateId, sub.NextVoiceHalfIndex))
            {
                sub.NextVoiceHalfIndex++;
                return false;
            }

            audio.HoldHeadlessSpeechIndefinitely();
            return false;
        }

        if (sub.LineOffset + VisionCatalog.LinesPerPage < totalLines)
        {
            sub.LineOffset += VisionCatalog.LinesPerPage;

            if (TryStartVoiceClip(sub.TemplateId, sub.NextVoiceHalfIndex))
            {
                sub.NextVoiceHalfIndex++;
                return false;
            }
        }

        return CompleteSpeechOrContinue(ref sub, loopMovie);
    }

    /// <summary>Advances manually to the next 3-line subtitle page if available, returning false when already at the final page.</summary>
    public bool TryAdvancePageManually(ref CutsceneSubtitleState sub, int totalLines)
    {
        if (sub.IsFullScreenOverlay || sub.LineOffset + VisionCatalog.LinesPerPage >= totalLines)
            return false;

        sub.LineOffset += VisionCatalog.LinesPerPage;

        if (sub.HasSpeech)
        {
            audio.StopSpeech();
            var startHalf = (sub.LineOffset / VisionCatalog.LinesPerPage) * 2;
            sub.HasSpeech = TryStartVoiceClip(sub.TemplateId, startHalf);
            sub.NextVoiceHalfIndex = sub.HasSpeech ? startHalf + 1 : startHalf;
        }

        return true;
    }

    /// <summary>Draws centered bottom-band subtitles or full-screen victory epilogue text onto the classic framebuffer.</summary>
    public void DrawTextOverlay(in CutsceneSubtitleState sub, IReadOnlyList<string> lines, bool hasNativePalette)
    {
        var font = host.Ui.ArenaFont ?? host.Assets.DefaultFont;

        if (font == null || lines.Count == 0)
            return;

        var screen = host.Screen;
        var fg = hasNativePalette
            ? sub.TextColorIndex
            : screen.FindNearestColor(248, 224, 152);

        if (sub.IsFullScreenOverlay)
        {
            var y = VisionCatalog.EndgameHouseTextStartY;

            for (var i = 0; i < lines.Count; i++)
            {
                screen.DrawTextCentered(font, lines[i], VisionCatalog.SubtitleCenterX, y, fg);
                y += VisionCatalog.EndgameHouseLineStepY;
            }

            return;
        }

        if (sub.LineOffset >= lines.Count)
            return;

        var remaining = Math.Min(VisionCatalog.LinesPerPage, lines.Count - sub.LineOffset);
        var subY = VisionCatalog.SubtitleStartY;

        for (var i = 0; i < remaining; i++)
        {
            screen.DrawTextCentered(font, lines[sub.LineOffset + i], VisionCatalog.SubtitleCenterX, subY, fg);
            subY += VisionCatalog.SubtitleLineStepY;
        }
    }

    private bool StepPostLoopShortHold(ref CutsceneFlicState flic, byte[] vramPixels, int clipBottom, bool transparentZero)
    {
        if (flic.FrameTimer + 1e-9 < RetraceDelaySeconds)
            return false;

        flic.PendingPostLoopFrame1ShortHold = false;
        flic.FrameTimer = 0.0;

        if (flic.Decoder!.DecodeNextFrame(true))
        {
            BlitCurrentFrame(in flic, vramPixels, clipBottom, transparentZero);

            if (flic.Decoder.PaletteDirty)
                host.Screen.SetPaletteRgb6(flic.Decoder.PaletteRgb6);
        }

        return false;
    }

    private void RestartLoopPass(ref CutsceneFlicState flic, byte[] vramPixels, int clipBottom, bool transparentZero)
    {
        flic.LoopPass++;
        flic.Decoder!.Reset();

        if (flic.Decoder.DecodeNextFrame())
            flic.Decoder.DecodeNextFrame();

        BlitCurrentFrame(in flic, vramPixels, clipBottom, transparentZero);
        flic.FrameTimer = 0.0;
        flic.PendingPostLoopFrame1ShortHold = flic.Movie!.FrameCount > 1;
        host.Screen.SetPaletteRgb6(flic.Decoder.PaletteRgb6);
    }

    private bool TryStartVoiceClip(int templateId, int voiceHalfIndex) =>
        audio.TryPlaySpeech(VisionCatalog.FormatSpeechClipPath(templateId, voiceHalfIndex), 1.0f);

    private static bool CompleteSpeechOrContinue(ref CutsceneSubtitleState sub, bool loopMovie)
    {
        if (loopMovie)
            return true;

        sub.HasSpeech = false;
        return false;
    }
}
