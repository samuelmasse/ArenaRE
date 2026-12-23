namespace ArenaRE;

/// <summary>Manages per-column wall depth stamping, screen-space viewport click picking, and temporary wall timers.</summary>
[Level]
public class LevelRenderPicker(LevelVoxelGrid grid, LevelRenderState state)
{
    /// <summary>Hit-tests <paramref name="cursorPos"/> against rendered 3D sprites in front-to-back order.</summary>
    public bool TryPickSpriteAt(Vec2i cursorPos, out Classic3DPickHit hit, int expandPx)
    {
        hit = default;

        if ((uint)cursorPos.X >= LevelRenderConstants.ViewportWidth
            || (uint)cursorPos.Y >= LevelRenderConstants.ViewportHeight)
            return false;

        var hits = state.Picks.SpritePickHits;

        for (var i = state.Picks.SpritePickCount - 1; i >= 0; i--)
        {
            var candidate = hits[i];
            var rect = candidate.ScreenRect;
            var minX = expandPx == 0 ? rect.Min.X + 1 : rect.Min.X - expandPx;
            var maxX = rect.Max.X + expandPx;
            var minY = expandPx == 0 ? rect.Min.Y + 1 : rect.Min.Y - expandPx;
            var maxY = rect.Max.Y + expandPx;

            if (cursorPos.X < minX || cursorPos.X > maxX || cursorPos.Y < minY || cursorPos.Y > maxY)
                continue;

            hit = candidate;
            return true;
        }

        return false;
    }

    /// <summary>Hit-tests <paramref name="cursorPos"/> against rendered 3D wall and door faces in front-to-back order.</summary>
    public bool TryPickWallOrDoorAt(Vec2i cursorPos, out Classic3DPickHit hit)
    {
        hit = default;

        if ((uint)cursorPos.X >= LevelRenderConstants.ViewportWidth
            || (uint)cursorPos.Y >= LevelRenderConstants.ViewportHeight)
            return false;

        var hits = state.Picks.WallPickHits;

        for (var i = state.Picks.WallPickCount - 1; i >= 0; i--)
        {
            var candidate = hits[i];
            var rect = candidate.ScreenRect;

            if (cursorPos.X < rect.Min.X || cursorPos.X > rect.Max.X)
                continue;

            hit = candidate;
            return true;
        }

        return false;
    }

    /// <summary>Returns the projected screen bounding rectangle of a rendered loot pile at <paramref name="tile"/>.</summary>
    public bool TryGetRenderedLootScreenRect(Vec2i tile, out Box2i screenRect)
    {
        var hits = state.Picks.SpritePickHits;

        for (var i = state.Picks.SpritePickCount - 1; i >= 0; i--)
        {
            var candidate = hits[i];

            if (candidate.Kind == Classic3DPickKind.LootPile && candidate.Tile == tile)
            {
                var rect = candidate.ScreenRect;
                var minX = Math.Clamp(rect.Min.X, 0, LevelRenderConstants.ViewportWidth - 1);
                var minY = Math.Clamp(rect.Min.Y, 0, LevelRenderConstants.ViewportHeight - 1);
                var maxX = Math.Clamp(rect.Max.X, 0, LevelRenderConstants.ViewportWidth - 1);
                var maxY = Math.Clamp(rect.Max.Y, 0, LevelRenderConstants.ViewportHeight - 1);
                screenRect = new(new(minX, minY), new(maxX, maxY));
                return true;
            }
        }

        screenRect = default;
        return false;
    }

    /// <summary>Stamps perspective-interpolated depth across opaque wall columns for sprite occlusion testing.</summary>
    public void StampWallDepthBuffer(int x0, int x1, int rawZ0, int rawZ1)
    {
        var spanX = x1 - x0;

        if (spanX <= 0 || rawZ0 <= 0 || rawZ1 <= 0)
            return;

        var startX = Math.Max(0, x0);
        var endX = Math.Min(LevelRenderConstants.ViewportWidth - 1, x1);
        var invZ0 = 1.0f / rawZ0;
        var invZ1 = 1.0f / rawZ1;
        var invSpan = 1.0f / spanX;
        var zBuffer = state.Picks.ZBuffer;

        for (var sx = startX; sx <= endX; sx++)
        {
            var t = (sx - x0) * invSpan;
            var invZ = invZ0 + (invZ1 - invZ0) * t;
            var depth = invZ > 1e-6f ? (int)(1.0f / invZ) : int.MaxValue;

            if (depth < zBuffer[sx])
                zBuffer[sx] = depth;
        }
    }

