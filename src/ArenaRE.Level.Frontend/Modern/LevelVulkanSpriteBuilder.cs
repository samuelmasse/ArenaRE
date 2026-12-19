namespace ArenaRE;

/// <summary>Builds depth-tested 3D billboard vertices for actors, flats, perched props, loot, effects, and projectiles.</summary>
[Level]
public class LevelVulkanSpriteBuilder(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelTextureBank textures,
    LevelRenderConfigState config,
    LevelFlatBag flatBag,
    LevelLootBag lootBag,
    LevelProjectileBag projectileBag,
    LevelVulkanAssets assets,
    LevelRenderSnapshot snapshot,
    LevelVulkanActorSpriteEmitter actorEmitter)
{
    private readonly GpuSpriteVertexBuffer opaqueVerts = new();
    private readonly GpuSpriteVertexBuffer translucentVerts = new();

    /// <summary>Gets the opaque 3D sprite vertices generated for the current frame.</summary>
    public ReadOnlySpan<GpuSpriteVertex> OpaqueVertices => opaqueVerts.Span;

    /// <summary>Gets the alpha-blended translucent 3D sprite vertices generated for the current frame.</summary>
    public ReadOnlySpan<GpuSpriteVertex> TranslucentVertices => translucentVerts.Span;

    /// <summary>Rebuilds all visible 3D world sprite billboards around <paramref name="camera"/>.</summary>
    public void Build(in InterpolatedCameraPose camera, float maxDrawDist, float interpAlpha)
    {
        opaqueVerts.Clear();
        translucentVerts.Clear();

        var s = MathF.Sin(camera.HeadingRad);
        var c = MathF.Cos(camera.HeadingRad);
        var ctx = new SpriteBuildContext(
            camera.CamX,
            camera.CamZ,
            (c, -s),
            (s, c),
            (maxDrawDist + 128f) * (maxDrawDist + 128f),
            Math.Max(64, grid.Meta.CeilingHeight),
            Math.Clamp((int)MathF.Ceiling(maxDrawDist / LevelVoxelGrid.TileUnits), 18, 32),
            interpAlpha,
            config.Options.DosFrameCounter >= 0 ? (uint)config.Options.DosFrameCounter : session.Clock.PitTicks);

        actorEmitter.EmitActors(opaqueVerts, translucentVerts, in ctx);
        EmitFlats(in ctx);
        EmitPerchedFloorFlats(in ctx);
        EmitLoot(in ctx);
        EmitProjectiles(in ctx, camera.EyeUp);
    }

    private void EmitFlats(in SpriteBuildContext ctx)
    {
        var ents = flatBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            if ((ent.Flags & LevelEntFlags.EffectFlat) != 0)
            {
                EmitEffectFlat(in ctx, ent);
                continue;
            }

            var col = ent.Position.X >> 7;
            var row = ent.Position.Y >> 7;

            if (!grid.InBounds(col, row))
                continue;

            var flatIdx = ent.FlatIndex;
            var wallWord = grid.WallPlane[(row << 7) | col];

            if ((wallWord >> 12) == 0x8 && (wallWord & 0x0200) == 0)
                flatIdx = wallWord & 0xFF;

            EmitMapFlat(in ctx, col, row, flatIdx, ent.Position.Z);
        }
    }

    private void EmitPerchedFloorFlats(in SpriteBuildContext ctx)
    {
        var mapW = Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim);
        var mapD = Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim);
        var pCol = (int)MathF.Floor(ctx.CamX / LevelVoxelGrid.TileUnits);
        var pRow = (int)MathF.Floor(ctx.CamZ / LevelVoxelGrid.TileUnits);
        var minCol = Math.Max(0, pCol - ctx.DrawRings);
        var maxCol = Math.Min(mapW - 1, pCol + ctx.DrawRings);
        var minRow = Math.Max(0, pRow - ctx.DrawRings);
        var maxRow = Math.Min(mapD - 1, pRow + ctx.DrawRings);

        for (var row = minRow; row <= maxRow; row++)
        {
            var rowBase = row << 7;

            for (var col = minCol; col <= maxCol; col++)
            {
                var cellIdx = rowBase | col;
                var floorLow = grid.FloorPlane[cellIdx] & 0xFF;

                if (floorLow == 0)
                    continue;

                var wallWord = grid.WallPlane[cellIdx];
                var elevation = 0;
                var flatIdx = floorLow;

                if ((wallWord & 0x8000) == 0 && wallWord != 0)
                {
                    elevation = (wallWord & 0xFF) != (wallWord >> 8) ? grid.GetWallTopHeight(wallWord) : ctx.CeilH;
                    flatIdx = Math.Max(0, flatIdx - 1);
                }

                EmitMapFlat(in ctx, col, row, flatIdx, elevation);
            }
        }
    }

    private void EmitMapFlat(in SpriteBuildContext ctx, int col, int row, int flatIdx, int baseUp)
    {
        var infFlats = grid.Meta.Inf?.Flats;

        if (infFlats == null || (uint)flatIdx >= (uint)infFlats.Count)
            return;

        var wx = (col << 7) + 64f;
        var wz = (row << 7) + 64f;

        if (!IsWithinRange(in ctx, wx, wz))
            return;

        var asset = textures.GetFlatSprite(flatIdx);

        if (asset == null || asset.Frames.Count == 0)
            return;

        var def = infFlats[flatIdx];
        var frameIdx = asset.Frames.Count > 1 ? (int)((ctx.AnimTick & 0xFFu) % (uint)asset.Frames.Count) : 0;
        var frame = asset.Frames[frameIdx];
        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var scale = (def.IsDoubleScale ? 2f : 1f) * (def.IsQuarterDepth ? 4f : 1f);
        var worldW = frame.Size.X * scale;
        var worldH = frame.Size.Y * scale;
        var botUp = baseUp - def.YOffset + (def.IsHanging ? ctx.CeilH : 0);
        var dst = def.IsTranslucent ? translucentVerts : opaqueVerts;
        var flags = (def.IsFullbright ? GpuSpriteVertex.FlagFullbright : 0u)
            | (def.IsTranslucent ? GpuSpriteVertex.FlagTranslucent : 0u);
        dst.AddBillboard(
            (wx, wz),
            botUp,
            botUp + worldH,
            worldW * 0.5f,
            0f,
            0f,
            ctx.CamRightXZ,
            ctx.CamFwdXZ,
            frame.Size.X,
            frame.Size.Y,
            false,
            texId,
            flags);
    }

    private void EmitEffectFlat(in SpriteBuildContext ctx, EntMutIdx ent)
    {
        var asset = textures.GetEffectFlatSprite(ent.FlatIndex);

        if (asset == null || asset.Frames.Count == 0 || (uint)ent.AnimFrame >= (uint)asset.Frames.Count)
            return;

        var wx = (float)ent.Position.X;
        var wz = (float)ent.Position.Y;

        if (!IsWithinRange(in ctx, wx, wz))
            return;

        var frame = asset.Frames[ent.AnimFrame];
        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var isLitHit = ent.FlatIndex is 0x18 or 0x1A;
        var flags = isLitHit ? 0u : GpuSpriteVertex.FlagFullbright;
        var botUp = (float)ent.Position.Z;
        opaqueVerts.AddBillboard(
            (wx, wz),
            botUp,
            botUp + frame.Size.Y,
            frame.Size.X * 0.5f,
            0f,
            0f,
            ctx.CamRightXZ,
            ctx.CamFwdXZ,
            frame.Size.X,
            frame.Size.Y,
            false,
            texId,
            flags);
    }

    private void EmitLoot(in SpriteBuildContext ctx)
    {
        var ents = lootBag.Ents;
        var infFlats = grid.Meta.Inf?.Flats;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            var wx = (float)ent.Position.X;
            var wz = (float)ent.Position.Y;

            if (!IsWithinRange(in ctx, wx, wz))
                continue;

            var asset = textures.GetFlatSprite(ent.FlatIndex) ?? textures.GetCorpseFlatSprite();

            if (asset == null || asset.Frames.Count == 0)
                continue;

            InfFlatEntry? def = infFlats != null && (uint)ent.FlatIndex < (uint)infFlats.Count ? infFlats[ent.FlatIndex] : null;
            var frameIdx = asset.Frames.Count > 1 ? (int)((session.Clock.PitTicks >> 1) % asset.Frames.Count) : 0;
            var frame = asset.Frames[frameIdx];
            var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
            var scale = ((def?.IsDoubleScale ?? false) ? 2f : 1f) * ((def?.IsQuarterDepth ?? false) ? 4f : 1f);
            var botUp = ent.Position.Z - (def.HasValue ? def.Value.YOffset : 0);
            var isTrans = def?.IsTranslucent ?? false;
            var dst = isTrans ? translucentVerts : opaqueVerts;
            var flags = ((def?.IsFullbright ?? false) ? GpuSpriteVertex.FlagFullbright : 0u)
                | (isTrans ? GpuSpriteVertex.FlagTranslucent : 0u);
            dst.AddBillboard(
                (wx, wz),
                botUp,
                botUp + frame.Size.Y * scale,
                frame.Size.X * scale * 0.5f,
                0f,
                0f,
                ctx.CamRightXZ,
                ctx.CamFwdXZ,
                frame.Size.X,
                frame.Size.Y,
                false,
                texId,
                flags);
        }
    }

    private void EmitProjectiles(in SpriteBuildContext ctx, float eyeUp)
    {
        if (snapshot.HasPreTickSnapshot && ctx.InterpAlpha < 0.999f)
        {
            var prevs = snapshot.PreTickProjectiles;

            for (var i = 0; i < prevs.Count; i++)
            {
                var prev = prevs[i];

                if (prev.IsInvisible)
                    continue;

                var pos = snapshot.InterpolateProjectilePosition(in prev, ctx.InterpAlpha);
                EmitSingleProjectile(in ctx, eyeUp, pos, prev.SpellId, prev.FlatIndex, prev.AnimFrame, prev.AnimTimer);
            }

            return;
        }

        var ents = projectileBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Invisible) != 0)
                continue;

            var pos = new Vec3(ent.Position.X, ent.Position.Y, ent.Position.Z);
            EmitSingleProjectile(in ctx, eyeUp, pos, ent.SpellId, ent.FlatIndex, ent.AnimFrame, ent.AnimTimer);
        }
    }

    private void EmitSingleProjectile(
        in SpriteBuildContext ctx, float eyeUp, Vec3 pos, int spellId, int flatIndex, int animFrame, int animTimer)
    {
        if (!IsWithinRange(in ctx, pos.X, pos.Y))
            return;

        var asset = ResolveProjectileAsset(spellId, flatIndex, animTimer);

        if (asset == null || asset.Frames.Count == 0)
            return;

        var frame = asset.GetFrame(animFrame % asset.Frames.Count);
        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var isQuarter = grid.Meta.EffectFlatsQuarterDepth && spellId >= 0 && flatIndex is >= 0 and < 12;
        var scaleMod = spellId < 0 ? 4f : 1f;
        var scaledW = frame.Size.X * scaleMod;
        var scaledH = frame.Size.Y * scaleMod;
        var depthMult = isQuarter ? 4f : 1f;
        var topUp = pos.Z + scaledH;
        var botUp = topUp - scaledH * depthMult;
        var halfW = scaledW * depthMult * 0.5f;
        var drawX = pos.X;
        var drawZ = pos.Y;

        // Perspective-invariant ray pull keeps quarter-depth projectiles above the floor depth plane.
        if (botUp < 0.5f && eyeUp > 2f)
        {
            var k = Math.Clamp((eyeUp - 0.5f) / (eyeUp - botUp), 0.15f, 1f);
            drawX = ctx.CamX + (drawX - ctx.CamX) * k;
            drawZ = ctx.CamZ + (drawZ - ctx.CamZ) * k;
            botUp = eyeUp + (botUp - eyeUp) * k;
            topUp = eyeUp + (topUp - eyeUp) * k;
            halfW *= k;
        }

        opaqueVerts.AddBillboard(
            (drawX, drawZ), botUp, topUp, halfW, 0f, 0f, ctx.CamRightXZ, ctx.CamFwdXZ,
            frame.Size.X, frame.Size.Y, false, texId, GpuSpriteVertex.FlagFullbright);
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

    private static bool IsWithinRange(in SpriteBuildContext ctx, float wx, float wz)
    {
        var dx = wx - ctx.CamX;
        var dz = wz - ctx.CamZ;
        var fwd = dx * ctx.CamFwdXZ.X + dz * ctx.CamFwdXZ.Y;
        return fwd > LevelRasterConstants.SpriteMinDepth && dx * dx + dz * dz <= ctx.MaxDistSq;
    }
}
