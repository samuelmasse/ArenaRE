namespace ArenaRE;

/// <summary>3D DDA and billboard projection picker for Modern widescreen clicks outside the classic 0..319 columns.</summary>
public static class LevelModernPicker
{
    private const float HeadingToRadians = (float)(2.0 * Math.PI / 512.0);
    private const float HalfClassicWidth = ClassicFramebuffer.Width * 0.5f;
    private const float HorizonCenterY = LevelRenderConstants.ViewportHeight * 0.5f;
    private const float DefaultActorHalfW = 24f;
    private const float DefaultActorHeight = 64f;

    /// <summary>Casts a widescreen ray through <paramref name="clickPos"/> to pick the nearest visible wall or door tile.</summary>
    public static bool TryPickWallOrDoorAt(
        LevelVoxelGrid grid,
        LevelPlayerMotor motor,
        Vec2i clickPos,
        int detailRings,
        out Classic3DPickHit hit)
    {
        hit = default;

        if ((uint)clickPos.Y >= LevelRenderConstants.ViewportHeight)
            return false;

        var cam = motor.CameraPosition;
        var headingRad = (motor.Heading & 0x01FF) * HeadingToRadians;
        var sinH = MathF.Sin(headingRad);
        var cosH = MathF.Cos(headingRad);
        var tanX = (clickPos.X - HalfClassicWidth) / LevelRenderConstants.ProjScaleX;
        var rx = sinH + tanX * cosH;
        var rz = cosH - tanX * sinH;
        var maxDepth = Math.Clamp(detailRings, LevelRenderConstants.MinDetailRings, LevelRenderConstants.MaxDetailRings)
            * (float)LevelVoxelGrid.TileUnits;

        if (!TryCastGridRay(
            grid, cam.X, cam.Y, rx, rz, maxDepth, true, out var col, out var row, out var depth, out var wallWord))
            return false;

        var isDoor = (wallWord >> 12) == 0xB;
        hit = new(
            isDoor ? Classic3DPickKind.Door : Classic3DPickKind.Wall, -1, new(col, row), -1,
            new((col << 7) + 64, (row << 7) + 64, 0), (int)MathF.Round(depth), new(clickPos, clickPos), !isDoor);
        return true;
    }

    /// <summary>Hit-tests <paramref name="clickPos"/> against actors, loot piles, and static flats in widescreen 3D space.</summary>
    public static bool TryPickSpriteAt(
        LevelVoxelGrid grid,
        LevelPlayerMotor motor,
        LevelTextureBank textures,
        LevelActorBag actorBag,
        LevelLootBag lootBag,
        LevelFlatBag flatBag,
        Vec2i clickPos,
        int detailRings,
        int expandPx,
        out Classic3DPickHit hit)
    {
        hit = default;

        if ((uint)clickPos.Y >= LevelRenderConstants.ViewportHeight)
            return false;

        var cam = motor.CameraPosition;
        var headingRad = (motor.Heading & 0x01FF) * HeadingToRadians;
        var sinH = MathF.Sin(headingRad);
        var cosH = MathF.Cos(headingRad);
        var tanX = (clickPos.X - HalfClassicWidth) / LevelRenderConstants.ProjScaleX;
        var rx = sinH + tanX * cosH;
        var rz = cosH - tanX * sinH;
        var maxDepth = Math.Clamp(detailRings, LevelRenderConstants.MinDetailRings, LevelRenderConstants.MaxDetailRings)
            * (float)LevelVoxelGrid.TileUnits;
        var wallLimit = TryCastGridRay(grid, cam.X, cam.Y, rx, rz, maxDepth, stopOnDoors: false, out _, out _, out var wallDepth, out _)
            ? wallDepth + 32f
            : maxDepth;

        var ctx = new PickRayContext(
            new(cam.X, cam.Y), motor.Position.Z, new(sinH, cosH), Math.Max(64, grid.Meta.CeilingHeight), wallLimit, clickPos, expandPx);
        var bestDepth = float.MaxValue;
        var found = false;

        PickActors(actorBag, in ctx, ref bestDepth, ref hit, ref found);
        PickLoot(grid, textures, lootBag, in ctx, ref bestDepth, ref hit, ref found);
        PickFlats(grid, textures, flatBag, in ctx, ref bestDepth, ref hit, ref found);
        return found;
    }

