namespace ArenaRE;

/// <summary>Interactive classic Character Creation wizard state coordinating stage controllers and transitions.</summary>
[World]
public class CharCreationState(
    AppMenuHost host,
    WorldCharCreationRuntime runtime,
    WorldCharCreationTransitions transitions,
    WorldCharCreationLifecycle wizardLifecycle,
    WorldCharCreationIdentityController identityController,
    WorldCharCreationQuizController quizController,
    WorldCharCreationProvinceController provinceController,
    WorldCharCreationStatsController statsController) : State, ITextEntryScreen
{
    /// <inheritdoc />
    public bool IsTextEntryActive => runtime.Flow.Stage == CharCreationStage.EnterName;

    /// <summary>Gets the active character creation draft.</summary>
    public CharacterCreationDraft Draft => runtime.Draft;

    /// <summary>Gets the active wizard stage.</summary>
    public CharCreationStage CurrentStage => runtime.Flow.Stage;

    /// <summary>Gets the active modal overlay kind.</summary>
    public CharCreationOverlayKind CurrentOverlay => runtime.Flow.Overlay;

    /// <summary>Gets whether a dissolve, fade, scroll-unroll, or retrace wait is currently running.</summary>
    public bool IsTransitioning => transitions.IsTransitioning;

    /// <summary>Gets whether an LCG pixel dissolve is actively running.</summary>
    public bool IsDissolving => host.Dissolve.IsActive;

    /// <summary>Gets whether a palette fade or black hold is actively running.</summary>
    public bool IsFadingOrHolding => runtime.Fade.IsFading || runtime.Fade.IsFadingOut;

    /// <summary>Gets whether character creation finished and faded out to the intro vision.</summary>
    public bool IsCompleted => runtime.Flow.Completed;

    /// <summary>Sets the line-edit caret visibility explicitly.</summary>
    public void SetCaretVisible(bool visible)
    {
        runtime.Edit.CaretVisible = visible;
        runtime.Edit.CaretBlinkTimer = 0.0;
    }

    /// <summary>Restores the wizard directly to a checkpointed stage and draft without replaying earlier stages.</summary>
    public void RestoreCheckpointStage(
        CharCreationStage stage,
        CharacterCreationDraft sourceDraft,
        CharCreationOverlayKind overlay,
        int bioStep,
        bool beginEntryTransition) =>
        transitions.RestoreCheckpointStage(
            stage, sourceDraft, overlay, bioStep, beginEntryTransition, wizardLifecycle.RollStatsIfUnrolled);

    /// <inheritdoc />
    public override void Load()
    {
        transitions.CancelDissolve();
        wizardLifecycle.BeginWizard(host.Mouse.IsMainDown());
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        if (host.IsOverlayCapturingInput)
            return;

        if (host.Keyboard.IsKeyPressed(Keys.F6))
            wizardLifecycle.ToggleMusicBackend();

        runtime.Flow.CursorPos = host.CursorPosition;

        if (transitions.StepTimersAndFade(delta))
            return;

        if (runtime.Flow.AwaitingMouseRelease && !host.Mouse.IsMainDown() && !host.Mouse.IsSecondaryDown())
            runtime.Flow.AwaitingMouseRelease = false;

        var clicked = host.CanAcceptRawClick && !runtime.Flow.AwaitingMouseRelease && host.Mouse.IsMainPressed();

        if (transitions.StepDissolveAndScroll(delta, clicked))
            return;

        CharCreationInputHelper.UpdateCaretBlink(ref runtime.Edit, delta);
        DispatchStageUpdate(delta, clicked);
    }

    /// <inheritdoc />
    public override void Render() => transitions.RenderFrame();

    private void DispatchStageUpdate(double delta, bool clicked)
    {
        switch (runtime.Flow.Stage)
        {
            case CharCreationStage.ChooseMode:
                identityController.UpdateChooseMode(clicked);
                break;

            case CharCreationStage.Quiz:
                quizController.UpdateQuiz(delta, clicked);
                break;

            case CharCreationStage.SelectClass:
                identityController.UpdateSelectClass(clicked);
                break;

            case CharCreationStage.EnterName:
                identityController.UpdateEnterName();
                break;

            case CharCreationStage.SelectGender:
                identityController.UpdateSelectGender(clicked);
                break;

            case CharCreationStage.SelectProvince:
                provinceController.UpdateSelectProvince(delta, clicked);
                break;

            case CharCreationStage.RaceBio:
                provinceController.UpdateRaceBio(clicked);
                break;

            case CharCreationStage.AllocateStats:
                statsController.UpdateAllocateStats(clicked);
                break;

            case CharCreationStage.SelectPortrait:
                statsController.UpdateSelectPortrait(clicked);
                break;
        }
    }
}
