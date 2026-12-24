namespace ArenaRE;

/// <summary>Handles input for the 10-question character creation class quiz, scroll rollers, and resolved class prompt.</summary>
[World]
public class WorldCharCreationQuizController(
    AppArenaContent content,
    AppMenuHost host,
    AppCharCreationRenderer renderer,
    WorldCharCreationQuizSession quizSession,
    WorldCharCreationRuntime runtime,
    WorldCharCreationTransitions transitions,
    WorldCharCreationQuizMovie quizMovie)
{
    private const double QuizRollerPixelsPerSecond = 70.0;

    /// <summary>Gets the number of rolled questions in the active quiz session.</summary>
    public int QuestionCount => quizSession.ActiveQuestions.Count;

    /// <summary>Gets whether a quiz answer figure movie is actively playing frames.</summary>
    public bool IsPlayingAnswerMovie => quizMovie.IsPlayingAnswerMovie;

    /// <summary>Gets the PIT tick delay per frame for the currently playing quiz figure movie.</summary>
    public int ActiveMovieFrameDelayTicks => quizMovie.ActiveMovieFrameDelayTicks;

    /// <summary>Gets the active quiz question, or <see langword="null"/> when out of range.</summary>
    public QuizQuestion? CurrentQuestion =>
        (uint)runtime.Quiz.QuestionIndex < (uint)quizSession.ActiveQuestions.Count
            ? quizSession.ActiveQuestions[runtime.Quiz.QuestionIndex]
            : null;

    /// <summary>Starts a fresh 10-question class quiz immediately for the Modern UI wizard.</summary>
    public void ModernStartQuiz()
    {
        if (!quizSession.HasFullQuiz)
        {
            runtime.Flow.Stage = CharCreationStage.SelectClass;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            return;
        }

        quizSession.RollNewSession();
        runtime.Quiz = default;
        runtime.Flow.Stage = CharCreationStage.Quiz;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
    }

    /// <summary>Applies quiz option <paramref name="optionIndex"/> (0..2) and advances immediately for Modern UI.</summary>
    public void ModernPickOption(int optionIndex)
    {
        var q = CurrentQuestion;

        if (!q.HasValue || (uint)optionIndex >= (uint)q.Value.Options.Count)
            return;

        var archetype = q.Value.Options[optionIndex].Archetype;
        var c = runtime.Quiz.ArchetypeCounts;
        runtime.Quiz.ArchetypeCounts = archetype == QuizArchetype.Warrior
            ? new(c.X + 1, c.Y, c.Z)
            : archetype == QuizArchetype.Mage
                ? new(c.X, c.Y, c.Z + 1)
                : new(c.X, c.Y + 1, c.Z);

        var nextIndex = runtime.Quiz.QuestionIndex + 1;

        if (nextIndex < WorldCharCreationQuizSession.QuestionsPerRun && nextIndex < quizSession.ActiveQuestions.Count)
        {
            runtime.Quiz.QuestionIndex = nextIndex;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            return;
        }

        var final = runtime.Quiz.ArchetypeCounts;
        runtime.Draft.Identity.ClassIndex = quizSession.ResolveClassId(final.X, final.Y, final.Z);
        runtime.Flow.CameFromQuiz = true;
        runtime.Flow.Overlay = CharCreationOverlayKind.QuizConfirmClass;
    }

    /// <summary>Accepts the quiz-resolved class or switches to manual class selection for Modern UI.</summary>
    public void ModernConfirmClass(bool accept)
    {
        if (accept)
        {
            runtime.Flow.Stage = CharCreationStage.EnterName;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
            return;
        }

        runtime.Flow.CameFromQuiz = false;
        runtime.Flow.Stage = CharCreationStage.SelectClass;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
    }

    /// <summary>Updates the active quiz stage, intro prompt, figure movie, or final class confirmation.</summary>
    public void UpdateQuiz(double delta, bool clicked)
    {
        if (runtime.Flow.Overlay == CharCreationOverlayKind.QuizIntro)
        {
            UpdateQuizIntro(clicked);
            return;
        }

        if (runtime.Flow.Overlay == CharCreationOverlayKind.QuizAnswerMovie)
        {
            quizMovie.UpdateAnswerMovie(delta, clicked);
            return;
        }

        if (runtime.Flow.Overlay == CharCreationOverlayKind.QuizConfirmClass)
        {
            UpdateQuizConfirmClass(clicked);
            return;
        }

        if (host.Controls.MenuCancel.WasPressed)
        {
            transitions.TransitionStage(() =>
            {
                runtime.Flow.Stage = CharCreationStage.ChooseMode;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            }, CharCreationStage.ChooseMode, false);
            return;
        }

        if (renderer.Assets.HasQuizRollerDfas)
            UpdateQuizRollerScroll(delta);

        var chosen = ReadChosenQuizOption(clicked);

        if (chosen < 0 || (uint)runtime.Quiz.QuestionIndex >= (uint)quizSession.ActiveQuestions.Count)
            return;

        if (clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        var options = quizSession.ActiveQuestions[runtime.Quiz.QuestionIndex].Options;

        if ((uint)chosen < (uint)options.Count)
            quizMovie.BeginAnswerMovie(options[chosen].Archetype);
    }

    private void UpdateQuizIntro(bool clicked)
    {
        var controls = host.Controls;

        if (controls.MenuCancel.WasPressed)
        {
            transitions.TransitionStage(() =>
            {
                runtime.Flow.Stage = CharCreationStage.ChooseMode;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            }, CharCreationStage.ChooseMode, false);
            return;
        }

        if (!clicked && !controls.MenuConfirm.WasPressed && !controls.MenuAdvance.WasPressed)
            return;

        if (clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        transitions.DissolveOutToBackdrop(() =>
        {
            transitions.WaitRetraces(3, () =>
            {
                quizSession.RollNextQuestion();
                transitions.DissolveInFromBackdrop(() =>
                {
                    runtime.Flow.Overlay = CharCreationOverlayKind.None;
                    runtime.Quiz.ScrollPixelY = 0;
                    runtime.Quiz.RollerFrame = 0;
                }, new(new(0, 0x0077), new(ClassicFramebuffer.Width, 0x0077 + 0x0050)));
            }, true);
        }, false);
    }

    private int ReadChosenQuizOption(bool clicked)
    {
        var chosen = host.Keyboard.IsKeyPressed(Keys.A) ? 0
            : host.Keyboard.IsKeyPressed(Keys.B) ? 1
            : host.Keyboard.IsKeyPressed(Keys.C) ? 2 : -1;

        if (chosen >= 0 || !clicked)
            return chosen;

        var lines = quizSession.GetScrollLines(runtime.Quiz.QuestionIndex);

        if (renderer.Assets.HasQuizRollerDfas && lines != null && lines.Count > 0)
            return CharCreationLayout.HitTestQuizScrollOption(lines, runtime.Quiz.ScrollPixelY, runtime.Flow.CursorPos);

        var rects = renderer.LastMenuRects;

        for (var i = 0; i < rects.Length && i < 3; i++)
        {
            if (AppMenuHost.ContainsInclusive(rects[i], runtime.Flow.CursorPos))
                chosen = i;
        }

        return chosen;
    }

    private void UpdateQuizRollerScroll(double delta)
    {
        var lines = quizSession.GetScrollLines(runtime.Quiz.QuestionIndex);

        if (lines == null)
            return;

        var maxPixelY = Math.Max(0, lines.Count * CharCreationLayout.QuizLineHeight - CharCreationLayout.QuizViewportHeight);

        if (maxPixelY <= 0)
            return;

        var scrollDir = GetRollerScrollDirection();

        if (scrollDir != 0)
        {
            runtime.Quiz.RollerTimer += Math.Max(0.0, delta) * QuizRollerPixelsPerSecond;
            var pxSteps = (int)runtime.Quiz.RollerTimer;

            if (pxSteps > 0)
            {
                runtime.Quiz.RollerTimer -= pxSteps;
                ScrollQuizByPixels(scrollDir * pxSteps, maxPixelY);
            }
        }
        else runtime.Quiz.RollerTimer = 0.0;

        var pageStep = host.Controls.MenuPage.DigitalStep;

        if (pageStep < 0)
            ScrollQuizByPixels(-24, maxPixelY);
        else if (pageStep > 0)
            ScrollQuizByPixels(24, maxPixelY);
    }

    private int GetRollerScrollDirection()
    {
        var mainDown = host.CanAcceptRawClick && host.Mouse.IsMainDown();
        var navY = host.Controls.MenuNavigate.Value.Y;

        if ((mainDown && AppMenuHost.ContainsInclusive(CharCreationLayout.QuizTopRollerRect, runtime.Flow.CursorPos))
            || navY < -0.5f)
            return -1;

        if ((mainDown && AppMenuHost.ContainsInclusive(CharCreationLayout.QuizBottomRollerRect, runtime.Flow.CursorPos))
            || navY > 0.5f)
            return 1;

        return 0;
    }

    private void ScrollQuizByPixels(int deltaPixels, int maxPixelY)
    {
        var prev = runtime.Quiz.ScrollPixelY;
        var next = Math.Clamp(prev + deltaPixels, 0, maxPixelY);
        var moved = next - prev;

        if (moved == 0)
            return;

        runtime.Quiz.ScrollPixelY = next;
        runtime.Quiz.RollerFrame = (runtime.Quiz.RollerFrame + moved) & 15;
    }

    private void UpdateQuizConfirmClass(bool clicked)
    {
        var controls = host.Controls;
        var keys = content.Catalog.Tables.Domains.UiScreens.CharCreation.Menus.Confirm.Keys;
        var rects = renderer.LastMenuRects;
        var yesClicked = clicked && rects.Length > 0 && AppMenuHost.ContainsInclusive(rects[0], runtime.Flow.CursorPos);
        var noClicked = clicked && rects.Length > 1 && AppMenuHost.ContainsInclusive(rects[1], runtime.Flow.CursorPos);

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[0]) || controls.MenuConfirm.WasPressed || yesClicked)
        {
            AcceptQuizResolvedClass(clicked);
            return;
        }

        var secondaryClick = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[1])
            || controls.MenuCancel.WasPressed
            || secondaryClick
            || noClicked)
        {
            RejectQuizResolvedClass(clicked);
        }
    }

    private void AcceptQuizResolvedClass(bool clicked)
    {
        if (clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        transitions.DissolveOutToBackdrop(() => UploadStartMenuPaletteAndContinue(() =>
            transitions.DissolveInFromBackdrop(EnterNameFromQuiz), EnterNameFromQuiz), true);
    }

    private void EnterNameFromQuiz()
    {
        runtime.Quiz.Movie = default;
        runtime.Flow.Stage = CharCreationStage.EnterName;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
        runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
        CharCreationInputHelper.PrepareClassicLineEdit(ref runtime.Edit);
    }

    private void RejectQuizResolvedClass(bool clicked)
    {
        if (clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        void EnterSelectClass()
        {
            runtime.Quiz.Movie = default;
            runtime.Flow.CameFromQuiz = false;
            runtime.Flow.Stage = CharCreationStage.SelectClass;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
        }

        transitions.DissolveOutToBackdrop(() => UploadStartMenuPaletteAndContinue(EnterSelectClass, EnterSelectClass), true);
    }

    private void UploadStartMenuPaletteAndContinue(Action onClassicUploaded, Action onModernImmediate)
    {
        if (host.IsModernUiActive)
        {
            onModernImmediate();
            return;
        }

        Span<byte> fromRgb6 = stackalloc byte[ArenaPalette.RawByteCount];
        host.Screen.CopyCurrentPaletteRgb6(fromRgb6);
        Span<byte> toRgb6 = stackalloc byte[ArenaPalette.RawByteCount];
        var basePal = host.Assets.TryGetImage("STARTGAM.MNU")?.Palette;

        if (basePal != null)
            basePal.Rgb6.CopyTo(toRgb6);
        else fromRgb6.CopyTo(toRgb6);

        runtime.Transitions.FadeBackdropOnly = true;
        runtime.Fade.StartDirectUpload(fromRgb6, toRgb6, () =>
        {
            runtime.Transitions.FadeBackdropOnly = false;
            runtime.Quiz.Movie = default;
            onClassicUploaded();
        });
    }
}
