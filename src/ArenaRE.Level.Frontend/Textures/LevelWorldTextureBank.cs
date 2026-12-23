namespace ArenaRE;

/// <summary>Level-scoped 64x64 wall/box/chasm textures, billboard flat sprites, and animated chasm backdrops.</summary>
[Level]
public class LevelWorldTextureBank(
    AppArenaContent content,
    AppAssetCache assets,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelSpriteLoader sprites)
{
    private const int MaxTextureSlots = 128;
    private const int MaxWallBankTextureId = 60;
    private const int ChasmFrameBytes = 320 * 100;
    private const int CorpseInfItemId = 2;

    private readonly byte[]?[] textures64 = new byte[MaxTextureSlots][];
    private readonly List<LevelSpriteAsset?> flatSprites = [];
    private LevelChasmBuffers chasm = new()
    {
        WaterFrames = new byte[LevelTextureBank.ChasmAnimFrameCount][],
        LavaFrames = new byte[LevelTextureBank.ChasmAnimFrameCount][],
    };

    /// <summary>Loads wall textures, flat sprites, and animated chasm backdrops for the active level.</summary>
    public void Load()
    {
        Clear();

        if (!content.IsLoaded)
            return;

        LoadChasmBackdrops();

        if (grid.Meta.Inf == null)
            return;

        LoadTextureSlots(grid.Meta.Inf);
        LoadFlatSprites(grid.Meta.Inf);
    }

    /// <summary>Returns the 64x64 indexed pixel buffer for 1-based texture ID <paramref name="textureId"/>.</summary>
    public byte[]? GetTexture64(int textureId) =>
        (uint)textureId < MaxTextureSlots ? textures64[textureId] : null;

    /// <summary>Reads one byte from the packed column-major layout of the first 15 64x64 world texture slots.</summary>
    public byte ReadFirstBankTextureByte(int bankOffset)
    {
        var texId = (bankOffset >> 12) + 1;

        if ((uint)texId >= MaxTextureSlots)
            return 0;

        var tex = textures64[texId];

        if (tex == null || tex.Length < TextureSet.TileBytes)
            return 0;

        var tileOff = bankOffset & 0x0FFF;
        var transposedIdx = ((tileOff & 63) << 6) | (tileOff >> 6);
        return tex[transposedIdx];
    }

    /// <summary>Returns the 64x64 <c>*BOXCAP</c> cap texture for raised-block slot <paramref name="boxCapSlot"/>.</summary>
    public byte[]? GetBoxCapTexture64(int boxCapSlot)
    {
        var ids = grid.Meta.Inf?.Metadata.BoxCapTextureIds;
        var slot = boxCapSlot & 0x0F;
        return ids != null && (uint)slot < (uint)ids.Length ? GetTexture64(ids[slot]) : null;
    }

    /// <summary>Returns the 64x64 <c>*BOXSIDE</c> side texture for raised-block slot <paramref name="boxSideSlot"/>.</summary>
    public byte[]? GetBoxSideTexture64(int boxSideSlot)
    {
        var ids = grid.Meta.Inf?.Metadata.BoxSideTextureIds;
        var slot = boxSideSlot & 0x0F;
        return ids != null && (uint)slot < (uint)ids.Length ? GetTexture64(ids[slot]) : null;
    }

    /// <summary>Returns the 64x64 <c>*TOP</c> texture defined in the active level <c>.INF</c>, if any.</summary>
    public byte[]? GetTopTexture64()
    {
        var topId = grid.Meta.Inf?.Metadata.TopTextureId ?? -1;
        return topId > 0 ? GetTexture64(topId) : null;
    }

    /// <summary>Returns the 64x64 <c>*CEILING</c> texture defined in the active level <c>.INF</c>, if any.</summary>
    public byte[]? GetCeilingTexture64()
    {
        var ceilId = grid.Meta.Inf?.Metadata.CeilingTextureId ?? -1;
        return ceilId > 0 ? GetTexture64(ceilId) : null;
    }

    /// <summary>Returns the 64x64 pit side-wall texture for chasm kind (1=Dry, 2=Wet, 3=Lava).</summary>
    public byte[]? GetChasmWallTexture64(int chasmKind)
    {
        if (grid.Meta.Inf == null)
            return null;

        var meta = grid.Meta.Inf.Metadata;
        var texId = chasmKind switch
        {
            1 => meta.DryChasmTextureId,
            2 => meta.WetChasmTextureId,
            3 => meta.LavaChasmTextureId,
            _ => -1,
        };
        return texId > 0 ? GetTexture64(texId) : null;
    }

    /// <summary>Returns the chasm side texture or 320x100 animated water/lava backdrop frame.</summary>
    public byte[]? GetChasmFrame(int chasmKind, int frameIndex)
    {
        EnsureChasmBackdropsLoaded();
        var count = LevelTextureBank.ChasmAnimFrameCount;
        var wrapped = ((frameIndex % count) + count) % count;

        return chasmKind switch
        {
            1 => GetChasmWallTexture64(1),
            2 => chasm.WaterFrames[wrapped] ?? GetChasmWallTexture64(2),
            3 => chasm.LavaFrames[wrapped] ?? GetChasmWallTexture64(3),
            _ => null,
        };
    }

    /// <summary>Returns frame <paramref name="frameIndex"/> (0..4) of the 320x100 animated water backdrop.</summary>
    public byte[]? GetWaterBackdropFrame(int frameIndex)
    {
        EnsureChasmBackdropsLoaded();
        var count = LevelTextureBank.ChasmAnimFrameCount;
        return chasm.WaterFrames[((frameIndex % count) + count) % count];
    }

    /// <summary>Returns frame <paramref name="frameIndex"/> (0..4) of the 320x100 animated lava backdrop.</summary>
    public byte[]? GetLavaBackdropFrame(int frameIndex)
    {
        EnsureChasmBackdropsLoaded();
        var count = LevelTextureBank.ChasmAnimFrameCount;
        return chasm.LavaFrames[((frameIndex % count) + count) % count];
    }

    /// <summary>Returns the billboard sprite asset for flat index <paramref name="flatIndex"/>.</summary>
    public LevelSpriteAsset? GetFlatSprite(int flatIndex) =>
        (uint)flatIndex < (uint)flatSprites.Count ? flatSprites[flatIndex] : null;

    /// <summary>Returns the humanoid corpse flat sprite mapped by <c>*ITEM 2</c> in the active level <c>.INF</c>.</summary>
    public LevelSpriteAsset? GetCorpseFlatSprite()
    {
        if (grid.Meta.Inf == null || !grid.Meta.Inf.ItemFlats.TryGetValue(CorpseInfItemId, out var flatIndex))
            return null;

        return GetFlatSprite(flatIndex);
    }

    /// <summary>Clears all cached world textures, flats, and chasm backdrop frames.</summary>
    public void Clear()
    {
        textures64.AsSpan().Clear();
        flatSprites.Clear();
        chasm.WaterFrames.AsSpan().Clear();
        chasm.LavaFrames.AsSpan().Clear();
        chasm.Loaded = false;
    }

    private void LoadTextureSlots(InfDescriptor inf)
    {
        var slots = inf.TextureSlots;

        for (var i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];

            if ((uint)slot.TextureId >= MaxTextureSlots)
                continue;

            if (slot.AssetName.EndsWith(".SET", StringComparison.OrdinalIgnoreCase))
            {
                if (sprites.ResolveAssetByteLength(slot.AssetName) <= 0)
                    continue;

                var set = assets.TryGetTextureSet(slot.AssetName);

                if (set != null && (uint)slot.SetFrameIndex < (uint)set.TextureCount)
                    textures64[slot.TextureId] = set.GetTilePixels(slot.SetFrameIndex).ToArray();
            }
            else
            {
                var img = assets.TryGetImage(slot.AssetName);

                if (img != null && img.Pixels.Length >= TextureSet.TileBytes)
                    textures64[slot.TextureId] = img.Pixels.ToArray();
            }
        }

        UpdateWaterOverflowOverlay();
    }

    private void UpdateWaterOverflowOverlay()
    {
        var renderCarry = session.State.Carryover.Render;

        if (!renderCarry.WaterBackdropCached)
        {
            renderCarry.WaterFrame0OverflowOverlay = null;
            renderCarry.WaterBackdropCached = true;
            return;
        }

        var maxOverflowId = MaxWallBankTextureId;

        for (var id = MaxWallBankTextureId + 1; id < MaxTextureSlots; id++)
        {
            if (textures64[id] != null)
                maxOverflowId = id;
        }

        if (maxOverflowId <= MaxWallBankTextureId)
        {
            renderCarry.WaterFrame0OverflowOverlay = null;
            return;
        }

        var overflowCount = maxOverflowId - MaxWallBankTextureId;
        var overlay = new byte[overflowCount * TextureSet.TileBytes];

        for (var k = 0; k < overflowCount; k++)
        {
            var src = textures64[MaxWallBankTextureId + 1 + k];

            if (src == null || src.Length < TextureSet.TileBytes)
                continue;

            var dstBase = k * TextureSet.TileBytes;

            for (var r = 0; r < 64; r++)
            {
                for (var c = 0; c < 64; c++)
                    overlay[dstBase + (c << 6) + r] = src[(r << 6) + c];
            }
        }

        renderCarry.WaterFrame0OverflowOverlay = overlay;
    }

    private void LoadFlatSprites(InfDescriptor inf)
    {
        for (var i = 0; i < inf.Flats.Count; i++)
            flatSprites.Add(sprites.TryLoadCachedSprite(inf.Flats[i].AssetName));
    }

    private void EnsureChasmBackdropsLoaded()
    {
        if (!chasm.Loaded && content.IsLoaded)
            LoadChasmBackdrops();
    }

    private void LoadChasmBackdrops()
    {
        if (!content.IsLoaded)
            return;

        chasm.Loaded = true;
        var flats = content.Catalog.Tables.Domains.Media.Textures.WorldFlats;
        LoadRawChasmFrames(flats.WaterAnimName, chasm.WaterFrames);
        LoadRawChasmFrames(flats.LavaAnimName, chasm.LavaFrames);
    }

    private void LoadRawChasmFrames(string assetName, byte[]?[] destination)
    {
        if (string.IsNullOrEmpty(assetName) || !content.Archive.TryReadAllBytes(assetName, out var raw))
            return;

        var count = Math.Min(LevelTextureBank.ChasmAnimFrameCount, raw.Length / ChasmFrameBytes);

        for (var f = 0; f < count; f++)
            destination[f] = raw.AsSpan(f * ChasmFrameBytes, ChasmFrameBytes).ToArray();
    }
}
