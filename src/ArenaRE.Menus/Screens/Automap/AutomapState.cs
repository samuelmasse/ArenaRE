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
        runtime.Fade.StartFadeIn();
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

        var secondaryClick = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (host.Keyboard.IsKeyPressed(Keys.Escape) || host.Keyboard.IsKeyPressed(Keys.M) || secondaryClick)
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

        if (host.Keyboard.IsKeyPressed(Keys.N))
            noteController.TryBeginNoteFromHotkey(runtime);
    }

    /// <inheritdoc />
    public override void Render() => renderer.Render(runtime);

    private void BeginCloseAutomap()
    {
        persistence.Persist(runtime.Notes, runtime.Viewport.StorageKind, runtime.Viewport.AutomapKey);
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
        var kb = host.Keyboard;
        var moved = false;

        if (kb.IsKeyPressedRepeated(Keys.Up) || kb.IsKeyPressedRepeated(Keys.W))
        {
            persistence.ApplyCompassAction(AutomapRules.ButtonHandlerPanUp, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
            moved = true;
        }

        if (kb.IsKeyPressedRepeated(Keys.Down) || kb.IsKeyPressedRepeated(Keys.S))
        {
            persistence.ApplyCompassAction(AutomapRules.ButtonHandlerPanDown, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
            moved = true;
        }

        if (kb.IsKeyPressedRepeated(Keys.Right) || kb.IsKeyPressedRepeated(Keys.D))
        {
            persistence.ApplyCompassAction(AutomapRules.ButtonHandlerPanDecX, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
            moved = true;
        }

        if (kb.IsKeyPressedRepeated(Keys.Left) || kb.IsKeyPressedRepeated(Keys.A))
        {
            persistence.ApplyCompassAction(AutomapRules.ButtonHandlerPanIncX, ref runtime.Viewport.CenterX, ref runtime.Viewport.CenterY);
            moved = true;
        }

        if (kb.IsKeyPressed(Keys.C))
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
