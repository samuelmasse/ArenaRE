namespace ArenaRE;

/// <summary>Case-insensitive virtual filesystem overlaying loose directory files over GLOBAL.BSA.</summary>
public class ArenaArchive
{
    private const int BsaRecordBytes = 18;
    private const int BsaNameFieldBytes = 14;
    private const int BsaDataStartOffset = 2;

    private readonly byte[] bsaBytes;
    private readonly BsaEncryptionConfig encryption;
    private readonly Dictionary<string, string> looseFiles = [];
    private readonly Dictionary<string, BsaRecord> bsaRecords = [];
    private readonly List<ArenaArchiveEntry> entries = [];

    /// <summary>Gets all mounted entries (loose overrides plus BSA-only entries).</summary>
    public IReadOnlyList<ArenaArchiveEntry> Entries => entries;
    /// <summary>Gets the number of entries inside GLOBAL.BSA.</summary>
    public int BsaEntryCount => bsaRecords.Count;
    /// <summary>Gets the number of mounted loose files.</summary>
    public int LooseFileCount => looseFiles.Count;

    private ArenaArchive(byte[] bsaBytes, BsaEncryptionConfig encryption)
    {
        this.bsaBytes = bsaBytes;
        this.encryption = encryption;
    }

    /// <summary>Mounts <paramref name="gameDirectory"/> using <paramref name="catalog"/> metadata.</summary>
    public static ArenaArchive Mount(string gameDirectory, ExeDataCatalog catalog)
    {
        var bsaPath = FindFileCaseInsensitive(gameDirectory, catalog.BsaArchiveName);

        if (bsaPath == null)
            throw new FileNotFoundException($"Could not locate '{catalog.BsaArchiveName}' in '{gameDirectory}'.");

        var bsaBytes = File.ReadAllBytes(bsaPath);
        var archive = new ArenaArchive(bsaBytes, catalog.BsaEncryption);
        archive.IndexBsaDirectory(bsaPath);
        archive.IndexLooseDirectory(gameDirectory, catalog.BsaArchiveName);
        archive.RebuildEntryList();
        return archive;
    }

    /// <summary>Returns whether <paramref name="name"/> exists as a loose file or inside GLOBAL.BSA.</summary>
    public bool Contains(string name)
    {
        var key = NormalizeKey(name);
        return looseFiles.ContainsKey(key) || bsaRecords.ContainsKey(key);
    }

    /// <summary>Reads all bytes for <paramref name="name"/>, preferring loose files and decrypting BSA entries as needed.</summary>
    public byte[] ReadAllBytes(string name)
    {
        if (TryReadAllBytes(name, out var bytes))
            return bytes;

        throw new KeyNotFoundException($"Arena asset '{name}' not found in loose directory or GLOBAL.BSA.");
    }

    /// <summary>Attempts to get the byte size of <paramref name="name"/> without reading or allocating its payload.</summary>
    public bool TryGetEntrySize(string name, out int size)
    {
        var key = NormalizeKey(name);

        if (looseFiles.TryGetValue(key, out var loosePath))
        {
            var info = new FileInfo(loosePath);

            if (info.Exists)
            {
                size = (int)Math.Min(info.Length, int.MaxValue);
                return true;
            }
        }

        if (bsaRecords.TryGetValue(key, out var rec))
        {
            size = rec.Size;
            return true;
        }

        size = 0;
        return false;
    }

    /// <summary>Attempts to read all bytes for <paramref name="name"/>.</summary>
    public bool TryReadAllBytes(string name, out byte[] bytes)
    {
        var key = NormalizeKey(name);

        if (looseFiles.TryGetValue(key, out var loosePath))
        {
            bytes = File.ReadAllBytes(loosePath);
            return true;
        }

        if (bsaRecords.TryGetValue(key, out var rec))
        {
            bytes = ExtractBsaRecord(rec);
            return true;
        }

        bytes = [];
        return false;
    }

