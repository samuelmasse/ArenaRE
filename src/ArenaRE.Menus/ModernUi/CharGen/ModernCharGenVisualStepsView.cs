namespace ArenaRE;

/// <summary>
/// Builds the visual character creation stages for <see cref="ModernCharGenView"/>:
/// Tamriel homeland map (<see cref="CharCreationStage.SelectProvince"/>), teal-marble attribute allocation
/// (<see cref="CharCreationStage.AllocateStats"/>), and portrait carousel (<see cref="CharCreationStage.SelectPortrait"/>).
/// </summary>
[App]
public class ModernCharGenVisualStepsView(ArenaRetroStyle style, ModernCharGenData data)
{
    /// <summary>Mounts the Homeland Province Map, Attribute Allocation, and Portrait stages under <paramref name="body"/>.</summary>
    public void BuildVisualStages(EntMut body)
    {
        BuildProvinceStage(body);
        BuildAllocateStatsStage(body);
        BuildPortraitStage(body);
    }

    private void BuildProvinceStage(EntMut body)
    {
        Node(body, out var root)
            .IsDisabledF(() => data.Stage != CharCreationStage.SelectProvince)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(16f);
        {
            Node(root, out var left)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((0f, 1f))
                .SizeV((320f, 0f))
                .PaddingV((12f, 12f, 12f, 12f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(6f);
            style.MarbleSlab(left);
            {
                for (var i = 0; i < ModernCharGenData.RaceCount; i++)
                {
                    var raceIdx = i;
                    Node(left, out var row)
                        .SizeWeightTypeV(SizeWeightType.Self)
                        .SizeRelativeV((1f, 0f))
                        .SizeV((0f, 44f))
                        .PaddingV((12f, 0f, 10f, 0f))
                        .FontV(style.Fonts.Body)
                        .FontSizeV(16)
                        .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                        .TextColorF(() => data.SelectedIndex == raceIdx ? ArenaRetroPalette.BrightGold : ArenaRetroPalette.FocusText)
                        .TextF(() => data.GetRaceLabel(raceIdx))
                        .OnClickF(() => data.ClickProvince(raceIdx));
                    style.MarbleRow(row, raceIdx, () => data.SelectedIndex == raceIdx);
                }

                Node(left).SizeRelativeV((1f, 0f)).SizeWeightV(1f);

                Node(left, out var back)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 42f))
                    .TextV("BACK")
                    .OnClickF(data.TriggerBackProvince);
                style.StoneButton(back, 2, () => false, isDanger: false);
                back.Mutate().FontSizeV(16);
            }

            Node(root, out var right)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .PaddingV((12f, 12f, 12f, 12f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(10f);
            style.MarbleSlab(right);
            {
                Node(right, out var mapFrame)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .PaddingV((4f, 4f, 4f, 4f));
                style.GoldFramedBox(mapFrame, () => false);
                {
                    Node(mapFrame)
                        .SizeRelativeV((1f, 1f))
                        .TextureF(() => data.MapTexture);
                }

                BuildProvinceConfirmStrip(right);
            }
        }
    }

    private void BuildProvinceConfirmStrip(EntMut right)
    {
        Node(right, out var bar).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 48f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(10f);
        {
            Node(bar).SizeRelativeV((0f, 1f)).SizeWeightV(1f).FontV(style.Fonts.Heading).FontSizeV(17)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical).TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.ProvinceBannerText);

            Node(bar, out var accept).IsDisabledF(() => data.Overlay != CharCreationOverlayKind.ProvinceConfirm)
                .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((150f, 44f))
                .TextV("CONFIRM").OnClickF(() => data.TriggerConfirmProvince(true));
            style.StoneButton(accept, 0, () => true, isDanger: false);
            accept.Mutate().FontSizeV(16);

            Node(bar, out var cancel).IsDisabledF(() => data.Overlay != CharCreationOverlayKind.ProvinceConfirm)
                .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((120f, 44f))
                .TextV("CANCEL").OnClickF(() => data.TriggerConfirmProvince(false));
            style.StoneButton(cancel, 1, () => false, isDanger: false);
            cancel.Mutate().FontSizeV(16);
        }
    }

