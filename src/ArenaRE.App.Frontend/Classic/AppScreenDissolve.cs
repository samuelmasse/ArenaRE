namespace ArenaRE;

/// <summary>Application-scoped 16-bit LCG random-pixel scatter screen transition paced at 70 Hz VGA retraces.</summary>
[App]
public class AppScreenDissolve
{
    /// <summary>Total LCG iterations per dissolve (64,000).</summary>
    public const int TotalIterations = 0xFA00;

    /// <summary>Initial 16-bit dissolve LCG seed on fresh boot.</summary>
    public const ushort InitialDissolveSeed = 0x1235;

    /// <summary>16-bit LCG multiplier (1,509).</summary>
    public const ushort LcgMultiplier = 0x05E5;

    /// <summary>16-bit LCG increment (41).</summary>
    public const ushort LcgIncrement = 0x0029;

    /// <summary>Pixels scattered per 70 Hz VGA vertical retrace wait.</summary>
    public const int PixelsPerRetrace = 1024;

    /// <summary>Nominal VGA Mode 13h vertical retrace frequency in Hz.</summary>
    public const double VgaRetraceHz = 70.0;

    private const double RetraceDurationSeconds = 1.0 / VgaRetraceHz;
    private const double RetraceEpsilon = 1e-9;
    private const int ClassicViewportPixels = 147 * ClassicFramebuffer.Width;

