namespace ArenaRE;

/// <summary>Plays post-answer archetype figure movies, applies pedestal glow tallies, and advances quiz steps.</summary>
[World]
public class WorldCharCreationQuizMovie(
    AppArenaContent content,
    AppAudio audio,
    AppMenuHost host,
    WorldCharCreationQuizSession quizSession,
    WorldCharCreationRuntime runtime,
    WorldCharCreationTransitions transitions)
{
    private const double QuizPostAnswerHoldSeconds = 20.0 / 70.0;

    /// <summary>Gets whether an archetype figure movie is actively playing frames (before the post-answer hold).</summary>
    public bool IsPlayingAnswerMovie =>
        runtime.Flow.Overlay == CharCreationOverlayKind.QuizAnswerMovie && !runtime.Quiz.Movie.MovieFinished;

    /// <summary>Gets the PIT tick delay per frame for the currently playing quiz figure movie.</summary>
    public int ActiveMovieFrameDelayTicks =>
        runtime.Quiz.Movie.ActiveMovie is { } movie ? ClassicFlicTiming.ComputeFrameDelayTicks(movie.SpeedMs) : 1;

    /// <summary>Starts the archetype answer sound and figure movie for <paramref name="archetype"/>.</summary>
    public void BeginAnswerMovie(QuizArchetype archetype)
    {
        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;
        audio.PlaySfx(cc.Menus.QuizAnswerSoundName, 0.85f, 0f);
        var kindIndex = archetype == QuizArchetype.Warrior ? 0 : archetype == QuizArchetype.Mage ? 2 : 1;
        var movies = cc.GenderAndConfirm.QuizFigureMovies;
        var movie = (uint)kindIndex < (uint)movies.Length ? host.Assets.TryLoadMovie(movies[kindIndex]) : null;
        var decoder = movie != null ? new FlcDecoder(movie) : null;

        runtime.Quiz.Movie = new()
        {
            ActiveMovie = movie,
            ActiveDecoder = decoder,
            PendingArchetype = kindIndex,
        };

        if (decoder != null && movie != null && decoder.DecodeNextFrame())
        {
            if (decoder.CurrentFrame >= movie.FrameCount - 1)
            {
                ApplyPendingQuizAnswerCount();
                runtime.Quiz.Movie.MovieFinished = true;
            }

            runtime.Flow.Overlay = CharCreationOverlayKind.QuizAnswerMovie;
            return;
        }

        ApplyPendingQuizAnswerCount();
        runtime.Quiz.Movie.MovieFinished = true;
        runtime.Flow.Overlay = CharCreationOverlayKind.QuizAnswerMovie;
    }

    /// <summary>Advances or skips the active archetype figure movie and post-answer glow hold.</summary>
    public void UpdateAnswerMovie(double delta, bool clicked)
    {
        if (!runtime.Quiz.Movie.MovieFinished)
        {
            if (clicked || host.Controls.MenuAdvance.WasPressed || host.Controls.MenuConfirm.WasPressed)
            {
                SkipQuizAnswerMovie(clicked);
                return;
            }

            StepQuizAnswerMovieFrame(delta);
            return;
        }

        if (host.IsModernUiActive)
        {
            CompleteQuizAnswerStep();
            return;
        }

        runtime.Quiz.Movie.HoldTimer += Math.Max(0.0, delta);

        if (runtime.Quiz.Movie.HoldTimer >= QuizPostAnswerHoldSeconds - 1e-9)
            CompleteQuizAnswerStep();
    }

    private void SkipQuizAnswerMovie(bool clicked)
    {
        if (clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        if (host.IsModernUiActive)
        {
            ApplyPendingQuizAnswerCount();
            CompleteQuizAnswerStep();
            return;
        }

        ApplyPendingQuizAnswerCount();
        runtime.Quiz.Movie.MovieFinished = true;
        runtime.Quiz.Movie.CancelledByInput = true;
        runtime.Quiz.Movie.HoldTimer = 0.0;
    }

    private void StepQuizAnswerMovieFrame(double delta)
    {
        var movie = runtime.Quiz.Movie.ActiveMovie;
        var decoder = runtime.Quiz.Movie.ActiveDecoder;

        if (movie == null || decoder == null)
        {
            ApplyPendingQuizAnswerCount();
            runtime.Quiz.Movie.MovieFinished = true;
            return;
        }

        var frameDelay = ClassicFlicTiming.ComputeFrameDelaySeconds(movie.SpeedMs);
        runtime.Quiz.Movie.MovieTimer += Math.Max(0.0, delta);

        while (runtime.Quiz.Movie.MovieTimer >= frameDelay)
        {
            runtime.Quiz.Movie.MovieTimer -= frameDelay;

            if (!decoder.DecodeNextFrame() || decoder.CurrentFrame >= movie.FrameCount - 1)
            {
                ApplyPendingQuizAnswerCount();
                runtime.Quiz.Movie.MovieFinished = true;
                runtime.Quiz.Movie.HoldTimer = 0.0;
                return;
            }
        }
    }

    private void ApplyPendingQuizAnswerCount()
    {
        if (runtime.Quiz.Movie.AnswerCountApplied)
            return;

        runtime.Quiz.Movie.AnswerCountApplied = true;
        var counts = runtime.Quiz.ArchetypeCounts;

        if (runtime.Quiz.Movie.PendingArchetype == 0)
            counts = new(counts.X + 1, counts.Y, counts.Z);
        else if (runtime.Quiz.Movie.PendingArchetype == 2)
            counts = new(counts.X, counts.Y, counts.Z + 1);
        else counts = new(counts.X, counts.Y + 1, counts.Z);

        runtime.Quiz.ArchetypeCounts = counts;
    }

    private void CompleteQuizAnswerStep()
    {
        var nextIndex = runtime.Quiz.QuestionIndex + 1;

        if (nextIndex < WorldCharCreationQuizSession.QuestionsPerRun && quizSession.RollNextQuestion())
        {
            transitions.WaitRetraces(3, () =>
            {
                transitions.TransitionWithDissolve(
                    () =>
                    {
                        runtime.Quiz.Movie.ActiveMovie = null;
                        runtime.Quiz.Movie.ActiveDecoder = null;
                        runtime.Quiz.QuestionIndex = nextIndex;
                        runtime.Quiz.ScrollPixelY = 0;
                        runtime.Quiz.RollerFrame = 0;
                        runtime.Flow.Overlay = CharCreationOverlayKind.None;
                    },
                    new(new(0, 0x0077), new(ClassicFramebuffer.Width, 0x0077 + 0x0050)));
            }, false);
            return;
        }

        if (!host.IsModernUiActive && runtime.Quiz.Movie.CancelledByInput && runtime.Quiz.Movie.ActiveDecoder != null)
            runtime.Quiz.Movie.ActiveDecoder.DecodeNextFrame();

        var counts = runtime.Quiz.ArchetypeCounts;
        runtime.Draft.Identity.ClassIndex = quizSession.ResolveClassId(counts.X, counts.Y, counts.Z);
        runtime.Flow.CameFromQuiz = true;
        runtime.Flow.Overlay = CharCreationOverlayKind.QuizConfirmClass;
    }
}