    /// <summary>Records a rendered wall or door screen-space pick region.</summary>
    public void RecordWallPickHit(
        int col,
        int row,
        short screenX0,
        short screenX1,
        short topY0,
        short topY1,
        short botY0,
        short botY1,
        short rawZ0,
        short rawZ1,
        bool isDoor,
        bool isOpaqueOccluder)
    {
        if (state.Picks.WallPickCount >= LevelRenderConstants.MaxWallPickHits)
            return;

        var wallWord = grid.InBounds(col, row) ? grid.GetWall(col, row) : (ushort)0;

        if ((wallWord >> 12) == 0xA && (wallWord & 0x0100) == 0)
            return;

        var rawMinX = (int)Math.Min(screenX0, screenX1);
        var rawMaxX = (int)Math.Max(screenX0, screenX1);
        var rawMinY = (int)Math.Min(topY0, topY1);
        var rawMaxY = (int)Math.Max(botY0, botY1);

        if (rawMaxX < 0 || rawMinX >= LevelRenderConstants.ViewportWidth)
            return;

        var pickMinX = Math.Clamp(rawMinX, 0, LevelRenderConstants.ViewportWidth - 1);
        var pickMaxX = Math.Clamp(rawMaxX, 0, LevelRenderConstants.ViewportWidth - 1);
        var pickMinY = Math.Clamp(rawMinY, 0, LevelRenderConstants.ViewportHeight - 1);
        var pickMaxY = Math.Clamp(rawMaxY, 0, LevelRenderConstants.ViewportHeight - 1);

        if (pickMinX > pickMaxX || pickMinY > pickMaxY)
            return;

        state.Picks.WallPickHits[state.Picks.WallPickCount++] = new(
            isDoor ? Classic3DPickKind.Door : Classic3DPickKind.Wall,
            -1,
            new(col, row),
            -1,
            new((col << 7) + 64, (row << 7) + 64, 0),
            Math.Min(rawZ0, rawZ1),
            new(new(pickMinX, pickMinY), new(pickMaxX, pickMaxY)),
            isOpaqueOccluder);
    }

    /// <summary>Records a rendered sprite screen-space pick region.</summary>
    public void RecordSpritePickHit(
        Classic3DPickKind kind,
        int bagIndex,
        Vec2i tile,
        int flatIndex,
        Vec3i worldPos,
        int depth,
        in ProjectedSpriteRect rect)
    {
        if (state.Picks.SpritePickCount >= LevelRenderConstants.MaxSpritePickHits)
            return;

        if (rect.DstWidth <= 0 || rect.DstHeight <= 0)
            return;

        var rawMinX = rect.ScreenX;
        var rawMinY = rect.ScreenY;
        var rawMaxX = rect.ScreenX + rect.DstWidth - 1;
        var rawMaxY = rect.ScreenY + rect.DstHeight - 1;

        if (rawMaxX < 0 || rawMinX >= LevelRenderConstants.ViewportWidth)
            return;

        if (rawMaxY < 0 || rawMinY >= LevelRenderConstants.ViewportHeight)
            return;

        state.Picks.SpritePickHits[state.Picks.SpritePickCount++] = new(
            kind,
            bagIndex,
            tile,
            flatIndex,
            worldPos,
            depth,
            new(new(rawMinX, rawMinY), new(rawMaxX, rawMaxY)),
            false);
    }

