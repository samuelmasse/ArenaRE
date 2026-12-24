namespace ArenaRE;

/// <summary>
/// Level-scoped texture, chasm animation, flat, creature, layered humanoid outfit,
/// townsfolk remap, projectile, weapon, gauntlet, cast-hand, and HUD graphic facade.
/// </summary>
[Level]
public class LevelTextureBank(
    AppArenaContent content,
    LevelVoxelGrid grid,
    LevelSpriteLoader sprites,
    LevelWorldTextureBank world,
    LevelWeaponSpriteBank weapons,
    LevelOutfitSpriteBank outfits,
    LevelCreatureSpriteBank creatures,
    LevelTownsfolkSpriteBank townsfolk)
{
    /// <summary>Number of shared global spell, explosion, blood, sparkle, dust, and arrow effect flats.</summary>
    public const int EffectFlatCount = 28;
    /// <summary>Global effect flat index for flying arrows (<c>arrow02.cfa</c>).</summary>
    public const int ArrowMissileFlatIndex = 0x1B;
    /// <summary>Global effect flat index for projected light orbs (<c>fx_mb.cfa</c>).</summary>
    public const int LightMissileFlatIndex = 0x16;
    /// <summary>Offset added to explosion flat indices to obtain in-flight projectile flats.</summary>
    public const int ProjectileFlightOffset = 0x0C;
    /// <summary>Number of animation frames in <c>WATERANI.RCI</c> and <c>LAVAANI.RCI</c>.</summary>
    public const int ChasmAnimFrameCount = 5;
    /// <summary>Weapon class 0: Staff.</summary>
    public const int WeaponClassStaff = 0;
    /// <summary>Weapon class 1: Sword and blade family.</summary>
    public const int WeaponClassSword = 1;
    /// <summary>Weapon class 2: Mace.</summary>
    public const int WeaponClassMace = 2;
    /// <summary>Weapon class 3: Flail and morningstar.</summary>
    public const int WeaponClassFlail = 3;
    /// <summary>Weapon class 4: War hammer.</summary>
    public const int WeaponClassHammer = 4;
    /// <summary>Weapon class 5: Axe family.</summary>
    public const int WeaponClassAxe = 5;
    /// <summary>Weapon class 6: Bow (<c>arrowhlf.cfa</c>).</summary>
    public const int WeaponClassBow = 6;
    /// <summary>Base weapon class for unarmed fists and gauntlets (7=Plate, 8=Chain, 9=Leather/Bare).</summary>
    public const int WeaponClassBareHandsBase = 7;

    /// <summary>Pixel dimensions (320x100) of each raw chasm water or lava backdrop frame.</summary>
    public static readonly Vec2i ChasmAnimFrameSize = new(320, 100);

    private int loadVersion;

    /// <summary>Gets a monotonic version incremented each time level textures are loaded or reloaded.</summary>
    public int LoadVersion => loadVersion;

    /// <summary>Gets the active level 256-color light shading table.</summary>
    public LightTable? ActiveLightTable => grid.Meta.HasFog ? weapons.FogLightTable ?? weapons.NormalLightTable : weapons.NormalLightTable;
    /// <summary>Gets the standard indoor/outdoor light shading table.</summary>
    public LightTable? NormalLightTable => weapons.NormalLightTable;
    /// <summary>Gets the fog light shading table.</summary>
    public LightTable? FogLightTable => weapons.FogLightTable;
    /// <summary>Gets the active dark or fog fill palette index.</summary>
    public byte ActiveFogFillColor => grid.Meta.HasFog ? LightTable.FogFillColor : LightTable.DefaultDarkFillColor;
    /// <summary>Gets the classic HUD status panel graphic (<c>P1.IMG</c>).</summary>
    public ImgGraphic? HudPanel => weapons.HudPanel;
    /// <summary>Gets the non-caster HUD spell button patch (<c>NOSPELL.IMG</c>).</summary>
    public ImgGraphic? NoSpellPatch => weapons.NoSpellPatch;
    /// <summary>Gets the scrolling compass ribbon (<c>SLIDER.IMG</c>).</summary>
    public ImgGraphic? CompassSlider => weapons.CompassSlider;
    /// <summary>Gets the compass bezel overlay (<c>COMPASS.IMG</c>).</summary>
    public ImgGraphic? CompassFrame => weapons.CompassFrame;
    /// <summary>Gets the first-person boat prow foreground overlay graphic (<c>BOATPROL.IMG</c>).</summary>
    public ImgGraphic? BoatProw => weapons.GetBoatProwImage();
    /// <summary>Gets the 16-entry townsfolk clothing band start table.</summary>
    public ReadOnlySpan<byte> PersonBandTable => content.Catalog.Tables.Domains.Media.Textures.Townsfolk.PersonBandTable;
    /// <summary>Gets the 10-entry skin-tone destination index table.</summary>
    public ReadOnlySpan<byte> ClimateTintDestTable => content.Catalog.Tables.Domains.Media.Textures.Townsfolk.ClimateTintDestTable;
    /// <summary>Gets the 16-sector armed weapon swing start-frame table.</summary>
    public ReadOnlySpan<byte> SwingFramesWeapon => content.IsLoaded ? content.Catalog.Tables.Combat.SwingFramesWeapon : [];
    /// <summary>Gets the 16-sector unarmed hand swing start-frame table.</summary>
    public ReadOnlySpan<byte> SwingFramesHands => content.IsLoaded ? content.Catalog.Tables.Combat.SwingFramesHands : [];

    /// <summary>Maps a normalized 0..7 relative octant into a 0..4 view index and horizontal mirror flag.</summary>
    public static int ComputeActorViewOctant(int relativeOctant, out bool flipX) =>
        LevelActorViewMath.ComputeActorViewOctant(relativeOctant, out flipX);

    /// <summary>Computes the 0..4 directional sprite view index and horizontal mirror bit from headings.</summary>
    public static int ComputeDosActorView(int actorHeading, int headingToPlayer, out bool flipX) =>
        LevelActorViewMath.ComputeDosActorView(actorHeading, headingToPlayer, out flipX);

    /// <summary>Encodes an explicit <c>(viewIdx, flipX)</c> pair for <see cref="ComputeActorViewOctant"/>.</summary>
    public static int EncodeDosActorView(int viewIdx, bool flipX) =>
        LevelActorViewMath.EncodeDosActorView(viewIdx, flipX);

    /// <summary>Computes the 0..7 relative viewing octant from two 0..511 Arena headings.</summary>
    public static int ComputeRelativeOctant(int actorHeading, int headingToPlayer) =>
        LevelActorViewMath.ComputeRelativeOctant(actorHeading, headingToPlayer);

    /// <summary>Applies a 256-byte palette remap LUT to <paramref name="source"/>.</summary>
    public static LevelSpriteFrame ApplyPaletteRemap(LevelSpriteFrame source, ReadOnlySpan<byte> remap256) =>
        LevelActorViewMath.ApplyPaletteRemap(source, remap256);

    /// <summary>Loads all level textures, flat sprites, chasm animations, light tables, and HUD graphics.</summary>
    public void Load()
    {
        Clear();
        weapons.Load();
        world.Load();
        loadVersion++;
    }

    /// <summary>Clears all level-owned texture, chasm, sprite, outfit, and weapon caches.</summary>
    public void Clear()
    {
        world.Clear();
        weapons.Clear();
        outfits.Clear();
        creatures.Clear();
        sprites.Clear();
    }

    /// <summary>Returns the 64x64 indexed pixel buffer for 1-based texture ID <paramref name="textureId"/>.</summary>
    public byte[]? GetTexture64(int textureId) => world.GetTexture64(textureId);

    /// <summary>Reads one byte from the packed column-major layout of the first 15 64x64 world texture slots.</summary>
    public byte ReadFirstBankTextureByte(int bankOffset) => world.ReadFirstBankTextureByte(bankOffset);

    /// <summary>Returns the 64x64 <c>*BOXCAP</c> cap texture for raised-block slot <paramref name="boxCapSlot"/>.</summary>
    public byte[]? GetBoxCapTexture64(int boxCapSlot) => world.GetBoxCapTexture64(boxCapSlot);

    /// <summary>Returns the 64x64 <c>*BOXSIDE</c> side texture for raised-block slot <paramref name="boxSideSlot"/>.</summary>
    public byte[]? GetBoxSideTexture64(int boxSideSlot) => world.GetBoxSideTexture64(boxSideSlot);

    /// <summary>Returns the 64x64 <c>*TOP</c> texture defined in the active level <c>.INF</c>.</summary>
    public byte[]? GetTopTexture64() => world.GetTopTexture64();

    /// <summary>Returns the 64x64 <c>*CEILING</c> texture defined in the active level <c>.INF</c>.</summary>
    public byte[]? GetCeilingTexture64() => world.GetCeilingTexture64();

    /// <summary>Returns the 64x64 pit side-wall texture for chasm kind (1=Dry, 2=Wet, 3=Lava).</summary>
    public byte[]? GetChasmWallTexture64(int chasmKind) => world.GetChasmWallTexture64(chasmKind);

    /// <summary>Returns the chasm side texture or 320x100 animated water/lava backdrop frame.</summary>
    public byte[]? GetChasmFrame(int chasmKind, int frameIndex) => world.GetChasmFrame(chasmKind, frameIndex);

    /// <summary>Returns frame <paramref name="frameIndex"/> of the 320x100 animated water backdrop.</summary>
    public byte[]? GetWaterBackdropFrame(int frameIndex) => world.GetWaterBackdropFrame(frameIndex);

    /// <summary>Returns frame <paramref name="frameIndex"/> of the 320x100 animated lava backdrop.</summary>
    public byte[]? GetLavaBackdropFrame(int frameIndex) => world.GetLavaBackdropFrame(frameIndex);

    /// <summary>Returns the billboard sprite asset for flat index <paramref name="flatIndex"/>.</summary>
    public LevelSpriteAsset? GetFlatSprite(int flatIndex) => world.GetFlatSprite(flatIndex);

    /// <summary>Returns the humanoid corpse flat sprite mapped by <c>*ITEM 2</c>.</summary>
    public LevelSpriteAsset? GetCorpseFlatSprite() => world.GetCorpseFlatSprite();

    /// <summary>Gets or loads one of the 28 global effect flats.</summary>
    public LevelSpriteAsset? GetEffectFlatSprite(int effectFlatIndex) => creatures.GetEffectFlatSprite(effectFlatIndex);

    /// <summary>Gets or loads an elemental spell projectile or explosion sprite (variant 0).</summary>
    public LevelSpriteAsset? GetProjectileSprite(int elementOrKind, bool isExploding) =>
        creatures.GetProjectileSprite(elementOrKind, isExploding, 0);

    /// <summary>Gets or loads an elemental spell projectile or explosion sprite with explicit variant.</summary>
    public LevelSpriteAsset? GetProjectileSprite(int elementOrKind, bool isExploding, int variant) =>
        creatures.GetProjectileSprite(elementOrKind, isExploding, variant);

    /// <summary>Returns the hit-splatter effect flat for <paramref name="creatureTypeId"/>.</summary>
    public LevelSpriteAsset? GetBloodFlatSprite(int creatureTypeId) => creatures.GetBloodFlatSprite(creatureTypeId);

    /// <summary>Gets or loads directional or death animation view (1..6) for <paramref name="creatureTypeId"/>.</summary>
    public LevelSpriteAsset? GetCreatureView(int creatureTypeId, int viewNumber1To6) =>
        creatures.GetCreatureView(creatureTypeId, viewNumber1To6);

    /// <summary>Resolves the directional, attacking, or dying/corpse sprite frame for <paramref name="creatureTypeId"/>.</summary>
    public bool ResolveCreatureSprite(
        int creatureTypeId,
        int relativeOctant,
        bool isAttacking,
        bool isDead,
        int animFrame,
        out LevelSpriteFrame frame,
        out bool flipX) =>
        creatures.ResolveCreatureSprite(creatureTypeId, relativeOctant, isAttacking, isDead, animFrame, out frame, out flipX);

    /// <summary>Builds the canonical city guard outfit plan.</summary>
    public LevelOutfitSpritePlan BuildGuardOutfitPlan(int guardRank, bool isFemale) =>
        outfits.BuildGuardOutfitPlan(guardRank, isFemale);

    /// <summary>Builds an outfit plan for a humanoid NPC class using rolled equipment.</summary>
    public LevelOutfitSpritePlan BuildHumanoidOutfitPlan(
        int npcClassIndex, bool isFemale, byte weaponType, byte armorQuality, byte shieldType) =>
        outfits.BuildHumanoidOutfitPlan(npcClassIndex, isFemale, weaponType, armorQuality, shieldType);

    /// <summary>Builds a default outfit plan for one of the 18 humanoid NPC classes.</summary>
    public LevelOutfitSpritePlan BuildNpcClassOutfitPlan(int npcClassIndex, bool isFemale) =>
        outfits.BuildNpcClassOutfitPlan(npcClassIndex, isFemale);

    /// <summary>Resolves composited draw layers for a humanoid <paramref name="plan"/>.</summary>
    public bool ResolveOutfitLayers(
        LevelOutfitSpritePlan plan,
        int relativeOctant,
        bool isAttacking,
        int animFrame,
        List<LevelOutfitLayerDraw> outLayers,
        bool includeShieldLayer,
        bool includeWeaponLayer) =>
        outfits.ResolveOutfitLayers(
            plan, relativeOctant, isAttacking, animFrame, outLayers, includeShieldLayer, includeWeaponLayer);

    /// <summary>Resolves directional townsfolk sprite frame for the active climate and weather.</summary>
    public bool GetTownsfolkSprite(
        bool isFemale, int relativeOctant, int animFrame, out LevelSpriteFrame frame, out bool flipX) =>
        townsfolk.GetTownsfolkSprite(isFemale, relativeOctant, animFrame, null, null, out frame, out flipX);

    /// <summary>
    /// Returns whether a loaded monster sprite overflowed into the stale townsfolk sprite slot for <paramref name="viewIdx"/>.
    /// </summary>
    public bool IsStaleTownsfolkSlotClobberedByCreature(bool isFemale, int viewIdx) =>
        creatures.IsStaleTownsfolkSlotClobberedByCreature(isFemale, viewIdx);

    /// <summary>Builds a 256-byte townsfolk clothing and province skin-tone palette remap LUT.</summary>
    public void BuildPersonPaletteRemap(
        ReadOnlySpan<byte> baseShadeRow, ushort colorMask, int provinceId, Span<byte> destination256) =>
        townsfolk.BuildPersonPaletteRemap(baseShadeRow, colorMask, provinceId, destination256);

    /// <summary>Gets or loads the first-person weapon hand <see cref="CifGraphic"/> for weapon type ID.</summary>
    public CifGraphic? GetWeaponCif(int weaponType) => weapons.GetWeaponCif(weaponType);

    /// <summary>Gets or builds the unarmed first-person <c>HAND.CIF</c> with gauntlet palette shading.</summary>
    public CifGraphic? GetGauntletHandCif(int gauntletKind) => weapons.GetGauntletHandCif(gauntletKind);

    /// <summary>Gets or loads the first-person bow sprite (<c>ARROWHLF.CFA</c>).</summary>
    public LevelSpriteAsset? GetBowSprite() => weapons.GetBowSprite();

    /// <summary>Gets or loads the first-person spell-casting hand animation asset.</summary>
    public LevelSpriteAsset? GetSpellHandAsset(int elementIndex) => weapons.GetSpellHandAsset(elementIndex);

    /// <summary>Reads the raw archive bytes for first-person weapon class <paramref name="weaponClass"/>.</summary>
    public bool TryReadWeaponClassRawBytes(int weaponClass, out byte[] raw) =>
        weapons.TryReadWeaponClassRawBytes(weaponClass, out raw);

    /// <summary>Reads the raw archive bytes for spell-casting hand animation <paramref name="elementIndex"/>.</summary>
    public bool TryReadSpellHandRawBytes(int elementIndex, out byte[] raw) =>
        weapons.TryReadSpellHandRawBytes(elementIndex, out raw);

    /// <summary>Gets or loads the first-person boat prow foreground overlay.</summary>
    public ImgGraphic? GetBoatProwImage() => weapons.GetBoatProwImage();

    /// <summary>Resolves the starting melee swing animation frame index for 16-sector <paramref name="swingSector"/>.</summary>
    public int ResolveSwingStartFrame(int swingSector, bool isUnarmed) =>
        weapons.ResolveSwingStartFrame(swingSector, isUnarmed);
}
