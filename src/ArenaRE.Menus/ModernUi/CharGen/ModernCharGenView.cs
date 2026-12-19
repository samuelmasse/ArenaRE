namespace ArenaRE;

/// <summary>
/// Retro-2D stone &amp; marble Character Creation wizard view covering all 9 Arena stages
/// with full keyboard, mouse, and gamepad support.
/// </summary>
[App]
public class ModernCharGenView(
    ArenaRetroStyle style,
    ModernCharGenData data,
    ModernCharGenIdentityStepsView identitySteps,
    ModernCharGenVisualStepsView visualSteps)
{
    private static readonly string[] StepLabels = ["1. CLASS", "2. IDENTITY", "3. HOMELAND", "4. STATS", "5. PORTRAIT"];

    /// <summary>Updates wizard snapshot and input controls from <paramref name="state"/>.</summary>
    public void Update(CharCreationState state) => data.Update(state);

    /// <summary>Mounts the Modern Character Creation screen under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var dim)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var shell)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((1120f, 650f))
                .PaddingV((24f, 18f, 24f, 16f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(12f);
            style.GranitePanel(shell, addRivets: true);
            {
                BuildStepHeader(shell);
                BuildStageBody(shell);
                BuildFooter(shell);
            }
        }

        return dim;
    }

    private void BuildStepHeader(EntMut shell)
    {
        Node(shell, out var top)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 76f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(6f);
        {
            Node(top, out var steps)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 34f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(8f);
            {
                for (var i = 0; i < StepLabels.Length; i++)
                {
                    var idx = i;
                    Node(steps, out var tab)
                        .SizeRelativeV((0f, 1f))
                        .SizeWeightV(1f)
                        .TextV(StepLabels[i]);
                    style.RetroTab(tab, idx, () => data.StepIndex == idx);
                    tab.Mutate().FontSizeV(14);
                }
            }

            Node(top)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 34f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(22)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.HeaderTitle);
        }
    }

    private void BuildStageBody(EntMut shell)
    {
        Node(shell, out var body)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f);
        {
            BuildChooseModeStage(body);
            BuildQuizStage(body);
            identitySteps.BuildIdentityStages(body);
            visualSteps.BuildVisualStages(body);
        }
    }

    private void BuildChooseModeStage(EntMut body)
    {
        Node(body, out var panel)
            .IsDisabledF(() => data.Stage != CharCreationStage.ChooseMode)
            .SizeRelativeV((1f, 1f))
            .PaddingV((80f, 36f, 80f, 36f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(16f);
        style.MarbleSlab(panel);
        {
            Node(panel)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(() => data.BodyText);

            AddBigChoiceBtn(panel, 0, "ANSWER THE 10 CLASS QUESTIONS", data.TriggerChooseQuiz, false);
            AddBigChoiceBtn(panel, 1, "SELECT FROM 18 HERO CLASSES", data.TriggerChooseList, false);
            AddBigChoiceBtn(panel, 2, "RETURN TO TITLE MENU", data.TriggerCancelToTitle, true);
        }
    }

    private void BuildQuizStage(EntMut body)
    {
        Node(body, out var panel)
            .IsDisabledF(() => data.Stage != CharCreationStage.Quiz)
            .SizeRelativeV((1f, 1f))
            .PaddingV((32f, 24f, 32f, 22f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(12f);
        style.MarbleSlab(panel);
        {
            Node(panel)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextF(() => data.BodyText);

            Node(panel, out var optionsBox)
                .IsDisabledF(() => data.Overlay == CharCreationOverlayKind.QuizConfirmClass)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 200f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(8f);
            {
                for (var i = 0; i < 3; i++)
                {
                    var optIdx = i;
                    Node(optionsBox, out var opt)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, 60f))
                        .PaddingV((14f, 4f, 14f, 4f))
                        .TextWrapV(true)
                        .FontV(style.Fonts.Body)
                        .FontSizeV(16)
                        .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                        .TextColorF(() => data.SelectedIndex == optIdx ? ArenaRetroPalette.BrightGold : ArenaRetroPalette.FocusText)
                        .TextF(() => data.GetQuizOption(optIdx))
                        .OnClickF(() => data.TriggerQuizOption(optIdx));
                    style.MarbleRow(opt, optIdx, () => data.SelectedIndex == optIdx);
                }
            }

            Node(panel, out var confirmRow)
                .IsDisabledF(() => data.Overlay != CharCreationOverlayKind.QuizConfirmClass)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 58f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(16f);
            {
                Node(confirmRow, out var yes)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextV("ACCEPT THIS CLASS")
                    .OnClickF(() => data.TriggerConfirmQuizClass(true));
                style.StoneButton(yes, 0, () => true, isDanger: false);
                yes.Mutate().FontSizeV(18);

                Node(confirmRow, out var no)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextV("CHOOSE ANOTHER CLASS")
                    .OnClickF(() => data.TriggerConfirmQuizClass(false));
                style.StoneButton(no, 1, () => false, isDanger: false);
                no.Mutate().FontSizeV(18);
            }
        }
    }

    private void AddBigChoiceBtn(EntMut panel, int idx, string label, Action onClick, bool isDanger)
    {
        Node(panel, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 60f))
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, idx, () => data.SelectedIndex == idx, isDanger: isDanger);
        btn.Mutate().FontSizeV(20);
    }

    private void BuildFooter(EntMut shell)
    {
        Node(shell, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 34f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(18f);
        {
            Node(footer, out var kbm)
                .IsDisabledF(() => data.IsGamepad)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(18f);
            {
                style.AddKeycapPrompt(kbm, "Arrows", "Navigate");
                style.AddKeycapPrompt(kbm, "Enter", "Confirm");
                style.AddKeycapPrompt(kbm, "Esc", "Back");
                style.AddKeycapPrompt(kbm, "F6", "Classic UI");
            }

            Node(footer, out var pad)
                .IsDisabledF(() => !data.IsGamepad)
                .SizeRelativeV((1f, 1f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(18f);
            {
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, ArenaRetroPalette.FocusText, "Confirm");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, ArenaRetroPalette.FocusText, "Back");
                style.AddGamepadPrompt(pad, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk, "Reroll Stats");
            }
        }
    }
}
