namespace ArenaRE;

/// <summary>Level-scoped HUD panel, compass, boat prow, first-person weapon, gauntlet, and spell-hand graphic bank.</summary>
[Level]
public class LevelWeaponSpriteBank(
    AppArenaContent content,
    AppAssetCache assets,
    LevelSpriteLoader sprites)
{
    private const int ClimateTintCount = 10;

    private readonly Dictionary<int, CifGraphic?> weaponCifs = [];
    private readonly Dictionary<int, CifGraphic?> gauntletHandCifs = [];
    private readonly Dictionary<int, LevelSpriteAsset?> spellHandAssets = [];
    private readonly Dictionary<int, CifGraphic?> spellHandCifs = [];
    private LevelHudGraphicsData hud;

    /// <summary>Gets the standard indoor/outdoor light shading table.</summary>
    public LightTable? NormalLightTable => hud.NormalLight;

    /// <summary>Gets the fog light shading table.</summary>
    public LightTable? FogLightTable => hud.FogLight;

    /// <summary>Gets the classic HUD status panel graphic (<c>P1.IMG</c>).</summary>
    public ImgGraphic? HudPanel => hud.HudPanel;

    /// <summary>Gets the non-caster HUD spell button patch (<c>NOSPELL.IMG</c>).</summary>
    public ImgGraphic? NoSpellPatch => hud.NoSpellPatch;

    /// <summary>Gets the scrolling compass ribbon (<c>SLIDER.IMG</c>).</summary>
    public ImgGraphic? CompassSlider => hud.CompassSlider;

    /// <summary>Gets the compass bezel overlay (<c>COMPASS.IMG</c>).</summary>
    public ImgGraphic? CompassFrame => hud.CompassFrame;

    /// <summary>Loads HUD panels, compass graphics, light tables, and boat prow for the active level.</summary>
    public void Load()
    {
        Clear();

        if (!content.IsLoaded)
            return;

        hud.NormalLight = LoadLightTable("NORMAL.LGT", LightTable.DefaultDarkFillColor);
        hud.FogLight = LoadLightTable("FOG.LGT", LightTable.FogFillColor);
        hud.HudPanel = assets.TryGetImage("P1.IMG");
        hud.NoSpellPatch = assets.TryGetImage("NOSPELL.IMG");
        hud.CompassSlider = assets.TryGetImage("SLIDER.IMG");
        hud.CompassFrame = assets.TryGetImage("COMPASS.IMG");
        var boatName = content.Catalog.Tables.Domains.Media.Textures.WorldFlats.BoatProwImageName;

        if (!string.IsNullOrEmpty(boatName))
            hud.BoatProw = assets.TryGetImage(boatName);
    }

    /// <summary>Gets or loads the first-person weapon hand <see cref="CifGraphic"/> for weapon type ID.</summary>
    public CifGraphic? GetWeaponCif(int weaponType)
    {
        if (weaponCifs.TryGetValue(weaponType, out var cached))
            return cached;

        var cif = GetWeaponClassCif(LevelOutfitRules.MapWeaponBaseTypeToClass(weaponType));
        weaponCifs[weaponType] = cif;
        return cif;
    }

    /// <summary>Gets or loads the first-person weapon hand <see cref="CifGraphic"/> by weapon class (0..9).</summary>
    public CifGraphic? GetWeaponClassCif(int weaponClass)
    {
        if (!content.IsLoaded)
            return null;

        var names = content.Catalog.Tables.Domains.Media.Textures.Weapons.HandsNames;

        if (names.Length == 0)
            return null;

        var cls = Math.Clamp(weaponClass, 0, names.Length - 1);
        var assetName = names[cls];

        if (string.IsNullOrEmpty(assetName))
            return null;

        if (cls == LevelTextureBank.WeaponClassBow || assetName.EndsWith(".CFA", StringComparison.OrdinalIgnoreCase))
            return sprites.TryLoadCfaAsCif(assetName) ?? assets.TryGetCif(assetName);

        return assets.TryGetCif(assetName);
    }

    /// <summary>Gets or builds the unarmed first-person <c>HAND.CIF</c> with gauntlet palette shading.</summary>
    public CifGraphic? GetGauntletHandCif(int gauntletKind)
    {
        var key = gauntletKind is >= 0 and <= 2 ? gauntletKind : -1;

        if (gauntletHandCifs.TryGetValue(key, out var cached))
            return cached;

        var baseHands = GetWeaponClassCif(LevelTextureBank.WeaponClassBareHandsBase + 2);

        if (baseHands == null)
        {
            gauntletHandCifs[key] = null;
            return null;
        }

        if (key < 0)
        {
            gauntletHandCifs[key] = baseHands;
            return baseHands;
        }

        var remappedCif = BuildRemappedGauntletCif(baseHands, key);
        gauntletHandCifs[key] = remappedCif;
        return remappedCif;
    }

    /// <summary>Builds a 256-byte remap LUT mapping hand skin indices onto Plate, Chain, or Leather ramps.</summary>
    public void BuildGauntletHandRemap(int gauntletKind, Span<byte> destination256)
    {
        if (destination256.Length < 256)
            throw new ArgumentException("Destination remap buffer must be at least 256 bytes.", nameof(destination256));

        for (var i = 0; i < 256; i++)
            destination256[i] = (byte)i;

        var townsfolk = content.Catalog.Tables.Domains.Media.Textures.Townsfolk;
        var destIndices = townsfolk.ClimateTintDestTable;
        var bands = townsfolk.PersonBandTable;

        if (destIndices.Length < ClimateTintCount || bands.Length < 16)
            return;

        var bandSlot = gauntletKind switch
        {
            InventoryItem.ArmorKindPlate => 0,
            InventoryItem.ArmorKindChain => 7,
            InventoryItem.ArmorKindLeather => 10,
            _ => -1,
        };

        if (bandSlot < 0)
            return;

        var rampBase = bands[bandSlot];

        for (var i = 0; i < ClimateTintCount; i++)
            destination256[destIndices[i]] = (byte)(rampBase + i);
    }

    /// <summary>Gets or loads the first-person bow sprite (<c>ARROWHLF.CFA</c>).</summary>
    public LevelSpriteAsset? GetBowSprite()
    {
        if (!content.IsLoaded)
            return null;

        var names = content.Catalog.Tables.Domains.Media.Textures.Weapons.HandsNames;
        return names.Length > LevelTextureBank.WeaponClassBow
            ? sprites.TryLoadCachedSprite(names[LevelTextureBank.WeaponClassBow])
            : null;
    }

    /// <summary>Gets or loads the first-person spell-casting hand animation asset for <paramref name="elementIndex"/>.</summary>
    public LevelSpriteAsset? GetSpellHandAsset(int elementIndex)
    {
        if (!content.IsLoaded)
            return null;

        var names = content.Catalog.Tables.Magic.ElementHandNames;

        if (names.Length == 0)
            return null;

        var idx = Math.Clamp(elementIndex, 0, names.Length - 1);

        if (spellHandAssets.TryGetValue(idx, out var cached))
            return cached;

        var loaded = sprites.TryLoadCachedSprite(names[idx]);
        spellHandAssets[idx] = loaded;
        return loaded;
    }

    /// <summary>Gets or loads the first-person spell-casting hand animation wrapped as a <see cref="CifGraphic"/>.</summary>
    public CifGraphic? GetSpellHandCif(int elementIndex)
    {
        if (!content.IsLoaded)
            return null;

        var names = content.Catalog.Tables.Magic.ElementHandNames;

        if (names.Length == 0)
            return null;

        var idx = Math.Clamp(elementIndex, 0, names.Length - 1);

        if (spellHandCifs.TryGetValue(idx, out var cached))
            return cached;

        var cif = sprites.TryLoadCfaAsCif(names[idx]);
        spellHandCifs[idx] = cif;
        return cif;
    }

    /// <summary>Reads the raw archive bytes for first-person weapon class <paramref name="weaponClass"/>.</summary>
    public bool TryReadWeaponClassRawBytes(int weaponClass, out byte[] raw)
    {
        raw = [];

        if (!content.IsLoaded)
            return false;

        var names = content.Catalog.Tables.Domains.Media.Textures.Weapons.HandsNames;

        if (names.Length == 0)
            return false;

        var assetName = names[Math.Clamp(weaponClass, 0, names.Length - 1)];
        return !string.IsNullOrEmpty(assetName) && content.Archive.TryReadAllBytes(assetName, out raw);
    }

    /// <summary>Reads the raw archive bytes for spell-casting hand animation <paramref name="elementIndex"/>.</summary>
    public bool TryReadSpellHandRawBytes(int elementIndex, out byte[] raw)
    {
        raw = [];

        if (!content.IsLoaded)
            return false;

        var names = content.Catalog.Tables.Magic.ElementHandNames;

        if (names.Length == 0)
            return false;

        var assetName = names[Math.Clamp(elementIndex, 0, names.Length - 1)];
        return !string.IsNullOrEmpty(assetName) && content.Archive.TryReadAllBytes(assetName, out raw);
    }

    /// <summary>Gets or loads the first-person boat prow foreground overlay (<c>BOATPROL.IMG</c>).</summary>
    public ImgGraphic? GetBoatProwImage()
    {
        if (hud.BoatProw != null || !content.IsLoaded)
            return hud.BoatProw;

        var boatName = content.Catalog.Tables.Domains.Media.Textures.WorldFlats.BoatProwImageName;

        if (!string.IsNullOrEmpty(boatName))
            hud.BoatProw = assets.TryGetImage(boatName);

        return hud.BoatProw;
    }

    /// <summary>Resolves the starting melee swing animation frame index for 16-sector <paramref name="swingSector"/>.</summary>
    public int ResolveSwingStartFrame(int swingSector, bool isUnarmed)
    {
        var sector = swingSector & 0x0F;
        var combat = content.Catalog.Tables.Combat;
        var table = isUnarmed ? combat.SwingFramesHands : combat.SwingFramesWeapon;
        return sector < table.Length ? table[sector] : 0;
    }

    /// <summary>Clears all cached weapon, gauntlet, spell-hand, and HUD graphics.</summary>
    public void Clear()
    {
        weaponCifs.Clear();
        gauntletHandCifs.Clear();
        spellHandAssets.Clear();
        spellHandCifs.Clear();
        hud = default;
    }

    private CifGraphic BuildRemappedGauntletCif(CifGraphic baseHands, int gauntletKind)
    {
        Span<byte> remap = stackalloc byte[256];
        BuildGauntletHandRemap(gauntletKind, remap);
        var remappedFrames = new List<ImgGraphic>(baseHands.Frames.Count);

        for (var f = 0; f < baseHands.Frames.Count; f++)
        {
            var src = baseHands.Frames[f];
            var srcPx = src.Pixels;
            var dstPx = new byte[srcPx.Length];

            for (var i = 0; i < srcPx.Length; i++)
            {
                var px = srcPx[i];
                dstPx[i] = px == 0 ? (byte)0 : remap[px];
            }

            remappedFrames.Add(new(src.Offset, src.Size, src.Flags, dstPx, src.Palette));
        }

        return new(remappedFrames);
    }

    private LightTable? LoadLightTable(string name, byte fillColor)
    {
        var cached = assets.TryGetLightTable(name);

        if (cached != null)
            return fillColor == LightTable.DefaultDarkFillColor ? cached : cached.WithFogFillColor(fillColor);

        if (!content.Archive.TryReadAllBytes(name, out var raw))
            return null;

        return LightTable.Parse(raw, fillColor);
    }
}
