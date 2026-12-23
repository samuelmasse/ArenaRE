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

    /// <summary>Gets the shared mutable character creation runtime state for Modern UI projection.</summary>
    public WorldCharCreationRuntime Runtime => runtime;

    /// <summary>Gets the number of rolled questions in the active class quiz.</summary>
    public int QuizQuestionCount => quizController.QuestionCount;

    /// <summary>Gets whether a quiz archetype figure movie is actively playing frames.</summary>
    public bool IsPlayingQuizAnswerMovie => quizController.IsPlayingAnswerMovie;

    /// <summary>Gets the PIT tick delay per frame for the active quiz figure movie.</summary>
    public int QuizAnswerMovieFrameDelayTicks => quizController.ActiveMovieFrameDelayTicks;

    /// <summary>Gets the active class quiz question, or <see langword="null"/> when none is active.</summary>
    public QuizQuestion? CurrentQuizQuestion => quizController.CurrentQuestion;

    /// <summary>Starts the 10-question class quiz from Modern UI.</summary>
    public void ModernChooseQuiz() => quizController.ModernStartQuiz();

    /// <summary>Opens the 18-class list directly from Modern UI.</summary>
    public void ModernChooseClassList()
    {
        runtime.Flow.Stage = CharCreationStage.SelectClass;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
    }

    /// <summary>Cancels character creation back to the Title Menu from Modern UI.</summary>
    public void ModernCancelToTitle() => wizardLifecycle.CancelToTitle(host.IsModernUiActive);

    /// <summary>Picks option <paramref name="optionIndex"/> (0..2) in the active quiz question.</summary>
    public void ModernPickQuizOption(int optionIndex) => quizController.ModernPickOption(optionIndex);

    /// <summary>Accepts or rejects the quiz-resolved class from Modern UI.</summary>
    public void ModernConfirmQuizClass(bool accept) => quizController.ModernConfirmClass(accept);

    /// <summary>Selects <paramref name="classIndex"/> and advances to character naming from Modern UI.</summary>
    public void ModernSelectClass(int classIndex) => identityController.ModernSelectClass(classIndex);

    /// <summary>Commits the typed character name and advances to gender selection from Modern UI.</summary>
    public void ModernCommitName() => identityController.ModernCommitName();

    /// <summary>Selects character gender and opens the Tamriel homeland map from Modern UI.</summary>
    public void ModernSelectGender(bool isFemale) => identityController.ModernSelectGender(isFemale);

    /// <summary>Steps back from identity creation stages in Modern UI.</summary>
    public void ModernBackFromIdentity() => identityController.ModernBackFromIdentityStage();

    /// <summary>Hit-tests a classic 320x200 coordinate against the Tamriel province masks (-1 if none).</summary>
    public int ModernHitTestProvince(Vec2i classicPt) => provinceController.ModernHitTestProvince(classicPt);

    /// <summary>Highlights homeland province <paramref name="raceIndex"/> on the map without opening confirmation.</summary>
    public void ModernHoverProvince(int raceIndex) => provinceController.ModernHoverProvince(raceIndex);

    /// <summary>Highlights and selects homeland province <paramref name="raceIndex"/> in Modern UI.</summary>
    public void ModernPickProvince(int raceIndex) => provinceController.ModernPickProvince(raceIndex);

    /// <summary>Confirms or clears the selected homeland province in Modern UI.</summary>
    public void ModernConfirmProvince(bool accept) => provinceController.ModernConfirmProvince(accept);

    /// <summary>Returns from province selection back to gender selection in Modern UI.</summary>
    public void ModernBackFromProvince()
    {
        runtime.Flow.Stage = CharCreationStage.SelectGender;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
    }

    /// <summary>Advances or rewinds the 4-step racial bio sequence in Modern UI.</summary>
    public void ModernStepBio(int delta) => provinceController.ModernStepBio(delta);

    /// <summary>Formats the localized text for the active racial bio step.</summary>
    public string ModernFormatBioText() => provinceController.ModernFormatBioText(runtime.Sheet.BioStep);

    /// <summary>Adjusts attribute <paramref name="attrIndex"/> (0..7) by +1 or -1 from Modern UI.</summary>
    public void ModernAdjustStat(int attrIndex, int delta)
    {
        runtime.Sheet.SelectedAttr = Math.Clamp(attrIndex, 0, WorldPlayer.AttributeCount - 1);

        if (delta > 0)
            runtime.Draft.TryIncrementAttribute(runtime.Sheet.SelectedAttr);
        else if (delta < 0)
            runtime.Draft.TryDecrementAttribute(runtime.Sheet.SelectedAttr);
    }

    /// <summary>Rerolls base attributes and bonus points from Modern UI.</summary>
    public void ModernRerollStats()
    {
        wizardLifecycle.RollStats();
        runtime.Sheet.SelectedAttr = 0;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
    }

    /// <summary>Keeps rolled attributes (requiring 0 unspent bonus points) and opens portrait selection.</summary>
    public bool ModernKeepStats()
    {
        if (runtime.Draft.BonusPoints > 0)
        {
            runtime.Flow.Overlay = CharCreationOverlayKind.StatsSpendPointsNotice;
            return false;
        }

        runtime.Flow.Stage = CharCreationStage.SelectPortrait;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
        return true;
    }

    /// <summary>Dismisses any active stat-allocation modal notice in Modern UI.</summary>
    public void ModernDismissOverlay() => runtime.Flow.Overlay = CharCreationOverlayKind.None;

    /// <summary>Cycles the character portrait head index by <paramref name="delta"/> in Modern UI.</summary>
    public void ModernStepFace(int delta) => runtime.Draft.Identity.FaceIndex += delta;

    /// <summary>Returns from portrait selection back to attribute allocation in Modern UI.</summary>
    public void ModernBackFromPortrait()
    {
        runtime.Flow.Stage = CharCreationStage.AllocateStats;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
    }

    /// <summary>Returns from attribute allocation back to homeland province selection in Modern UI.</summary>
    public void ModernBackFromStats()
    {
        runtime.Flow.Stage = CharCreationStage.SelectProvince;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
    }

    /// <summary>Draws the clean Modern UI stage backdrop, province map, or paperdoll pixels without presenting.</summary>
    public void ModernDrawBackdropPixels() => transitions.ModernDrawBackdropPixels();

    /// <summary>Finalizes the new hero and enters the opening intro vision from Modern UI.</summary>
    public void ModernCommitCharacter()
    {
        if (!runtime.Fade.IsFadingOut)
            wizardLifecycle.CommitCharacter(host.IsModernUiActive);
    }

    /// <summary>Sets the line-edit caret visibility explicitly.</summary>
    public void SetCaretVisible(bool visible)
    {
        runtime.Edit.CaretVisible = visible;
        runtime.Edit.CaretBlinkTimer = 0.0;
    }

    /// <summary>Advances the classic 8-poll XOR block caret state machine by one poll.</summary>
    public void StepClassicCaretPoll() => CharCreationInputHelper.StepClassicCaretPoll(ref runtime.Edit);

    /// <summary>Clears any active stacked-menu cursor warp override after an explicit pointer move.</summary>
    public void ClearPendingCursorOverride() => transitions.ClearPendingCursorOverride();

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
        wizardLifecycle.BeginWizard(host.Mouse.IsMainDown(), host.IsModernUiActive);
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        if (host.IsOverlayCapturingInput)
            return;

        if (host.Overlay.IsModernUiOwningScreen)
        {
            runtime.Fade.Update(delta);

            if (runtime.Fade.IsFadingOut)
                return;

            if (runtime.Flow.Stage == CharCreationStage.EnterName)
                UpdateModernNameEntry(delta);

            return;
        }

        runtime.Flow.CursorPos = transitions.ResolveCursorPos();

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

    private void UpdateModernNameEntry(double delta)
    {
        CharCreationInputHelper.UpdateCaretBlink(ref runtime.Edit, delta);

        if (host.Keyboard.IsKeyPressed(Keys.Escape))
        {
            identityController.ModernBackFromIdentityStage();
            return;
        }

        var currentName = runtime.Draft.Identity.Name;

        if (CharCreationInputHelper.ApplyLineEditInput(
            host.Keyboard, ref currentName, ref runtime.Edit.NameCaret, CharCreationInputHelper.MaxCharacterNameLength))
        {
            runtime.Draft.Identity.Name = currentName;
            CharCreationInputHelper.ResetCaretBlink(ref runtime.Edit);
        }

        if (host.Keyboard.IsKeyPressed(Keys.Enter) || host.Keyboard.IsKeyPressed(Keys.KeypadEnter))
            identityController.ModernCommitName();
    }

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