    /// <summary>Finds a direct child file in <paramref name="directory"/> case-insensitively.</summary>
    public static string? FindFileCaseInsensitive(string directory, string fileName)
    {
        if (!Directory.Exists(directory))
            return null;

        var exact = Path.Combine(directory, fileName);

        if (File.Exists(exact))
            return exact;

        foreach (var path in Directory.EnumerateFiles(directory))
        {
            if (Path.GetFileName(path).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                return path;
        }

        return null;
    }

    private void IndexBsaDirectory(string bsaPath)
    {
        if (bsaBytes.Length < BsaDataStartOffset)
            throw new InvalidDataException($"Archive '{bsaPath}' is truncated.");

        var rawCount = BinaryPrimitives.ReadUInt16LittleEndian(bsaBytes.AsSpan(0, 2));
        var count = rawCount == 0 ? 65536 : rawCount;
        var dirBytes = count * BsaRecordBytes;

        if (dirBytes > bsaBytes.Length - BsaDataStartOffset)
            throw new InvalidDataException($"Corrupt BSA directory length in '{bsaPath}'.");

        var dirOffset = bsaBytes.Length - dirBytes;
        var runningOffset = BsaDataStartOffset;

        for (var i = 0; i < count; i++)
        {
            var recOff = dirOffset + i * BsaRecordBytes;
            var name = DecodeBsaName(bsaBytes.AsSpan(recOff, BsaNameFieldBytes));
            var size = BinaryPrimitives.ReadInt32LittleEndian(bsaBytes.AsSpan(recOff + BsaNameFieldBytes, 4));

            if (size < 0 || runningOffset + size > dirOffset)
                throw new InvalidDataException($"Corrupt BSA entry '{name}' bounds in '{bsaPath}'.");

            var encrypted = IsEncryptedExtension(name);
            // Arena scans BSA entries linearly and returns the first match for duplicate filenames.
            bsaRecords.TryAdd(name, new(name, runningOffset, size, encrypted));
            runningOffset += size;
        }
    }

    private void IndexLooseDirectory(string gameDirectory, string bsaArchiveName)
    {
        var bsaKey = NormalizeKey(bsaArchiveName);

        foreach (var path in Directory.EnumerateFiles(gameDirectory, "*", SearchOption.AllDirectories))
        {
            var relPath = Path.GetRelativePath(gameDirectory, path);
            var key = NormalizeKey(relPath);

            if (key.Equals(bsaKey, StringComparison.OrdinalIgnoreCase))
                continue;

            looseFiles.TryAdd(key, path);
        }
    }

    private static string NormalizeKey(string name)
    {
        var normalized = name.Replace('\\', '/');

        while (normalized.StartsWith("./", StringComparison.Ordinal))
            normalized = normalized[2..];

        return normalized.TrimStart('/').ToUpperInvariant();
    }

    private void RebuildEntryList()
    {
        entries.Clear();
        var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var pair in looseFiles)
        {
            var info = new FileInfo(pair.Value);
            entries.Add(new(pair.Key.ToUpperInvariant(), (int)Math.Min(info.Length, int.MaxValue), true, false));
            emitted.Add(pair.Key);
        }

        foreach (var rec in bsaRecords.Values)
        {
            if (emitted.Add(rec.Name))
                entries.Add(new(rec.Name, rec.Size, false, rec.Encrypted));
        }

        entries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
    }

    private byte[] ExtractBsaRecord(BsaRecord rec)
    {
        var result = new byte[rec.Size];
        bsaBytes.AsSpan(rec.Offset, rec.Size).CopyTo(result);

        if (rec.Encrypted && encryption.XorKey.Length == 8)
            DecryptInPlace(result, encryption.XorKey);

        return result;
    }

    private static void DecryptInPlace(Span<byte> buffer, ReadOnlySpan<byte> key)
    {
        for (var i = 0; i < buffer.Length; i++)
        {
            var mask = (byte)((i & 0xFF) + key[i & 7]);
            buffer[i] ^= mask;
        }
    }

    private bool IsEncryptedExtension(string name)
    {
        var dot = name.LastIndexOf('.');

        if (dot < 0 || dot + 1 >= name.Length)
            return false;

        var ext = name[(dot + 1)..];

        foreach (var encryptedExt in encryption.EncryptedExtensions)
        {
            if (ext.Equals(encryptedExt, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string DecodeBsaName(ReadOnlySpan<byte> raw)
    {
        var len = 0;

        while (len < raw.Length && raw[len] != 0)
            len++;

        return Encoding.ASCII.GetString(raw[..len]).ToUpperInvariant();
    }

    private readonly record struct BsaRecord(string Name, int Offset, int Size, bool Encrypted);
}
