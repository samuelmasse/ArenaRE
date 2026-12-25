namespace ArenaRE;

/// <summary>Builds rotated per-scanline floor and ceiling UV span tables for classic horizontal plane rendering.</summary>
[Level]
public class LevelRenderRowTableBuilder(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelClassicRasterizer rasterizer,
    LevelRenderState state)
{
    /// <summary>Computes active floor and indoor ceiling row UV span tables for the current frame pose.</summary>
    public void BuildRowTables()
    {
        var rowEyeHeight = motor.ResolveRowTableEyeHeight(state.Frame.Pose.EyeHeight);

        if (rowEyeHeight <= 0)
            return;

        var floorLimit = (LevelRenderConstants.ViewportHeight - 1) - state.Frame.Pose.HorizonY + 2;
        state.Rows.ActiveFloorRowCount = Math.Clamp(floorLimit - 2, 0, state.Rows.FloorRowTable.Length);
        var floorNumerator = (uint)rowEyeHeight * (uint)LevelRenderConstants.ProjScaleY;
        FillRowTableEntries(state.Rows.FloorRowTable, floorNumerator, state.Rows.ActiveFloorRowCount);

        if ((uint)state.Rows.ActiveFloorRowCount < (uint)state.Rows.FloorRowTable.Length)
        {
            var (leftU, leftV, rightU, rightV) = grid.Meta.AreaKind is ArenaAreaKind.Interior
                or ArenaAreaKind.Dungeon
                or ArenaAreaKind.StartDungeon
                ? session.State.Carryover.Render.UnpopulatedFloorRowSpan
                : default;
            state.Rows.FloorRowTable[state.Rows.ActiveFloorRowCount] = new(leftU, leftV, rightU, rightV);
        }

        if (!grid.Meta.HasCeiling)
        {
            state.TexCache.LastCeilingPlaneHeight = 0;
            return;
        }

        var rowCeilHeight = ResolveRowCeilingHeight();
        state.TexCache.LastCeilingPlaneHeight = (short)rowCeilHeight;
        var ceilDelta = (ushort)(rowCeilHeight - rowEyeHeight);

        if (rowEyeHeight == (rowCeilHeight >> 1))
        {
            state.Rows.FloorRowTable.AsSpan().CopyTo(state.Rows.CeilRowTable);
            state.Rows.ActiveCeilRowCount = state.Rows.ActiveFloorRowCount;
            return;
        }

        var ceilLimit = (LevelRenderConstants.ViewportHeight - 1) - state.Frame.Pose.HorizonY + 3;

        if (ceilLimit > 0x0064)
            ceilLimit = 0x0066;

        state.Rows.ActiveCeilRowCount = Math.Clamp(ceilLimit - 2, 0, state.Rows.CeilRowTable.Length);
        var ceilNumerator = ((uint)ceilDelta * (uint)LevelRenderConstants.ProjScaleY) & 0xFFFFu;
        FillRowTableEntries(state.Rows.CeilRowTable, ceilNumerator, state.Rows.ActiveCeilRowCount);
    }

    private int ResolveRowCeilingHeight()
    {
        if (motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics) || grid.Meta.IsLoadedFromSave)
        {
            session.State.Carryover.PreviousAreaCeilingHeight = state.Frame.World.CeilingHeight;
            return state.Frame.World.CeilingHeight;
        }

        if (grid.Meta.AreaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.Interior
            && session.State.Carryover.PreviousAreaCeilingHeight > 0)
            return session.State.Carryover.PreviousAreaCeilingHeight;

        if (grid.Meta.AreaKind == ArenaAreaKind.Interior)
            return 100;

        return state.Frame.World.CeilingHeight;
    }

    private void FillRowTableEntries(RowSpanEntry[] table, uint numerator, int rowCount)
    {
        var leftDelta = -LevelRenderConstants.ViewCenterX;
        var turnAngle = (0x01FF - state.Frame.Pose.Heading) & 0x01FF;

        for (var i = 0; i < rowCount; i++)
        {
            var rowNum = (uint)(i + 2);
            var dist = (int)Math.Min(ushort.MaxValue, numerator / rowNum);
            var xLeft = (short)Math.Clamp((dist * leftDelta) / LevelRenderConstants.ProjScaleX, short.MinValue, short.MaxValue);
            var xRight = (short)-xLeft;
            var (lx, lz) = rasterizer.RotateXZ(turnAngle, xLeft, (short)dist);
            var (rx, rz) = rasterizer.RotateXZ(turnAngle, xRight, (short)dist);
            table[i] = new((short)(lx >> 1), (short)(lz >> 1), (short)(rx >> 1), (short)(rz >> 1));
        }
    }

    /// <summary>Projects a classic viewport cursor position below the horizon onto its world floor map tile.</summary>
    public bool TryPickFloorTileAt(Vec2i cursorPos, out Vec2i tile)
    {
        tile = default;
        var screenX = (ushort)(cursorPos.X + 4);
        var screenY = (ushort)(cursorPos.Y + 4);
        var horizon = (ushort)state.Frame.Pose.HorizonY;

        if ((short)screenY <= (short)horizon)
            return false;

        var rowsBelow = (ushort)(screenY - horizon);

        if ((short)rowsBelow >= LevelRenderConstants.ViewportHeight)
            return false;

        var eyeHeight = (uint)(ushort)motor.Position.Z;
        var depthQuot = (eyeHeight * (uint)LevelRenderConstants.ProjScaleY) / (uint)rowsBelow;

        if (depthQuot > 0xFFFFu)
            return false;

        var depth = (ushort)depthQuot;
        var colDelta = (short)(ushort)(screenX - (ushort)LevelRenderConstants.ViewCenterX);
        var lateralQuot = ((long)(short)depth * (long)colDelta) / (long)LevelRenderConstants.ProjScaleX;

        if (lateralQuot < short.MinValue || lateralQuot > short.MaxValue)
            return false;

        var invAngle = (0x01FF - motor.Heading) & 0x01FF;
        var (rotX, rotZ) = rasterizer.RotateXZ(invAngle, (short)lateralQuot, (short)depth);
        var worldX = (ushort)(rotX + motor.Position.X);
        var worldY = (ushort)(rotZ + motor.Position.Y);

        if ((short)worldX < 0 || (short)worldY < 0)
            return false;

        var tx = worldX >> 7;
        var ty = worldY >> 7;

        if (!grid.InBounds(tx, ty))
            return false;

        tile = new(tx, ty);
        return true;
    }
}
