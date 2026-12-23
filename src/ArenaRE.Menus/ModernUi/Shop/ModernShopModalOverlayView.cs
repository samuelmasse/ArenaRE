namespace ArenaRE;

/// <summary>
/// Mounts the ornate Haggle window, illuminated Parchment Spell Preview scroll, and Yes/No,
/// Numeric Input, and MessageBox modal overlays for <see cref="ModernShopView"/>.
/// </summary>
[App]
public class ModernShopModalOverlayView(
    ArenaRetroStyle style,
    ArenaRetroScrollText scrollText,
    ModernShopData data)
{
    private readonly ModernTextScroll haggleScroll = new();
    private readonly ModernTextScroll spellPreviewScroll = new();
    private readonly ModernTextScroll modalBodyScroll = new();
    /// <summary>Mounts the centered ornate Haggle panel under <paramref name="root"/>.</summary>
    public void BuildHaggleWindow(EntMut root)
    {
        Node(root, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Overlay != ShopOverlayKind.Haggle)
            .AlignmentV(Alignment.Center)
            .OffsetV((0f, 12f))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((680f, 404f))
            .PaddingV((28f, 24f, 28f, 22f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(12f);
        style.OrnateMarbleWindow(card, tealVariant: false);
        {
            Node(card)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 28f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(20)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.BrightGold)
                .TextF(() => $"{data.HaggleTitle}  —  ASKING: {data.HaggleAskText}");

            Node(card, out var hagDlgWrap).SizeRelativeV((1f, 0f)).SizeWeightV(1f);
            scrollText.Add(hagDlgWrap, haggleScroll, new(
                () => data.DialogueText,
                style.Fonts.Body,
                19,
                () => ArenaRetroPalette.ClassicYellow,
                () => Alignment.Left | Alignment.Top,
                false,
                true,
                0f));

            Node(card, out var stepper)
                .SizeWeightTypeV(SizeWeightType.Self)
                .IsDisabledF(() => !data.HaggleCanCounter)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(10f);
            {
                AddStepBtn(stepper, "-", 0, () => data.StepOffer(-1));

                Node(stepper, out var valBox)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(22)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.ArenaGreen)
                    .TextF(() => data.HaggleOfferText);
                style.GoldFramedBox(valBox, () => false);

                AddStepBtn(stepper, "+", 1, () => data.StepOffer(1));
            }

            Node(card, out var btns)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(10f);
            {
                Node(btns, out var offerBtn)
                    .IsDisabledF(() => !data.HaggleCanCounter)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "OFFER (X)" : "OFFER [X]")
                    .OnClickF(data.SubmitHaggleOffer);
                style.StoneButton(offerBtn, 0, () => false, isDanger: false);

                Node(btns, out var buyBtn)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "ACCEPT (A)" : "ACCEPT [Enter]")
                    .OnClickF(data.AcceptHagglePrice);
                style.StoneButton(buyBtn, 1, () => true, isDanger: false);

                Node(btns, out var refBtn)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "REFUSE (B)" : "REFUSE [Esc]")
                    .OnClickF(data.RefuseHaggle);
                style.StoneButton(refBtn, 2, () => false, isDanger: true);
            }
        }
    }

    /// <summary>Mounts the illuminated Parchment Scroll for Mages Guild Spell Preview under <paramref name="root"/>.</summary>
    public void BuildSpellPreviewScroll(EntMut root)
    {
        Node(root, out var scroll)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Overlay != ShopOverlayKind.SpellPreview)
            .AlignmentV(Alignment.Center)
            .OffsetV((0f, 12f))
            .SizeRelativeV(Vec2.Zero)
            .SizeV((640f, 410f))
            .PaddingV((34f, 26f, 34f, 24f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(14f);
        style.Parchment.ParchmentFrame(scroll);
        {
            Node(scroll)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .TextWrapV(true)
                .FontV(style.Fonts.Signboard)
                .FontSizeV(28)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextF(() => data.SpellPreviewTitle);

            Node(scroll, out var spBodyWrap).SizeRelativeV((1f, 0f)).SizeWeightV(1f);
            scrollText.Add(spBodyWrap, spellPreviewScroll, new(
                () => data.SpellPreviewBody,
                style.Fonts.Body,
                19,
                () => ArenaRetroPalette.DarkInk,
                () => Alignment.Left | Alignment.Top,
                true,
                false,
                0f));

            Node(scroll, out var row)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 46f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(12f);
            {
                Node(row, out var buy)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "BUY SPELL (A)" : "BUY SPELL [Enter]")
                    .OnClickF(() => data.ResolveSpellPreview(true));
                style.Parchment.ParchmentButton(buy, 0, () => true, isDanger: false);

                Node(row, out var back)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => data.IsGamepadActive ? "BACK (B)" : "BACK [Esc]")
                    .OnClickF(() => data.ResolveSpellPreview(false));
                style.Parchment.ParchmentButton(back, 1, () => false, isDanger: false);
            }
        }
    }

    /// <summary>Mounts the modal dim layer and ornate dialog box under <paramref name="root"/>.</summary>
    public void Build(EntMut root)
    {
        Node(root, out var dim)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.HasModal)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            Node(dim, out var box)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((660f, 0f))
                .SizeInnerSumRelativeV((0f, 1f))
                .PaddingV((28f, 22f, 28f, 20f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(14f);
            style.OrnateMarbleWindow(box, tealVariant: false);
            {
                Node(box)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 28f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(20)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.BrightGold)
                    .TextF(() => data.ModalTitle);

                scrollText.Add(box, modalBodyScroll, new(
                    () => data.ModalBody,
                    style.Fonts.Body,
                    20,
                    () => ArenaRetroPalette.ClassicYellow,
                    () => Alignment.Center,
                    false,
                    true,
                    360f));

                Node(box, out var numSteps)
                    .IsDisabledF(() => data.Overlay != ShopOverlayKind.NumericInput)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 38f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(8f);
                {
                    AddFlexStepBtn(numSteps, "-10", 0, () => data.StepOffer(-10));
                    AddFlexStepBtn(numSteps, "-1", 1, () => data.StepOffer(-1));
                    AddFlexStepBtn(numSteps, "+1", 2, () => data.StepOffer(1));
                    AddFlexStepBtn(numSteps, "+10", 3, () => data.StepOffer(10));
                }

                Node(box, out var btns)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 44f))
                    .InnerLayoutV(InnerLayout.HorizontalList)
                    .InnerSizingV(InnerSizing.HorizontalWeight)
                    .InnerSpacingV(12f);
                {
                    AddModalBtn(btns, () => data.ModalPrimaryLabel, () => true, 0);
                    AddModalBtn(btns, () => data.ModalSecondaryLabel, () => data.ModalSecondaryLabel.Length > 0, 1);
                    AddModalBtn(btns, () => data.ModalThirdLabel, () => data.ModalThirdLabel.Length > 0, 2);
                }
            }
        }
    }

    /// <summary>Mounts the adaptive KBM/Controller shop footer bar under <paramref name="root"/>.</summary>
    public void BuildFooterBar(EntMut root)
    {
        Node(root, out var footer)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
            .OffsetV((0f, -14f))
            .SizeRelativeV((0.94f, 0f))
            .SizeV((0f, 34f))
            .PaddingV((14f, 4f, 14f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        style.GranitePanel(footer, addRivets: false);
        {
            BuildBrowseFooter(footer);
            BuildHaggleFooter(footer);
        }
    }

    private void BuildBrowseFooter(EntMut footer)
    {
        Node(footer, out var kbm)
            .IsDisabledF(() => data.IsGamepadActive || data.Overlay == ShopOverlayKind.Haggle)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.AddKeycapPrompt(kbm, "Enter", "Select");
            style.AddKeycapPrompt(kbm, "Wheel", "Scroll");
            style.AddKeycapPrompt(kbm, "Esc", "Back / Leave");
        }

        Node(footer, out var pad)
            .IsDisabledF(() => !data.IsGamepadActive || data.Overlay == ShopOverlayKind.Haggle)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Select");
            style.AddGamepadPrompt(pad, "RS", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Scroll");
            style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back / Leave");
        }
    }

    private void BuildHaggleFooter(EntMut footer)
    {
        Node(footer, out var kbm)
            .IsDisabledF(() => data.IsGamepadActive || data.Overlay != ShopOverlayKind.Haggle)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.AddKeycapPrompt(kbm, "Enter", "Accept");
            style.AddKeycapPrompt(kbm, "- / + / 0-9", "Adjust Offer");
            style.AddKeycapPrompt(kbm, "X", "Counter-Offer");
            style.AddKeycapPrompt(kbm, "Esc", "Refuse");
        }

        Node(footer, out var pad)
            .IsDisabledF(() => !data.IsGamepadActive || data.Overlay != ShopOverlayKind.Haggle)
            .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
        {
            style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Accept");
            style.AddGamepadPrompt(pad, "LT/RT", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Offer -/+");
            style.AddGamepadPrompt(pad, "X", ArenaRetroPalette.PadXBlue, Vec4.One, "Counter-Offer");
            style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Refuse");
        }
    }

    private void AddStepBtn(EntMut parent, string label, int stagger, Action onClick)
    {
        Node(parent, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((54f, 44f))
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: false);
    }

    private void AddFlexStepBtn(EntMut parent, string label, int stagger, Action onClick)
    {
        Node(parent, out var btn)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: false);
        btn.Mutate().FontSizeV(16);
    }

    private void AddModalBtn(EntMut row, Func<string> label, Func<bool> visible, int choice)
    {
        Node(row, out var btn)
            .IsDisabledF(() => !visible())
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .TextF(() => label())
            .OnClickF(() => data.ResolveModal(choice));
        style.StoneButton(btn, choice, () => data.SelectedModalButton == choice, isDanger: false);
    }
}
