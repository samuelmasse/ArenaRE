namespace ArenaRE;

/// <summary>Parsed .INF level descriptor containing textures, flats, sounds, text entries, and keywords.</summary>
public class InfDescriptor
{
    private static readonly HashSet<int> EmptyIntSet = [];

    private readonly IReadOnlyList<string> floorTextures;
    private readonly IReadOnlyList<string> wallTextures;
    private readonly IReadOnlyList<InfTextureSlot> textureSlots;
    private readonly IReadOnlyList<InfFlatEntry> flats;
    private readonly IReadOnlyList<InfSoundEntry> sounds;
    private readonly InfMetadata metadata;
    private readonly InfDescriptorMaps maps;

    /// <summary>Gets raw texture lines listed under @FLOORS.</summary>
    public IReadOnlyList<string> FloorTextures => floorTextures;
    /// <summary>Gets raw texture lines listed under @WALLS.</summary>
    public IReadOnlyList<string> WallTextures => wallTextures;
    /// <summary>Gets unified 1-based texture slots across @FLOORS and @WALLS (expanding .SET#N).</summary>
    public IReadOnlyList<InfTextureSlot> TextureSlots => textureSlots;
    /// <summary>Gets parsed @FLATS entries.</summary>
    public IReadOnlyList<InfFlatEntry> Flats => flats;
    /// <summary>Gets *ITEM id to flat index mappings.</summary>
    public IReadOnlyDictionary<int, int> ItemFlats => maps.ItemFlats;
    /// <summary>Gets flat indices marked used by *ITEM directives.</summary>
    public IReadOnlySet<int> UsedItemFlats => maps.UsedItemFlats;
    /// <summary>Gets @SOUND entries.</summary>
    public IReadOnlyList<InfSoundEntry> Sounds => sounds;
    /// <summary>Gets indexed @TEXT messages preserving raw \r line breaks and markup markers.</summary>
    public IReadOnlyDictionary<int, string> TextEntries => maps.TextEntries;
    /// <summary>Gets raw indexed @TEXT messages preserving verbatim line breaks and riddle markup.</summary>
    public IReadOnlyDictionary<int, string> RawTextEntries => maps.RawTextEntries;
    /// <summary>Gets parsed *KEYWORD directives (*CEILING, *CHASM, *LEVELUP/DOWN, *BOXSIDE/CAP, *MENU).</summary>
    public InfMetadata Metadata => metadata;

    /// <summary>Builds the null-terminated packed ASCII text buffer matching classic level text page layout.</summary>
    public byte[] BuildPackedTextBytes()
    {
        if (maps.RawTextEntries.Count == 0)
            return [];

        var totalBytes = 0;

        foreach (var text in maps.RawTextEntries.Values)
            totalBytes += text.Length + 1;

        var buf = new byte[totalBytes];
        var pos = 0;

        foreach (var text in maps.RawTextEntries.Values)
        {
            pos += Encoding.ASCII.GetBytes(text, buf.AsSpan(pos));
            buf[pos++] = 0;
        }

        return buf;
    }

    /// <summary>Initializes an <see cref="InfDescriptor"/> with pre-parsed collections.</summary>
    public InfDescriptor(
        IReadOnlyList<string> floorTextures,
        IReadOnlyList<string> wallTextures,
        IReadOnlyList<InfTextureSlot> textureSlots,
        IReadOnlyList<InfFlatEntry> flats,
        IReadOnlyDictionary<int, int> itemFlats,
        IReadOnlyList<InfSoundEntry> sounds,
        IReadOnlyDictionary<int, string> textEntries,
        InfMetadata metadata,
        IReadOnlySet<int>? usedItemFlats,
        IReadOnlyDictionary<int, string>? rawTextEntries)
    {
        this.floorTextures = floorTextures;
        this.wallTextures = wallTextures;
        this.textureSlots = textureSlots;
        this.flats = flats;
        this.sounds = sounds;
        this.metadata = metadata;
        maps = new()
        {
            ItemFlats = itemFlats,
            UsedItemFlats = usedItemFlats ?? EmptyIntSet,
            TextEntries = textEntries,
            RawTextEntries = rawTextEntries ?? textEntries,
        };
    }

    /// <summary>Parses a decrypted .INF ASCII text buffer.</summary>
    public static InfDescriptor Parse(ReadOnlySpan<byte> data) => new InfParser(null).Parse(data);

    /// <summary>Parses a decrypted .INF ASCII text buffer, resolving .SET file byte lengths for lines omitting #N.</summary>
    public static InfDescriptor Parse(ReadOnlySpan<byte> raw, Func<string, int>? resolveFileByteLength) =>
        new InfParser(resolveFileByteLength).Parse(raw);

    private struct InfDescriptorMaps
    {
        public IReadOnlyDictionary<int, int> ItemFlats;
        public IReadOnlySet<int> UsedItemFlats;
        public IReadOnlyDictionary<int, string> TextEntries;
        public IReadOnlyDictionary<int, string> RawTextEntries;
    }
}
