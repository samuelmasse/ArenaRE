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
    /// <summary>Emits all visible projectile billboards into <paramref name="opaqueVerts"/>.</summary>
    public void EmitProjectiles(GpuSpriteVertexBuffer opaqueVerts, in SpriteBuildContext ctx)
    {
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
                EmitSingleProjectile(opaqueVerts, in ctx, wallPlane, pos, prev.SpellId, prev.FlatIndex, prev.AnimFrame, prev.AnimTimer);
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
                ent.SpellId, ent.FlatIndex, ent.AnimFrame, ent.AnimTimer);
        }
    }

    private void EmitSingleProjectile(
        GpuSpriteVertexBuffer opaqueVerts, in SpriteBuildContext ctx, ReadOnlySpan<ushort> wallPlane,
        Vec3 pos, int spellId, int flatIndex, int animFrame, int animTimer)
    {
        if (ctx.UseClassicProjection ? !ctx.IsWithinDrawRings(pos.X, pos.Y) : !ctx.IsWithinRange(pos.X, pos.Y))
            return;

        var asset = ResolveProjectileAsset(spellId, flatIndex, animTimer);

        if (asset == null || asset.Frames.Count == 0)
            return;

        var frame = asset.GetFrame(animFrame % asset.Frames.Count);
        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var isQuarter = grid.Meta.EffectFlatsQuarterDepth && spellId >= 0 && flatIndex is >= 0 and < 12;
        var wallPull = LevelVulkanSpriteDepthHelper.ComputeWallImpactDepthPull(
            grid, wallPlane, in ctx, pos.X, pos.Y, out var wallPullScale);

        if (ctx.UseClassicProjection)
        {
            var liftAboveFloor = wallPull <= 0f;
            var clipXRange = wallPull > 0f
                ? LevelVulkanSpriteDepthHelper.ComputeCornerDoorClipX(grid, snapshot, wallPlane, in ctx, pos.X, pos.Y)
                : new Vec2i(int.MinValue, int.MaxValue);
            LevelVulkanClassicSpriteProjection.TryEmitFramed(
                opaqueVerts, snapshot, in ctx, (int)pos.X, (int)pos.Y, 0, -(int)pos.Z + (int)ctx.EyeUp,
                frame.Size.X, frame.Size.Y, isQuarter, spellId < 0 ? 0x0400 : 0, false,
                LevelRasterConstants.DefaultActorHeightScale, false, wallPull, liftAboveFloor, clipXRange, texId,
                GpuSpriteVertex.FlagFullbright);
            return;
        }

        EmitModernProjectileBillboard(opaqueVerts, in ctx, pos, frame.Size, spellId < 0 ? 4f : 1f, isQuarter, wallPullScale, texId);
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
