namespace ArenaRE;

/// <summary>
/// Faithful retro-2D Character Creation UI letting Arena's original full-screen starry night cottage,
/// full-screen Empire of Tamriel map, and dark-teal character sheet shine behind compact illuminated parchment
/// modals with full keyboard, mouse, and controller support.
/// </summary>
[App]
public class ModernCharGenView(
    ArenaRetroStyle style,
    ArenaRetroScrollText scrollText,
    ModernCharGenData data,
    ModernCharGenIdentityStepsView identitySteps,
    ModernCharGenVisualStepsView visualSteps)
{
    private static readonly string[] StepLabels = ["1. Class", "2. Identity", "3. Homeland", "4. Stats", "5. Portrait"];
    private readonly ModernTextScroll quizBodyScroll = new();

    /// <summary>Updates wizard snapshot and polls Modern input controls from <paramref name="state"/>.</summary>
    public void Update(CharCreationState state) => data.Update(state, true);

    /// <summary>Updates wizard snapshot and optionally polls Modern input controls from <paramref name="state"/>.</summary>
    public void Update(CharCreationState state, bool pollInput) => data.Update(state, pollInput);

    /// <summary>Mounts the atmospheric Character Creation overlay under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .SizeRelativeV((1f, 1f))
            .InnerSizingV(InnerSizing.None);
        {
            BuildTopStepRibbon(root);
            BuildChooseModeModal(root);
            BuildQuizModal(root);
            identitySteps.BuildIdentityStages(root);
            visualSteps.BuildVisualStages(root);
            BuildBottomHintBar(root);
        }

        return root;
    }

    private void BuildTopStepRibbon(EntMut root)
    {
        Node(root, out var ribbon)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Top | Alignment.Horizontal)
            .OffsetV((0f, 5f))
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitWidth(root, 740f, 34f, 24f))
            .PaddingV((8f, 4f, 8f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f);
        style.Parchment.ParchmentFrame(ribbon);
        {
            for (var i = 0; i < StepLabels.Length; i++)
            {
                var idx = i;
                Node(ribbon, out var pill)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextV(StepLabels[i]);
                style.Parchment.ParchmentTab(pill, idx, () => data.StepIndex == idx);
                pill.Mutate().FontSizeV(14);
            }
        }
    }

    private void BuildChooseModeModal(EntMut root)
    {
        Node(root, out var wrap)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Stage != CharCreationStage.ChooseMode)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitSize(root, 560f, 344f, 32f, 96f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight);
        {
            Node(wrap)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .TextureF(() => style.Sprites.ScrollRollerTop);

            Node(wrap, out var sheet)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV((0.94f, 0f))
                .SizeWeightV(1f)
                .PaddingV((36f, 18f, 36f, 18f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(10f);
            style.Parchment.ParchmentFrame(sheet);
            {
                AddScrollTitle(sheet, () => data.HeaderTitle);

                Node(sheet)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .TextWrapV(true)
                    .FontV(style.Fonts.Body)
                    .FontSizeV(21)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextF(() => data.BodyText);

                AddParchmentChoiceBtn(sheet, 0, () => data.GetModeChoice(0), data.TriggerChooseQuiz, false);
                AddParchmentChoiceBtn(sheet, 1, () => data.GetModeChoice(1), data.TriggerChooseList, false);
                AddParchmentChoiceBtn(sheet, 2, () => "Back", data.TriggerCancelToTitle, true);
            }

            Node(wrap)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .TextureF(() => style.Sprites.ScrollRollerBottom);
        }
    }

    private void BuildQuizModal(EntMut root)
    {
        Node(root, out var wrap)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Stage != CharCreationStage.Quiz)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitSize(root, 760f, 490f, 32f, 96f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight);
        {
            Node(wrap)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .TextureF(() => style.Sprites.ScrollRollerTop);

            Node(wrap, out var sheet)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV((0.95f, 0f))
                .SizeWeightV(1f)
                .PaddingV((36f, 20f, 36f, 18f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(12f);
            style.Parchment.ParchmentFrame(sheet);
            {
                AddScrollTitle(sheet, () => data.HeaderTitle);

                Node(sheet, out var qBodyWrap).SizeRelativeV((1f, 0f)).SizeWeightV(1f);
                scrollText.Add(qBodyWrap, quizBodyScroll, new(
                    () => data.BodyText,
                    style.Fonts.Body,
                    19,
                    () => ArenaRetroPalette.DarkInk,
                    () => Alignment.Left | Alignment.Top,
                    true,
                    false,
                    0f));

                BuildQuizOptions(sheet);
                BuildQuizConfirmRow(sheet);
            }

            Node(wrap)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .TextureF(() => style.Sprites.ScrollRollerBottom);
        }
    }

    private void BuildQuizOptions(EntMut sheet)
    {
        Node(sheet, out var optionsBox)
            .IsDisabledF(() => data.Overlay == CharCreationOverlayKind.QuizConfirmClass)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(8f);
        {
            for (var i = 0; i < 3; i++)
            {
                var optIdx = i;
                Node(optionsBox, out var opt)
                    .SizeRelativeV((1f, 0f))
                    .SizeTextRelativeV((0f, 1f))
                    .SizeV((0f, 16f))
                    .TextPaddingV((14f, 6f, 14f, 6f))
                    .TextWrapV(true)
                    .TextF(() => data.GetQuizOption(optIdx))
                    .OnClickF(() => data.TriggerQuizOption(optIdx));
                style.Parchment.ParchmentRow(opt, optIdx, () => data.SelectedIndex == optIdx);
                opt.Mutate().FontSizeV(16);
            }
        }
    }

    private void BuildQuizConfirmRow(EntMut sheet)
    {
        Node(sheet, out var confirmRow)
            .IsDisabledF(() => data.Overlay != CharCreationOverlayKind.QuizConfirmClass)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 52f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(14f);
        {
            Node(confirmRow, out var yes)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .TextV("YES")
                .OnClickF(() => data.TriggerConfirmQuizClass(true));
            style.Parchment.ParchmentButton(yes, 0, () => true, isDanger: false);
            yes.Mutate().FontSizeV(18);

            Node(confirmRow, out var no)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .TextV("NO")
                .OnClickF(() => data.TriggerConfirmQuizClass(false));
            style.Parchment.ParchmentButton(no, 1, () => false, isDanger: false);
            no.Mutate().FontSizeV(18);
        }
    }

    private void AddScrollTitle(EntMut parent, Func<string> title) =>
        Node(parent)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 40f))
            .TextWrapV(true)
            .FontV(style.Fonts.Signboard)
            .FontSizeV(26)
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.ParchmentHeading)
            .TextShadowOffsetV((1f, 1f))
            .TextShadowColorV(ArenaRetroPalette.ParchmentBevelLight)
            .TextF(() => title());

    private void AddParchmentChoiceBtn(EntMut panel, int idx, Func<string> label, Action onClick, bool isDanger)
    {
        Node(panel, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 48f))
            .TextF(() => label())
            .OnClickF(onClick);
        style.Parchment.ParchmentButton(btn, idx, () => data.SelectedIndex == idx, isDanger: isDanger);
        btn.Mutate().FontSizeV(18);
    }

    private void BuildBottomHintBar(EntMut root)
    {
        Node(root, out var bar)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
            .OffsetV((0f, -10f))
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 34f))
            .PaddingV((16f, 4f, 16f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        style.Parchment.ParchmentFooterStrip(bar);
        {
            Node(bar, out var kbm)
                .IsDisabledF(() => data.IsGamepad)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeInnerSumRelativeV((1f, 0f))
                .SizeV((0f, 26f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.Parchment.AddParchmentKeycapPrompt(kbm, "Arrows", "Navigate");
                style.Parchment.AddParchmentKeycapPrompt(kbm, "Enter", "Confirm");
                style.Parchment.AddParchmentKeycapPrompt(kbm, "Esc", "Back");
                style.Parchment.AddParchmentKeycapPrompt(kbm, "F6", "Classic UI");
            }

            Node(bar, out var pad)
                .IsDisabledF(() => !data.IsGamepad)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeInnerSumRelativeV((1f, 0f))
                .SizeV((0f, 26f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSpacingV(16f);
            {
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, ArenaRetroPalette.FocusText, "Confirm");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, ArenaRetroPalette.FocusText, "Back");
                Node(pad, out var rerollHint)
                    .IsDisabledF(() => data.Stage != CharCreationStage.AllocateStats)
                    .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeInnerSumRelativeV((1f, 0f)).SizeV((0f, 26f));
                style.AddGamepadPrompt(rerollHint, "Y", ArenaRetroPalette.PadYGold, ArenaRetroPalette.DarkInk, "Reroll");
            }
        }
    }
}
