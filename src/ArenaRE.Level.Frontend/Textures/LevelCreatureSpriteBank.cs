namespace ArenaRE;

/// <summary>Level-scoped effect flat, projectile, 8-directional creature, and guard sprite bank.</summary>
[Level]
public class LevelCreatureSpriteBank(
    AppArenaContent content,
    WorldSession session,
    LevelSpriteLoader sprites,
    LevelWorldTextureBank worldTextures,
    LevelOutfitSpriteBank outfits,
    LevelTownsfolkSpriteBank townsfolk)
{
    private const int CreatureViewCount = 6;

    private readonly LevelSpriteAsset?[] effectFlats = new LevelSpriteAsset?[LevelTextureBank.EffectFlatCount];
    private readonly Dictionary<int, LevelSpriteAsset?[]> creatureViews = [];

    /// <summary>Gets or loads one of the 28 global spell, explosion, blood, sparkle, dust, and arrow effect flats.</summary>
    public LevelSpriteAsset? GetEffectFlatSprite(int effectFlatIndex)
    {
        if ((uint)effectFlatIndex >= LevelTextureBank.EffectFlatCount || !content.IsLoaded)
            return null;

        var cached = effectFlats[effectFlatIndex];

        if (cached != null)
            return cached;

        var names = content.Catalog.Tables.Domains.Media.Textures.WorldFlats.EffectFlatNames;

        if (effectFlatIndex >= names.Length)
            return null;

        var loaded = sprites.TryLoadCachedSprite(names[effectFlatIndex]);
        effectFlats[effectFlatIndex] = loaded;
        return loaded;
    }

    /// <summary>Gets or loads the elemental spell projectile or explosion sprite asset.</summary>
    public LevelSpriteAsset? GetProjectileSprite(int elementOrKind, bool isExploding, int variant)
    {
        if (!content.IsLoaded)
            return null;

        if (elementOrKind < 0 || elementOrKind == LevelTextureBank.ArrowMissileFlatIndex)
            return GetEffectFlatSprite(LevelTextureBank.ArrowMissileFlatIndex);

        if (elementOrKind < 5)
        {
            var table = content.Catalog.Tables.Magic.ElementMissileFlats;

            if (table.Length < 20)
                return null;

            var explosionFlat = table[(elementOrKind << 2) + (variant & 1) * 2 + 1];
            return GetEffectFlatSprite(isExploding ? explosionFlat : explosionFlat + LevelTextureBank.ProjectileFlightOffset);
        }

        if (elementOrKind == 5)
            return GetEffectFlatSprite(isExploding ? 5 : 5 + LevelTextureBank.ProjectileFlightOffset);

        if (elementOrKind >= LevelTextureBank.EffectFlatCount)
            return null;

        var flatId = elementOrKind;

        if (isExploding && flatId is >= LevelTextureBank.ProjectileFlightOffset and < LevelTextureBank.ProjectileFlightOffset + 12)
            flatId -= LevelTextureBank.ProjectileFlightOffset;
        else if (!isExploding && flatId < 12)
            flatId += LevelTextureBank.ProjectileFlightOffset;

        return GetEffectFlatSprite(flatId);
    }

    /// <summary>Returns the hit-splatter effect flat (<c>bloodexp.cfa</c>, <c>sparkle.cfa</c>, or <c>dust.cfa</c>).</summary>
    public LevelSpriteAsset? GetBloodFlatSprite(int creatureTypeId)
    {
        if (!content.IsLoaded)
            return null;

        var table = content.Catalog.Tables.Combat.BloodFlatTable;
        var tableIdx = creatureTypeId == 42 ? 23 : creatureTypeId - 1;
        var flatId = (uint)tableIdx < (uint)table.Length ? table[tableIdx] : 0x18;
        return GetEffectFlatSprite(flatId);
    }

    /// <summary>Gets or loads directional or death animation view (1..6) for <paramref name="creatureTypeId"/>.</summary>
    public LevelSpriteAsset? GetCreatureView(int creatureTypeId, int viewNumber1To6)
    {
        var viewIdx = Math.Clamp(viewNumber1To6 - 1, 0, CreatureViewCount - 1);
        var views = GetOrLoadCreatureViews(creatureTypeId);
        return views[viewIdx] ?? views[0];
    }

    /// <summary>Resolves the directional, attacking, or dying/corpse sprite frame for <paramref name="creatureTypeId"/>.</summary>
    public bool ResolveCreatureSprite(
        int creatureTypeId,
        int relativeOctant,
        bool isAttacking,
        bool isDead,
        int animFrame,
        out LevelSpriteFrame frame,
        out bool flipX)
    {
        frame = default;
        flipX = false;

        if (!content.IsLoaded)
            return false;

        if (creatureTypeId is >= 24 and <= 41)
        {
            var plan = outfits.GetOrBuildNpcClassPlan(creatureTypeId - 24);
            return ResolveHumanoidPlanPrimaryFrame(plan, relativeOctant, isAttacking, isDead, animFrame, out frame, out flipX);
        }

        if (creatureTypeId == 102)
            return GetGuardSprite(relativeOctant, isAttacking, isDead, animFrame, 0, out frame, out flipX);

        if (creatureTypeId is 100 or 101)
        {
            return isDead
                ? TryResolveCorpseFrame(out frame, out flipX)
                : townsfolk.GetTownsfolkSprite(creatureTypeId == 101, relativeOctant, animFrame, null, null, out frame, out flipX);
        }

        return ResolveMonsterViewFrame(creatureTypeId, relativeOctant, isAttacking, isDead, animFrame, out frame, out flipX);
    }

    /// <summary>Resolves the primary city guard sprite frame for direction, attack/death state, and rank.</summary>
    public bool GetGuardSprite(
        int relativeOctant,
        bool isAttacking,
        bool isDead,
        int animFrame,
        int guardRank,
        out LevelSpriteFrame frame,
        out bool flipX)
    {
        var plan = outfits.GetOrBuildGuardPlan(guardRank);
        return ResolveHumanoidPlanPrimaryFrame(plan, relativeOctant, isAttacking, isDead, animFrame, out frame, out flipX);
    }

    /// <summary>Clears cached effect flats and directional creature view arrays.</summary>
    public void Clear()
    {
        effectFlats.AsSpan().Clear();
        creatureViews.Clear();
    }

    /// <summary>
    /// Returns whether a loaded monster directional sprite overflowed into the stale townsfolk slot for <paramref name="viewIdx"/>.
    /// </summary>
    public bool IsStaleTownsfolkSlotClobberedByCreature(bool isFemale, int viewIdx)
    {
        var monsterType = session.State.Carryover.Render.LastLoadedMonsterSpriteTypeId;

        if (monsterType == 0 || !content.IsLoaded || (uint)viewIdx >= 5u)
            return false;

        var slot = (isFemale ? 57 : 52) + viewIdx;

        if (((slot - 52) & 1) == 0)
            return false;

        var prevMonsterView = (slot - 53) >> 1;

        if ((uint)prevMonsterView >= 5u)
            return false;

        var template = ResolveCreatureTemplate(monsterType);

        if (string.IsNullOrEmpty(template))
            return false;

        var fileName = LevelActorViewMath.ExpandViewTemplate(template, prevMonsterView + 1);

        if (!content.Archive.TryReadAllBytes(fileName, out var raw) || raw.Length < 0x8004)
            return false;

        var overflowWidth = BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(0x8000, 2));
        var overflowHeight = BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(0x8002, 2));
        return overflowWidth <= 0 || overflowHeight <= 0;
    }

    private bool ResolveMonsterViewFrame(
        int creatureTypeId,
        int relativeOctant,
        bool isAttacking,
        bool isDead,
        int animFrame,
        out LevelSpriteFrame frame,
        out bool flipX)
    {
        frame = default;
        flipX = false;
        var views = GetOrLoadCreatureViews(creatureTypeId);

        if (isDead)
            return ResolveMonsterDeathFrame(views[5], relativeOctant, animFrame, out frame, out flipX);

        if (isAttacking)
            return ResolveMonsterAttackFrame(views[0], animFrame, out frame);

        if (animFrame == 255)
        {
            var front = views[0];

            if (front == null || front.Frames.Count == 0)
                return false;

            frame = front.Frames[0];
            return true;
        }

        var viewIdx = LevelActorViewMath.ComputeActorViewOctant(relativeOctant, out flipX);
        var asset = views[viewIdx] ?? views[0];

        if (asset == null || asset.Frames.Count == 0)
            return false;

        var walkCount = Math.Min(6, asset.Frames.Count);
        frame = asset.Frames[((animFrame % walkCount) + walkCount) % walkCount];
        return true;
    }

    private bool ResolveMonsterDeathFrame(
        LevelSpriteAsset? deathView, int relativeOctant, int animFrame, out LevelSpriteFrame frame, out bool flipX)
    {
        if (deathView != null && deathView.Frames.Count > 0)
        {
            LevelActorViewMath.ComputeActorViewOctant(relativeOctant, out flipX);
            frame = deathView.Frames[Math.Clamp(animFrame, 0, deathView.Frames.Count - 1)];
            return true;
        }

        return TryResolveCorpseFrame(out frame, out flipX);
    }

    private static bool ResolveMonsterAttackFrame(LevelSpriteAsset? front, int animFrame, out LevelSpriteFrame frame)
    {
        frame = default;

        if (front == null || front.Frames.Count == 0)
            return false;

        int idx;

        if (front.Frames.Count >= 12)
        {
            var attackCount = front.Frames.Count - 8;
            var local = animFrame >= 8 ? animFrame - 8 : animFrame;
            idx = 8 + (((local % attackCount) + attackCount) % attackCount);
        }
        else idx = ((animFrame % front.Frames.Count) + front.Frames.Count) % front.Frames.Count;

        frame = front.Frames[idx];
        return true;
    }

    private LevelSpriteAsset?[] GetOrLoadCreatureViews(int creatureTypeId)
    {
        if (creatureViews.TryGetValue(creatureTypeId, out var cached))
            return cached;

        var views = new LevelSpriteAsset?[CreatureViewCount];

        if (content.IsLoaded)
        {
            var template = ResolveCreatureTemplate(creatureTypeId);

            if (!string.IsNullOrEmpty(template))
            {
                for (var viewNum = 1; viewNum <= CreatureViewCount; viewNum++)
                    views[viewNum - 1] = sprites.TryLoadCachedSprite(LevelActorViewMath.ExpandViewTemplate(template, viewNum));

                views[0] ??= sprites.TryLoadCachedSprite(LevelActorViewMath.ExpandViewTemplate(template, 0));
            }
        }

        creatureViews[creatureTypeId] = views;
        return views;
    }

    private string ResolveCreatureTemplate(int creatureTypeId)
    {
        var monsterNames = content.Catalog.Tables.Combat.MonsterGraphicNames;

        if (creatureTypeId is >= 1 and <= 23 && creatureTypeId < monsterNames.Length)
            return monsterNames[creatureTypeId];

        if (creatureTypeId == 42 && monsterNames.Length > 24)
            return monsterNames[24];

        if (creatureTypeId is 100 or 101)
        {
            var weather = session.Geography.Weather;
            return townsfolk.GetTownsfolkTemplate(creatureTypeId == 101, weather.ClimateCode, weather.ActiveWeatherCode);
        }

        if (creatureTypeId == 102)
            return outfits.GetOrBuildGuardPlan(0).WalkTemplate;

        if (creatureTypeId is >= 24 and <= 41)
            return outfits.GetOrBuildNpcClassPlan(creatureTypeId - 24).WalkTemplate;

        return monsterNames.Length > 1 ? monsterNames[1] : string.Empty;
    }

    private bool ResolveHumanoidPlanPrimaryFrame(
        LevelOutfitSpritePlan plan,
        int relativeOctant,
        bool isAttacking,
        bool isDead,
        int animFrame,
        out LevelSpriteFrame frame,
        out bool flipX)
    {
        if (isDead)
            return TryResolveCorpseFrame(out frame, out flipX);

        var layers = new List<LevelOutfitLayerDraw>(3);

        if (!outfits.ResolveOutfitLayers(plan, relativeOctant, isAttacking, animFrame, layers, false, true) || layers.Count == 0)
        {
            frame = default;
            flipX = false;
            return false;
        }

        frame = layers[0].Frame;
        flipX = layers[0].FlipX;
        return true;
    }

    private bool TryResolveCorpseFrame(out LevelSpriteFrame frame, out bool flipX)
    {
        flipX = false;
        var corpse = worldTextures.GetCorpseFlatSprite();

        if (corpse != null && corpse.Frames.Count > 0)
        {
            frame = corpse.Frames[0];
            return true;
        }

        frame = default;
        return false;
    }
}
