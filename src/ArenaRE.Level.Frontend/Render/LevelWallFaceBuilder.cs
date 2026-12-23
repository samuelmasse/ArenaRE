namespace ArenaRE;

/// <summary>Pure parameter builders for MAP1 wall/block/fence/door/diagonal faces, MAP2 upper tiers, and chasm banks.</summary>
public static class LevelWallFaceBuilder
{
    private static readonly WallFaceDoorState NoDoor = new(false, 0, 0, false);

    /// <summary>Builds draw parameters for a full-height solid or dissolving MAP1 wall face.</summary>
    public static WallFaceDrawParams BuildSolidWall(
        int col, int row, int texId, int sideDir, int ceilH, int eyeHeight, int tempSlot, TempWallEntry[] tempWalls)
    {
        var dissolveFrame = -1;
        int? tempShade = null;

        if (tempSlot >= 0)
        {
            var tw = tempWalls[tempSlot];
            tempShade = Math.Clamp(tw.ShadeStep, 0, LevelRenderConstants.TempWallMaxFadeStep);
        }

        return new(
            new(col, row, texId, sideDir, sideDir, sideDir, 0),
            new((short)-ceilH, 0, LevelRasterConstants.TextureDim, 0, 0, false, false),
            new(NoDoor, false, dissolveFrame < 0 && eyeHeight <= ceilH, dissolveFrame, tempShade, false));
    }

    /// <summary>Builds draw parameters for a special MAP1 face (fence, edge barrier, door, or diagonal).</summary>
    public static bool TryBuildSpecialMap1(
        int col, int row, ushort wallWord, ushort nbWord, byte loByte, byte hiByte,
        int sideDir, int ceilH, int eyeHeight, bool isOutdoor, bool isWilderness, bool doorJustClosed,
        out WallFaceDrawParams draw, out int sideResult)
    {
        draw = default;
        sideResult = 0;
        var texId = loByte & 0x3F;

        switch (wallWord >> 12)
        {
            case 0x9:
                if (isWilderness && wallWord == nbWord)
                    return false;

                draw = new(
                    new(col, row, texId, sideDir, sideDir, sideDir, 0),
                    new((short)-ceilH, 0, LevelRasterConstants.TextureDim, 0, 0, true, false),
                    new(NoDoor, false, false, -1, null, false));
                return true;
            case 0xA:
                draw = BuildEdgeBarrier(col, row, texId, loByte, hiByte, sideDir, ceilH, isOutdoor);
                sideResult = 1;
                return true;
            case 0xB:
                draw = BuildDoorFace(col, row, texId, loByte, hiByte, sideDir, ceilH, doorJustClosed);
                return true;
            case 0xD:
                var diagSide = (hiByte & 0x01) != 0 ? 2 : 0;
                draw = new(
                    new(col, row, texId, diagSide, diagSide, -1, 8),
                    new((short)-ceilH, 0, LevelRasterConstants.TextureDim, 0, 0, false, true),
                    new(NoDoor, false, eyeHeight <= ceilH, -1, null, false));
                sideResult = 1;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Builds draw parameters for a multi-story MAP2 upper wall tier.</summary>
    public static WallFaceDrawParams BuildUpperMap2(
        int col, int row, int texId, int sideDir, short topY, short botY, int repeatCount) =>
        new(
            new(col, row, texId, sideDir, sideDir, sideDir, 0),
            new(topY, botY, LevelRasterConstants.TextureDim, 0, repeatCount, false, false),
            new(NoDoor, false, false, -1, null, false));

    /// <summary>Builds draw parameters for a sunken pit, water, or lava chasm drop-off bank.</summary>
    public static WallFaceDrawParams BuildChasmBank(
        int col, int row, int chasmTexId, int sideDir, bool transparentChasm, bool chasmAdjust) =>
        new(
            new(col, row, chasmTexId, sideDir, sideDir, sideDir, 0),
            new(LevelRenderConstants.ChasmTopY, LevelRenderConstants.ChasmBottomY,
                LevelRasterConstants.TextureDim, 0, 0, transparentChasm, false),
            new(NoDoor, chasmAdjust, false, -1, null, true));

    private static WallFaceDrawParams BuildEdgeBarrier(
        int col, int row, int texId, byte loByte, byte hiByte, int sideDir, int ceilH, bool isOutdoor)
    {
        var edgeSide = (loByte >> 6) & 0x03;
        var shift = ((hiByte & 0x0F) >> 1) << 3;

        if (isOutdoor)
            shift = (shift << 2) - 8;

        return new(
            new(col, row, texId, edgeSide, sideDir, -1, 4),
            new((short)(-ceilH - shift), (short)-shift, LevelRasterConstants.TextureDim, 0, 0, true, false),
            new(NoDoor, false, false, -1, null, false));
    }

    private static WallFaceDrawParams BuildDoorFace(
        int col, int row, int texId, byte loByte, byte hiByte, int sideDir, int ceilH, bool doorJustClosed)
    {
        var doorStyle = (loByte >> 6) & 0x03;
        var doorProgress = (hiByte >> 1) & 0x07;
        var isActiveDoor = (hiByte & 0x0F) != 0
            || (doorJustClosed && doorStyle == LevelRasterConstants.DoorStyleSwinging);
        return new(
            new(col, row, texId, sideDir, sideDir, isActiveDoor ? -1 : sideDir, 0),
            new((short)-ceilH, 0, LevelRasterConstants.TextureDim, 0, 0, true, false),
            new(new(true, doorStyle, doorProgress, isActiveDoor), false, false, -1, null, false));
    }
}
