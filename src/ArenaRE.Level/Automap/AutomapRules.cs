namespace ArenaRE;

/// <summary>Pure automap coordinate conversions, viewport clamping, visibility marking, and note hit-testing rules.</summary>
public static class AutomapRules
{
    /// <summary>Automap viewport width in tiles.</summary>
    public const int ViewCols = 60;

    /// <summary>Automap viewport height in tiles.</summary>
    public const int ViewRows = 42;

    /// <summary>Pixel dimension of each rendered map square.</summary>
    public const int CellPixels = 3;

    /// <summary>Screen X of the leftmost 3x3 automap cell.</summary>
    public const int ViewportOriginX = 25;

    /// <summary>Screen Y of the topmost 3x3 automap cell.</summary>
    public const int ViewportOriginY = 40;

    /// <summary>Screen X of the rightmost 3x3 automap cell.</summary>
    public const int RightmostCellScreenX = ViewportOriginX + (ViewCols - 1) * CellPixels;

    /// <summary>Origin screen X used for note map-to-screen and screen-to-map conversion.</summary>
    public const int NoteOriginScreenX = 0x00CD;

    /// <summary>Origin screen Y used for note map-to-screen and screen-to-map conversion.</summary>
    public const int NoteOriginScreenY = 0x0028;

    /// <summary>Inclusive minimum screen X for interactive map note clicks.</summary>
    public const int NoteHitMinX = 25;

    /// <summary>Exclusive maximum screen X for interactive map note clicks.</summary>
    public const int NoteHitEndX = 280;

    /// <summary>Inclusive minimum screen Y for interactive map note clicks.</summary>
    public const int NoteHitMinY = 35;

    /// <summary>Exclusive maximum screen Y for interactive map note clicks.</summary>
    public const int NoteHitEndY = 184;

    /// <summary>High bit on a note's RawX marking screen-relative coordinates.</summary>
    public const ushort NoteScreenCoordBit = 0x8000;

    /// <summary>15-bit mask clearing <see cref="NoteScreenCoordBit"/>.</summary>
    public const ushort NoteCoordMask = 0x7FFF;

    /// <summary>Maximum number of map notes stored per area.</summary>
    public const int MaxNotes = LevelVoxelGrid.MaxAutomapNotes;

    /// <summary>Maximum character cap for inline automap note editing.</summary>
    public const int NoteMaxChars = 0x3B;

    /// <summary>Maximum automap visibility intensity written for fully seen cells.</summary>
    public const byte SeenMax = 0x15;

    /// <summary>World-unit pan step per compass arrow click (1 tile).</summary>
    public const ushort PanStepUnits = 0x0080;

    /// <summary>Minimum map width enabling viewport center clamping.</summary>
    public const short MinClampWidth = 0x003C;

    /// <summary>Minimum map depth enabling viewport center clamping.</summary>
    public const short MinClampDepth = 0x002A;

    /// <summary>Minimum clamped center X in world units.</summary>
    public const short MinCenterX = 0x0F00;

    /// <summary>Minimum clamped center Y in world units.</summary>
    public const short MinCenterY = 0x0A7F;

    /// <summary>Right-side world-unit clamping margin.</summary>
    public const ushort MaxXMargin = 0x0E80;

    /// <summary>Bottom-side world-unit clamping margin.</summary>
    public const ushort MaxYMargin = 0x0A00;

    /// <summary>Wilderness road floor tile word in un-offset floor plane.</summary>
    public const ushort WildRoadFloorWord = 0x0100;

    /// <summary>Compass button handler ID for panning North/Up.</summary>
    public const ushort ButtonHandlerPanUp = 0x37ED;

    /// <summary>Compass button handler ID for panning South/Down.</summary>
    public const ushort ButtonHandlerPanDown = 0x37F7;

    /// <summary>Compass button handler ID for panning East/Right (-X).</summary>
    public const ushort ButtonHandlerPanDecX = 0x3801;

    /// <summary>Compass button handler ID for panning West/Left (+X).</summary>
    public const ushort ButtonHandlerPanIncX = 0x380B;

    /// <summary>Compass button handler ID for centering on the player.</summary>
    public const ushort ButtonHandlerCenter = 0x3815;

    /// <summary>Converts an Arena compass heading (0..511) into its 8-directional octant (0..7).</summary>
    public static int GetHeadingOctant(int heading) => ((heading + 0x20) & 0x01FF) >> 6;

    /// <summary>Maps a voxel tile coordinate to the top-left screen pixel of its 3x3 automap square.</summary>
    public static Vec2i MapTileToScreen(int tileCol, int tileRow, int mapLeft, int mapTop)
    {
        var screenX = RightmostCellScreenX - (tileCol - mapLeft) * CellPixels;
        var screenY = ViewportOriginY + (tileRow - mapTop) * CellPixels;
        return new(screenX, screenY);
    }

    /// <summary>Converts a note's map tile coordinate into screen coordinates.</summary>
    public static Vec2i NoteMapToScreen(int tileCol, int tileRow, int mapLeft, int mapTop)
    {
        var relCol = (ushort)(tileCol - mapLeft);
        var relRow = (ushort)(tileRow - mapTop);
        var screenX = (ushort)(NoteOriginScreenX - (ushort)(relCol * CellPixels));
        var screenY = (ushort)((ushort)(relRow * CellPixels) + NoteOriginScreenY);
        return new((short)screenX, (short)screenY);
    }

