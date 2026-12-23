namespace ArenaRE;

/// <summary>Assembles per-frame render inputs and presents character creation frames, dissolves, and palette holds.</summary>
[World]
public class WorldCharCreationFramePresenter(
    AppMenuHost host,
    AppCharCreationRenderer renderer,
    WorldSession session,
    WorldCharCreationQuizSession quizSession,
    WorldCharCreationRuntime runtime)
{
    /// <summary>Renders and presents the active dissolve, black hold, cleared-VRAM wait, or live creation stage.</summary>
    public void RenderFrame()
    {
        if (host.Overlay.IsModernUiOwningScreen)
        {
            RenderModernBackdrop();
            return;
        }

        if (host.Dissolve.IsActive)
        {
            host.Dissolve.ApplyTo(host.Screen);
            host.Presenter.Present(host.Screen, runtime.Fade);
            return;
        }

        if (runtime.Fade.IsBlackHold)
        {
            RenderBlackHold();
            return;
        }

        if (runtime.Transitions.HoldClearedPaletteVram)
        {
            RenderCurrentStage(false, true, null);
            host.Screen.Clear(0);
            host.Presenter.Present(host.Screen, runtime.Fade);
            return;
        }

        var backdropOnly = runtime.Transitions.HideInitialMenuDuringFade || runtime.Transitions.FadeBackdropOnly;
        var drawCursor = !backdropOnly && !runtime.Fade.IsFadingIn && runtime.Transitions.SecondPaletteWaitTimer <= 0.0;
        RenderCurrentStage(drawCursor, backdropOnly, null);
        host.Presenter.Present(host.Screen, runtime.Fade);
    }

    /// <summary>Clears any active stacked-menu cursor warp override after an explicit pointer move.</summary>
    public void ClearPendingCursorOverride() => runtime.Transitions.CursorWarp.HasOverride = false;

    /// <summary>Resolves the effective 320x200 classic cursor coordinate, honoring stacked-menu warps and bounds.</summary>
    public Vec2i ResolveCursorPos()
    {
        var rawPos = host.CursorPosition;

        if (host.IsModernUiActive)
        {
            runtime.Transitions.CursorWarp = default;
            return rawPos;
        }

        ref var warp = ref runtime.Transitions.CursorWarp;
        var effective = rawPos;

        if (warp.HasOverride)
        {
            if (rawPos == warp.RawPosAtOverride)
                effective = warp.OverridePos;
            else warp.HasOverride = false;
        }

        var menuKey = GetActiveStackedMenuKey();

        if (menuKey != 0 && warp.ActiveMenuKey == menuKey && renderer.LastMenuRects.Length >= 2)
        {
            var rects = renderer.LastMenuRects;
            return ClassicUiBoxHelper.ClampOrWarpMenuCursor(effective, warp.ActiveMenuOpenedRawPos, rects[0], rects[^1]);
        }

        return effective;
    }

    /// <summary>Renders the active stage directly into the classic framebuffer with explicit cursor and backdrop flags.</summary>
    public void RenderCurrentStage(bool drawCursor, bool backdropOnly, bool? caretVisibleOverride)
    {
        var frame = BuildRenderFrame(drawCursor, backdropOnly, caretVisibleOverride);

        if (!renderer.RenderStage(in frame))
            return;

        var drawCursorPos = runtime.Flow.CursorPos;

        if (drawCursor && !host.IsModernUiActive)
        {
            drawCursorPos = ApplyStackedMenuCursorBounds();
            runtime.Flow.CursorPos = drawCursorPos;
        }

        renderer.DrawStageCursor(in frame, drawCursorPos);
    }

    private CharCreationRenderFrame BuildRenderFrame(bool drawCursor, bool backdropOnly, bool? caretVisibleOverride) => new()
    {
        Stage = runtime.Flow.Stage,
        Overlay = runtime.Flow.Overlay,
        Draft = runtime.Draft,
        TextEngine = session.TextEngine,
        Quiz = new()
        {
            Questions = quizSession.ActiveQuestions,
            QuestionIndex = runtime.Quiz.QuestionIndex,
            ScrollLines = quizSession.GetScrollLines(runtime.Quiz.QuestionIndex),
            ScrollPixelY = runtime.Quiz.ScrollPixelY,
            RollerFrame = runtime.Quiz.RollerFrame,
            ArchetypeCounts = runtime.Quiz.ArchetypeCounts,
            ActiveMovie = runtime.Quiz.Movie.ActiveMovie,
            ActiveMovieDecoder = runtime.Quiz.Movie.ActiveDecoder,
        },
        Ui = new()
        {
            ClassScroll = runtime.Flow.ClassScroll,
            SelectedClassRow = runtime.Flow.SelectedClassRow,
            SelectedAttr = runtime.Sheet.SelectedAttr,
            BioStep = runtime.Sheet.BioStep,
            ProvinceFactText = runtime.Sheet.ProvinceFactText,
            UnrollStep = runtime.ScrollAnim.UnrollStep,
            GenericScrollFrame = runtime.ScrollAnim.GenericScrollFrame,
            IsPlayingGenericScroll = runtime.ScrollAnim.IsPlayingGenericScroll,
        },
        Edit = new()
        {
            NameCaretIndex = runtime.Edit.NameCaret,
            CaretVisible = caretVisibleOverride ?? runtime.Edit.CaretVisible,
            EditingSheetName = runtime.Edit.EditingSheetName,
            CursorPos = runtime.Flow.CursorPos,
            DrawCursor = drawCursor,
            BackdropOnly = backdropOnly,
        },
    };

    private Vec2i ApplyStackedMenuCursorBounds()
    {
        ref var warp = ref runtime.Transitions.CursorWarp;
        var menuKey = GetActiveStackedMenuKey();
        var rects = renderer.LastMenuRects;

        if (menuKey == 0 || rects.Length < 2)
        {
            warp.ActiveMenuKey = 0;
            return ResolveCursorPos();
        }

        var rawPos = host.CursorPosition;
        var current = ResolveCursorPos();

        if (warp.ActiveMenuKey != menuKey)
        {
            warp.ActiveMenuKey = menuKey;
            warp.ActiveMenuOpenedRawPos = current;
            var bounded = ClassicUiBoxHelper.ClampOrWarpMenuCursor(current, current, rects[0], rects[^1]);

            if (bounded != current)
            {
                warp.HasOverride = true;
                warp.OverridePos = bounded;
                warp.RawPosAtOverride = rawPos;
            }

            return bounded;
        }

        return ClassicUiBoxHelper.ClampOrWarpMenuCursor(current, warp.ActiveMenuOpenedRawPos, rects[0], rects[^1]);
    }

    private int GetActiveStackedMenuKey()
    {
        if (runtime.ScrollAnim.IsPlayingGenericScroll)
            return 0;

        return (runtime.Flow.Stage, runtime.Flow.Overlay) switch
        {
            (CharCreationStage.ChooseMode, CharCreationOverlayKind.None) => 1,
            (CharCreationStage.SelectGender, CharCreationOverlayKind.None) => 2,
            (CharCreationStage.SelectProvince, CharCreationOverlayKind.ProvinceConfirm) => 3,
            (CharCreationStage.AllocateStats, CharCreationOverlayKind.StatsConfirmReroll) => 4,
            (CharCreationStage.SelectPortrait, CharCreationOverlayKind.PortraitConfirmFinal) => 5,
            (CharCreationStage.Quiz, CharCreationOverlayKind.QuizConfirmClass) => 6,
            _ => 0,
        };
    }

    private void RenderBlackHold()
    {
        host.Screen.Clear(0);

        if (runtime.Transitions.ShowSheetBgDuringBlackHold)
        {
            var race = Math.Clamp(runtime.Draft.Identity.RaceIndex, 0, 7);
            var bgName = runtime.Draft.Identity.IsFemale ? $"CHRBKF0{race}.IMG" : $"CHARBK0{race}.IMG";
            var bgImg = host.Assets.TryGetImage(bgName);

            if (bgImg != null)
                host.Screen.DrawImage(bgImg);
        }

        host.Presenter.Present(host.Screen, runtime.Fade);
    }

    /// <summary>Draws the clean Modern UI backdrop, province map, or paperdoll into the classic framebuffer without presenting.</summary>
    public void DrawModernBackdropToFramebuffer()
    {
        if (runtime.Flow.Stage is CharCreationStage.SelectProvince or CharCreationStage.RaceBio)
        {
            host.Screen.Clear(0);
            renderer.Assets.DrawProvinceMapBase(runtime.Draft.Identity.RaceIndex);
        }
        else RenderCurrentStage(false, true, false);
    }

    private void RenderModernBackdrop()
    {
        if (runtime.Flow.Stage is CharCreationStage.AllocateStats or CharCreationStage.SelectPortrait)
            host.Screen.Clear(0);
        else DrawModernBackdropToFramebuffer();

        host.Presenter.Present(host.Screen, runtime.Fade);
    }
}
