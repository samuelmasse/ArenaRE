namespace ArenaRE;

/// <summary>Interactive classic Automap screen with panning, edge scrolling, compass controls, and persisted map notes.</summary>
[Level]
public class AutomapState(
    AppMenuHost host,
    AppWorldLifecycle lifecycle,
    LevelAutomapPersistence persistence,
    LevelAutomapNoteController noteController,
    LevelAutomapRenderer renderer) : State, ITextEntryScreen
{
    private const int ExitMinX = 0x00F0;
    private const int ExitMaxX = 0x0120;
    private const int ExitMinY = 0x00A4;
    private const int ExitMaxY = 0x00BB;
    private const int EdgeScrollMarginPx = 6;
    private const double PanHoldRepeatIntervalSeconds = 0.07;

    private readonly AutomapRuntime runtime = new();

    /// <inheritdoc />
    public bool IsTextEntryActive => runtime.NoteEdit.EditingNote;

    /// <summary>Gets the active area's automap storage classification.</summary>
    public AutomapStorageKind StorageKind => runtime.Viewport.StorageKind;

    /// <summary>Gets the computed 32-bit automap archive key for the active area.</summary>
    public uint AutomapKey => runtime.Viewport.AutomapKey;

    /// <summary>Gets the current viewport origin tile (MapLeft, MapTop).</summary>
    public Vec2i ViewportOriginTile => new(runtime.Viewport.MapLeft, runtime.Viewport.MapTop);

    /// <summary>Gets whether the Automap is currently fading in or out.</summary>
    public bool IsFading => runtime.Fade.IsFading || runtime.Fade.IsFadingOut;

    /// <summary>Gets the live automap runtime state for Modern UI inspection.</summary>
    public AutomapRuntime Runtime => runtime;

    /// <summary>Gets whether map notes can be authored in the active area.</summary>
    public bool AreNotesAllowed => persistence.NotesAllowedInCurrentArea(runtime.Viewport.IsWilderness);

    /// <summary>Pans the automap by one tile along <paramref name="dx"/> / <paramref name="dy"/>.</summary>
    public void ModernPan(int dx, int dy)
    {
        if (dy < 0)
            DispatchCompass(AutomapRules.ButtonHandlerPanUp);
        else if (dy > 0)
            DispatchCompass(AutomapRules.ButtonHandlerPanDown);

        if (dx > 0)
            DispatchCompass(AutomapRules.ButtonHandlerPanDecX);
        else if (dx < 0)
            DispatchCompass(AutomapRules.ButtonHandlerPanIncX);
    }

    /// <summary>Recenters the automap viewport on the player's current tile.</summary>
    public void ModernCenter() => DispatchCompass(AutomapRules.ButtonHandlerCenter);

    /// <summary>Opens the inline note editor at the player's tile.</summary>
    public void ModernBeginAddNote() => noteController.TryBeginNoteFromHotkey(runtime);

    /// <summary>Begins adding or editing a map note at classic automap screen coordinates for Modern UI clicks.</summary>
    public void ModernBeginNoteAtScreenPos(int sx, int sy)
    {
        if (persistence.NotesAllowedInCurrentArea(runtime.Viewport.IsWilderness)
            && AutomapRules.IsClickInAutomap(sx, sy))
        {
            noteController.BeginNoteEditAtScreenPos(runtime, sx, sy);
        }
    }

    /// <summary>Opens the inline note editor for an existing note index.</summary>
    public void ModernEditNote(int index)
    {
        if ((uint)index < (uint)runtime.Notes.Count)
            noteController.BeginExistingNoteEdit(runtime, index);
    }

    /// <summary>Commits the active inline map note edit.</summary>
    public void ModernCommitNote() => noteController.CommitNoteEdit(runtime);

    /// <summary>Cancels the active inline map note edit.</summary>
    public void ModernCancelNote() => LevelAutomapNoteController.CancelNoteEdit(runtime);

    /// <summary>Draws the live automap pixels into the classic framebuffer without presenting.</summary>
    public void ModernDrawPixels() => renderer.DrawToFramebuffer(runtime);

    /// <summary>Persists notes and returns immediately to live 3D gameplay for Modern UI.</summary>
    public void ModernClose()
    {
        persistence.Persist(runtime.Notes, runtime.Viewport.StorageKind, runtime.Viewport.AutomapKey);
        lifecycle.ResumeCurrentLevel();
    }

    /// <inheritdoc />
    public override void Load()
    {
        runtime.CompassButtons = persistence.GetCompassButtons();
        persistence.OpenAndLoad(
            runtime.Notes,
            out var storageKind,
            out var key,
            out var isWild,
            out var centerX,
            out var centerY);
        var (mapLeft, mapTop) = AutomapRules.ComputeAutomapOrigin(centerX, centerY);

        runtime.Viewport = new()
        {
            StorageKind = storageKind,
            AutomapKey = key,
            IsWilderness = isWild,
            CenterX = centerX,
            CenterY = centerY,
            MapLeft = mapLeft,
            MapTop = mapTop,
        };
        runtime.Cursor = new()
        {
            CursorPos = new(160, 100),
            FadeOutCursorPos = new(160, 100),
        };
        runtime.NoteEdit = new()
        {
            EditingIndex = -1,
            HoveredNoteIndex = -1,
            DraftNote = string.Empty,
        };
        if (host.IsModernUiActive)
            runtime.Fade.Reset();
        else runtime.Fade.StartFadeIn();
    }

    /// <inheritdoc />
    public override void Unload() =>
        persistence.Persist(runtime.Notes, runtime.Viewport.StorageKind, runtime.Viewport.AutomapKey);

    /// <inheritdoc />
    public override void Update(double delta)
    {
        runtime.Cursor.CursorPos = host.CursorPosition;
        runtime.Cursor.CaretTimer += delta;
        var wasFading = runtime.Fade.IsFading || runtime.Fade.IsFadingOut;
        runtime.Fade.Update(delta);

        if (wasFading || runtime.Fade.IsFading || runtime.Fade.IsFadingOut)
            return;

        if (host.IsOverlayCapturingInput)
            return;

        if (runtime.NoteEdit.EditingNote)
        {
            noteController.UpdateNoteEdit(runtime);
            return;
        }

        if (host.Overlay.IsModernUiOwningScreen)
            return;

        var secondaryClick = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (host.Controls.AutomapClose.WasPressed || secondaryClick)
        {
            BeginCloseAutomap();
            return;
        }

        if (host.CanAcceptRawClick && host.Mouse.IsMainPressed())
        {
            HandleMainClick();
            return;
        }

        UpdateKeyboardPan();
        UpdateEdgeAndHoldPan(delta);
        noteController.UpdateHoveredNote(runtime);

        if (host.Controls.AutomapAddNote.WasPressed)
            noteController.TryBeginNoteFromHotkey(runtime);
    }

    /// <inheritdoc />
    public override void Render() => renderer.Render(runtime);

    private void BeginCloseAutomap()
    {
        persistence.Persist(runtime.Notes, runtime.Viewport.StorageKind, runtime.Viewport.AutomapKey);

        if (host.IsModernUiActive)
        {
            lifecycle.ResumeCurrentLevel();
            return;
        }

        runtime.Fade.StartFadeOut(
            lifecycle.ResumeCurrentLevel,
            ClassicPaletteFade.DefaultFadeInSteps,
            ClassicPaletteFade.FastFadeRetraces);
    }

    private void HandleMainClick()
    {
        var click = runtime.Cursor.CursorPos;

        if (click.X >= ExitMinX && click.X <= ExitMaxX && click.Y >= ExitMinY && click.Y <= ExitMaxY)
        {
            BeginCloseAutomap();
            return;
        }

        noteController.UpdateHoveredNote(runtime);

        for (var i = 0; i < runtime.CompassButtons.Length; i++)
        {
            if (AppMenuHost.ContainsInclusive(runtime.CompassButtons[i].Rect, click))
            {
                DispatchCompass(runtime.CompassButtons[i].Handler);
                return;
            }
        }

        if (persistence.NotesAllowedInCurrentArea(runtime.Viewport.IsWilderness)
            && AutomapRules.IsClickInAutomap(click.X, click.Y))
        {
            noteController.BeginNoteEditAtScreenPos(runtime, click.X, click.Y);
        }
    }

    private void UpdateKeyboardPan()
    {
        var controls = host.Controls;
        var panStep = controls.AutomapPan.DigitalStep;
        var moved = false;

        if (panStep.Y < 0)
        {
            persistence.ApplyCompassAction(AutomapRules.ButtonHandlerPanUp, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
            moved = true;
        }
        else if (panStep.Y > 0)
        {
            persistence.ApplyCompassAction(AutomapRules.ButtonHandlerPanDown, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
            moved = true;
        }

        if (panStep.X > 0)
        {
            persistence.ApplyCompassAction(AutomapRules.ButtonHandlerPanDecX, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
            moved = true;
        }
        else if (panStep.X < 0)
        {
            persistence.ApplyCompassAction(AutomapRules.ButtonHandlerPanIncX, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
            moved = true;
        }

        if (controls.AutomapCenter.WasPressed)
        {
            persistence.ApplyCompassAction(AutomapRules.ButtonHandlerCenter, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
            moved = true;
        }

        if (moved)
            UpdateViewportOrigin();
    }

    private void UpdateEdgeAndHoldPan(double delta)
    {
        var heldHandler = ResolveHeldPanHandler();

        if (heldHandler == 0 || heldHandler == AutomapRules.ButtonHandlerCenter)
        {
            runtime.Viewport.PanHoldTimer = 0.0;
            return;
        }

        runtime.Viewport.PanHoldTimer += delta;

        if (runtime.Viewport.PanHoldTimer < PanHoldRepeatIntervalSeconds)
            return;

        runtime.Viewport.PanHoldTimer = 0.0;
        DispatchCompass(heldHandler);
    }

    private ushort ResolveHeldPanHandler()
    {
        var pos = runtime.Cursor.CursorPos;

        if (host.Mouse.IsMainDown())
        {
            for (var i = 0; i < runtime.CompassButtons.Length; i++)
            {
                if (AppMenuHost.ContainsInclusive(runtime.CompassButtons[i].Rect, pos))
                    return runtime.CompassButtons[i].Handler;
            }

            return 0;
        }

        if (pos.X < EdgeScrollMarginPx)
            return AutomapRules.ButtonHandlerPanIncX;

        if (pos.X >= ClassicFramebuffer.Width - EdgeScrollMarginPx)
            return AutomapRules.ButtonHandlerPanDecX;

        if (pos.Y < EdgeScrollMarginPx)
            return AutomapRules.ButtonHandlerPanUp;

        if (pos.Y >= ClassicFramebuffer.Height - EdgeScrollMarginPx)
            return AutomapRules.ButtonHandlerPanDown;

        return 0;
    }

    private void DispatchCompass(ushort handler)
    {
        persistence.ApplyCompassAction(handler, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
        UpdateViewportOrigin();
    }

    private void UpdateViewportOrigin()
    {
        var (left, top) = AutomapRules.ComputeAutomapOrigin(runtime.Viewport.CenterX, runtime.Viewport.CenterY);
        runtime.Viewport.MapLeft = left;
        runtime.Viewport.MapTop = top;
    }
}
