namespace ArenaRE;

/// <summary>
/// Builds the identity and heritage character creation stages for <see cref="ModernCharGenView"/>:
/// 18-class picker, name entry, gender selection, and 4-step parchment racial bio.
/// </summary>
[App]
public class ModernCharGenIdentityStepsView(ArenaRetroStyle style, ModernCharGenData data)
{
    /// <summary>Mounts the SelectClass, EnterName, SelectGender, and RaceBio stages under <paramref name="body"/>.</summary>
    public void BuildIdentityStages(EntMut body)
    {
        BuildSelectClassStage(body);
        BuildEnterNameStage(body);
        BuildSelectGenderStage(body);
        BuildRaceBioStage(body);
    }

    private void BuildSelectClassStage(EntMut body)
    {
        Node(body, out var root)
            .IsDisabledF(() => data.Stage != CharCreationStage.SelectClass)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(16f);
        {
            BuildClassListLeft(root);
            BuildClassDetailsRight(root);
        }
    }

    private void BuildClassListLeft(EntMut root)
    {
        Node(root, out var left)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0f, 1f))
            .SizeV((360f, 0f))
            .PaddingV((12f, 10f, 12f, 10f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(5f);
        style.MarbleSlab(left);
        {
            for (var i = 0; i < ModernCharGenData.VisibleClassRows; i++)
            {
                var slot = i;
                Node(left, out var row)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 43f))
                    .PaddingV((14f, 0f, 10f, 0f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(17)
                    .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                    .TextColorF(() => data.IsClassSlotSelected(slot) ? ArenaRetroPalette.BrightGold : ArenaRetroPalette.FocusText)
                    .TextF(() => data.GetClassRowLabel(slot))
                    .OnClickF(() => data.ClickClassSlot(slot));
                style.MarbleRow(row, slot, () => data.IsClassSlotSelected(slot));
            }

            Node(left, out var nav)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 38f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(8f);
            {
                Node(nav, out var up).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                    .TextV("SCROLL UP").OnClickF(() => data.ScrollClassList(-3));
                style.StoneButton(up, 0, () => false, isDanger: false);
                up.Mutate().FontSizeV(14);

                Node(nav, out var dn).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                    .TextV("SCROLL DOWN").OnClickF(() => data.ScrollClassList(3));
                style.StoneButton(dn, 1, () => false, isDanger: false);
                dn.Mutate().FontSizeV(14);
            }
        }
    }

    private void BuildClassDetailsRight(EntMut root)
    {
        Node(root, out var right)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .PaddingV((24f, 22f, 24f, 20f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(16f);
        style.MarbleSlab(right);
        {
            Node(right)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Left | Alignment.Top)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(() => data.ClassInfoText);

            Node(right, out var btns)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 54f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(12f);
            {
                Node(btns, out var back).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((150f, 52f))
                    .TextV("BACK").OnClickF(data.TriggerBackIdentity);
                style.StoneButton(back, 2, () => false, isDanger: false);
                back.Mutate().FontSizeV(18);

                Node(btns, out var sel).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                    .TextV("SELECT CLASS").OnClickF(data.ConfirmSelectedClass);
                style.StoneButton(sel, 0, () => true, isDanger: false);
                sel.Mutate().FontSizeV(19);
            }
        }
    }

    private void BuildEnterNameStage(EntMut body)
    {
        Node(body, out var panel)
            .IsDisabledF(() => data.Stage != CharCreationStage.EnterName)
            .SizeRelativeV((1f, 1f))
            .PaddingV((120f, 50f, 120f, 50f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(18f);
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

            Node(panel, out var field)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 64f))
                .PaddingV((18f, 0f, 18f, 0f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(26)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => data.NameInputText);
            style.GoldFramedBox(field, () => false);

            Node(panel, out var btns)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 56f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(14f);
            {
                Node(btns, out var back).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((140f, 54f))
                    .TextV("BACK").OnClickF(data.TriggerBackIdentity);
                style.StoneButton(back, 2, () => false, isDanger: false);
                back.Mutate().FontSizeV(18);

                Node(btns, out var rnd).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((195f, 54f))
                    .TextV("RANDOM NAME").OnClickF(data.TriggerRandomName);
                style.StoneButton(rnd, 1, () => false, isDanger: false);
                rnd.Mutate().FontSizeV(17);

                Node(btns, out var ok).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                    .TextV("CONTINUE [Enter]").OnClickF(data.TriggerCommitName);
                style.StoneButton(ok, 0, () => true, isDanger: false);
                ok.Mutate().FontSizeV(19);
            }
        }
    }

    private void BuildSelectGenderStage(EntMut body)
    {
        Node(body, out var panel)
            .IsDisabledF(() => data.Stage != CharCreationStage.SelectGender)
            .SizeRelativeV((1f, 1f))
            .PaddingV((120f, 50f, 120f, 50f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(18f);
        style.MarbleSlab(panel);
        {
            Node(panel)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Body)
                .FontSizeV(19)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(() => data.BodyText);

            AddChoiceBtn(panel, 0, "MALE", () => data.TriggerSelectGender(false));
            AddChoiceBtn(panel, 1, "FEMALE", () => data.TriggerSelectGender(true));
            AddChoiceBtn(panel, 2, "BACK TO NAME", data.TriggerBackIdentity);
        }
    }

    private void BuildRaceBioStage(EntMut body)
    {
        Node(body, out var panel)
            .IsDisabledF(() => data.Stage != CharCreationStage.RaceBio)
            .SizeRelativeV((1f, 1f))
            .PaddingV((48f, 32f, 48f, 28f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(18f);
        style.ParchmentPanel(panel);
        {
            Node(panel)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(20)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.DarkInk)
                .TextF(() => data.BodyText);

            Node(panel, out var btns)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 54f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(16f);
            {
                Node(btns, out var back).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((170f, 52f))
                    .TextV("BACK").OnClickF(() => data.TriggerStepBio(-1));
                style.StoneButton(back, 2, () => false, isDanger: false);
                back.Mutate().FontSizeV(18);

                Node(btns, out var cont).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                    .TextV("CONTINUE").OnClickF(() => data.TriggerStepBio(1));
                style.StoneButton(cont, 0, () => true, isDanger: false);
                cont.Mutate().FontSizeV(19);
            }
        }
    }

    private void AddChoiceBtn(EntMut panel, int idx, string label, Action onClick)
    {
        Node(panel, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 60f))
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, idx, () => data.SelectedIndex == idx, isDanger: false);
        btn.Mutate().FontSizeV(20);
    }
}
