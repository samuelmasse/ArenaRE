namespace ArenaRE;

/// <summary>Emits depth-tested 3D billboard vertices for spell projectiles and arrows.</summary>
[Level]
public class LevelVulkanProjectileSpriteEmitter(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelTextureBank textures,
    LevelProjectileBag projectileBag,
    LevelVulkanAssets assets,
    LevelRenderSnapshot snapshot)
{
    private const float CellOverlayDepthStep = 0.25f;

    private readonly record struct ClassicProjectileEntry(
        Vec3 Pos, int SpellId, int FlatIndex, int AnimFrame, int AnimTimer, int DrawOrder, int SeqOrder);

    private readonly List<ClassicProjectileEntry> classicDrawScratch = [];

    /// <summary>Emits Classic pre-launch spell flash billboards before actors and effect flats.</summary>
    public void EmitPreLaunchProjectiles(
        GpuSpriteVertexBuffer opaqueVerts, in SpriteBuildContext ctx, Dictionary<int, float> cellOverlayMinZ)
    {
        if (!ctx.UseClassicProjection)
            return;

        classicDrawScratch.Clear();
        CollectClassicEntries(in ctx, true);
        FlushClassicEntries(opaqueVerts, in ctx, cellOverlayMinZ);
    }

    /// <summary>Emits all visible projectile billboards into <paramref name="opaqueVerts"/>.</summary>
    public void EmitProjectiles(
        GpuSpriteVertexBuffer opaqueVerts, in SpriteBuildContext ctx, Dictionary<int, float> cellOverlayMinZ)
    {
        if (ctx.UseClassicProjection)
        {
            classicDrawScratch.Clear();
            CollectClassicEntries(in ctx, false);
            FlushClassicEntries(opaqueVerts, in ctx, cellOverlayMinZ);
            return;
        }

        var wallPlane = snapshot.ResolveWallPlane(ctx.InterpAlpha);

        if (snapshot.HasPreTickSnapshot && ctx.InterpAlpha < 0.999f)
        {
            var prevs = snapshot.PreTickProjectiles;

            for (var i = 0; i < prevs.Count; i++)
            {
                var prev = prevs[i];

                if (prev.IsInvisible)
                    continue;

                var pos = snapshot.InterpolateProjectilePosition(in prev, ctx.InterpAlpha);
                EmitSingleProjectile(
                    opaqueVerts, in ctx, wallPlane, pos, prev.SpellId, prev.FlatIndex,
                    prev.AnimFrame, prev.AnimTimer, float.PositiveInfinity, out _);
            }

            return;
        }

        var ents = projectileBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Invisible) != 0)
                continue;

            EmitSingleProjectile(
                opaqueVerts, in ctx, wallPlane, new(ent.Position.X, ent.Position.Y, ent.Position.Z),
                ent.SpellId, ent.FlatIndex, ent.AnimFrame, ent.AnimTimer, float.PositiveInfinity, out _);
        }
    }

    private void CollectClassicEntries(in SpriteBuildContext ctx, bool preLaunchOnly)
    {
        if (snapshot.HasPreTickSnapshot && ctx.InterpAlpha < 0.999f)
        {
            var prevs = snapshot.PreTickProjectiles;

            for (var i = 0; i < prevs.Count; i++)
            {
                var prev = prevs[i];

                if (preLaunchOnly)
                {
                    if (!prev.HasLaunchOrigin)
                        continue;

                    var casterOrder = prev.LaunchCasterSlot >= 0 ? prev.LaunchCasterSlot + 1 : 24;
                    var pos = snapshot.InterpolateProjectilePosition(in prev, ctx.InterpAlpha);
                    classicDrawScratch.Add(new(
                        pos, prev.SpellId, prev.FlatIndex, prev.AnimFrame, prev.AnimTimer,
                        100 + casterOrder * 2 - 1, i));
                }
                else
                {
                    if (prev.IsInvisible)
                        continue;

                    var pos = snapshot.InterpolateProjectilePosition(in prev, ctx.InterpAlpha);
                    var frame = prev.HasLaunchOrigin ? prev.AnimFrame + 1 : prev.AnimFrame;
                    classicDrawScratch.Add(new(
                        pos, prev.SpellId, prev.FlatIndex, frame, prev.AnimTimer,
                        300 + prev.ProjectileSlot + 1, i));
                }
            }

            return;
        }

        var ents = projectileBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            var pos = new Vec3(ent.Position.X, ent.Position.Y, ent.Position.Z);

            if (preLaunchOnly)
            {
                if (!ent.HasLaunchOrigin)
                    continue;

                var casterOrder = ent.LaunchOrigin.CasterSlot >= 0 ? ent.LaunchOrigin.CasterSlot + 1 : 24;
                classicDrawScratch.Add(new(
                    pos, ent.SpellId, ent.FlatIndex, ent.AnimFrame, ent.AnimTimer,
                    100 + casterOrder * 2 - 1, i));
            }
            else
            {
                if ((ent.Flags & LevelEntFlags.Invisible) != 0)
                    continue;

                var slot = ent.HasProjectileSlot ? ent.ProjectileSlot : 98;
                var frame = ent.HasLaunchOrigin ? ent.AnimFrame + 1 : ent.AnimFrame;
                classicDrawScratch.Add(new(
                    pos, ent.SpellId, ent.FlatIndex, frame, ent.AnimTimer,
                    300 + slot + 1, i));
            }
        }
    }

    private void FlushClassicEntries(
        GpuSpriteVertexBuffer opaqueVerts, in SpriteBuildContext ctx, Dictionary<int, float> cellOverlayMinZ)
    {
        if (classicDrawScratch.Count == 0)
            return;

        classicDrawScratch.Sort(static (a, b) =>
        {
            var cmp = a.DrawOrder.CompareTo(b.DrawOrder);
            return cmp != 0 ? cmp : a.SeqOrder.CompareTo(b.SeqOrder);
        });
        var wallPlane = snapshot.ResolveWallPlane(ctx.InterpAlpha);

        for (var i = 0; i < classicDrawScratch.Count; i++)
        {
            var entry = classicDrawScratch[i];
            var cellIdx = (((int)entry.Pos.Y >> 7) << 7) | ((int)entry.Pos.X >> 7);
            var hasPrev = cellOverlayMinZ.TryGetValue(cellIdx, out var prevMinZ);
            var maxDepthZ = hasPrev ? prevMinZ - CellOverlayDepthStep : float.PositiveInfinity;

            if (EmitSingleProjectile(
                opaqueVerts, in ctx, wallPlane, entry.Pos, entry.SpellId, entry.FlatIndex,
                entry.AnimFrame, entry.AnimTimer, maxDepthZ, out var emittedZ))
            {
                cellOverlayMinZ[cellIdx] = hasPrev ? MathF.Min(prevMinZ, emittedZ) : emittedZ;
            }
        }
    }

    private bool EmitSingleProjectile(
        GpuSpriteVertexBuffer opaqueVerts, in SpriteBuildContext ctx, ReadOnlySpan<ushort> wallPlane,
        Vec3 pos, int spellId, int flatIndex, int animFrame, int animTimer, float maxDepthZ, out float emittedZ)
    {
        emittedZ = 0f;

        if (ctx.UseClassicProjection ? !ctx.IsWithinDrawRings(pos.X, pos.Y) : !ctx.IsWithinRange(pos.X, pos.Y))
            return false;

        var asset = ResolveProjectileAsset(spellId, flatIndex, animTimer);

        if (asset == null || asset.Frames.Count == 0)
            return false;

        var frame = asset.GetFrame(animFrame % asset.Frames.Count);
        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var isQuarter = grid.Meta.EffectFlatsQuarterDepth && spellId >= 0 && flatIndex is >= 0 and < 12;
        var wallPull = LevelVulkanSpriteDepthHelper.ComputeWallImpactDepthPull(
            grid, wallPlane, in ctx, pos.X, pos.Y, out var wallPullScale);

        if (ctx.UseClassicProjection)
        {
            var scaleMod = spellId < 0 ? 0x0400 : 0;
            var earlierWallPull = ctx.AllowClassicHorizontalCull && wallPull <= 0f
                ? LevelVulkanSpriteDepthHelper.ComputeEarlierRingWallCornerPull(
                    grid, snapshot, wallPlane, in ctx, (int)pos.X, (int)pos.Y, frame.Size.X, isQuarter, scaleMod)
                : 0f;
            var effPull = MathF.Max(wallPull, earlierWallPull);
            var liftAboveFloor = !LevelVulkanSpriteDepthHelper.IsInsideFenceCell(grid, wallPlane, pos.X, pos.Y)
                && (wallPull <= 0f
                    || !LevelVulkanSpriteDepthHelper.HasCloserLaterDrawnWallOverlap(
                        grid, snapshot, wallPlane, in ctx, (int)pos.X, (int)pos.Y, frame.Size.X, isQuarter, scaleMod, effPull));
            var clipXRange = wallPull > 0f
                ? LevelVulkanSpriteDepthHelper.ComputeCornerDoorClipX(grid, snapshot, wallPlane, in ctx, pos.X, pos.Y)
                : new Vec2i(int.MinValue, int.MaxValue);
            return LevelVulkanClassicSpriteProjection.TryEmitFramed(
                opaqueVerts, snapshot, in ctx, (int)pos.X, (int)pos.Y, 0, -(int)pos.Z + (int)ctx.EyeUp,
                frame.Size.X, frame.Size.Y, isQuarter, scaleMod, false,
                LevelRasterConstants.DefaultActorHeightScale, false, effPull,
                liftAboveFloor, clipXRange, maxDepthZ, texId, GpuSpriteVertex.FlagFullbright, out emittedZ);
        }

        EmitModernProjectileBillboard(opaqueVerts, in ctx, pos, frame.Size, spellId < 0 ? 4f : 1f, isQuarter, wallPullScale, texId);
        return true;
    }

    private static void EmitModernProjectileBillboard(
        GpuSpriteVertexBuffer opaqueVerts, in SpriteBuildContext ctx, Vec3 pos, Vec2i frameSize,
        float scaleMod, bool isQuarter, float wallPullScale, uint texId)
    {
        var scaledW = frameSize.X * scaleMod;
        var scaledH = frameSize.Y * scaleMod;
        var depthMult = isQuarter ? 4f : 1f;
        var topUp = ctx.EyeUp + (pos.Z + scaledH - ctx.EyeUp) * wallPullScale;
        var botUp = ctx.EyeUp + (pos.Z + scaledH - scaledH * depthMult - ctx.EyeUp) * wallPullScale;
        var halfW = scaledW * depthMult * 0.5f * wallPullScale;
        var drawX = ctx.CamXZ.X + (pos.X - ctx.CamXZ.X) * wallPullScale;
        var drawZ = ctx.CamXZ.Y + (pos.Y - ctx.CamXZ.Y) * wallPullScale;

        if (botUp < 0.5f && ctx.EyeUp > 2f)
        {
            var k = Math.Clamp((ctx.EyeUp - 0.5f) / (ctx.EyeUp - botUp), 0.15f, 1f);
            drawX = ctx.CamXZ.X + (drawX - ctx.CamXZ.X) * k;
            drawZ = ctx.CamXZ.Y + (drawZ - ctx.CamXZ.Y) * k;
            botUp = ctx.EyeUp + (botUp - ctx.EyeUp) * k;
            topUp = ctx.EyeUp + (topUp - ctx.EyeUp) * k;
            halfW *= k;
        }

        opaqueVerts.AddBillboard(
            (drawX, drawZ), botUp, topUp, halfW, 0f, 0f, ctx.CamRightXZ, ctx.CamFwdXZ,
            frameSize.X, frameSize.Y, false, texId, GpuSpriteVertex.FlagFullbright);
    }

    private LevelSpriteAsset? ResolveProjectileAsset(int spellId, int flatIndex, int animTimer)
    {
        if (spellId < 0)
            return textures.GetProjectileSprite(LevelTextureBank.ArrowMissileFlatIndex, false);

        if (flatIndex >= 0 && flatIndex < LevelTextureBank.EffectFlatCount)
            return textures.GetEffectFlatSprite(flatIndex);

        var spell = session.State.Archive.TryGetSpell(spellId);
        var element = spell.HasValue ? (int)spell.Value.Element : 0;
        return textures.GetProjectileSprite(element, animTimer <= 2);
    }
}