    /// <summary>Registers a temporary Passwall or Create Wall dissolve animation on tile <c>(tileX, tileY)</c>.</summary>
    public bool AddTempWallAnim(int tileX, int tileY, bool isCreateWall, int durationTicks)
    {
        if (!grid.InBounds(tileX, tileY))
            return false;

        var cellIdx = (tileY << 7) | tileX;
        var savedWord = grid.WallPlane[cellIdx];

        if (savedWord == 0)
            savedWord = 0x0101;

        var clampedTicks = Math.Clamp(durationTicks, 1, LevelRasterConstants.DissolveFrameCount);
        var entry = new TempWallEntry
        {
            Active = true,
            CellIndex = cellIdx,
            IsCreateWall = isCreateWall,
            RemainingTicks = clampedTicks,
            ShadeStep = isCreateWall ? LevelRenderConstants.TempWallMaxFadeStep : 0,
            SavedWallWord = savedWord,
        };
        var tempWalls = state.TempWalls.TempWalls;

        for (var i = 0; i < LevelRenderConstants.MaxTempWallAnims; i++)
        {
            if (tempWalls[i].Active && tempWalls[i].CellIndex == cellIdx)
            {
                tempWalls[i] = entry;
                return true;
            }
        }

        for (var i = 0; i < LevelRenderConstants.MaxTempWallAnims; i++)
        {
            if (!tempWalls[i].Active)
            {
                tempWalls[i] = entry;
                state.TempWalls.ActiveTempWallCount++;
                return true;
            }
        }

        return false;
    }

    /// <summary>Clears all active temporary Passwall and Create Wall dissolve animations.</summary>
    public void ClearTempWallAnims()
    {
        state.TempWalls.TempWalls.AsSpan().Clear();
        state.TempWalls.ActiveTempWallCount = 0;
    }

    /// <summary>Finds the active temporary wall dissolve slot occupying <paramref name="cellIdx"/>, or -1 if none.</summary>
    public int FindTempWallSlot(int cellIdx)
    {
        if (state.TempWalls.ActiveTempWallCount <= 0)
            return -1;

        var tempWalls = state.TempWalls.TempWalls;

        for (var i = 0; i < LevelRenderConstants.MaxTempWallAnims; i++)
        {
            if (tempWalls[i].Active && tempWalls[i].CellIndex == cellIdx)
                return i;
        }

        return -1;
    }

    /// <summary>Resets the per-frame temporary wall step guard before rendering a new 3D frame.</summary>
    public void BeginTempWallFrame()
    {
        state.TempWalls.SteppedThisFrame = false;
        state.TempWalls.HasPendingTempWallShade = false;
    }

    /// <summary>Advances a drawn temporary wall's fade step at most once per rendered 3D frame.</summary>
    public void StepTempWallDrawn(int slotIndex)
    {
        if ((uint)slotIndex >= 16u)
            return;

        ref var entry = ref state.TempWalls.TempWalls[slotIndex];

        if (!entry.Active)
            return;

        if (!state.TempWalls.SteppedThisFrame)
        {
            if (entry.IsCreateWall)
                entry.ShadeStep = Math.Max(0, entry.ShadeStep - 1);
            else entry.ShadeStep = Math.Min(LevelRenderConstants.TempWallMaxFadeStep, entry.ShadeStep + 1);

            entry.RemainingTicks = entry.IsCreateWall
                ? entry.ShadeStep
                : Math.Max(0, LevelRenderConstants.TempWallMaxFadeStep - entry.ShadeStep);
            state.TempWalls.SteppedThisFrame = true;
        }

        state.TempWalls.HasPendingTempWallShade = true;
        state.TempWalls.PendingTempWallShade = entry.ShadeStep;
    }

    /// <summary>Finalizes completed Passwall and Create Wall transitions at frame end.</summary>
    public void UpdateTempWallsFrame()
    {
        if (state.TempWalls.ActiveTempWallCount <= 0)
            return;

        var tempWalls = state.TempWalls.TempWalls;

        for (var i = 0; i < LevelRenderConstants.MaxTempWallAnims; i++)
        {
            ref var entry = ref tempWalls[i];

            if (!entry.Active)
                continue;

            if (!entry.IsCreateWall && entry.ShadeStep >= LevelRenderConstants.TempWallMaxFadeStep)
            {
                grid.SetWall(entry.CellIndex & 0x7F, entry.CellIndex >> 7, 0);
                entry.Active = false;
                state.TempWalls.ActiveTempWallCount--;
            }
            else if (entry.IsCreateWall && entry.ShadeStep <= 0)
            {
                entry.Active = false;
                state.TempWalls.ActiveTempWallCount--;
            }
        }
    }

    /// <summary>Retained for compatibility; temporary walls now step once per rendered frame when drawn.</summary>
    public void AdvanceOneEffectTick()
    {
    }
}
