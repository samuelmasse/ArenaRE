namespace ArenaRE;

/// <summary>Classifies automap tile palette indices, runs pass-1 edge smoothing, and stamps the 8-direction player arrow.</summary>
public static class AutomapColorClassifier
{
    /// <summary>VGA palette index for the 8-directional player arrow.</summary>
    public const byte PlayerColor = 0x96;

    /// <summary>VGA palette index for doors and menu trigger walls.</summary>
    public const byte TriggerColor = 0x4A;

    /// <summary>VGA palette index for level-down stairs and exits.</summary>
    public const byte ExitColor = 0x97;

    /// <summary>VGA palette index for level-up stairs.</summary>
    public const byte StairsColor = 0x95;

    /// <summary>Base VGA palette index for shaded solid walls and closed fences.</summary>
    public const byte WallColorBase = 0x3F;

    /// <summary>Shaded floor/raised-block base color.</summary>
    public const byte ShadeFloorWall = 0xF4;

    /// <summary>Shaded dry chasm floor base color.</summary>
    public const byte ShadeFloorPlain = 0xD4;

    /// <summary>Shaded water chasm floor base color.</summary>
    public const byte ShadeFloorRaised = 0xB4;

    /// <summary>Shaded lava chasm floor base color.</summary>
    public const byte ShadeFloorHigh = 0x94;

    /// <summary>Wilderness automap color for roads and non-water walls.</summary>
    public const byte WildRoadColor = 0x30;

    /// <summary>Wilderness automap color for water walls and water flats.</summary>
    public const byte WildWaterColor = 0x94;

    /// <summary>Wilderness automap color for chasm/water floor cells.</summary>
    public const byte WildFloorColor = 0xB4;

    /// <summary>VGA palette index for rendered automap notes.</summary>
    public const byte NoteDrawColor = 0x18;

    /// <summary>VGA palette index for active inline note editing.</summary>
    public const byte NoteEditColor = 0x06;

    /// <summary>VGA palette index for automap title drop shadow.</summary>
    public const byte TitleShadowColor = 0x74;

    /// <summary>VGA palette index for automap title foreground.</summary>
    public const byte TitleMainColor = 0x18;

    private static readonly (int Dx, int Dy)[][] PlayerArrowShapes =
    [
        [(0, 1), (1, 2), (2, 1)],
        [(0, 0), (0, 1), (0, 2), (1, 2), (2, 2)],
        [(1, 0), (0, 1), (1, 2)],
        [(1, 0), (2, 0), (0, 0), (0, 1), (0, 2)],
        [(1, 0), (0, 1), (2, 1)],
        [(0, 0), (1, 0), (2, 0), (2, 2), (2, 1)],
        [(1, 0), (2, 1), (1, 2)],
        [(2, 0), (2, 1), (0, 2), (1, 2), (2, 2)],
    ];

    /// <summary>Returns the 3 or 5 pixel offsets within a 3x3 automap cell for player arrow octant <paramref name="direction"/>.</summary>
    public static ReadOnlySpan<(int Dx, int Dy)> GetPlayerArrowOffsets(int direction) =>
        PlayerArrowShapes[Math.Clamp(direction, 0, PlayerArrowShapes.Length - 1)];

    /// <summary>Computes the VGA palette index for a non-wilderness automap square, or null when transparent parchment.</summary>
    public static byte? ClassifyAutomapPixel(
        int col, int row, int mapWidth, int mapHeight, int playerCol, int playerRow,
        byte seenLevel, ushort wallWord, ushort floorWord, ushort solidFloorThreshold,
        byte levelDownTexId, byte levelUpTexId, ReadOnlySpan<int> menuTextureIds)
    {
        if (col < 0 || row < 0 || col >= mapWidth || row >= mapHeight)
            return null;

        if (col == playerCol && row == playerRow)
            return PlayerColor;

        if (seenLevel == 0)
            return null;

        var shadeDelta = (byte)(AutomapRules.SeenMax - seenLevel);
        var signedWall = (short)wallWord;
        var wallPositive = signedWall > 0;
        var wallLow = (byte)(wallWord & 0xFF);
        var wallHigh = (byte)(wallWord >> 8);

        if (signedWall >= 0 && wallHigh != wallLow)
            return ShadeAutomapColor(ShadeFloorWall, shadeDelta);

        if (signedWall < 0 && TryClassifyNegativeWall(wallWord, wallHigh, seenLevel, out var negColor))
            return negColor;

        if (floorWord < solidFloorThreshold)
            return wallPositive ? ResolveWallColor(wallWord, seenLevel, levelDownTexId, levelUpTexId, menuTextureIds) : null;

        if (floorWord == solidFloorThreshold)
            return ShadeAutomapColor(wallPositive ? ShadeFloorWall : ShadeFloorPlain, shadeDelta);

        var waterThreshold = (ushort)(solidFloorThreshold + 0x0100);
        return ShadeAutomapColor(floorWord == waterThreshold ? ShadeFloorRaised : ShadeFloorHigh, shadeDelta);
    }

