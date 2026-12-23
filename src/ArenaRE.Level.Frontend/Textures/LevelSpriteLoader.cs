namespace ArenaRE;

/// <summary>Level-scoped decoded sprite cache parsing .IMG, .DFA, and .CFA archive assets on demand.</summary>
[Level]
public class LevelSpriteLoader(AppArenaContent content)
{
    private readonly Dictionary<string, LevelSpriteAsset?> spriteCache = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Resolves the byte length of <paramref name="assetName"/> in the mounted archive, or -1 if absent.</summary>
    public int ResolveAssetByteLength(string assetName) =>
        content.IsLoaded && content.Archive.TryGetEntrySize(assetName, out var size) ? size : -1;

    /// <summary>Gets or loads a cached <see cref="LevelSpriteAsset"/> from the mounted archive.</summary>
    public LevelSpriteAsset? TryLoadCachedSprite(string assetName)
    {
        if (string.IsNullOrEmpty(assetName) || !content.IsLoaded)
            return null;

        if (spriteCache.TryGetValue(assetName, out var cached))
            return cached;

        var loaded = TryLoadSpriteAsset(assetName);
        spriteCache[assetName] = loaded;
        return loaded;
    }

    /// <summary>Loads a cached .CFA or .IMG sprite wrapped as a <see cref="CifGraphic"/>.</summary>
    public CifGraphic? TryLoadCfaAsCif(string assetName)
    {
        var sprite = TryLoadCachedSprite(assetName);

        if (sprite == null || sprite.Frames.Count == 0)
            return null;

        var frames = new List<ImgGraphic>(sprite.Frames.Count);

        for (var i = 0; i < sprite.Frames.Count; i++)
        {
            var f = sprite.Frames[i];
            frames.Add(new(sprite.Offset, f.Size, ImgGraphic.FlagTransparent, f.Pixels, null));
        }

        return new(frames);
    }

    /// <summary>Clears all cached sprite assets for this level.</summary>
    public void Clear() => spriteCache.Clear();

    private LevelSpriteAsset? TryLoadSpriteAsset(string assetName)
    {
        if (!content.Archive.TryReadAllBytes(assetName, out var raw))
            return null;

        if (assetName.EndsWith(".DFA", StringComparison.OrdinalIgnoreCase))
        {
            var dfa = DfaGraphic.Parse(raw);
            var list = new List<LevelSpriteFrame>(dfa.Frames.Count);

            for (var f = 0; f < dfa.Frames.Count; f++)
                list.Add(new(dfa.Size, dfa.Frames[f]));

            return list.Count > 0 ? new(list, default, 8, true) : null;
        }

        if (assetName.EndsWith(".CFA", StringComparison.OrdinalIgnoreCase))
        {
            var cfa = CfaGraphic.Parse(raw);
            var posX = raw.Length >= 10 ? BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(6, 2)) : 0;
            var posY = raw.Length >= 10 ? BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(8, 2)) : 0;
            CfaGraphic.TryExtractPackedFrameSlices(
                raw,
                WorldRenderCarryover.ScratchTierBaseOffset,
                WorldRenderCarryover.ScratchTierWindowBytes,
                out var packedSlices);
            var list = new List<LevelSpriteFrame>(cfa.Frames.Count);

            var isPackedBpp = cfa.BitsPerPixel != 8;

            for (var f = 0; f < cfa.Frames.Count; f++)
            {
                var tierSlice = (uint)f < (uint)packedSlices.Length ? packedSlices[f] : null;
                list.Add(new(cfa.Size, cfa.Frames[f], tierSlice, isPackedBpp));
            }

            return list.Count > 0 ? new(list, new(posX, posY), cfa.BitsPerPixel) : null;
        }

        var img = ImgGraphic.Parse(raw);
        return new([new(img.Size, img.Pixels.ToArray())], img.Offset);
    }
}
