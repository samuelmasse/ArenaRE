namespace ArenaRE;

/// <summary>Dispatches Modern keyboard and gamepad navigation inputs across all 9 Character Creation stages.</summary>
internal static class ModernCharGenInputDriver
{
    public static void Poll(
        CharCreationState state,
        AppArenaContent content,
        AppModernControls modernControls,
        ModernMenuFocus menuFocus,
        ref ModernCharGenSnap snap,
        Action confirmSelectedClass)
    {
        if (snap.Stage == CharCreationStage.EnterName)
        {
            if (snap.IsGamepad && modernControls.MenuTertiary.WasPressed)
                return;

            if (snap.IsGamepad && modernControls.MenuConfirm.WasPressed)
                state.ModernCommitName();
            else if (snap.IsGamepad && modernControls.MenuCancel.WasPressed)
                state.ModernBackFromIdentity();

            return;
        }

        var step = modernControls.MenuNavigate.DigitalStep;
        var confirm = modernControls.MenuConfirm.WasPressed;
        var cancel = modernControls.MenuCancel.WasPressed;

        switch (snap.Stage)
        {
            case CharCreationStage.ChooseMode:
                PollChooseMode(state, menuFocus, ref snap, step.Y, confirm, cancel);
                break;
            case CharCreationStage.Quiz:
                PollQuiz(state, menuFocus, ref snap, step.Y, confirm, cancel);
                break;
            case CharCreationStage.SelectClass:
                PollClassList(state, content, modernControls, ref snap, step.Y, confirm, cancel, confirmSelectedClass);
                break;
            case CharCreationStage.SelectGender:
                if (step.Y != 0 || step.X != 0)
                    snap.SelectedIndex = menuFocus.StepWrapping(snap.SelectedIndex, step.Y != 0 ? step.Y : step.X, 2);
                if (confirm && menuFocus.ShowFocusHighlight) state.ModernSelectGender(snap.SelectedIndex == 1);
                else if (cancel) state.ModernBackFromIdentity();
                break;
            case CharCreationStage.SelectProvince:
                PollProvince(state, ref snap, step.Y, confirm, cancel);
                break;
            case CharCreationStage.RaceBio:
                if (confirm) state.ModernStepBio(1);
                else if (cancel) state.ModernStepBio(-1);
                break;
            case CharCreationStage.AllocateStats:
                PollStats(state, modernControls, menuFocus, in snap, step, confirm, cancel);
                break;
            case CharCreationStage.SelectPortrait:
                if (step.X != 0) state.ModernStepFace(step.X);
                if (confirm) state.ModernCommitCharacter();
                else if (cancel) state.ModernBackFromPortrait();
                break;
        }
    }

    private static void PollChooseMode(
        CharCreationState state, ModernMenuFocus menuFocus, ref ModernCharGenSnap snap, int stepY, bool confirm, bool cancel)
    {
        if (stepY != 0)
            snap.SelectedIndex = menuFocus.StepWrapping(snap.SelectedIndex, stepY, 3);

        if (confirm && menuFocus.ShowFocusHighlight)
        {
            if (snap.SelectedIndex == 0) state.ModernChooseQuiz();
            else if (snap.SelectedIndex == 1) state.ModernChooseClassList();
            else state.ModernCancelToTitle();
        }
        else if (cancel) state.ModernCancelToTitle();
    }

    private static void PollQuiz(
        CharCreationState state, ModernMenuFocus menuFocus, ref ModernCharGenSnap snap, int stepY, bool confirm, bool cancel)
    {
        if (snap.Overlay == CharCreationOverlayKind.QuizConfirmClass)
        {
            if (confirm) state.ModernConfirmQuizClass(true);
            else if (cancel) state.ModernConfirmQuizClass(false);

            return;
        }

        if (stepY != 0)
            snap.SelectedIndex = menuFocus.StepWrapping(snap.SelectedIndex, stepY, 3);

        if (confirm && menuFocus.ShowFocusHighlight) state.ModernPickQuizOption(Math.Clamp(snap.SelectedIndex, 0, 2));
        else if (cancel) state.ModernChooseClassList();
    }

    private static void PollClassList(
        CharCreationState state,
        AppArenaContent content,
        AppModernControls modernControls,
        ref ModernCharGenSnap snap,
        int stepY,
        bool confirm,
        bool cancel,
        Action confirmSelectedClass)
    {
        var count = content.Catalog.Characters.AlphabeticalClassIndices.Count;
        snap.ClassListScroll.SyncTotal(count, ModernCharGenData.VisibleClassRows);

        if (stepY != 0 && count > 0)
        {
            var next = Math.Clamp(snap.SelectedIndex + stepY, 0, count - 1);
            snap.SelectedIndex = next;
            snap.ClassListScroll.SelectAbsolute(next);
        }

        snap.ClassListScroll.ScrollByStick(modernControls.MenuScroll.Value.Y, 1f / 60f);

        if (confirm) confirmSelectedClass();
        else if (cancel) state.ModernBackFromIdentity();
    }

    private static void PollProvince(CharCreationState state, ref ModernCharGenSnap snap, int stepY, bool confirm, bool cancel)
    {
        if (snap.Overlay == CharCreationOverlayKind.ProvinceConfirm)
        {
            if (confirm) state.ModernConfirmProvince(true);
            else if (cancel) state.ModernConfirmProvince(false);

            return;
        }

        if (stepY != 0)
        {
            snap.SelectedIndex = (snap.SelectedIndex + (stepY > 0 ? 1 : ModernCharGenData.RaceCount - 1)) % ModernCharGenData.RaceCount;
            state.Draft.Identity.RaceIndex = snap.SelectedIndex;
        }

        if (confirm) state.ModernPickProvince(snap.SelectedIndex);
        else if (cancel) state.ModernBackFromProvince();
    }

    private static void PollStats(
        CharCreationState state,
        AppModernControls modernControls,
        ModernMenuFocus menuFocus,
        in ModernCharGenSnap snap,
        Vec2i step,
        bool confirm,
        bool cancel)
    {
        if (snap.Overlay == CharCreationOverlayKind.StatsSpendPointsNotice)
        {
            if (confirm || cancel) state.ModernDismissOverlay();
            return;
        }

        if (step.Y != 0)
            state.Runtime.Sheet.SelectedAttr = menuFocus.StepClamped(state.Runtime.Sheet.SelectedAttr, step.Y, WorldPlayer.AttributeCount);

        if (step.X != 0)
            state.ModernAdjustStat(state.Runtime.Sheet.SelectedAttr, step.X);

        if (modernControls.MenuTertiary.WasPressed || modernControls.MenuSecondary.WasPressed)
            state.ModernRerollStats();
        else if (confirm) state.ModernKeepStats();
        else if (cancel) state.ModernBackFromStats();
    }
}