    private static bool TryClassifyNegativeWall(ushort wallWord, byte wallHigh, byte seenLevel, out byte? color)
    {
        var topNibble = (byte)(wallWord >> 12);

        if (topNibble == 0x09)
        {
            color = (wallHigh & 1) != 0 ? null : (byte)(WallColorBase - (seenLevel >> 1));
            return true;
        }

        if (topNibble == 0x0A)
        {
            color = (byte)(WallColorBase - (seenLevel >> 1));
            return true;
        }

        if (topNibble == 0x0B)
        {
            color = TriggerColor;
            return true;
        }

        color = null;
        return topNibble != 0x08;
    }

    /// <summary>Computes the VGA palette index for a wilderness automap square.</summary>
    public static byte? ClassifyWildernessAutomapPixel(
        int col,
        int row,
        int mapWidth,
        int mapHeight,
        int playerCol,
        int playerRow,
        ushort wallWord,
        ushort floorWord,
        ushort roadFloorWord,
        ushort solidFloorThreshold,
        ReadOnlySpan<int> menuTextureIds,
        int wildWaterFlatId)
    {
        if (col < 0 || row < 0 || col >= mapWidth || row >= mapHeight)
            return null;

        if (col == playerCol && row == playerRow)
            return PlayerColor;

        var signedWall = (short)wallWord;

        if (signedWall > 0)
        {
            var wallId = (byte)(wallWord & 0x3F);
            var isWaterWall = MatchesMenuSlot(menuTextureIds, 1, wallId)
                || MatchesMenuSlot(menuTextureIds, 5, wallId)
                || MatchesMenuSlot(menuTextureIds, 8, wallId)
                || MatchesMenuSlot(menuTextureIds, 9, wallId);
            return isWaterWall ? WildWaterColor : WildRoadColor;
        }

        if (signedWall < 0 && (wallWord >> 12) == 0x08 && wildWaterFlatId >= 0 && (wallWord & 0x3F) == (wildWaterFlatId & 0xFF))
            return WildWaterColor;

        if (floorWord == roadFloorWord)
            return WildRoadColor;

        if (floorWord >= solidFloorThreshold)
            return WildFloorColor;

        return null;
    }

    /// <summary>Averages <paramref name="baseColor"/> with <paramref name="neighborColor"/> when eligible in the same band.</summary>
    public static BlendAutomapPixelResult BlendAutomapPixel(byte baseColor, byte neighborColor)
    {
        var inRange = (sbyte)neighborColor >= 0x30
            && neighborColor != PlayerColor
            && (sbyte)(byte)(neighborColor - 0xF4) >= 0;
        var sameBand = (baseColor >> 5) == (neighborColor >> 5);

        if (inRange && sameBand)
            return new((byte)((byte)(neighborColor + baseColor) >> 1), true);

        return new(baseColor, false);
    }

