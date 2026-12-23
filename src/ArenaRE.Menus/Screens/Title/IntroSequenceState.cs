namespace ArenaRE;

/// <summary>Plays the Arena CD-ROM startup intro sequence of FLIC movies and dissolved scroll slides.</summary>
[App]
public class IntroSequenceState(
    RootState rootState,
    AppScope app,
    AppArenaContent content,
    AppSequenceRunner runner) : State
{
    private bool preserveFlcBackdrop;

    /// <summary>Gets the underlying intro sequence player.</summary>
    public AppSequencePlayer SequencePlayer => runner.Player;

    /// <summary>Gets whether the intro sequence (including any exit fade) has completed.</summary>
    public bool IsCompleted => runner.IsCompleted;

    /// <summary>Configures whether FLIC steps preserve the existing framebuffer backdrop when blitting.</summary>
    public void Configure(bool preserveBackdrop) => preserveFlcBackdrop = preserveBackdrop;

    /// <summary>Advances past the active intro slide or movie for Modern UI/gamepad controls.</summary>
    public void ModernSkipStep() => runner.ModernSkipCurrentStep();

    /// <summary>Cancels the intro sequence to the Title Menu for Modern UI/gamepad controls.</summary>
    public void ModernCancel() => runner.ModernCancelSequence();

    /// <inheritdoc />
    public override void Load()
    {
        var title = content.Catalog.TitleSequence;
        var steps = new List<SequenceStep>
        {
            new(SequenceStepKind.FlcMovie, title.IntroMovieName, 0, false, true, false),
            new(SequenceStepKind.ImageSlide, title.TitleImageName, title.TitleHoldRetraces, true, true, false),
            new(SequenceStepKind.ImageSlide, title.QuoteImageName, title.QuoteHoldRetraces, true, false, false),
            new(SequenceStepKind.FlcMovie, title.ScrollMovieName, 0, false, false, false),
        };

        for (var i = 0; i < title.IntroScrollSlides.Count; i++)
        {
            var slide = title.IntroScrollSlides[i];
            var isLast = i == title.IntroScrollSlides.Count - 1;
            steps.Add(new(SequenceStepKind.ImageSlide, slide.ImageName, slide.HoldRetraces, false, isLast, true));
        }

        runner.Start(steps, title.IntroSongName, false, preserveFlcBackdrop, EnterTitleMenu);
    }

    /// <inheritdoc />
    public override void Update(double delta) => runner.Update(delta);

    /// <inheritdoc />
    public override void Render() => runner.Render();

    private void EnterTitleMenu()
    {
        if (app != null)
            rootState.Current = app.New<TitleMenuState>();
    }
}
