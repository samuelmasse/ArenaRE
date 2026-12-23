namespace ArenaRE;

/// <summary>Renders the classic 320x200 Automap parchment, title, 2-pass smoothed map cells, notes, and quill cursor.</summary>
[Level]
public class LevelAutomapRenderer(
    AppArenaContent content,
    AppMenuHost host,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelAutomapPersistence persistence)
{
    private const int WildWaterFlatItemId = 15;
    private const int TitleShadowX = 0x007B;
    private const int TitleShadowY = 0x0019;
    private const int TitleMainX = 0x0079;
    private const int TitleMainY = 0x0017;
    private const double CaretBlinkPeriodSeconds = 0.44;

    /// <summary>Draws the automap backdrop, map cells, and notes directly into the classic framebuffer without presenting.</summary>
    public void DrawToFramebuffer(AutomapRuntime runtime)
    {
        var screen = host.Screen;
        var bgName = content.IsLoaded
            ? content.Catalog.Tables.Domains.UiScreens.Automap.BackdropFilename
            : "AUTOMAP.IMG";
        var bg = host.Assets.TryGetImage(bgName);

        if (bg?.Palette != null)
            screen.SetPalette(bg.Palette);
        else if (host.Assets.WorldPalette != null)
            screen.SetPalette(host.Assets.WorldPalette);

        screen.Clear(0);

        if (bg != null)
            screen.DrawImage(bg);

        DrawAutomapTitle(screen);
        DrawAutomapPasses(screen, in runtime.Viewport);
        DrawAutomapNotesAndEditor(screen, runtime);

        if (!runtime.Fade.IsFadingIn && !host.Overlay.IsModernUiOwningScreen)
        {
            var drawCursor = runtime.Fade.IsFadingOut
                ? runtime.Cursor.FadeOutCursorPos
                : runtime.Cursor.CursorPos;

            if (!runtime.Fade.IsFadingOut)
                runtime.Cursor.FadeOutCursorPos = runtime.Cursor.CursorPos;

            DrawPointerCursor(screen, drawCursor);
        }
    }

    /// <summary>Renders the full automap screen and presents it through <paramref name="runtime"/>'s active fade.</summary>
    public void Render(AutomapRuntime runtime)
    {
        DrawToFramebuffer(runtime);
        host.Presenter.Present(host.Screen, runtime.Fade);
    }

    private void DrawAutomapTitle(ClassicFramebuffer screen)
    {
        var loc = session.Geography.Location;
        var isMainQuestDungeon = loc.LocationKind == 3
            && loc.LocationId <= 0x21
            && (session.State.Flags.GameFlags & 0x4000) == 0;

        if (grid.Meta.AreaKind == ArenaAreaKind.Dungeon && !isMainQuestDungeon)
            return;

        var titleFont = host.Ui.FontA;

        if (titleFont == null)
            return;

        var title = session.Geography.Location.LocationName;
        screen.DrawTextCentered(titleFont, title, TitleShadowX, TitleShadowY, AutomapColorClassifier.TitleShadowColor);
        screen.DrawTextCentered(titleFont, title, TitleMainX, TitleMainY, AutomapColorClassifier.TitleMainColor);
    }

    private void DrawAutomapPasses(ClassicFramebuffer screen, in AutomapViewportState vp)
    {
        var pixels = screen.Pixels;
        var inf = grid.Meta.Inf;
        var levelDownTex = inf != null && inf.Metadata.LevelDownTextureId >= 0 ? (byte)inf.Metadata.LevelDownTextureId : (byte)0xFF;
        var levelUpTex = inf != null && inf.Metadata.LevelUpTextureId >= 0 ? (byte)inf.Metadata.LevelUpTextureId : (byte)0xFF;
        var menuTex = inf != null ? inf.Metadata.MenuTextureIds : [];
        var wildWaterFlat = inf != null && inf.ItemFlats.TryGetValue(WildWaterFlatItemId, out var wf) ? wf : -1;
        var arrowDir = AutomapRules.GetHeadingOctant(motor.Heading);
        var passCount = vp.IsWilderness ? 1 : 2;

        for (var pass = 0; pass < passCount; pass++)
        {
            DrawSinglePass(pixels, in vp, pass, arrowDir, levelDownTex, levelUpTex, menuTex, wildWaterFlat);
        }
    }

    private void DrawSinglePass(
        Span<byte> pixels,
        in AutomapViewportState vp,
        int pass,
        int arrowDir,
        byte levelDownTex,
        byte levelUpTex,
        ReadOnlySpan<int> menuTex,
        int wildWaterFlat)
    {
        var mapW = grid.Meta.MapSize.X;
        var mapH = grid.Meta.MapSize.Y;
        var playerCol = motor.TileX;
        var playerRow = motor.TileY;
        var seen = grid.AutomapSeen;
        var walls = grid.WallPlane;
        var floors = grid.FloorPlane;
        var rowStartOff = AutomapRules.ViewportOriginY * ClassicFramebuffer.Width + AutomapRules.ViewportOriginX;

        for (var r = 0; r < AutomapRules.ViewRows; r++)
        {
            var tileRow = vp.MapTop + r;
            var cellOff = rowStartOff;

            for (var c = 0; c < AutomapRules.ViewCols; c++)
            {
                var tileCol = vp.MapLeft + (AutomapRules.ViewCols - 1) - c;
                byte? color = null;

                if (tileCol >= 0 && tileRow >= 0 && tileCol < mapW && tileRow < mapH)
                {
                    var gridIdx = (tileRow << 7) | tileCol;
                    color = vp.IsWilderness
                        ? AutomapColorClassifier.ClassifyWildernessAutomapPixel(
                            tileCol, tileRow, mapW, mapH, playerCol, playerRow,
                            walls[gridIdx], floors[gridIdx], AutomapRules.WildRoadFloorWord,
                            LevelVoxelGrid.ChasmFloorThreshold, menuTex, wildWaterFlat)
                        : AutomapColorClassifier.ClassifyAutomapPixel(
                            tileCol, tileRow, mapW, mapH, playerCol, playerRow,
                            seen[gridIdx], walls[gridIdx], floors[gridIdx],
                            LevelVoxelGrid.ChasmFloorThreshold, levelDownTex, levelUpTex, menuTex);
                }

                if (color.HasValue)
                    StampAutomapCell(pixels, cellOff, color.Value, pass, vp.IsWilderness, arrowDir);

                cellOff += AutomapRules.CellPixels;
            }

            rowStartOff += AutomapRules.CellPixels * ClassicFramebuffer.Width;
        }
    }

    private static void StampAutomapCell(Span<byte> pixels, int cellOff, byte colVal, int pass, bool isWilderness, int arrowDir)
    {
        if (colVal == AutomapColorClassifier.PlayerColor)
            AutomapColorClassifier.DrawPlayerArrow(pixels, cellOff, arrowDir);
        else if (pass != 0 && !isWilderness && colVal != AutomapColorClassifier.TriggerColor)
            AutomapColorClassifier.SmoothAutomapSquare(pixels, cellOff, colVal);
        else if (pass == 0)
            AutomapColorClassifier.FillAutomapCell(pixels, cellOff, colVal);
    }

    private void DrawAutomapNotesAndEditor(ClassicFramebuffer screen, AutomapRuntime runtime)
    {
        if (!persistence.NotesAllowedInCurrentArea(runtime.Viewport.IsWilderness))
            return;

        var noteFont = host.Ui.FontS;

        if (noteFont == null)
            return;

        var vp = runtime.Viewport;
        var edit = runtime.NoteEdit;
        var mapRight = vp.MapLeft + AutomapRules.ViewCols;
        var mapBottom = vp.MapTop + AutomapRules.ViewRows;

        for (var i = 0; i < runtime.Notes.Count; i++)
        {
            if (edit.EditingNote && i == edit.EditingIndex)
                continue;

            var note = runtime.Notes[i];

            if (!note.IsOccupied)
                continue;

            if (!TryResolveVisibleNotePos(note, vp.MapLeft, vp.MapTop, mapRight, mapBottom, out var drawPos))
                continue;

            screen.DrawText(noteFont, note.Text, drawPos, AutomapColorClassifier.NoteDrawColor);
        }

        if (!edit.EditingNote)
            return;

        var editPos = edit.EditScreenPos;
        screen.DrawText(noteFont, edit.DraftNote, editPos, AutomapColorClassifier.NoteEditColor);

        if (((int)(runtime.Cursor.CaretTimer / (CaretBlinkPeriodSeconds * 0.5)) & 1) == 0)
        {
            var clampedCaret = Math.Clamp(edit.EditCaret, 0, edit.DraftNote.Length);
            var prefixW = noteFont.MeasureText(edit.DraftNote.AsSpan(0, clampedCaret));
            var caretX = Math.Clamp(editPos.X + prefixW, 0, ClassicFramebuffer.Width - 2);
            screen.FillRect(
                new(new(caretX, editPos.Y), new(caretX + 2, editPos.Y + Math.Max(5, noteFont.Height))),
                AutomapColorClassifier.NoteEditColor);
        }
    }

    private static bool TryResolveVisibleNotePos(
        AutomapNoteEntry note,
        short mapLeft,
        short mapTop,
        int mapRight,
        int mapBottom,
        out Vec2i drawPos)
    {
        if (note.IsScreenCoord)
        {
            drawPos = new(note.MaskedX, note.Y);
            return true;
        }

        var col = (short)note.RawX;
        var row = (short)note.Y;

        if (col < mapLeft || row < mapTop || col >= mapRight || row >= mapBottom)
        {
            drawPos = default;
            return false;
        }

        drawPos = AutomapRules.NoteMapToScreen(col, row, mapLeft, mapTop);
        return true;
    }

    private void DrawPointerCursor(ClassicFramebuffer screen, Vec2i cursorPos)
    {
        var ptrName = content.IsLoaded
            ? content.Catalog.Tables.Domains.UiScreens.Automap.PointerFilename
            : "QUILL.IMG";
        var pointer = host.Assets.TryGetImage(ptrName);

        if (pointer != null)
            screen.DrawImageAt(pointer, new(cursorPos.X, cursorPos.Y - pointer.Size.Y), true);
        else host.Ui.DrawCursor(screen, cursorPos);
    }
}
