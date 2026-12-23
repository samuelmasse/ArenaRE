namespace ArenaRE;

/// <summary>Pure actor sprite flag classification, projection, pixel remapping, and scale lookup helpers.</summary>
public static class LevelActorSpriteHelper
{
    /// <summary>Classifies actor death, attack, translucency, and static-corpse flags for rendering.</summary>
    public static (bool IsDead, bool IsVisuallyDead, bool IsAttacking, bool IsTranslucent, bool IsStaticHumanoidCorpse)
        ClassifyActorState(EntMutIdx ent)
    {
        var isDead = (ent.Flags & LevelEntFlags.Dead) != 0;
        var isHumanoid = (ent.Flags & LevelEntFlags.Humanoid) != 0;
        var isVisuallyDead = isDead && (!isHumanoid || ent.AnimFrame == 255);
        var isAttacking = isHumanoid
            ? ent.AnimFrame >= 6 && ent.AnimFrame != 255
            : !isDead && ent.AnimFrame >= 8 && ent.AnimFrame != 255;
        var creatureId = ent.CreatureTypeId;
        var isTranslucent = creatureId is 12 or 15 || (!isVisuallyDead && (ent.Flags & LevelEntFlags.Invisible) != 0);
        var isStaticHumanoidCorpse = isDead && isHumanoid && ent.AnimFrame == 255;
        return (isDead, isVisuallyDead, isAttacking, isTranslucent, isStaticHumanoidCorpse);
    }

    /// <summary>Projects a standard creature or static humanoid corpse frame into screen space.</summary>
    public static bool TryProjectStandardCreature(
        in SpriteProjectionInput projIn,
        in CameraView3D camera,
        bool isStaticHumanoidCorpse,
        int monsterScale,
        ref bool flipX,
        out ProjectedSpriteRect projRect)
    {
        if (isStaticHumanoidCorpse)
        {
            flipX = false;
            return LevelSpriteProjectionMath.ComputeFlatProjection(in projIn, in camera, false, false, 0, false, out projRect);
        }

        return LevelSpriteProjectionMath.ComputeFramedSpriteProjection(
            in projIn, in camera, false, monsterScale, true, LevelRasterConstants.DefaultActorHeightScale, out projRect);
    }

    /// <summary>Remaps non-zero source sprite pixels through a 256-byte palette lookup table into scratch storage.</summary>
    public static ReadOnlySpan<byte> RemapSpritePixels(
        ReadOnlySpan<byte> srcPixels, ReadOnlySpan<byte> remap, ref byte[] scratch)
    {
        var pixelCount = srcPixels.Length;

        if (scratch.Length < pixelCount)
            scratch = new byte[pixelCount];

        for (var i = 0; i < pixelCount; i++)
        {
            var px = srcPixels[i];
            scratch[i] = px == 0 ? (byte)0 : remap[px];
        }

        return scratch.AsSpan(0, pixelCount);
    }

    /// <summary>Packs dynamic humanoid outfit attributes into a deterministic cache lookup key.</summary>
    public static uint PackDynamicHumanoidPlanKey(
        int effectiveClassIdx, byte weaponType, byte armorQuality, byte shieldType, bool isFemale) =>
        (uint)effectiveClassIdx
        | ((uint)weaponType << 8)
        | ((uint)armorQuality << 16)
        | ((uint)shieldType << 20)
        | (isFemale ? 0x80000000u : 0u);

    /// <summary>Looks up the classic per-monster sprite height scale entry for <paramref name="creatureTypeId"/>.</summary>
    public static int LookupMonsterSpriteScale(ReadOnlySpan<ushort> scaleTable, int creatureTypeId)
    {
        if (creatureTypeId is (< 1 or > 23) and not 42)
            return 0;

        var tableIdx = creatureTypeId == 42 ? 23 : creatureTypeId - 1;
        return scaleTable[tableIdx];
    }
}
