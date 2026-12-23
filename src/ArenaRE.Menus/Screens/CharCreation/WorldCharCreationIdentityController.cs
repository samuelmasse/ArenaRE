namespace ArenaRE;

/// <summary>Handles input for ChooseMode, SelectClass, EnterName, and SelectGender character creation stages.</summary>
[World]
public class WorldCharCreationIdentityController(
    AppArenaContent content,
    AppMenuHost host,
    AppCharCreationRenderer renderer,
    WorldCharCreationQuizSession quizSession,
    WorldCharCreationRuntime runtime,
    WorldCharCreationTransitions transitions,
    WorldCharCreationLifecycle wizardLifecycle)
{
    /// <summary>Selects <paramref name="classIndex"/> immediately for the Modern UI wizard.</summary>
    public void ModernSelectClass(int classIndex)
    {
        runtime.Draft.Identity.ClassIndex = classIndex;
        runtime.Flow.CameFromQuiz = false;
        runtime.Flow.Stage = CharCreationStage.EnterName;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
        runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
        CharCreationInputHelper.ResetCaretBlink(ref runtime.Edit);
    }

    /// <summary>Commits the typed character name immediately for the Modern UI wizard.</summary>
    public void ModernCommitName()
    {
        if (string.IsNullOrWhiteSpace(runtime.Draft.Identity.Name))
            return;

        runtime.Draft.Identity.Name = runtime.Draft.Identity.Name.Trim();
        runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
        runtime.Flow.Stage = CharCreationStage.SelectGender;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
    }

    /// <summary>Selects gender and opens the Tamriel province map immediately for the Modern UI wizard.</summary>
    public void ModernSelectGender(bool isFemale)
    {
        runtime.Draft.Identity.IsFemale = isFemale;
        runtime.Flow.Stage = CharCreationStage.SelectProvince;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
        runtime.ScrollAnim.UnrollStep = CharCreationLayout.ParchmentUnrollSteps - 1;
    }

    /// <summary>Steps backward from identity stages immediately for the Modern UI wizard.</summary>
    public void ModernBackFromIdentityStage()
    {
        if (runtime.Flow.Stage == CharCreationStage.SelectClass)
        {
            runtime.Flow.Stage = CharCreationStage.ChooseMode;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
        }
        else if (runtime.Flow.Stage == CharCreationStage.EnterName)
        {
            runtime.Flow.Stage = runtime.Flow.CameFromQuiz ? CharCreationStage.ChooseMode : CharCreationStage.SelectClass;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
        }
        else if (runtime.Flow.Stage == CharCreationStage.SelectGender)
        {
            runtime.Flow.Stage = CharCreationStage.EnterName;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
        }
    }

    /// <summary>Handles the Generate-by-Quiz vs Select-from-List choice menu.</summary>
    public void UpdateChooseMode(bool clicked)
    {
        if (host.Controls.MenuCancel.WasPressed)
        {
            wizardLifecycle.CancelToTitle(host.IsModernUiActive);
            return;
        }

        var keys = content.Catalog.Tables.Domains.UiScreens.CharCreation.Menus.QuizMenu.Keys;
        var rects = renderer.LastMenuRects;
        var genClicked = clicked && rects.Length > 0 && AppMenuHost.ContainsInclusive(rects[0], runtime.Flow.CursorPos);
        var selClicked = clicked && rects.Length > 1 && AppMenuHost.ContainsInclusive(rects[1], runtime.Flow.CursorPos);

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[0]) || genClicked)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            StartQuizOrClassList();
            return;
        }

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[1]) || selClicked)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            OpenClassListFromChooseMode();
        }
    }

    /// <summary>Handles the 18-class scrollable list selection stage.</summary>
    public void UpdateSelectClass(bool clicked)
    {
        var order = content.Catalog.Characters.AlphabeticalClassIndices;
        var layout = renderer.LastClassListLayout;
        var vis = Math.Max(1, layout.VisibleRows);
        var maxScroll = Math.Max(0, order.Count - vis);

        if (host.Controls.MenuCancel.WasPressed)
        {
            transitions.TransitionStage(() =>
            {
                runtime.Flow.Stage = CharCreationStage.ChooseMode;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            }, CharCreationStage.ChooseMode, false);
            return;
        }

        ApplyClassListKeyboard(order.Count, vis);

        if (ApplyClassListPointer(order, layout, vis, maxScroll, clicked))
            return;

        ClampClassScrollToSelection(vis);

        if (host.Controls.MenuConfirm.WasPressed && order.Count > 0)
            ConfirmSelectedClass(order[runtime.Flow.SelectedClassRow]);
    }

    /// <summary>Handles the parchment character name entry prompt.</summary>
    public void UpdateEnterName()
    {
        if (host.Keyboard.IsKeyPressed(Keys.Escape))
        {
            var backStage = runtime.Flow.CameFromQuiz ? CharCreationStage.ChooseMode : CharCreationStage.SelectClass;
            transitions.TransitionStage(() =>
            {
                runtime.Flow.Stage = backStage;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            }, backStage, false);
            return;
        }

        var currentName = runtime.Draft.Identity.Name;

        if (CharCreationInputHelper.ApplyLineEditInput(
            host.Keyboard,
            ref currentName,
            ref runtime.Edit.NameCaret,
            CharCreationInputHelper.MaxCharacterNameLength,
            out var movedByArrow))
        {
            runtime.Draft.Identity.Name = currentName;

            if (host.IsModernUiActive)
                CharCreationInputHelper.ResetCaretBlink(ref runtime.Edit);
            else
            {
                runtime.Edit.CaretVisible = false;

                if (movedByArrow)
                    runtime.Edit.CaretBlinkCounter = 0;
            }
        }

        if (host.Keyboard.IsKeyPressed(Keys.Enter) || host.Keyboard.IsKeyPressed(Keys.KeypadEnter))
            TryCommitCharacterName();
    }

    /// <summary>Handles the Male / Female stacked selection menu.</summary>
    public void UpdateSelectGender(bool clicked)
    {
        if (host.Controls.MenuCancel.WasPressed)
        {
            transitions.TransitionStage(() =>
            {
                runtime.Flow.Stage = CharCreationStage.EnterName;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
                runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
                CharCreationInputHelper.PrepareClassicLineEdit(ref runtime.Edit);
            }, CharCreationStage.EnterName, false);
            return;
        }

        var keys = content.Catalog.Tables.Domains.UiScreens.CharCreation.Menus.Sex.Keys;
        var rects = renderer.LastMenuRects;
        var maleClick = clicked && rects.Length > 0 && AppMenuHost.ContainsInclusive(rects[0], runtime.Flow.CursorPos);
        var femClick = clicked && rects.Length > 1 && AppMenuHost.ContainsInclusive(rects[1], runtime.Flow.CursorPos);

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[0]) || maleClick)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            transitions.BeginProvinceTransition(false);
            return;
        }

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[1]) || femClick)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            transitions.BeginProvinceTransition(true);
        }
    }

    private void StartQuizOrClassList()
    {
        if (quizSession.HasFullQuiz)
        {
            transitions.DissolveOutToBackdrop(() =>
            {
                transitions.DissolveInFromBackdrop(() =>
                {
                    quizSession.BeginIncrementalSession();
                    runtime.Quiz = default;
                    runtime.Flow.Stage = CharCreationStage.Quiz;
                    runtime.Flow.Overlay = CharCreationOverlayKind.QuizIntro;
                });
            }, true);
        }
        else
        {
            transitions.TransitionStage(() =>
            {
                runtime.Flow.Stage = CharCreationStage.SelectClass;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            }, CharCreationStage.SelectClass, false);
        }
    }

    private void OpenClassListFromChooseMode()
    {
        transitions.DissolveOutToBackdrop(() =>
        {
            runtime.Transitions.HideInitialMenuDuringFade = true;
            runtime.Transitions.SecondPaletteWaitTimer =
                ClassicPaletteFade.FastFadeRetraces / ClassicPaletteFade.VgaRetraceHz;
            runtime.Transitions.PendingAfterSecondPaletteWait = () =>
            {
                runtime.Transitions.HideInitialMenuDuringFade = false;
                runtime.Flow.Stage = CharCreationStage.SelectClass;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            };
        }, true);
    }

    private void ApplyClassListKeyboard(int count, int vis)
    {
        var controls = host.Controls;
        var navStep = controls.MenuNavigate.DigitalStep.Y;
        var pageStep = controls.MenuPage.DigitalStep;

        if (navStep < 0 && runtime.Flow.SelectedClassRow > 0)
            runtime.Flow.SelectedClassRow--;
        else if (navStep > 0 && runtime.Flow.SelectedClassRow + 1 < count)
            runtime.Flow.SelectedClassRow++;
        else if (pageStep < 0)
            runtime.Flow.SelectedClassRow = Math.Max(0, runtime.Flow.SelectedClassRow - vis);
        else if (pageStep > 0)
            runtime.Flow.SelectedClassRow = Math.Min(count - 1, runtime.Flow.SelectedClassRow + vis);
        else if (controls.MenuHome.WasPressed)
            runtime.Flow.SelectedClassRow = 0;
        else if (controls.MenuEnd.WasPressed)
            runtime.Flow.SelectedClassRow = Math.Max(0, count - 1);
    }

    private bool ApplyClassListPointer(
        IReadOnlyList<int> order,
        ArenaListWindowLayout layout,
        int vis,
        int maxScroll,
        bool clicked)
    {
        if (clicked && AppMenuHost.ContainsInclusive(layout.ScrollbarRect, runtime.Flow.CursorPos))
            runtime.Sheet.DraggingClassScrollbar = true;
        else if (!host.Mouse.IsMainDown())
            runtime.Sheet.DraggingClassScrollbar = false;

        if (runtime.Sheet.DraggingClassScrollbar && maxScroll > 0)
        {
            var trackH = Math.Max(1, layout.ScrollbarRect.Max.Y - layout.ScrollbarRect.Min.Y);
            var relY = Math.Clamp(runtime.Flow.CursorPos.Y - layout.ScrollbarRect.Min.Y, 0, trackH);
            runtime.Flow.ClassScroll = Math.Clamp((relY * maxScroll + (trackH >> 1)) / trackH, 0, maxScroll);
            var maxSel = Math.Min(order.Count - 1, runtime.Flow.ClassScroll + vis - 1);
            runtime.Flow.SelectedClassRow = Math.Clamp(runtime.Flow.SelectedClassRow, runtime.Flow.ClassScroll, maxSel);
            return true;
        }

        if (clicked && AppMenuHost.ContainsInclusive(layout.UpRect, runtime.Flow.CursorPos) && runtime.Flow.ClassScroll > 0)
            runtime.Flow.ClassScroll--;
        else if (clicked && AppMenuHost.ContainsInclusive(layout.DownRect, runtime.Flow.CursorPos) && runtime.Flow.ClassScroll < maxScroll)
            runtime.Flow.ClassScroll++;
        else if (clicked)
            return TryClickClassRow(order, layout);

        return false;
    }

    private bool TryClickClassRow(IReadOnlyList<int> order, ArenaListWindowLayout layout)
    {
        var row = layout.HitTestRow(runtime.Flow.CursorPos);

        if (row < 0 || runtime.Flow.ClassScroll + row >= order.Count)
            return false;

        runtime.Flow.AwaitingMouseRelease = true;
        var nextRow = runtime.Flow.ClassScroll + row;

        if (nextRow != runtime.Flow.SelectedClassRow)
        {
            runtime.Flow.SelectedClassRow = nextRow;
            return true;
        }

        ConfirmSelectedClass(order[nextRow]);
        return true;
    }

    private void ClampClassScrollToSelection(int vis)
    {
        if (runtime.Flow.SelectedClassRow < runtime.Flow.ClassScroll)
            runtime.Flow.ClassScroll = runtime.Flow.SelectedClassRow;
        else if (runtime.Flow.SelectedClassRow >= runtime.Flow.ClassScroll + vis)
            runtime.Flow.ClassScroll = runtime.Flow.SelectedClassRow - vis + 1;
    }

    private void ConfirmSelectedClass(int classIndex)
    {
        transitions.DissolveInFromBackdrop(() =>
        {
            runtime.Draft.Identity.ClassIndex = classIndex;
            runtime.Flow.CameFromQuiz = false;
            runtime.Flow.Stage = CharCreationStage.EnterName;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
            CharCreationInputHelper.PrepareClassicLineEdit(ref runtime.Edit);
        });
    }

    private void TryCommitCharacterName()
    {
        if (string.IsNullOrWhiteSpace(runtime.Draft.Identity.Name))
        {
            if (host.IsModernUiActive)
                CharCreationInputHelper.ResetCaretBlink(ref runtime.Edit);
            else runtime.Edit.CaretVisible = false;

            return;
        }

        runtime.Draft.Identity.Name = runtime.Draft.Identity.Name.Trim();
        runtime.Edit.NameCaret = runtime.Draft.Identity.Name.Length;
        transitions.DissolveOutToBackdrop(() =>
        {
            runtime.Flow.Stage = CharCreationStage.SelectGender;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
        }, false);
    }
}
