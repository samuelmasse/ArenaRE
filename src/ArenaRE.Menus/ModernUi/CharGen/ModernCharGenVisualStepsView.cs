namespace ArenaRE;

/// <summary>
/// Builds the visual character creation stages for <see cref="ModernCharGenView"/>:
/// unencapsulated full-screen Tamriel map with floating parchment Homeland selector (<see cref="CharCreationStage.SelectProvince"/>),
/// ornate teal-marble attribute allocation (<see cref="CharCreationStage.AllocateStats"/>), and portrait carousel.
/// </summary>
[App]
public class ModernCharGenVisualStepsView(ArenaRetroStyle style, ModernCharGenData data, RootUi ui)
{
    /// <summary>Mounts the Homeland Province overlay, Attribute Allocation, and Portrait stages under <paramref name="root"/>.</summary>
    public void BuildVisualStages(EntMut root)
    {
        ModernCharGenProvincePanel.Build(root, style, data, ui);
        BuildAllocateStatsStage(root);
        BuildPortraitStage(root);
    }

    private void BuildAllocateStatsStage(EntMut root)
    {
        var wrap = CreateSplitStage(root, CharCreationStage.AllocateStats, 1020f, 570f);
        BuildStatsLeftColumn(wrap);
        BuildPaperdollColumn(wrap, isPortraitStage: false);
    }

    private void BuildStatsLeftColumn(EntMut wrap)
    {
        var left = CreateOrnateLeftPanel(wrap, 24f, 22f, 6f);
        {
            Node(left, out var topRow)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 34f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight);
            {
                Node(topRow)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .FontV(style.Fonts.Body)
                    .FontSizeV(16)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.FocusText)
                    .TextF(() => data.HeroSummary);

                Node(topRow)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((190f, 34f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(18)
                    .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.BrightGold)
                    .TextF(() => data.BonusPointsText);
            }

            for (var i = 0; i < WorldPlayer.AttributeCount; i++)
                BuildAttributeRow(left, i);

            Node(left)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => data.Overlay == CharCreationOverlayKind.StatsSpendPointsNotice
                    ? ArenaRetroPalette.DangerRed
                    : ArenaRetroPalette.MutedGold)
                .TextF(() => data.BodyText);

            BuildStatsActionRow(left);
        }
    }

    private void BuildAttributeRow(EntMut parent, int attrIdx)
    {
        Node(parent, out var row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 38f))
            .PaddingV((12f, 0f, 8f, 0f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f);
        style.MarbleRow(row, attrIdx, () => data.SelectedAttr == attrIdx);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => style.IsHighlighted(row, () => data.SelectedAttr == attrIdx)
                    ? ArenaRetroPalette.BrightGold
                    : ArenaRetroPalette.FocusText)
                .TextV(ModernCharGenData.GetAttrName(attrIdx));

            Node(row)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((54f, 36f))
                .FontV(style.Fonts.Body)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.GetAttrValue(attrIdx));

            AddStatStepBtn(row, "-", attrIdx, -1, 0);
            AddStatStepBtn(row, "+", attrIdx, 1, 1);
        }
    }

    private void AddStatStepBtn(EntMut row, string label, int attrIdx, int delta, int variant)
    {
        Node(row, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .AlignmentV(Alignment.Vertical)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((40f, 28f))
            .TextV(label)
            .OnClickF(() => data.TriggerAdjustStat(attrIdx, delta));
        style.StoneButton(btn, variant, () => false, isDanger: false);
        btn.Mutate().FontSizeV(16);
    }

    private void BuildStatsActionRow(EntMut left)
    {
        var bar = CreateActionBar(left, 48f);
        Node(bar, out var back)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((108f, 46f))
            .TextF(() => data.IsGamepad ? "BACK (B)" : "BACK")
            .OnClickF(data.TriggerBackStats);
        style.StoneButton(back, 2, () => false, isDanger: false);
        back.Mutate().FontSizeV(16);

        Node(bar, out var reroll)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextF(() => data.IsGamepad ? "REROLL (Y)" : "REROLL ATTRIBUTES")
            .OnClickF(data.TriggerRerollStats);
        style.StoneButton(reroll, 1, () => false, isDanger: false);
        reroll.Mutate().FontSizeV(16);

        AddActionBtn(bar, "KEEP & CONTINUE", 0, false, 16, data.TriggerKeepStats);
    }

    private void BuildPortraitStage(EntMut root)
    {
        var wrap = CreateSplitStage(root, CharCreationStage.SelectPortrait, 980f, 560f);
        var left = CreateOrnateLeftPanel(wrap, 28f, 26f, 16f);
        {
            Node(left)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 34f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(21)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.HeroSummary);

            Node(left)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(() => data.BodyText);

            BuildPortraitControls(left);
        }

        BuildPaperdollColumn(wrap, isPortraitStage: true);
    }

    private EntMut CreateSplitStage(EntMut root, CharCreationStage stage, float width, float height)
    {
        Node(root, out var wrap)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Stage != stage)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitSize(root, width, height, 32f, 96f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(18f);
        return wrap;
    }

    private EntMut CreateOrnateLeftPanel(EntMut wrap, float padX, float padY, float spacing)
    {
        Node(wrap, out var left)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((padX, padY, padX, padY))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(spacing);
        style.OrnateMarbleWindow(left, tealVariant: true);
        return left;
    }

    private void BuildPortraitControls(EntMut left)
    {
        var faceRow = CreateActionBar(left, 52f);
        AddActionBtn(faceRow, "<  PREVIOUS FACE", 0, false, 18, () => data.TriggerStepFace(-1));
        AddActionBtn(faceRow, "NEXT FACE  >", 1, false, 18, () => data.TriggerStepFace(1));

        var commitRow = CreateActionBar(left, 54f);
        {
            Node(commitRow, out var back)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((140f, 52f))
                .TextV("BACK")
                .OnClickF(data.TriggerBackPortrait);
            style.StoneButton(back, 2, () => false, isDanger: false);
            back.Mutate().FontSizeV(18);
            AddActionBtn(commitRow, "BEGIN ADVENTURE", 0, true, 20, data.TriggerCommitHero);
        }
    }

    private static EntMut CreateActionBar(EntMut parent, float height)
    {
        Node(parent, out var row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, height))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(12f);
        return row;
    }

    private void AddActionBtn(EntMut row, string label, int variant, bool primary, int fontSize, Action onClick)
    {
        Node(row, out var btn)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, variant, () => primary, isDanger: false);
        btn.Mutate().FontSizeV(fontSize);
    }

    private void BuildPaperdollColumn(EntMut root, bool isPortraitStage)
    {
        var maxColW = isPortraitStage ? 390f : 360f;
        Node(root, out var right)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0f, 1f))
            .SizeF(() => (MathF.Floor(MathF.Min(maxColW, MathF.Max(180f, root.SizeR.X * 0.36f))), 0f))
            .PaddingV((8f, 8f, 8f, 8f))
            .InnerSizingV(InnerSizing.None);
        style.GoldFramedBox(right, () => false);
        Node(right)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitAspect(right, ModernResponsiveLayout.PaperdollDisplayAspect, 16f, 16f))
            .TextureF(() => data.PaperdollTexture);
    }
}