    /// <summary>Runs the pass-1 3x3 edge-smoothing blend directly onto the 320x200 framebuffer pixels.</summary>
    public static void SmoothAutomapSquare(Span<byte> framebufferPixels, int topLeftOffset, byte baseColor)
    {
        const int stride = ClassicFramebuffer.Width;
        const int leftOff = 0x013D;
        const int rightOff = 0x0144;
        const int upOff = -0x027F;
        const int downOff = 0x0501;

        var cur = topLeftOffset;

        if (!SmoothBlendAt(framebufferPixels, baseColor, ref cur, leftOff))
        {
            cur--;
            SmoothBlendAt(framebufferPixels, baseColor, ref cur, upOff);
        }

        SmoothBlendAt(framebufferPixels, baseColor, ref cur, upOff);

        if (!SmoothBlendAt(framebufferPixels, baseColor, ref cur, rightOff))
        {
            cur--;
            SmoothBlendAt(framebufferPixels, baseColor, ref cur, downOff);
        }

        cur = topLeftOffset + stride;
        SmoothBlendAt(framebufferPixels, baseColor, ref cur, leftOff);

        if ((uint)cur < (uint)framebufferPixels.Length)
            framebufferPixels[cur] = baseColor;

        cur++;
        SmoothBlendAt(framebufferPixels, baseColor, ref cur, rightOff);

        cur = topLeftOffset + stride * 2;

        if (!SmoothBlendAt(framebufferPixels, baseColor, ref cur, leftOff))
        {
            cur--;
            SmoothBlendAt(framebufferPixels, baseColor, ref cur, downOff);
        }

        SmoothBlendAt(framebufferPixels, baseColor, ref cur, downOff);

        if (!SmoothBlendAt(framebufferPixels, baseColor, ref cur, rightOff))
        {
            cur--;
            SmoothBlendAt(framebufferPixels, baseColor, ref cur, downOff);
        }
    }

    /// <summary>Stamps the 8-directional 3x3 player arrow onto <paramref name="framebufferPixels"/>.</summary>
    public static void DrawPlayerArrow(Span<byte> framebufferPixels, int cellOffset, int direction)
    {
        var shape = GetPlayerArrowOffsets(direction);

        for (var i = 0; i < shape.Length; i++)
        {
            var px = cellOffset + shape[i].Dy * ClassicFramebuffer.Width + shape[i].Dx;

            if ((uint)px < (uint)framebufferPixels.Length)
                framebufferPixels[px] = PlayerColor;
        }
    }

    /// <summary>Fills a solid 3x3 automap cell at <paramref name="cellOffset"/> with <paramref name="color"/>.</summary>
    public static void FillAutomapCell(Span<byte> pixels, int cellOffset, byte color)
    {
        for (var py = 0; py < AutomapRules.CellPixels; py++)
        {
            var rowOff = cellOffset + py * ClassicFramebuffer.Width;

            if ((uint)(rowOff + AutomapRules.CellPixels) <= (uint)pixels.Length)
            {
                pixels[rowOff] = color;
                pixels[rowOff + 1] = color;
                pixels[rowOff + 2] = color;
            }
        }
    }

    /// <summary>Classifies a seen solid wall into exit, stairs, trigger, or shaded wall color.</summary>
    public static byte? ResolveWallColor(
        ushort wallWord,
        byte seenLevel,
        byte levelDownTexId,
        byte levelUpTexId,
        ReadOnlySpan<int> menuTextureIds)
    {
        if (seenLevel == 0)
            return null;

        var wallId = (byte)(wallWord & 0x3F);

        if (levelDownTexId != 0xFF && wallId == levelDownTexId)
            return ExitColor;

        if (levelUpTexId != 0xFF && wallId == levelUpTexId)
            return StairsColor;

        var limit = Math.Min(16, menuTextureIds.Length);

        for (var i = 0; i < limit; i++)
        {
            if (menuTextureIds[i] >= 0 && (byte)menuTextureIds[i] == wallId)
                return TriggerColor;
        }

        return (byte)(WallColorBase - (seenLevel >> 1));
    }

    private static bool SmoothBlendAt(Span<byte> framebufferPixels, byte baseColor, ref int cursor, int relOff)
    {
        var sampleIdx = cursor + relOff;
        var neighbor = (uint)sampleIdx < (uint)framebufferPixels.Length ? framebufferPixels[sampleIdx] : (byte)0;
        var res = BlendAutomapPixel(baseColor, neighbor);

        if ((uint)cursor < (uint)framebufferPixels.Length)
            framebufferPixels[cursor] = res.OutputColor;

        cursor++;
        return res.Blended;
    }

    private static byte? ShadeAutomapColor(byte baseColor, byte shadeDelta)
    {
        var bandFloor = (byte)(baseColor & 0xC0);
        var shaded = (byte)(baseColor - shadeDelta);
        return (sbyte)shaded < (sbyte)bandFloor ? null : shaded;
    }

    private static bool MatchesMenuSlot(ReadOnlySpan<int> menuTextureIds, int slot, byte wallId) =>
        (uint)slot < (uint)menuTextureIds.Length && menuTextureIds[slot] >= 0 && (byte)menuTextureIds[slot] == wallId;
}
