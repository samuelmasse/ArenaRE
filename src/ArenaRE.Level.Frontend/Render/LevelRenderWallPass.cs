namespace ArenaRE;

/// <summary>Emits MAP1 walls/blocks/doors/fences/diagonals, MAP2 multi-story upper tiers, and sunken chasm walls.</summary>
[Level]
public class LevelRenderWallPass(
    AppArenaContent content,
    LevelVoxelGrid grid,
    LevelTextureBank textures,
    LevelRenderState state,
    LevelRenderPicker picker,
    LevelRenderWallFaceDrawer faceDrawer)
{
    /// <summary>Draws MAP1 wall faces, raised platforms, doors, fences, diagonals, and caps for one cell.</summary>
    public void DrawSquareFacesMap1(ClassicFramebuffer framebuffer, int col, int row, int cellIdx)
    {
        var wallWord = grid.WallPlane[cellIdx];
        var tempSlot = picker.FindTempWallSlot(cellIdx);

        if (wallWord == 0 && tempSlot >= 0)
            wallWord = state.TempWalls.TempWalls[tempSlot].SavedWallWord;

        if (wallWord == 0 || (wallWord >> 12) == 0x8)
            return;

        var nsSide = row >= state.Frame.Pose.PlayerRow ? 0 : 2;
        var nsRow = row >= state.Frame.Pose.PlayerRow ? row - 1 : row + 1;
        var ewSide = col >= state.Frame.Pose.PlayerCol ? 3 : 1;
        var ewCol = col >= state.Frame.Pose.PlayerCol ? col - 1 : col + 1;
        var nsWallWord = (wallWord >> 12) == 0xB && grid.Annotations.TryGetDoorFirstFaceProgress(col, row, out var firstDoorProg)
            ? (ushort)((wallWord & 0xF1FF) | ((firstDoorProg & 0x07) << 9))
            : wallWord;
        var sideResult = DrawMap1Side(
            framebuffer, col, row, nsWallWord, tempSlot, col, nsRow, nsSide,
            out var raisedBottom, out var raisedTop, out var capTexSlot, out var nsDrewWall);
        var drewWall = nsDrewWall;

        if (sideResult != 1)
        {
            var ewResult = DrawMap1Side(
                framebuffer, col, row, wallWord, tempSlot, ewCol, row, ewSide,
                out var ewBot, out var ewTop, out var ewCapSlot, out var ewDrewWall);
            drewWall |= ewDrewWall;

            if (ewResult > sideResult)
            {
                sideResult = ewResult;
                raisedBottom = ewBot;
                raisedTop = ewTop;
                capTexSlot = ewCapSlot;
            }
        }

        DrawMap1HorizontalCaps(framebuffer, col, row, wallWord, sideResult, drewWall, raisedBottom, raisedTop, capTexSlot);
    }

    /// <summary>Draws MAP2 multi-story upper outdoor wall tiers and roof caps for one cell.</summary>
    public void DrawSquareFacesUpperMap2(ClassicFramebuffer framebuffer, int col, int row, int cellIdx)
    {
        var curWord = grid.CeilingPlane[cellIdx];

        if (curWord == 0)
            return;

        var curTier = LevelRenderMath.UnpackUpperWallTier(curWord);
        var texId = curWord & 0x3F;
        var nsSide = row >= state.Frame.Pose.PlayerRow ? 0 : 2;
        var nsRow = row >= state.Frame.Pose.PlayerRow ? row - 1 : row + 1;
        var ewSide = col >= state.Frame.Pose.PlayerCol ? 3 : 1;
        var ewCol = col >= state.Frame.Pose.PlayerCol ? col - 1 : col + 1;
        var highestTop = Math.Max(
            DrawUpperMap2Side(framebuffer, col, row, curTier, texId, col, nsRow, nsSide),
            DrawUpperMap2Side(framebuffer, col, row, curTier, texId, ewCol, row, ewSide));

        if (highestTop > 0 && state.Frame.Pose.EyeHeight > highestTop)
        {
            var topTex = ResolveDefaultTopCapTexture(out _);

            if (topTex != null)
                faceDrawer.DrawHorizontalCap(framebuffer, col, row, highestTop, 0, topTex);
        }
    }

    /// <summary>Draws sunken pit, water, or lava chasm drop-off bank walls and underside caps when submerged.</summary>
    public void DrawChasmSides(ClassicFramebuffer framebuffer, int col, int row, int cellIdx, ushort floorWord)
    {
        var floorHi = floorWord >> 8;

        if (floorHi >= 0x0C)
        {
            DrawSubmergedUndersideCap(framebuffer, col, row, cellIdx);
            return;
        }

        var transparentChasm = !state.Frame.World.IsOutdoor || state.Frame.World.IsWilderness;
        var ewSide = col >= state.Frame.Pose.PlayerCol ? 3 : 1;
        var ewCol = col >= state.Frame.Pose.PlayerCol ? col - 1 : col + 1;
        DrawChasmBorderIfChasm(framebuffer, col, row, ewCol, row, ewSide, transparentChasm, false);
        var nsSide = row >= state.Frame.Pose.PlayerRow ? 0 : 2;
        var nsRow = row >= state.Frame.Pose.PlayerRow ? row - 1 : row + 1;
        DrawChasmBorderIfChasm(framebuffer, col, row, col, nsRow, nsSide, transparentChasm, true);
    }

    private void DrawMap1HorizontalCaps(
        ClassicFramebuffer framebuffer, int col, int row, ushort wallWord, int sideResult, bool drewWall,
        int raisedBottom, int raisedTop, int capTexSlot)
    {
        if (sideResult > 1)
        {
            var capTex = textures.GetBoxCapTexture64(capTexSlot) ?? textures.GetTopTexture64() ?? textures.GetTexture64(1);

            if (capTex == null)
                return;

            if (state.Frame.Pose.EyeHeight > raisedTop)
            {
                RecordBoxCapTexBank(capTexSlot);
                faceDrawer.DrawHorizontalCap(framebuffer, col, row, raisedTop, 0, capTex);
            }
            else if (state.Frame.Pose.EyeHeight < raisedBottom)
            {
                RecordBoxCapTexBank(capTexSlot);
                faceDrawer.DrawHorizontalCap(framebuffer, col, row, raisedBottom + 2, 1, capTex);
            }

            return;
        }

        if (drewWall
            && (wallWord & 0x8000) == 0
            && (wallWord & 0xFF) == (wallWord >> 8)
            && state.Frame.Pose.EyeHeight > state.Frame.World.CeilingHeight)
        {
            var topTex = ResolveDefaultTopCapTexture(out var topTexId);

            if (topTex != null)
            {
                state.ClassicSolidCaps?.Add(new((row << 7) | col, topTexId));
                faceDrawer.DrawHorizontalCap(framebuffer, col, row, state.Frame.World.CeilingHeight, 0, topTex);
            }
        }
    }

    private int DrawMap1Side(
        ClassicFramebuffer framebuffer, int col, int row, ushort wallWord, int tempSlot, int nbCol, int nbRow, int sideDir,
        out int raisedBottom, out int raisedTop, out int capTexSlot, out bool drewWall)
    {
        raisedBottom = 0;
        raisedTop = 0;
        capTexSlot = 0;
        drewWall = false;
        var nbWord = grid.InBounds(nbCol, nbRow) ? grid.WallPlane[(nbRow << 7) | nbCol] : (ushort)0;

        if (LevelRenderMath.IsNeighborOccluding(nbWord))
            return 0;

        var loByte = (byte)(wallWord & 0xFF);
        var hiByte = (byte)(wallWord >> 8);

        if ((wallWord & 0x8000) == 0)
        {
            if (loByte == hiByte)
            {
                if (tempSlot >= 0)
                    picker.StepTempWallDrawn(tempSlot);

                drewWall = true;
                var solid = LevelWallFaceBuilder.BuildSolidWall(
                    col, row, loByte & 0x3F, sideDir, state.Frame.World.CeilingHeight, state.Frame.Pose.EyeHeight,
                    tempSlot, state.TempWalls.TempWalls);
                faceDrawer.DrawStandardWallFace(framebuffer, in solid);
                return 0;
            }

            DrawRaisedBlockSide(framebuffer, col, row, loByte, hiByte, sideDir, out raisedBottom, out raisedTop, out capTexSlot);
            return 2;
        }

        if (LevelWallFaceBuilder.TryBuildSpecialMap1(
                col, row, wallWord, nbWord, loByte, hiByte, sideDir, state.Frame.World.CeilingHeight, state.Frame.Pose.EyeHeight,
                state.Frame.World.IsOutdoor, state.Frame.World.IsWilderness, grid.Annotations.WasDoorJustClosed(col, row),
                out var special, out var result))
        {
            faceDrawer.DrawStandardWallFace(framebuffer, in special);
            return result;
        }

        return 0;
    }

    private void DrawRaisedBlockSide(
        ClassicFramebuffer framebuffer,
        int col,
        int row,
        byte loByte,
        byte hiByte,
        int sideDir,
        out int raisedBottom,
        out int raisedTop,
        out int capTexSlot)
    {
        var voxels = content.Catalog.Tables.Domains.Media.Renderer.Voxels;
        var bottomSlot = hiByte & 0x07;
        var heightSlot = (hiByte >> 3) & 0x0F;
        var bank = !state.Frame.World.IsOutdoor ? 0 : state.Frame.World.IsWilderness ? 2 : 1;
        var texVOff = voxels.RaisedTexVTable[bank * 8 + bottomSlot] & 0x3F;
        var texH = voxels.RaisedTexHTable[heightSlot];
        var texStartV = LevelRasterConstants.TextureDim - (texH + texVOff);
        raisedBottom = grid.WallBottomTable[bottomSlot];
        raisedTop = raisedBottom + grid.WallTopTable[heightSlot];
        capTexSlot = (loByte >> 4) & 0x0F;
        var sideTexSlot = loByte & 0x0F;
        var sideIds = grid.Meta.Inf?.Metadata.BoxSideTextureIds;
        var sideTexId = sideIds != null && (uint)sideTexSlot < (uint)sideIds.Length ? sideIds[sideTexSlot] : Math.Max(1, sideTexSlot);
        var draw = new WallFaceDrawParams(
            new(col, row, sideTexId, sideDir, sideDir, sideDir, 0),
            new((short)-raisedTop, (short)-raisedBottom, texH, texStartV, 0, true, false),
            new(false, 0, 0, false, false, -1, null, false, false));
        faceDrawer.DrawStandardWallFace(framebuffer, in draw);
    }

    private int DrawUpperMap2Side(
        ClassicFramebuffer framebuffer,
        int col,
        int row,
        int curTier,
        int texId,
        int nbCol,
        int nbRow,
        int sideDir)
    {
        var baseTiers = 0;
        var extraTiers = curTier;
        var nbWord = grid.InBounds(nbCol, nbRow) ? grid.CeilingPlane[(nbRow << 7) | nbCol] : (ushort)0;

        if (nbWord != 0)
        {
            var nbTier = LevelRenderMath.UnpackUpperWallTier(nbWord);

            if (nbTier >= curTier)
                return 0;

            baseTiers = nbTier + 1;
            extraTiers = curTier - nbTier - 1;
        }

        var repeatCount = extraTiers + 1;
        var botY = -(baseTiers * LevelRenderConstants.UpperTierHeight + LevelRenderConstants.UpperTierHeight);
        var topY = botY - repeatCount * LevelRenderConstants.UpperTierHeight;
        var draw = LevelWallFaceBuilder.BuildUpperMap2(col, row, texId, sideDir, (short)topY, (short)botY, repeatCount);
        faceDrawer.DrawStandardWallFace(framebuffer, in draw);
        return -topY;
    }

    private void DrawSubmergedUndersideCap(ClassicFramebuffer framebuffer, int col, int row, int cellIdx)
    {
        if (state.Frame.Pose.EyeHeight >= 0)
            return;

        var wallWord = grid.WallPlane[cellIdx];

        if ((wallWord & 0x8000) != 0 || wallWord == 0 || (wallWord & 0xFF) != (wallWord >> 8))
            return;

        var topTex = ResolveDefaultTopCapTexture(out _);

        if (topTex != null)
            faceDrawer.DrawHorizontalCap(framebuffer, col, row, 0, 1, topTex);
    }

    private byte[]? ResolveDefaultTopCapTexture(out int resolvedTexId)
    {
        var topId = grid.Meta.Inf?.Metadata.TopTextureId ?? -1;

        if (topId > 0)
        {
            state.TexCache.LastMappedTexBank = (topId - 1) / LevelRenderConstants.TexturesPerEmsBank;
            resolvedTexId = topId;
            return textures.GetTexture64(topId);
        }

        var fallbackTopTexId = (state.TexCache.LastMappedTexBank * LevelRenderConstants.TexturesPerEmsBank) + 1;
        var fallback = textures.GetTexture64(fallbackTopTexId);

        if (fallback != null)
        {
            resolvedTexId = fallbackTopTexId;
            return fallback;
        }

        resolvedTexId = 1;
        return textures.GetTexture64(1);
    }

    private void RecordBoxCapTexBank(int capTexSlot)
    {
        var capIds = grid.Meta.Inf?.Metadata.BoxCapTextureIds;
        var slot = capTexSlot & 0x0F;
        var capId = capIds != null && (uint)slot < (uint)capIds.Length ? capIds[slot] : -1;

        if (capId > 0)
            state.TexCache.LastMappedTexBank = (capId - 1) / LevelRenderConstants.TexturesPerEmsBank;
    }

    private void DrawChasmBorderIfChasm(
        ClassicFramebuffer framebuffer,
        int col,
        int row,
        int nbCol,
        int nbRow,
        int sideDir,
        bool transparentChasm,
        bool chasmAdjust)
    {
        if (!grid.InBounds(nbCol, nbRow))
            return;

        var nbHi = grid.FloorPlane[(nbRow << 7) | nbCol] >> 8;

        if (nbHi < 0x0C)
            return;

        var chasmTexId = ResolveChasmWallTextureId(nbHi - 0x0C + 1);
        var draw = LevelWallFaceBuilder.BuildChasmBank(col, row, chasmTexId, sideDir, transparentChasm, chasmAdjust);
        faceDrawer.DrawStandardWallFace(framebuffer, in draw);
    }

    private int ResolveChasmWallTextureId(int chasmKind)
    {
        if (grid.Meta.Inf == null)
            return 1;

        var meta = grid.Meta.Inf.Metadata;
        var id = chasmKind switch
        {
            1 => meta.DryChasmTextureId,
            2 => meta.WetChasmTextureId,
            3 => meta.LavaChasmTextureId,
            _ => 1,
        };
        return id > 0 ? id : 1;
    }
}