    private readonly byte[] compositePixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] sourcePixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] targetPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] revealMask = new byte[ClassicFramebuffer.PixelCount];
    private AppScreenDissolveState state = new() { LcgState = InitialDissolveSeed };
    private AppScreenDissolveRect rect;

    /// <summary>Gets whether a pixel dissolve animation is currently running.</summary>
    public bool IsActive => state.IsActive;

    /// <summary>Gets whether the dissolve started from an all-zero 320x147 classic viewport.</summary>
    public bool IsSourceViewportBlanked => state.IsSourceViewportBlanked;

    /// <summary>Gets the per-pixel reveal mask (<c>1</c> = switched to target, <c>0</c> = still source).</summary>
    public ReadOnlySpan<byte> RevealMask => revealMask;

    /// <summary>Gets the initial source framebuffer captured when the active dissolve started.</summary>
    public ReadOnlySpan<byte> SourcePixels => sourcePixels;

    /// <summary>Gets any sub-frame time in seconds carried past the final dissolve retrace.</summary>
    public double OverflowSeconds => state.OverflowSeconds;

    /// <summary>Gets the number of scatter iterations remaining in the active dissolve.</summary>
    public int RemainingIterations => state.Remaining;

    /// <summary>Gets or sets the persistent 16-bit dissolve LCG state shared across screens.</summary>
    public ushort LcgState
    {
        get => state.LcgState;
        set => state.LcgState = value;
    }

    /// <summary>Resets <see cref="LcgState"/> back to <see cref="InitialDissolveSeed"/> on fresh boot.</summary>
    public void ResetLcgState() => state.LcgState = InitialDissolveSeed;

    /// <summary>Begins a full-screen 320x200 pixel dissolve between two framebuffers.</summary>
    public void Start(ReadOnlySpan<byte> sourcePixels, ReadOnlySpan<byte> destinationPixels) =>
        Start(sourcePixels, destinationPixels, 0, 0, ClassicFramebuffer.Width, ClassicFramebuffer.Height);

    /// <summary>Begins a pixel dissolve inside the specified screen rectangle.</summary>
    public void Start(
        ReadOnlySpan<byte> sourcePixels,
        ReadOnlySpan<byte> destinationPixels,
        int dstX,
        int dstY,
        int width,
        int height)
    {
        sourcePixels[..ClassicFramebuffer.PixelCount].CopyTo(compositePixels);
        sourcePixels[..ClassicFramebuffer.PixelCount].CopyTo(this.sourcePixels);
        destinationPixels[..ClassicFramebuffer.PixelCount].CopyTo(targetPixels);
        revealMask.AsSpan().Clear();
        state.IsSourceViewportBlanked = sourcePixels[..ClassicViewportPixels].IndexOfAnyExcept((byte)0) < 0;

        var clampedX = Math.Clamp(dstX, 0, ClassicFramebuffer.Width);
        var clampedY = Math.Clamp(dstY, 0, ClassicFramebuffer.Height);
        var clampedW = Math.Clamp(width, 0, ClassicFramebuffer.Width - clampedX);
        var clampedH = Math.Clamp(height, 0, ClassicFramebuffer.Height - clampedY);

        if (clampedW <= 0 || clampedH <= 0)
        {
            targetPixels.AsSpan().CopyTo(compositePixels);
            state.Remaining = 0;
            state.IsActive = false;
            return;
        }

        rect = new() { X = clampedX, Y = clampedY, W = clampedW, H = clampedH };
        state.Remaining = TotalIterations;
        state.RetraceTimer = 0.0;
        state.OverflowSeconds = 0.0;
        state.IsActive = true;
        StepUntilNextRetraceWait();
    }

    /// <summary>Advances the active dissolve by <paramref name="delta"/> seconds and returns true once finished.</summary>
    public bool Update(double delta)
    {
        if (!state.IsActive)
            return true;

        state.RetraceTimer += Math.Max(0.0, delta);

        while (state.IsActive && state.RetraceTimer + RetraceEpsilon >= RetraceDurationSeconds)
        {
            state.RetraceTimer = Math.Max(0.0, state.RetraceTimer - RetraceDurationSeconds);
            StepUntilNextRetraceWait();
        }

        return !state.IsActive;
    }

    /// <summary>Copies the current composite dissolve frame into <paramref name="framebuffer"/>.</summary>
    public void ApplyTo(ClassicFramebuffer framebuffer) => compositePixels.AsSpan().CopyTo(framebuffer.Pixels);

    /// <summary>Immediately completes the dissolve and writes the final target image to <paramref name="framebuffer"/>.</summary>
    public void Finish(ClassicFramebuffer framebuffer)
    {
        if (state.IsActive)
        {
            state.RetraceTimer = 0.0;
            FinishComposite();
        }

        state.OverflowSeconds = 0.0;
        compositePixels.AsSpan().CopyTo(framebuffer.Pixels);
    }

    /// <summary>Cancels any active dissolve without altering the framebuffer.</summary>
    public void Cancel()
    {
        state.Remaining = 0;
        state.RetraceTimer = 0.0;
        state.OverflowSeconds = 0.0;
        state.IsActive = false;
    }

    /// <summary>Copies <paramref name="basePixels"/> into <paramref name="destination"/> and blits <paramref name="image"/>.</summary>
    public static void PrepareImageTarget(ReadOnlySpan<byte> basePixels, ImgGraphic image, Span<byte> destination)
    {
        basePixels[..ClassicFramebuffer.PixelCount].CopyTo(destination);

        if (image.Size.X <= 0 || image.Size.Y <= 0)
            return;

        var startX = Math.Max(0, image.Offset.X);
        var startY = Math.Max(0, image.Offset.Y);
        var endX = Math.Min(ClassicFramebuffer.Width, image.Offset.X + image.Size.X);
        var endY = Math.Min(ClassicFramebuffer.Height, image.Offset.Y + image.Size.Y);

        if (startX >= endX || startY >= endY)
            return;

        var copyW = endX - startX;
        var srcOffsetX = startX - image.Offset.X;

        for (var y = startY; y < endY; y++)
        {
            var srcRow = (y - image.Offset.Y) * image.Size.X + srcOffsetX;
            var dstRow = y * ClassicFramebuffer.Width + startX;

            if (!image.IsTransparent)
            {
                image.Pixels.Slice(srcRow, copyW).CopyTo(destination.Slice(dstRow, copyW));
                continue;
            }

            for (var col = 0; col < copyW; col++)
            {
                var px = image.Pixels[srcRow + col];

                if (px != 0)
                    destination[dstRow + col] = px;
            }
        }
    }

    private void StepUntilNextRetraceWait()
    {
        var totalPixels = rect.W * rect.H;

        while (state.Remaining > 0)
        {
            state.LcgState = (ushort)(state.LcgState * LcgMultiplier + LcgIncrement);
            var pixelIdx = state.LcgState % totalPixels;
            var row = pixelIdx / rect.W;
            var col = pixelIdx % rect.W;
            var off = (rect.Y + row) * ClassicFramebuffer.Width + (rect.X + col);
            compositePixels[off] = targetPixels[off];
            revealMask[off] = 1;

            var hitWait = (state.Remaining & 0x03FF) == 0;
            state.Remaining--;

            if (hitWait)
                return;
        }

        FinishComposite();
    }

    private void FinishComposite()
    {
        while (state.Remaining > 0)
        {
            state.LcgState = (ushort)(state.LcgState * LcgMultiplier + LcgIncrement);
            state.Remaining--;
        }

        for (var row = 0; row < rect.H; row++)
        {
            var off = (rect.Y + row) * ClassicFramebuffer.Width + rect.X;
            targetPixels.AsSpan(off, rect.W).CopyTo(compositePixels.AsSpan(off, rect.W));
            revealMask.AsSpan(off, rect.W).Fill(1);
        }

        state.Remaining = 0;
        state.OverflowSeconds = state.RetraceTimer;
        state.RetraceTimer = 0.0;
        state.IsActive = false;
    }
}
