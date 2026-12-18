namespace ArenaRE;

/// <summary>Application-scoped holder for the verified unpacked catalog and mounted Arena archive.</summary>
[App]
public class AppArenaContent
{
    private bool isLoaded;
    private string? gameDirectory;
    private string? missingReason;
    private ExeDataCatalog catalog;
    private ArenaArchive? archive;

    /// <summary>Gets whether verified Arena game files have been loaded.</summary>
    public bool IsLoaded => isLoaded;
    /// <summary>Gets the resolved Arena installation directory, or empty when missing.</summary>
    public string GameDirectory => gameDirectory ?? string.Empty;
    /// <summary>Gets the diagnostic message describing why files could not be loaded, if any.</summary>
    public string MissingReason => missingReason ?? string.Empty;
    /// <summary>Gets the extracted typed read-only metadata catalog.</summary>
    public ExeDataCatalog Catalog => isLoaded ? catalog : throw new InvalidOperationException("Arena content is not loaded.");
    /// <summary>Gets the mounted loose-over-BSA asset archive.</summary>
    public ArenaArchive Archive => archive ?? throw new InvalidOperationException("Arena content is not loaded.");

    /// <summary>Marks content as unavailable with a user-facing diagnostic <paramref name="reason"/>.</summary>
    public void SetMissing(string reason)
    {
        isLoaded = false;
        gameDirectory = null;
        missingReason = reason;
        catalog = default;
        archive = null;
    }

    /// <summary>Verifies <c>ACD.EXE</c>, extracts <see cref="ExeDataCatalog"/>, and mounts <c>GLOBAL.BSA</c>.</summary>
    public bool TryLoad(string directory, out string error)
    {
        var exePath = ArenaArchive.FindFileCaseInsensitive(directory, "ACD.EXE");

        if (exePath == null)
        {
            error = $"ACD.EXE not found in '{directory}'.";
            SetMissing(error);
            return false;
        }

        var packed = File.ReadAllBytes(exePath);
        var packedHash = PkLiteUnpacker.ComputeSha256Hex(packed);

        if (!packedHash.Equals(AcdImage.ExpectedPackedSha256, StringComparison.OrdinalIgnoreCase))
        {
            error = $"Unsupported ACD.EXE at '{exePath}' (expected {AcdImage.ExpectedPackedSha256}, got {packedHash}).";
            SetMissing(error);
            return false;
        }

        var exe = PkLiteUnpacker.UnpackVerified(packed);
        var extracted = ExeDataExtractor.Extract(exe);

        if (ArenaArchive.FindFileCaseInsensitive(directory, extracted.BsaArchiveName) == null)
        {
            error = $"{extracted.BsaArchiveName} not found in '{directory}'.";
            SetMissing(error);
            return false;
        }

        archive = ArenaArchive.Mount(directory, extracted);
        isLoaded = true;
        gameDirectory = directory;
        catalog = extracted;
        missingReason = string.Empty;
        error = string.Empty;
        return true;
    }
}