    /// <summary>Converts a screen click inside the automap into a voxel tile coordinate.</summary>
    public static Vec2i ScreenToMapTile(int screenX, int screenY, int mapLeft, int mapTop)
    {
        var deltaX = (ushort)(NoteOriginScreenX - screenX);
        var deltaY = (ushort)(screenY - NoteOriginScreenY);
        var colOff = (ushort)(deltaX / CellPixels);
        var rowOff = (ushort)(deltaY / CellPixels);
        var col = (short)(ushort)(colOff + mapLeft);
        var row = (short)(ushort)(rowOff + mapTop);
        return new(col, row);
    }

    /// <summary>Derives viewport origin tile coordinates from world-unit center coordinates.</summary>
    public static (short MapLeft, short MapTop) ComputeAutomapOrigin(ushort centerX, ushort centerY)
    {
        var left = (short)((centerX >> 7) - (ViewCols >> 1));
        var top = (short)((centerY >> 7) - (ViewRows >> 1));
        return (left, top);
    }

    /// <summary>Clamps world-unit viewport center coordinates when the map is at least 60x42 tiles.</summary>
    public static void ClampAutomapCenter(int mapWidth, int mapDepth, ref ushort centerX, ref ushort centerY)
    {
        if ((short)mapWidth < MinClampWidth || (short)mapDepth < MinClampDepth)
            return;

        if ((short)centerX < MinCenterX)
            centerX = (ushort)MinCenterX;

        if ((short)centerY < MinCenterY)
            centerY = (ushort)MinCenterY;

        var maxX = (ushort)((ushort)(mapWidth << 7) - MaxXMargin);

        if ((short)centerX >= (short)maxX)
            centerX = (ushort)(maxX - PanStepUnits);

        var maxY = (ushort)((ushort)(mapDepth << 7) - MaxYMargin);

        if ((short)centerY >= (short)maxY)
            centerY = (ushort)(maxY - PanStepUnits);
    }

    /// <summary>Raises the 9x9 automap cells around the player tile to at least the circular visibility stamp.</summary>
    public static void MarkAutomapAroundPlayer(Span<byte> seenBuffer, int playerCol, int playerRow, AutomapCatalog automapCatalog)
    {
        if (seenBuffer.Length < DosSaveCodec.AutomapBufferBytes)
            return;

        var marks = automapCatalog.VisibilityMarks9x9.AsSpan();
        var centerOff = ((playerRow & 0x7F) << 7) | (playerCol & 0x7F);
        var baseOff = (centerOff - 0x0204) & 0x3FFF;

        for (var r = 0; r < 9; r++)
        {
            var rowBase = (baseOff + (r << 7)) & 0x3FFF;

            for (var c = 0; c < 9; c++)
            {
                var mark = marks[r * 9 + c];

                if (mark == 0)
                    continue;

                var idx = (rowBase + c) & 0x3FFF;

                if (seenBuffer[idx] < mark)
                    seenBuffer[idx] = mark;
            }
        }
    }

    /// <summary>Fills all automap visibility cells with full visibility intensity.</summary>
    public static void RevealFullAutomap(Span<byte> seenBuffer) => seenBuffer.Fill(SeenMax);

    /// <summary>Zeroes all automap visibility bytes.</summary>
    public static void ClearAutomapBuffer(Span<byte> seenBuffer) => seenBuffer.Clear();

    /// <summary>Classifies whether the active area persists city notes, dungeon visibility+notes, or nothing.</summary>
    public static (AutomapStorageKind Kind, ushort RecordSize) GetAutomapStorageKind(
        ArenaAreaKind areaKind,
        bool isOutdoors,
        bool isWilderness)
    {
        if (areaKind == ArenaAreaKind.Interior || (isOutdoors && isWilderness))
            return (AutomapStorageKind.None, 0);

        if (isOutdoors)
            return (AutomapStorageKind.City, 0x1004);

        return (AutomapStorageKind.Dungeon, 0x2004);
    }

    /// <summary>Returns whether a screen click lies within the interactive note hit region.</summary>
    public static bool IsClickInAutomap(int screenX, int screenY) =>
        screenX >= NoteHitMinX && screenX < NoteHitEndX && screenY >= NoteHitMinY && screenY < NoteHitEndY;

    /// <summary>Hit-tests a single note entry against a clicked map tile and note pixel width.</summary>
    public static bool? HitTestNote(ushort noteRawX, ushort noteY, int noteWidthPx, int clickCol, int clickRow, bool fixDivide)
    {
        var maskedX = (short)(noteRawX & NoteCoordMask);
        var cCol = (short)clickCol;
        var cRow = (short)clickRow;

        if (cCol > maskedX || cRow < (short)noteY)
            return false;

        var maxRow = (short)(ushort)(noteY + 2);

        if (cRow > maxRow)
            return false;

        var spanCols = (ushort)(Math.Max(0, noteWidthPx) / CellPixels);

        if (spanCols > 0x00FF && !fixDivide)
            return null;

        var minCol = (short)(ushort)(maskedX - spanCols);
        return cCol >= minCol;
    }

    /// <summary>Returns whether <paramref name="notes"/> already contains an occupied note at exact coordinates and text.</summary>
    public static bool IsDuplicateNote(IReadOnlyList<AutomapNoteEntry> notes, ushort rawX, ushort y, string text)
    {
        for (var i = 0; i < notes.Count; i++)
        {
            var entry = notes[i];

            if (!entry.IsOccupied)
                continue;

            if (entry.RawX == rawX && entry.Y == y && string.Equals(entry.Text, text, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Computes the maximum editable character length for a note starting at <paramref name="clickX"/>.</summary>
    public static int ComputeNoteEditMaxChars(int clickX, int screenWidth) =>
        Math.Min(Math.Max(0, screenWidth - clickX) >> 2, NoteMaxChars);
}
