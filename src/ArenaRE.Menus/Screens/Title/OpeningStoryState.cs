namespace ArenaRE;

/// <summary>Plays the New Game opening story sequence before transitioning into Character Creation.</summary>
[App]
public class OpeningStoryState(
    Log log,
    AppArenaContent content,
    AppSequenceRunner runner,
    AppWorldLifecycle lifecycle) : State
{
    /// <summary>Gets the underlying opening story sequence player.</summary>
    public AppSequencePlayer SequencePlayer => runner.Player;

    /// <summary>Gets whether the opening story (including fade-out) has completed.</summary>
    public bool IsCompleted => runner.IsCompleted;

    /// <summary>Advances past the active opening story slide or movie for Modern UI/gamepad controls.</summary>
    public void ModernSkipStep() => runner.ModernSkipCurrentStep();

    /// <summary>Cancels the opening story sequence into Character Creation for Modern UI/gamepad controls.</summary>
    public void ModernCancel() => runner.ModernCancelSequence();

    /// <inheritdoc />
    public override void Load()
    {
        log.Info("Starting opening story sequence.");
        var title = content.Catalog.TitleSequence;
        var steps = new List<SequenceStep>
        {
            new(SequenceStepKind.FlcMovie, title.ScrollMovieName, 0, false, false, false),
        };

        for (var i = 0; i < title.OpeningStorySlides.Count; i++)
        {
            var slide = title.OpeningStorySlides[i];
            var isLast = i == title.OpeningStorySlides.Count - 1;
            steps.Add(new(SequenceStepKind.ImageSlide, slide.ImageName, slide.HoldRetraces, false, isLast, true));
        }

        runner.Start(steps, title.OpeningStorySongName, true, FinishStory);
    }

    /// <inheritdoc />
    public override void Update(double delta) => runner.Update(delta);

    /// <inheritdoc />
    public override void Render() => runner.Render();

    private void FinishStory()
    {
        log.Info("Opening story complete; launching Character Creation.");
        lifecycle.StartCharacterCreation();

        if (lifecycle.ActiveWorld is { } world)
        {
            var elapsedFlcTicks = runner.ConsumeElapsedFlcPitTicks();

            if (elapsedFlcTicks > 0)
                world.Get<WorldSession>().Clock.AdvanceBiosTicks(elapsedFlcTicks);
        }
    }
}
