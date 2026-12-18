namespace ArenaRE;

/// <summary>Owned fade timer, pixel scratch buffers, slot list, and pending banner callback for <see cref="LoadSaveState"/>.</summary>
public class LoadSaveBuffers
{
    private readonly ClassicPaletteFade fade = new();
    private readonly byte[] backdropPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] dissolveFromPixels = new byte[ClassicFramebuffer.PixelCount];
    private readonly byte[] dissolveToPixels = new byte[ClassicFramebuffer.PixelCount];
    private bool hasBackdrop;
    private SaveSlotSummary[] slots = [];
    private Action? pendingBannerCompleteAction;

    /// <summary>Gets the palette fade and timed hold timer.</summary>
    public ClassicPaletteFade Fade => fade;

    /// <summary>Gets the preserved gameplay backdrop pixels beneath the load/save overlay.</summary>
    public byte[] BackdropPixels => backdropPixels;

    /// <summary>Gets the pre-dissolve banner snapshot buffer.</summary>
    public byte[] DissolveFromPixels => dissolveFromPixels;

    /// <summary>Gets the post-dissolve banner snapshot buffer.</summary>
    public byte[] DissolveToPixels => dissolveToPixels;

    /// <summary>Gets or sets whether <see cref="BackdropPixels"/> holds a preserved live gameplay frame.</summary>
    public bool HasBackdrop
    {
        get => hasBackdrop;
        set => hasBackdrop = value;
    }

    /// <summary>Gets or sets the enumerated save slot summaries.</summary>
    public SaveSlotSummary[] Slots
    {
        get => slots;
        set => slots = value;
    }

    /// <summary>Gets or sets the callback invoked when the disk-access banner dissolve completes.</summary>
    public Action? PendingBannerCompleteAction
    {
        get => pendingBannerCompleteAction;
        set => pendingBannerCompleteAction = value;
    }
}
