namespace ArenaRE;

/// <summary>Handles automap note placement, hit-testing, inline keyboard editing, and commit/cancel persistence.</summary>
[Level]
public class LevelAutomapNoteController(
    AppMenuHost host,
    LevelPlayerMotor motor,
    LevelAutomapPersistence persistence)
{
    /// <summary>Opens an inline note editor via the 'N' hotkey at the cursor or player's current tile.</summary>
    public void TryBeginNoteFromHotkey(AutomapRuntime runtime)
    {
        if (!persistence.NotesAllowedInCurrentArea(runtime.Viewport.IsWilderness))
            return;

        if (AutomapRules.IsClickInAutomap(runtime.Cursor.CursorPos.X, runtime.Cursor.CursorPos.Y))
        {
            BeginNoteEditAtScreenPos(runtime, runtime.Cursor.CursorPos.X, runtime.Cursor.CursorPos.Y);
            return;
        }

        var playerScreen = AutomapRules.NoteMapToScreen(motor.TileX, motor.TileY, runtime.Viewport.MapLeft, runtime.Viewport.MapTop);
        var sx = Math.Clamp(playerScreen.X, AutomapRules.NoteHitMinX, AutomapRules.NoteHitEndX - 1);
        var sy = Math.Clamp(playerScreen.Y, AutomapRules.NoteHitMinY, AutomapRules.NoteHitEndY - 1);
        BeginNoteEditAtScreenPos(runtime, sx, sy);
    }

    /// <summary>Starts editing an existing note under <c>(clickX, clickY)</c> or begins authoring a new note there.</summary>
    public void BeginNoteEditAtScreenPos(AutomapRuntime runtime, int clickX, int clickY)
    {
        var hitIndex = FindNoteAtScreenPos(runtime, clickX, clickY);

        if (hitIndex >= 0)
        {
            BeginExistingNoteEdit(runtime, hitIndex);
            return;
        }

        if (runtime.Notes.Count >= AutomapRules.MaxNotes)
            return;

        ushort rawX;
        ushort y;

        if (clickX > AutomapRules.NoteOriginScreenX)
        {
            rawX = (ushort)(AutomapRules.NoteScreenCoordBit | (ushort)clickX);
            y = (ushort)clickY;
        }
        else
        {
            var tile = AutomapRules.ScreenToMapTile(clickX, clickY, runtime.Viewport.MapLeft, runtime.Viewport.MapTop);
            rawX = (ushort)Math.Clamp(tile.X, 1, AutomapRules.NoteCoordMask);
            y = (ushort)Math.Clamp(tile.Y, 0, ushort.MaxValue);
        }

        runtime.NoteEdit = new()
        {
            EditingNote = true,
            EditingIndex = -1,
            HoveredNoteIndex = runtime.NoteEdit.HoveredNoteIndex,
            DraftRawX = rawX,
            DraftY = y,
            EditScreenPos = new(clickX, clickY),
            DraftNote = string.Empty,
            EditCaret = 0,
        };
        runtime.Cursor.EditMaxChars = Math.Max(12, AutomapRules.ComputeNoteEditMaxChars(clickX, ClassicFramebuffer.Width));
        runtime.Cursor.CaretTimer = 0.0;
        runtime.Cursor.CaretBlinkCounter = 1;
        runtime.Cursor.CaretVisible = false;
    }

    /// <summary>Begins inline editing for an existing note at <paramref name="hitIndex"/>.</summary>
    public void BeginExistingNoteEdit(AutomapRuntime runtime, int hitIndex)
    {
        var existing = runtime.Notes[hitIndex];
        var screenPt = ResolveNoteScreenPos(existing, runtime.Viewport.MapLeft, runtime.Viewport.MapTop);
        runtime.NoteEdit = new()
        {
            EditingNote = true,
            EditingIndex = hitIndex,
            HoveredNoteIndex = runtime.NoteEdit.HoveredNoteIndex,
            DraftRawX = existing.RawX,
            DraftY = existing.Y,
            EditScreenPos = screenPt,
            DraftNote = existing.Text,
            EditCaret = existing.Text.Length,
        };
        runtime.Cursor.EditMaxChars = Math.Max(16, AutomapRules.ComputeNoteEditMaxChars(screenPt.X, ClassicFramebuffer.Width));
        runtime.Cursor.CaretTimer = 0.0;
        runtime.Cursor.CaretBlinkCounter = 1;
        runtime.Cursor.CaretVisible = false;
    }

    /// <summary>Processes inline keyboard note editing, clear on Escape, and commit on Enter or right-click.</summary>
    public void UpdateNoteEdit(AutomapRuntime runtime)
    {
        if (host.Mouse.IsSecondaryPressed())
        {
            CommitNoteEdit(runtime);
            return;
        }

        runtime.Cursor.CaretBlinkCounter = (runtime.Cursor.CaretBlinkCounter + 1) & 0xFFFF;
        persistence.RecordCarriedEditBlink((ushort)runtime.Cursor.CaretBlinkCounter);

        if ((runtime.Cursor.CaretBlinkCounter & 7) == 0)
            runtime.Cursor.CaretVisible = !runtime.Cursor.CaretVisible;

        if (host.Keyboard.IsKeyPressed(Keys.Escape))
        {
            runtime.NoteEdit.DraftNote = string.Empty;
            runtime.NoteEdit.EditCaret = 0;
            runtime.Cursor.CaretTimer = 0.0;
            runtime.Cursor.CaretVisible = false;
            return;
        }

        ApplyKeyEdits(runtime);

        if (host.Keyboard.IsKeyPressed(Keys.Enter))
            CommitNoteEdit(runtime);
    }

    /// <summary>Updates which existing map note is hovered beneath the live cursor.</summary>
    public void UpdateHoveredNote(AutomapRuntime runtime)
    {
        if (!persistence.NotesAllowedInCurrentArea(runtime.Viewport.IsWilderness)
            || !AutomapRules.IsClickInAutomap(runtime.Cursor.CursorPos.X, runtime.Cursor.CursorPos.Y))
        {
            runtime.NoteEdit.HoveredNoteIndex = -1;
            return;
        }

        runtime.NoteEdit.HoveredNoteIndex = FindNoteAtScreenPos(runtime, runtime.Cursor.CursorPos.X, runtime.Cursor.CursorPos.Y);
    }

    private void ApplyKeyEdits(AutomapRuntime runtime)
    {
        ref var edit = ref runtime.NoteEdit;
        var kb = host.Keyboard;
        ApplyCaretNavigation(ref edit, ref runtime.Cursor.CaretTimer);

        if (kb.IsKeyPressedRepeated(Keys.Backspace))
        {
            if (edit.EditCaret > 0)
            {
                edit.DraftNote = edit.DraftNote.Remove(edit.EditCaret - 1, 1);
                edit.EditCaret--;
            }

            runtime.Cursor.CaretTimer = 0.0;
            runtime.Cursor.CaretVisible = false;
        }

        if (kb.IsKeyPressedRepeated(Keys.Delete))
        {
            if (edit.EditCaret < edit.DraftNote.Length)
                edit.DraftNote = edit.DraftNote.Remove(edit.EditCaret, 1);

            runtime.Cursor.CaretTimer = 0.0;
            runtime.Cursor.CaretVisible = false;
        }

        if (kb.Text.Count > 0)
        {
            for (var i = 0; i < kb.Text.Count; i++)
            {
                var rune = kb.Text[i];

                if (rune.Value is >= 32 and <= 126)
                {
                    if (edit.DraftNote.Length < runtime.Cursor.EditMaxChars)
                    {
                        edit.DraftNote = edit.DraftNote.Insert(edit.EditCaret, ((char)rune.Value).ToString());
                        edit.EditCaret++;
                    }

                    runtime.Cursor.CaretTimer = 0.0;
                    runtime.Cursor.CaretVisible = false;
                }
            }

            return;
        }

        if (ApplyFallbackNoteKeyPresses(kb, ref edit, runtime.Cursor.EditMaxChars, ref runtime.Cursor.CaretTimer))
            runtime.Cursor.CaretVisible = false;
    }

    private static bool ApplyFallbackNoteKeyPresses(
        RootKeyboard kb, ref AutomapNoteEditState edit, int maxChars, ref double caretTimer)
    {
        var hadKey = false;
        var shift = kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift);

        for (var c = 0; c < 26; c++)
        {
            if (kb.IsKeyPressed(Keys.A + c))
            {
                hadKey = true;

                if (edit.DraftNote.Length < maxChars)
                {
                    edit.DraftNote = edit.DraftNote.Insert(edit.EditCaret, ((char)((shift ? 'A' : 'a') + c)).ToString());
                    edit.EditCaret++;
                }

                caretTimer = 0.0;
            }
        }

        for (var d = 0; d < 10; d++)
        {
            if (kb.IsKeyPressed(Keys.D0 + d) || kb.IsKeyPressed(Keys.Keypad0 + d))
            {
                hadKey = true;

                if (edit.DraftNote.Length < maxChars)
                {
                    edit.DraftNote = edit.DraftNote.Insert(edit.EditCaret, ((char)('0' + d)).ToString());
                    edit.EditCaret++;
                }

                caretTimer = 0.0;
            }
        }

        if (kb.IsKeyPressed(Keys.Space))
        {
            hadKey = true;

            if (edit.DraftNote.Length < maxChars)
            {
                edit.DraftNote = edit.DraftNote.Insert(edit.EditCaret, " ");
                edit.EditCaret++;
            }

            caretTimer = 0.0;
        }

        return hadKey;
    }

    private void ApplyCaretNavigation(ref AutomapNoteEditState edit, ref double caretTimer)
    {
        var kb = host.Keyboard;

        if (kb.IsKeyPressedRepeated(Keys.Left) && edit.EditCaret > 0)
        {
            edit.EditCaret--;
            caretTimer = 0.0;
        }
        else if (kb.IsKeyPressedRepeated(Keys.Right) && edit.EditCaret < edit.DraftNote.Length)
        {
            edit.EditCaret++;
            caretTimer = 0.0;
        }
        else if (kb.IsKeyPressed(Keys.Home))
        {
            edit.EditCaret = 0;
            caretTimer = 0.0;
        }
        else if (kb.IsKeyPressed(Keys.End))
        {
            edit.EditCaret = edit.DraftNote.Length;
            caretTimer = 0.0;
        }
    }

    /// <summary>Commits the active inline note edit and persists automap notes.</summary>
    public void CommitNoteEdit(AutomapRuntime runtime)
    {
        ref var edit = ref runtime.NoteEdit;
        var trimmed = edit.DraftNote.TrimEnd();

        if (edit.EditingIndex >= 0 && edit.EditingIndex < runtime.Notes.Count)
        {
            if (string.IsNullOrWhiteSpace(trimmed))
                runtime.Notes.RemoveAt(edit.EditingIndex);
            else runtime.Notes[edit.EditingIndex] = new(edit.DraftRawX, edit.DraftY, trimmed);
        }
        else if (!string.IsNullOrWhiteSpace(trimmed)
            && runtime.Notes.Count < AutomapRules.MaxNotes
            && !AutomapRules.IsDuplicateNote(runtime.Notes, edit.DraftRawX, edit.DraftY, trimmed))
        {
            runtime.Notes.Add(new(edit.DraftRawX, edit.DraftY, trimmed));
        }

        CancelNoteEdit(runtime);
        persistence.Persist(runtime.Notes, runtime.Viewport.StorageKind, runtime.Viewport.AutomapKey);
    }

    /// <summary>Cancels the active inline note edit without saving.</summary>
    public static void CancelNoteEdit(AutomapRuntime runtime)
    {
        runtime.NoteEdit.EditingNote = false;
        runtime.NoteEdit.EditingIndex = -1;
        runtime.NoteEdit.DraftNote = string.Empty;
        runtime.NoteEdit.EditCaret = 0;
    }

    private int FindNoteAtScreenPos(AutomapRuntime runtime, int screenX, int screenY)
    {
        var font = host.Ui.FontS;
        var clickTile = AutomapRules.ScreenToMapTile(screenX, screenY, runtime.Viewport.MapLeft, runtime.Viewport.MapTop);

        for (var i = 0; i < runtime.Notes.Count; i++)
        {
            var note = runtime.Notes[i];

            if (!note.IsOccupied)
                continue;

            var widthPx = font != null ? font.MeasureText(note.Text) : note.Text.Length * 4;

            if (note.IsScreenCoord)
            {
                var sx = note.MaskedX;
                var sy = note.Y;

                if (screenX >= sx && screenX <= sx + Math.Max(6, widthPx) && screenY >= sy && screenY <= sy + 6)
                    return i;

                continue;
            }

            if (AutomapRules.HitTestNote(note.RawX, note.Y, widthPx, clickTile.X, clickTile.Y, false) == true)
                return i;
        }

        return -1;
    }

    private static Vec2i ResolveNoteScreenPos(AutomapNoteEntry note, short mapLeft, short mapTop) =>
        note.IsScreenCoord
            ? new(note.MaskedX, note.Y)
            : AutomapRules.NoteMapToScreen(note.RawX, note.Y, mapLeft, mapTop);
}
