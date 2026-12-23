namespace ArenaRE;

/// <summary>
/// Builds the illuminated parchment Character Creation modals (18-class picker, floating name prompt,
/// floating gender prompt, and floating racial lore scroll) over Arena's full-screen painted backdrops.
/// </summary>
[App]
public class ModernCharGenIdentityStepsView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    ArenaRetroScrollText scrollText,
    ModernCharGenData data)
{
    private readonly ModernTextScroll classInfoScroll = new();
    /// <summary>Mounts the SelectClass, EnterName, SelectGender, and RaceBio floating parchment modals.</summary>
    public void BuildIdentityStages(EntMut root)
    {
        BuildSelectClassStage(root);
        BuildEnterNameStage(root);
        BuildSelectGenderStage(root);
        BuildRaceBioStage(root);
    }

    private void BuildSelectClassStage(EntMut root)
    {
        Node(root, out var wrap)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Stage != CharCreationStage.SelectClass)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitSize(root, 840f, 520f, 32f, 96f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight);
        {
            AddRoller(wrap, isTop: true);

            Node(wrap, out var sheet)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV((0.95f, 0f))
                .SizeWeightV(1f)
                .PaddingV((28f, 16f, 28f, 16f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSizingV(InnerSizing.VerticalWeight)
                .InnerSpacingV(10f);
            style.Parchment.ParchmentFrame(sheet);
            {
                AddScrollTitle(sheet, () => data.HeaderTitle);

                Node(sheet, out var split)
                    .SizeRelativeV((1f, 0f))
                    .SizeWeightV(1f)
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(16f);
                {
                    BuildClassListLeft(split);
                    BuildClassDetailsRight(split);
                }
            }

            AddRoller(wrap, isTop: false);
        }
    }

    private void BuildClassListLeft(EntMut split)
    {
        Node(split, out var left)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0f, 1f))
            .SizeF(() => (MathF.Floor(MathF.Min(320f, MathF.Max(200f, split.SizeR.X * 0.40f))), 0f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(6f)
            .IsScrollableF(() => data.CanScrollClassList)
            .OnScrollF(wheel => data.ScrollClassWheel(wheel.Y));
        {
            Node(left, out var listArea)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(8f);
            {
                Node(listArea, out var rows)
                    .SizeRelativeV((1f, 1f))
                    .InnerLayoutV(InnerLayout.VerticalList)
                    .InnerSpacingV(4f);
                {
                    for (var i = 0; i < ModernCharGenData.VisibleClassRows; i++)
                    {
                        var slot = i;
                        Node(rows, out var row)
                            .SizeRelativeV((1f, 0f))
                            .SizeV((0f, 36f))
                            .TextPaddingV((12f, 0f, 10f, 0f))
                            .TextF(() => data.GetClassRowLabel(slot))
                            .TooltipF(() => data.GetClassRowLabel(slot))
                            .OnClickF(() => data.ClickClassSlot(slot));
                        style.Parchment.ParchmentSelectionRow(row, slot, () => data.IsClassSlotSelected(slot));
                        row.Mutate().FontV(style.Fonts.Heading).FontSizeV(16);
                    }
                }

                scrollbar.AddVertical(
                    listArea,
                    ArenaRetroScrollbar.BindList(
                        () => data.ClassListScroll,
                        data.ScrollClassList,
                        data.SetClassScrollFraction),
                    true);
            }

            Node(left)
                .IsDisabledF(() => !data.CanScrollClassList)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 20f))
                .FontV(style.Fonts.Glyph)
                .FontSizeV(13)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextF(() => data.ClassRangeLabel);
        }
    }

    private void BuildClassDetailsRight(EntMut split)
    {
        Node(split, out var right)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .ColorV(ArenaRetroPalette.ParchmentNoteFill)
            .PaddingV((20f, 16f, 16f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(12f);
        ArenaRetroStyle.AddSolidBorder(right, ArenaRetroPalette.ParchmentBorder, 2f);
        {
            Node(right, out var infoWrap)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f);
            scrollText.Add(infoWrap, classInfoScroll, new(
                () => data.ClassInfoText,
                style.Fonts.Body,
                19,
                () => ArenaRetroPalette.DarkInk,
                () => Alignment.Left | Alignment.Top,
                true,
                false,
                0f));

            Node(right, out var btns)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 46f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(12f);
            {
                Node(btns, out var back)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((124f, 44f))
                    .TextV("BACK")
                    .OnClickF(data.TriggerBackIdentity);
                style.Parchment.ParchmentButton(back, 2, () => false, isDanger: false);
                back.Mutate().FontSizeV(16);

                AddFlexBtn(btns, "SELECT CLASS", 0, false, 17, data.ConfirmSelectedClass);
            }
        }
    }

    private void BuildEnterNameStage(EntMut root)
    {
        Node(root, out var modal)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Stage != CharCreationStage.EnterName)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitWidth(root, 540f, 0f, 32f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((30f, 22f, 30f, 20f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(16f);
        style.Parchment.ParchmentFrame(modal);
        {
            Node(modal)
                .SizeRelativeV((1f, 0f))
                .SizeTextRelativeV((0f, 1f))
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(22)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.DarkInk)
                .TextF(() => data.BodyText);

            Node(modal, out var field)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 52f))
                .ColorV(ArenaRetroPalette.ParchmentKeyFill)
                .TextPaddingV((16f, 0f, 16f, 0f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(24)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextF(() => data.NameInputText);
            ArenaRetroStyle.AddSolidBorder(field, ArenaRetroPalette.OrnateCrimsonLine, 2.5f);

            Node(modal, out var btns)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(10f);
            {
                Node(btns, out var back)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((104f, 44f))
                    .TextV("BACK")
                    .OnClickF(data.TriggerBackIdentity);
                style.Parchment.ParchmentButton(back, 2, () => false, isDanger: false);
                back.Mutate().FontSizeV(16);

                Node(btns, out var rnd)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((148f, 44f))
                    .TextV("RANDOM")
                    .OnClickF(data.TriggerRandomName);
                style.Parchment.ParchmentButton(rnd, 1, () => false, isDanger: false);
                rnd.Mutate().FontSizeV(16);

                Node(btns, out var ok)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepad ? "CONTINUE (Start)" : "CONTINUE [Enter]")
                    .OnClickF(data.TriggerCommitName);
                style.Parchment.ParchmentButton(ok, 0, () => true, isDanger: false);
                ok.Mutate().FontSizeV(16);
            }
        }
    }

    private void BuildSelectGenderStage(EntMut root)
    {
        Node(root, out var modal)
            .IsFloatingV(true).IsDisabledF(() => data.Stage != CharCreationStage.SelectGender)
            .AlignmentV(Alignment.Center).SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitWidth(root, 420f, 0f, 32f)).SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((30f, 22f, 30f, 20f)).InnerLayoutV(InnerLayout.VerticalList).InnerSpacingV(12f);
        style.Parchment.ParchmentFrame(modal);
        Node(modal).SizeRelativeV((1f, 0f)).SizeTextRelativeV((0f, 1f)).TextWrapV(true)
            .FontV(style.Fonts.Body).FontSizeV(22).TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.DarkInk).TextF(() => data.BodyText);
        AddChoiceBtn(modal, 0, "MALE", () => data.TriggerSelectGender(false));
        AddChoiceBtn(modal, 1, "FEMALE", () => data.TriggerSelectGender(true));
        AddChoiceBtn(modal, 2, "BACK", data.TriggerBackIdentity);
    }

    private void BuildRaceBioStage(EntMut root)
    {
        Node(root, out var box)
            .IsFloatingV(true).IsDisabledF(() => data.Stage != CharCreationStage.RaceBio)
            .AlignmentV(Alignment.Center).SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitWidth(root, 520f, 0f, 32f)).SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((28f, 22f, 28f, 20f)).InnerLayoutV(InnerLayout.VerticalList).InnerSpacingV(18f);
        style.Parchment.ParchmentFrame(box);
        Node(box).SizeRelativeV((1f, 0f)).SizeTextRelativeV((0f, 1f)).TextWrapV(true)
            .FontV(style.Fonts.Body).FontSizeV(23).TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.DarkInk).TextF(() => data.BodyText);
        Node(box, out var btns).SizeRelativeV((1f, 0f)).SizeV((0f, 42f))
            .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(12f);
        Node(btns, out var back).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((130f, 42f))
            .TextV("BACK").OnClickF(() => data.TriggerStepBio(-1));
        style.Parchment.ParchmentButton(back, 2, () => false, isDanger: false);
        back.Mutate().FontSizeV(17);
        AddFlexBtn(btns, "CONTINUE", 0, true, 18, () => data.TriggerStepBio(1));
    }

    private void AddRoller(EntMut wrap, bool isTop) =>
        Node(wrap)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 22f))
            .TextureF(() => isTop ? style.Sprites.ScrollRollerTop : style.Sprites.ScrollRollerBottom);

    private void AddScrollTitle(EntMut parent, Func<string> text) =>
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
            .TextF(() => text());

    private void AddFlexBtn(EntMut row, string label, int variant, bool primary, int fontSize, Action onClick)
    {
        Node(row, out var btn)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextV(label)
            .OnClickF(onClick);
        style.Parchment.ParchmentButton(btn, variant, () => primary, isDanger: false);
        btn.Mutate().FontSizeV(fontSize);
    }

    private void AddChoiceBtn(EntMut panel, int idx, string label, Action onClick)
    {
        Node(panel, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 50f))
            .TextV(label)
            .OnClickF(onClick);
        style.Parchment.ParchmentButton(btn, idx, () => data.SelectedIndex == idx, isDanger: false);
        btn.Mutate().FontSizeV(18);
    }
}
