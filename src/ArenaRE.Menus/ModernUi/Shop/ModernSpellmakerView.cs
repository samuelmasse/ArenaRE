namespace ArenaRE;

/// <summary>
/// Full Modern Spellmaker UI crafted as an Illuminated Parchment Scroll with authentic wooden rollers
/// and ruby corners over the dimmed 3D Mages Guild hall, paired with ornate teal-and-gold filigree
/// sub-modals mounted by <see cref="ModernSpellmakerModalsView"/>.
/// </summary>
[App]
public class ModernSpellmakerView(
    ArenaRetroStyle style,
    ModernSpellmakerData data,
    ModernSpellmakerModalsView modals)
{
    /// <summary>Refreshes Spellmaker draft state and polls Modern controls.</summary>
    public void Update(ShopServiceState shop) => data.Update(shop, true);

    /// <summary>Refreshes Spellmaker draft state and optionally polls Modern controls.</summary>
    public void Update(ShopServiceState shop, bool pollInput) => data.Update(shop, pollInput);

    /// <summary>Clears cached Spellmaker references on exit.</summary>
    public void Reset() => data.Reset();

    /// <summary>Mounts the Modern Spellmaker scroll and ornate sub-modals under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var root)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim)
            .InnerSizingV(InnerSizing.None);
        {
            BuildMainScroll(root);
            modals.BuildAll(root);
        }

        return root;
    }

    private void BuildMainScroll(EntMut root)
    {
        Node(root, out var wrap)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV((0.88f, 0.88f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(0f);
        {
            BuildRoller(wrap, isTop: true);
            BuildScrollSheet(wrap);
            BuildRoller(wrap, isTop: false);
        }
    }

    private void BuildRoller(EntMut wrap, bool isTop) =>
        Node(wrap)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .TextureF(() => isTop ? style.Sprites.ScrollRollerTop : style.Sprites.ScrollRollerBottom);

    private void BuildScrollSheet(EntMut wrap)
    {
        Node(wrap, out var sheet)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .PaddingV((34f, 18f, 34f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(12f);
        style.Parchment.ParchmentFrame(sheet);
        {
            BuildHeaderRow(sheet);

            Node(sheet, out var mid)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(18f);
            {
                BuildControlsColumn(mid);
                BuildEffectSlotsColumn(mid);
            }

            BuildFooterStrip(sheet);
        }
    }

    private void BuildHeaderRow(EntMut sheet)
    {
        Node(sheet, out var hdr)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 44f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(12f);
        {
            Node(hdr)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Signboard)
                .FontSizeV(30)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextV("Mages Guild Spellmaker");

            Node(hdr, out var meta)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((420f, 44f))
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(2f);
            {
                Node(meta)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 22f))
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(16)
                    .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.ParchmentHeading)
                    .TextF(() => data.CostSummaryText);

                Node(meta)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 18f))
                    .FontV(style.Fonts.Body)
                    .FontSizeV(15)
                    .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                    .TextColorV(ArenaRetroPalette.DarkInk)
                    .TextF(() => data.GoldText);
            }
        }
    }

    private void BuildControlsColumn(EntMut mid)
    {
        Node(mid, out var left)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0f, 1f))
            .SizeV((320f, 0f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(9f);
        {
            Node(left)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 20f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextV("SPELL NAME");

            Node(left, out var nameBtn)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .TextPaddingV((12f, 0f, 12f, 0f))
                .TextF(() => data.SpellNameDisplay)
                .OnClickF(() => data.InvokeAction(3));
            style.Parchment.ParchmentSelectionRow(
                nameBtn,
                0,
                () => data.IsEditingName || (style.ShowFocusHighlight && data.WorkbenchCol == 0 && data.WorkbenchRow == 0));

            AddParchmentBtn(left, () => data.TargetLabel, 1, 1, () => data.InvokeAction(1));
            AddParchmentBtn(left, () => data.ElementLabel, 2, 2, () => data.InvokeAction(2));
            AddParchmentBtn(left, () => "+ ADD / MODIFY EFFECTS", 0, 3, () => data.InvokeAction(0));
            AddParchmentBtn(left, () => "CLEAR DRAFT", 3, 4, () => data.InvokeAction(4));

            Node(left)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f);

            AddParchmentBtn(left, () => "INSCRIBE & BUY SPELL", 0, 5, () => data.InvokeAction(5));
            AddParchmentBtn(
                left,
                () => data.IsGamepadActive ? "EXIT SPELLMAKER (B)" : "EXIT SPELLMAKER [Esc]",
                4,
                6,
                () => data.InvokeAction(6));
        }
    }

    private void BuildEffectSlotsColumn(EntMut mid)
    {
        Node(mid, out var right)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(10f);
        {
            Node(right)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextV("INSCRIBED EFFECTS (UP TO 3)");

            for (var i = 0; i < SpellmakerDraft.MaxEffectSlots; i++)
                BuildEffectSlotCard(right, i);

            Node(right)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 34f))
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextF(() => data.StatusLine);
        }
    }

    private void BuildEffectSlotCard(EntMut right, int slot)
    {
        Node(right, out var card)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .ColorV(ArenaRetroPalette.ParchmentNoteFill)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Hand)
            .PaddingV((16f, 10f, 16f, 10f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(4f)
            .OnClickF(() => data.ClickSlot(slot));
        ArenaRetroStyle.AddReactiveSolidBorder(
            card,
            () => (style.ShowFocusHighlight && data.WorkbenchCol == 1 && data.WorkbenchRow == slot)
                ? ArenaRetroPalette.FocusGoldLight
                : (card.IsHoveredR || data.IsSlotOccupied(slot)
                    ? ArenaRetroPalette.ParchmentHeading
                    : ArenaRetroPalette.ParchmentBorder),
            2.5f);
        {
            Node(card)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 24f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => data.IsSlotOccupied(slot)
                    ? ArenaRetroPalette.ParchmentHeading
                    : ArenaRetroPalette.ParchmentBevelDark)
                .TextF(() => data.GetSlotTitle(slot));

            Node(card)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Top)
                .TextColorV(ArenaRetroPalette.DarkInk)
                .TextF(() => data.GetSlotDesc(slot));
        }
    }

    private void BuildFooterStrip(EntMut sheet)
    {
        Node(sheet, out var footer)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 34f))
            .PaddingV((12f, 4f, 12f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(16f);
        style.Parchment.ParchmentFooterStrip(footer);
        {
            Node(footer, out var kbm)
                .IsDisabledF(() => data.IsGamepadActive)
                .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
            {
                style.Parchment.AddParchmentKeycapPrompt(kbm, "Arrows", "Navigate");
                style.Parchment.AddParchmentKeycapPrompt(kbm, "Enter / Click", "Configure");
                style.Parchment.AddParchmentKeycapPrompt(kbm, "Esc", "Back / Exit");
            }

            Node(footer, out var pad)
                .IsDisabledF(() => !data.IsGamepadActive)
                .SizeRelativeV((1f, 1f)).InnerLayoutV(InnerLayout.HorizontalList).InnerSpacingV(16f);
            {
                style.AddGamepadPrompt(pad, "LS/DPad", ArenaRetroPalette.PadBumper, ArenaRetroPalette.FocusText, "Navigate");
                style.AddGamepadPrompt(pad, "A", ArenaRetroPalette.PadAGreen, Vec4.One, "Configure");
                style.AddGamepadPrompt(pad, "B", ArenaRetroPalette.PadBRed, Vec4.One, "Back / Exit");
            }
        }
    }

    private void AddParchmentBtn(EntMut col, Func<string> label, int variant, int focusRow, Action onClick)
    {
        Node(col, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 42f))
            .TextF(() => label())
            .OnClickF(onClick);
        style.Parchment.ParchmentButton(btn, variant, () => data.WorkbenchCol == 0 && data.WorkbenchRow == focusRow, isDanger: false);
        btn.Mutate().FontSizeV(15);
    }
}