    private static void PickActors(
        LevelActorBag actorBag,
        in PickRayContext ctx,
        ref float bestDepth,
        ref Classic3DPickHit bestHit,
        ref bool found)
    {
        var ents = actorBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            var isDead = (ent.Flags & LevelEntFlags.Dead) != 0 || ent.Hp <= 0;
            var botUp = isDead ? -ent.Position.Z : (ent.Kind == LevelEntKind.Townsfolk ? ent.Position.Z : -ent.Position.Z);
            var height = isDead ? 28f : DefaultActorHeight;
            var halfW = isDead ? 28f : DefaultActorHalfW;

            if (!TryMatchBillboard(
                in ctx, ent.Position.X, ent.Position.Y, botUp, botUp + height, halfW, bestDepth, out var depth, out var rect))
                continue;

            bestDepth = depth;
            found = true;
            bestHit = new(
                Classic3DPickKind.Actor, i, new(ent.Position.X >> 7, ent.Position.Y >> 7), -1,
                ent.Position, (int)MathF.Round(depth), rect, false);
        }
    }

    private static void PickLoot(
        LevelVoxelGrid grid,
        LevelTextureBank textures,
        LevelLootBag lootBag,
        in PickRayContext ctx,
        ref float bestDepth,
        ref Classic3DPickHit bestHit,
        ref bool found)
    {
        var ents = lootBag.Ents;
        var infFlats = grid.Meta.Inf?.Flats;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            var asset = textures.GetFlatSprite(ent.FlatIndex) ?? textures.GetCorpseFlatSprite();
            InfFlatEntry? def = infFlats != null && (uint)ent.FlatIndex < (uint)infFlats.Count ? infFlats[ent.FlatIndex] : null;
            var scale = ((def?.IsDoubleScale ?? false) ? 2f : 1f) * ((def?.IsQuarterDepth ?? false) ? 4f : 1f);
            var w = asset != null && asset.Frames.Count > 0 ? asset.Frames[0].Size.X * scale : 32f;
            var h = asset != null && asset.Frames.Count > 0 ? asset.Frames[0].Size.Y * scale : 24f;
            var botUp = ent.Position.Z - (def.HasValue ? def.Value.YOffset : 0);

            if (!TryMatchBillboard(
                in ctx, ent.Position.X, ent.Position.Y, botUp, botUp + h, w * 0.5f, bestDepth, out var depth, out var rect))
                continue;

            bestDepth = depth;
            found = true;
            bestHit = new(
                Classic3DPickKind.LootPile, i, new(ent.Position.X >> 7, ent.Position.Y >> 7), ent.FlatIndex,
                ent.Position, (int)MathF.Round(depth), rect, false);
        }
    }

    private static void PickFlats(
        LevelVoxelGrid grid,
        LevelTextureBank textures,
        LevelFlatBag flatBag,
        in PickRayContext ctx,
        ref float bestDepth,
        ref Classic3DPickHit bestHit,
        ref bool found)
    {
        var ents = flatBag.Ents;
        var infFlats = grid.Meta.Inf?.Flats;

        if (infFlats == null)
            return;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.EffectFlat) != 0)
                continue;

            var col = ent.Position.X >> 7;
            var row = ent.Position.Y >> 7;

            if (!grid.InBounds(col, row))
                continue;

            var flatIdx = ent.FlatIndex;
            var wallWord = grid.WallPlane[(row << 7) | col];

            if ((wallWord >> 12) == 0x8 && (wallWord & 0x0200) == 0)
                flatIdx = wallWord & 0xFF;

            if ((uint)flatIdx >= (uint)infFlats.Count)
                continue;

            var asset = textures.GetFlatSprite(flatIdx);

            if (asset == null || asset.Frames.Count == 0)
                continue;

            var def = infFlats[flatIdx];
            var frame = asset.Frames[0];
            var scale = (def.IsDoubleScale ? 2f : 1f) * (def.IsQuarterDepth ? 4f : 1f);
            var botUp = ent.Position.Z - def.YOffset + (def.IsHanging ? ctx.CeilH : 0);
            var wx = (col << 7) + 64f;
            var wz = (row << 7) + 64f;
            var topUp = botUp + frame.Size.Y * scale;

            if (!TryMatchBillboard(in ctx, wx, wz, botUp, topUp, frame.Size.X * scale * 0.5f, bestDepth, out var depth, out var rect))
                continue;

            bestDepth = depth;
            found = true;
            bestHit = new(
                Classic3DPickKind.StaticFlat, i, new(col, row), flatIdx,
                new((col << 7) + 64, (row << 7) + 64, ent.Position.Z), (int)MathF.Round(depth), rect, false);
        }
    }

    private static bool TryMatchBillboard(
        in PickRayContext ctx,
        float wx,
        float wz,
        float botUp,
        float topUp,
        float halfW,
        float bestDepth,
        out float depth,
        out Box2i rect)
    {
        depth = 0f;
        rect = default;
        var dx = wx - ctx.CamXZ.X;
        var dz = wz - ctx.CamXZ.Y;
        var fwd = dx * ctx.HeadingSC.X + dz * ctx.HeadingSC.Y;

        if (fwd <= LevelRasterConstants.SpriteMinDepth || fwd >= bestDepth || fwd > ctx.MaxWallDepth)
            return false;

        var right = dx * ctx.HeadingSC.Y - dz * ctx.HeadingSC.X;
        var invFwd = LevelRenderConstants.ProjScaleX / fwd;
        var centerX = HalfClassicWidth + right * invFwd;
        var projHalfW = halfW * invFwd;
        var minX = (int)MathF.Floor(centerX - projHalfW);
        var maxX = (int)MathF.Ceiling(centerX + projHalfW);
        var minY = (int)MathF.Floor(HorizonCenterY - (topUp - ctx.EyeUp) * invFwd);
        var maxY = (int)MathF.Ceiling(HorizonCenterY - (botUp - ctx.EyeUp) * invFwd);
        var exp = ctx.ExpandPx;

        if (ctx.ClickPos.X < minX - exp || ctx.ClickPos.X > maxX + exp
            || ctx.ClickPos.Y < minY - exp || ctx.ClickPos.Y > maxY + exp)
            return false;

        depth = fwd;
        rect = new(new(minX, minY), new(maxX, maxY));
        return true;
    }

    private static bool TryCastGridRay(
        LevelVoxelGrid grid,
        float camX,
        float camZ,
        float rx,
        float rz,
        float maxDepth,
        bool stopOnDoors,
        out int hitCol,
        out int hitRow,
        out float hitDepth,
        out ushort hitWall)
    {
        hitCol = 0;
        hitRow = 0;
        hitDepth = maxDepth;
        hitWall = 0;

        var col = (int)MathF.Floor(camX / LevelVoxelGrid.TileUnits);
        var row = (int)MathF.Floor(camZ / LevelVoxelGrid.TileUnits);
        var stepX = rx >= 0f ? 1 : -1;
        var stepZ = rz >= 0f ? 1 : -1;
        var absRx = MathF.Abs(rx);
        var absRz = MathF.Abs(rz);
        var tDeltaX = absRx > 1e-6f ? LevelVoxelGrid.TileUnits / absRx : float.PositiveInfinity;
        var tDeltaZ = absRz > 1e-6f ? LevelVoxelGrid.TileUnits / absRz : float.PositiveInfinity;
        var nextBorderX = (col + (stepX > 0 ? 1 : 0)) * (float)LevelVoxelGrid.TileUnits;
        var nextBorderZ = (row + (stepZ > 0 ? 1 : 0)) * (float)LevelVoxelGrid.TileUnits;
        var tMaxX = absRx > 1e-6f ? (nextBorderX - camX) / rx : float.PositiveInfinity;
        var tMaxZ = absRz > 1e-6f ? (nextBorderZ - camZ) / rz : float.PositiveInfinity;
        var t = 0f;

        for (var step = 0; step < 96 && t <= maxDepth; step++)
        {
            if (tMaxX < tMaxZ)
            {
                t = tMaxX;
                tMaxX += tDeltaX;
                col += stepX;
            }
            else
            {
                t = tMaxZ;
                tMaxZ += tDeltaZ;
                row += stepZ;
            }

            if (t > maxDepth || !grid.InBounds(col, row))
                return false;

            var wallWord = grid.GetWall(col, row);

            if (wallWord == 0)
                continue;

            var kind = wallWord >> 12;

            if (kind == 0x8)
                continue;

            if (kind == 0xA && (wallWord & 0x0100) == 0)
                continue;

            if (!stopOnDoors && (kind is 0x9 or 0xB))
                continue;

            hitCol = col;
            hitRow = row;
            hitDepth = t;
            hitWall = wallWord;
            return true;
        }

        return false;
    }

    private readonly record struct PickRayContext(
        Vec2 CamXZ,
        float EyeUp,
        Vec2 HeadingSC,
        int CeilH,
        float MaxWallDepth,
        Vec2i ClickPos,
        int ExpandPx);
}
