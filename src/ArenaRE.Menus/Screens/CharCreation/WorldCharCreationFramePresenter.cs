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

    /// <summary>Renders the active stage directly into the classic framebuffer with explicit cursor and backdrop flags.</summary>
    public void RenderCurrentStage(bool drawCursor, bool backdropOnly, bool? caretVisibleOverride)
    {
        var frame = new CharCreationRenderFrame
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
        renderer.Render(in frame);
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