    private void BuildAllocateStatsStage(EntMut body)
    {
        Node(body, out var root)
            .IsDisabledF(() => data.Stage != CharCreationStage.AllocateStats)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(18f);
        {
            BuildStatsLeftColumn(root);
            BuildPaperdollColumn(root, isPortraitStage: false);
        }
    }

    private void BuildStatsLeftColumn(EntMut root)
    {
        Node(root, out var left)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((18f, 12f, 18f, 12f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(5f);
        style.TealPanel(left);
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
                    .FontSizeV(15)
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
            .SizeV((0f, 35f))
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
                .TextColorF(() => data.SelectedAttr == attrIdx ? ArenaRetroPalette.BrightGold : ArenaRetroPalette.FocusText)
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
        Node(left, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 48f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(12f);
        {
            Node(bar, out var reroll)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .TextV("REROLL ATTRIBUTES")
                .OnClickF(data.TriggerRerollStats);
            style.StoneButton(reroll, 1, () => false, isDanger: false);
            reroll.Mutate().FontSizeV(17);

            Node(bar, out var keep)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .TextV("KEEP & CONTINUE")
                .OnClickF(data.TriggerKeepStats);
            style.StoneButton(keep, 0, () => true, isDanger: false);
            keep.Mutate().FontSizeV(17);
        }
    }

    private void BuildPortraitStage(EntMut body)
    {
        Node(body, out var root)
            .IsDisabledF(() => data.Stage != CharCreationStage.SelectPortrait)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(18f);
        {
            Node(root, out var left)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .PaddingV((24f, 22f, 24f, 22f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(16f);
            style.MarbleSlab(left);
            {
                Node(left)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 34f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(20)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.BrightGold)
                    .TextF(() => data.HeroSummary);

                Node(left)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .TextWrapV(true)
                    .FontV(style.Fonts.Body)
                    .FontSizeV(18)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.MutedGold)
                    .TextF(() => data.BodyText);

                BuildPortraitControls(left);
            }

            BuildPaperdollColumn(root, isPortraitStage: true);
        }
    }

    private void BuildPortraitControls(EntMut left)
    {
        Node(left, out var faceRow).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 52f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(12f);
        {
            Node(faceRow, out var prev).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                .TextV("<  PREVIOUS FACE").OnClickF(() => data.TriggerStepFace(-1));
            style.StoneButton(prev, 0, () => false, isDanger: false);
            prev.Mutate().FontSizeV(18);

            Node(faceRow, out var next).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                .TextV("NEXT FACE  >").OnClickF(() => data.TriggerStepFace(1));
            style.StoneButton(next, 1, () => false, isDanger: false);
            next.Mutate().FontSizeV(18);
        }

        Node(left, out var commitRow).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 56f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(12f);
        {
            Node(commitRow, out var back).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((150f, 54f))
                .TextV("BACK").OnClickF(data.TriggerBackPortrait);
            style.StoneButton(back, 2, () => false, isDanger: false);
            back.Mutate().FontSizeV(18);

            Node(commitRow, out var begin).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                .TextV("BEGIN ADVENTURE").OnClickF(data.TriggerCommitHero);
            style.StoneButton(begin, 0, () => true, isDanger: false);
            begin.Mutate().FontSizeV(20);
        }
    }

    private void BuildPaperdollColumn(EntMut root, bool isPortraitStage)
    {
        Node(root, out var right).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((0f, 1f))
            .SizeV((isPortraitStage ? 390f : 350f, 0f)).PaddingV((8f, 8f, 8f, 8f));
        style.GoldFramedBox(right, () => false);
        Node(right).SizeRelativeV((1f, 1f)).TextureF(() => data.PaperdollTexture);
    }
}
