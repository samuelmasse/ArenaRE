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
    LevelVulkanAssets assets,
    LevelRenderSnapshot snapshot,
    LevelVulkanActorSpriteEmitter actorEmitter,
    LevelVulkanProjectileSpriteEmitter projectileEmitter)
{
    private const float CellOverlayDepthStep = 0.25f;

    private readonly record struct EffectFlatDrawEntry(
        Vec3i Position, int FlatIndex, int AnimFrame, int DrawOrder, int SeqOrder);

    private readonly GpuSpriteVertexBuffer opaqueVerts = new();
    private readonly GpuSpriteVertexBuffer translucentVerts = new();
    private readonly bool[] cellHasFlatEnt = new bool[LevelVoxelGrid.GridCells];
    private readonly Dictionary<int, float> cellOverlayMinZ = [];
    private readonly List<EffectFlatDrawEntry> classicEffectScratch = [];

    /// <summary>Gets whether live creatures are suppressed on the current Classic render pass.</summary>
    public bool SuppressLiveCreatures => config.SuppressLiveCreatures;

    /// <summary>Gets the opaque 3D sprite vertices generated for the current frame.</summary>
    public ReadOnlySpan<GpuSpriteVertex> OpaqueVertices => opaqueVerts.Span;

    /// <summary>Gets the alpha-blended translucent 3D sprite vertices generated for the current frame.</summary>
    public ReadOnlySpan<GpuSpriteVertex> TranslucentVertices => translucentVerts.Span;

    /// <summary>Gets live flat Ents for pre-tick snapshot staging.</summary>
    public ReadOnlySpan<EntMutIdx> LiveFlats => flatBag.Ents;

    /// <summary>Gets live loot Ents for pre-tick snapshot staging.</summary>
    public ReadOnlySpan<EntMutIdx> LiveLoot => lootBag.Ents;

    /// <summary>Gets the live animated flat tick counter matching Classic <c>DrawMapFlatSprite</c>.</summary>
    public uint LiveAnimTick => config.Options.DosFrameCounter >= 0 ? (uint)config.Options.DosFrameCounter : session.Clock.PitTicks;

    /// <summary>Rebuilds all visible 3D world sprite billboards around <paramref name="camera"/>.</summary>
    public void Build(
        in InterpolatedCameraPose camera,
        float maxDrawDist,
        float interpAlpha,
        bool isModernUiActive,
        bool allowClassicHorizontalCull)
    {
        opaqueVerts.Clear();
        translucentVerts.Clear();
        cellHasFlatEnt.AsSpan().Clear();
        cellOverlayMinZ.Clear();
        classicEffectScratch.Clear();

        var s = MathF.Sin(camera.HeadingRad);
        var c = MathF.Cos(camera.HeadingRad);
        var sp = MathF.Sin(camera.PitchRad);
        var cp = MathF.Cos(camera.PitchRad);
        var drawRings = Math.Clamp(
            (int)MathF.Round(maxDrawDist / LevelVoxelGrid.TileUnits),
            LevelRenderConstants.MinDetailRings,
            LevelRenderConstants.MaxDetailRings);
        var spriteDrawRings = !isModernUiActive && camera.EyeUp < 0f ? Math.Max(1, drawRings >> 1) : drawRings;
        var animTick = snapshot.ShouldUseSnapshotVoxels(interpAlpha) ? snapshot.ActiveAnimTick : LiveAnimTick;
        var useClassicProj = !isModernUiActive && interpAlpha <= 0f && MathF.Abs(sp) <= 0.0001f;
        var ctx = new SpriteBuildContext(
            camera,
            (c, -s),
            (s, c),
            ((int)MathF.Floor(camera.CamX / LevelVoxelGrid.TileUnits), (int)MathF.Floor(camera.CamZ / LevelVoxelGrid.TileUnits)),
            (sp, cp),
            (Math.Max(64, grid.Meta.CeilingHeight), spriteDrawRings),
            interpAlpha,
            SpriteBuildContext.PackTickAndFlags(animTick, useClassicProj, allowClassicHorizontalCull));

        var wallPlane = snapshot.ResolveWallPlane(interpAlpha);

        if (useClassicProj)
            projectileEmitter.EmitPreLaunchProjectiles(opaqueVerts, in ctx, cellOverlayMinZ);

        actorEmitter.EmitActors(opaqueVerts, translucentVerts, grid, wallPlane, in ctx, cellOverlayMinZ);
        EmitFlats(in ctx);
        EmitPerchedAndWallPlaneFlats(in ctx);
        EmitLoot(in ctx);
        projectileEmitter.EmitProjectiles(opaqueVerts, in ctx, cellOverlayMinZ);
    }

    private void EmitFlats(in SpriteBuildContext ctx)
    {
        var wallPlane = snapshot.ResolveWallPlane(ctx.InterpAlpha);

        if (snapshot.ShouldUseSnapshotVoxels(ctx.InterpAlpha))
        {
            var prevs = snapshot.PreTickFlats;

            for (var i = 0; i < prevs.Count; i++)
            {
                var prev = prevs[i];
                EmitSingleFlat(in ctx, wallPlane, prev.Position, prev.FlatIndex, prev.AnimFrame, prev.Flags, prev.EffectOwnerSlot, i);
            }

            FlushClassicEffectFlats(in ctx, wallPlane);
            return;
        }

        var ents = flatBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive)
            {
                var ownerSlot = ent.HasEffectOwnerSlot ? ent.EffectOwnerSlot : -1;
                EmitSingleFlat(in ctx, wallPlane, ent.Position, ent.FlatIndex, ent.AnimFrame, ent.Flags, ownerSlot, i);
            }
        }

        FlushClassicEffectFlats(in ctx, wallPlane);
    }

    private void EmitSingleFlat(
        in SpriteBuildContext ctx,
        ReadOnlySpan<ushort> wallPlane,
        Vec3i position,
        int flatIdx,
        int animFrame,
        LevelEntFlags flags,
        int effectOwnerSlot,
        int seqOrder)
    {
        if ((flags & LevelEntFlags.EffectFlat) != 0)
        {
            if (ctx.UseClassicProjection)
            {
                var drawOrder = effectOwnerSlot >= 0 ? 100 + (effectOwnerSlot + 1) * 2 + 1 : 200;
                classicEffectScratch.Add(new(position, flatIdx, animFrame, drawOrder, seqOrder));
                return;
            }

            EmitEffectFlat(in ctx, wallPlane, position, flatIdx, animFrame, float.PositiveInfinity, out _);
            return;
        }

        var col = position.X >> 7;
        var row = position.Y >> 7;

        if (!grid.InBounds(col, row))
            return;

        var cellIdx = (row << 7) | col;
        cellHasFlatEnt[cellIdx] = true;
        var wallWord = wallPlane[cellIdx];

        if ((wallWord >> 12) == 0x8)
        {
            if (LevelVulkanSpriteDepthHelper.IsWallFlatOccludedByNeighbors(grid, wallPlane, in ctx, col, row))
                return;

            if ((wallWord & 0x0200) == 0)
                flatIdx = wallWord & 0xFF;
        }

        EmitMapFlat(in ctx, wallPlane, col, row, flatIdx, position.Z);
    }

    private void EmitPerchedAndWallPlaneFlats(in SpriteBuildContext ctx)
    {
        var mapW = Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim);
        var mapD = Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim);
        var minCol = Math.Max(0, ctx.PlayerTile.X - ctx.DrawRings);
        var maxCol = Math.Min(mapW - 1, ctx.PlayerTile.X + ctx.DrawRings);
        var minRow = Math.Max(0, ctx.PlayerTile.Y - ctx.DrawRings);
        var maxRow = Math.Min(mapD - 1, ctx.PlayerTile.Y + ctx.DrawRings);
        var floorPlane = snapshot.ResolveFloorPlane(ctx.InterpAlpha);
        var wallPlane = snapshot.ResolveWallPlane(ctx.InterpAlpha);

        for (var row = minRow; row <= maxRow; row++)
        {
            var rowBase = row << 7;

            for (var col = minCol; col <= maxCol; col++)
            {
                var cellIdx = rowBase | col;

                if (cellHasFlatEnt[cellIdx])
                    continue;

                var floorLow = floorPlane[cellIdx] & 0xFF;
                var wallWord = wallPlane[cellIdx];

                if (floorLow != 0)
                {
                    var elevation = 0;
                    var flatIdx = floorLow;

                    if ((wallWord & 0x8000) == 0 && wallWord != 0)
                    {
                        elevation = (wallWord & 0xFF) != (wallWord >> 8) ? grid.GetWallTopHeight(wallWord) : ctx.CeilH;
                        flatIdx = Math.Max(0, flatIdx - 1);
                    }

                    EmitMapFlat(in ctx, wallPlane, col, row, flatIdx, elevation);
                }

                if ((wallWord >> 12) == 0x8
                    && (wallWord & 0x0200) == 0
                    && !LevelVulkanSpriteDepthHelper.IsWallFlatOccludedByNeighbors(grid, wallPlane, in ctx, col, row))
                {
                    EmitMapFlat(in ctx, wallPlane, col, row, wallWord & 0xFF, 0);
                }
            }
        }
    }

    private void EmitMapFlat(in SpriteBuildContext ctx, ReadOnlySpan<ushort> wallPlane, int col, int row, int flatIdx, int baseUp)
    {
        var infFlats = grid.Meta.Inf?.Flats;

        if (infFlats == null || (uint)flatIdx >= (uint)infFlats.Count)
            return;

        var wx = (col << 7) + 64;
        var wz = (row << 7) + 64;

        if (ctx.UseClassicProjection ? !ctx.IsWithinDrawRings(wx, wz) : !ctx.IsWithinRange(wx, wz))
            return;

        var asset = textures.GetFlatSprite(flatIdx);

        if (asset == null || asset.Frames.Count == 0)
            return;

        var def = infFlats[flatIdx];
        var frameIdx = asset.Frames.Count > 1 ? (int)((ctx.AnimTick & 0xFFu) % (uint)asset.Frames.Count) : 0;
        var frame = asset.Frames[frameIdx];
        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var dst = def.IsTranslucent ? translucentVerts : opaqueVerts;
        var flags = (def.IsFullbright ? GpuSpriteVertex.FlagFullbright : 0u)
            | (def.IsTranslucent ? GpuSpriteVertex.FlagTranslucent : 0u);

        if (ctx.UseClassicProjection)
        {
            var yDelta = def.YOffset + (def.IsHanging ? -ctx.CeilH : 0);
            var cornerPull = ctx.AllowClassicHorizontalCull
                ? LevelVulkanSpriteDepthHelper.ComputeCardinalFlatCornerPull(grid, wallPlane, in ctx, col, row, wx, wz)
                : 0f;
            var allowRadialPush = LevelVulkanSpriteDepthHelper.HasNearbyOccludingWallForWideFlat(grid, wallPlane, in ctx, col, row);
            LevelVulkanClassicSpriteProjection.TryEmitFlat(
                dst, snapshot, in ctx, wx, wz, -baseUp + yDelta + (int)ctx.EyeUp,
                frame.Size.X, frame.Size.Y, def.IsQuarterDepth, def.IsDoubleScale, asset.IsPackedDfa,
                true, allowRadialPush, LevelRasterConstants.ViewportHeight - 2, cornerPull, texId, flags);
            return;
        }

        var scale = (def.IsDoubleScale ? 2f : 1f) * (def.IsQuarterDepth ? 4f : 1f);
        var botUp = (float)(baseUp - def.YOffset + (def.IsHanging ? ctx.CeilH : 0));
        dst.AddBillboard(
            (wx, wz), botUp, botUp + frame.Size.Y * scale, frame.Size.X * scale * 0.5f, 0f, 0f,
            ctx.CamRightXZ, ctx.CamFwdXZ, frame.Size.X, frame.Size.Y, false, texId, flags);
    }

    private void FlushClassicEffectFlats(in SpriteBuildContext ctx, ReadOnlySpan<ushort> wallPlane)
    {
        if (classicEffectScratch.Count == 0)
            return;

        classicEffectScratch.Sort(static (a, b) =>
        {
            var cmp = a.DrawOrder.CompareTo(b.DrawOrder);
            return cmp != 0 ? cmp : a.SeqOrder.CompareTo(b.SeqOrder);
        });

        for (var i = 0; i < classicEffectScratch.Count; i++)
        {
            var entry = classicEffectScratch[i];
            var cellIdx = ((entry.Position.Y >> 7) << 7) | (entry.Position.X >> 7);
            var hasPrev = cellOverlayMinZ.TryGetValue(cellIdx, out var prevMinZ);
            var maxDepthZ = hasPrev ? prevMinZ - CellOverlayDepthStep : float.PositiveInfinity;

            if (EmitEffectFlat(in ctx, wallPlane, entry.Position, entry.FlatIndex, entry.AnimFrame, maxDepthZ, out var emittedZ))
                cellOverlayMinZ[cellIdx] = hasPrev ? MathF.Min(prevMinZ, emittedZ) : emittedZ;
        }
    }

    private bool EmitEffectFlat(
        in SpriteBuildContext ctx, ReadOnlySpan<ushort> wallPlane, Vec3i position, int flatIndex,
        int animFrame, float maxDepthZ, out float emittedZ)
    {
        emittedZ = 0f;
        var asset = textures.GetEffectFlatSprite(flatIndex);

        if (asset == null || asset.Frames.Count == 0 || (uint)animFrame >= (uint)asset.Frames.Count)
            return false;

        if (ctx.UseClassicProjection ? !ctx.IsWithinDrawRings(position.X, position.Y) : !ctx.IsWithinRange(position.X, position.Y))
            return false;

        var frame = asset.Frames[animFrame];
        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var flags = flatIndex is 0x18 or 0x19 or 0x1A ? 0u : GpuSpriteVertex.FlagFullbright;
        var wallPull = LevelVulkanSpriteDepthHelper.ComputeWallImpactDepthPull(
            grid, wallPlane, in ctx, position.X, position.Y, out var wallPullScale);

        if (ctx.UseClassicProjection)
        {
            var liftAboveFloor = !LevelVulkanSpriteDepthHelper.IsInsideFenceCell(grid, wallPlane, position.X, position.Y);
            return LevelVulkanClassicSpriteProjection.TryEmitFramed(
                opaqueVerts, snapshot, in ctx, position.X, position.Y, 0, -position.Z + (int)ctx.EyeUp,
                frame.Size.X, frame.Size.Y, false, 0, false, LevelRasterConstants.DefaultActorHeightScale,
                false, wallPull, liftAboveFloor, new(int.MinValue, int.MaxValue), maxDepthZ, texId, flags, out emittedZ);
        }

        var drawX = ctx.CamXZ.X + (position.X - ctx.CamXZ.X) * wallPullScale;
        var drawZ = ctx.CamXZ.Y + (position.Y - ctx.CamXZ.Y) * wallPullScale;
        var botUp = ctx.EyeUp + (position.Z - ctx.EyeUp) * wallPullScale;
        var topUp = ctx.EyeUp + (position.Z + frame.Size.Y - ctx.EyeUp) * wallPullScale;
        var halfW = frame.Size.X * 0.5f * wallPullScale;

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
            (drawX, drawZ), botUp, topUp, halfW, 0f, 0f,
            ctx.CamRightXZ, ctx.CamFwdXZ, frame.Size.X, frame.Size.Y, false, texId, flags);
        return true;
    }

    private void EmitLoot(in SpriteBuildContext ctx)
    {
        var infFlats = grid.Meta.Inf?.Flats;

        if (snapshot.ShouldUseSnapshotVoxels(ctx.InterpAlpha))
        {
            var prevs = snapshot.PreTickLoot;

            for (var i = 0; i < prevs.Count; i++)
                EmitSingleLoot(in ctx, infFlats, prevs[i].Position, prevs[i].FlatIndex);

            return;
        }

        var ents = lootBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive)
                EmitSingleLoot(in ctx, infFlats, ent.Position, ent.FlatIndex);
        }
    }

    private void EmitSingleLoot(in SpriteBuildContext ctx, IReadOnlyList<InfFlatEntry>? infFlats, Vec3i position, int flatIndex)
    {
        if (ctx.UseClassicProjection ? !ctx.IsWithinDrawRings(position.X, position.Y) : !ctx.IsWithinRange(position.X, position.Y))
            return;

        var asset = textures.GetFlatSprite(flatIndex) ?? textures.GetCorpseFlatSprite();

        if (asset == null || asset.Frames.Count == 0)
            return;

        InfFlatEntry? def = infFlats != null && (uint)flatIndex < (uint)infFlats.Count ? infFlats[flatIndex] : null;
        var frameIdx = asset.Frames.Count > 1 ? (int)((session.Clock.PitTicks >> 1) % asset.Frames.Count) : 0;
        var frame = asset.Frames[frameIdx];
        var texId = assets.GetOrUploadRawSprite(frame.Pixels, frame.Size.X, frame.Size.Y);
        var isTrans = def?.IsTranslucent ?? false;
        var dst = isTrans ? translucentVerts : opaqueVerts;
        var flags = ((def?.IsFullbright ?? false) ? GpuSpriteVertex.FlagFullbright : 0u)
            | (isTrans ? GpuSpriteVertex.FlagTranslucent : 0u);

        if (ctx.UseClassicProjection)
        {
            var yDelta = def.HasValue ? (int)def.Value.YOffset : 0;
            LevelVulkanClassicSpriteProjection.TryEmitFlat(
                dst, snapshot, in ctx, position.X, position.Y, -position.Z + yDelta + (int)ctx.EyeUp,
                frame.Size.X, frame.Size.Y, def?.IsQuarterDepth ?? false, def?.IsDoubleScale ?? false, asset.IsPackedDfa,
                false, true, LevelRasterConstants.ViewportHeight - 2, 0f, texId, flags);
            return;
        }

        var scale = ((def?.IsDoubleScale ?? false) ? 2f : 1f) * ((def?.IsQuarterDepth ?? false) ? 4f : 1f);
        var botUp = (float)(position.Z - (def.HasValue ? def.Value.YOffset : 0));
        dst.AddBillboard(
            (position.X, position.Y), botUp, botUp + frame.Size.Y * scale, frame.Size.X * scale * 0.5f, 0f, 0f,
            ctx.CamRightXZ, ctx.CamFwdXZ, frame.Size.X, frame.Size.Y, false, texId, flags);
    }
}
