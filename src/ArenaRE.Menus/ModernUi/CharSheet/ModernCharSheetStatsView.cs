namespace ArenaRE;

/// <summary>Builds the left teal-marble attributes/vitals column and center live paperdoll column of the Character Sheet.</summary>
[App]
public class ModernCharSheetStatsView(ArenaRetroStyle style, ModernCharSheetData data)
{
    /// <summary>Mounts the left seamless CHARBK teal-marble attributes, modifiers, vitals, and level-up column.</summary>
    public void BuildLeftStatsColumn(EntMut columns)
    {
        Node(columns, out var left)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0.28f, 1f))
            .PaddingV((16f, 14f, 16f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(8f);
        style.TealPanel(left);
        {
            Node(left, out var nameBox)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 38f))
                .IsSelectableV(true)
                .CursorF(() => CursorShape.Hand)
                .FontV(style.Fonts.Heading)
                .FontSizeV(20)
                .TextPaddingV((10f, 0f, 10f, 0f))
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TooltipV("Click to rename character")
                .TextF(() => data.Name)
                .OnClickF(data.BeginRename);
            style.GoldFramedBox(nameBox, () => nameBox.IsHoveredR);

            Node(left)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .FontV(style.Fonts.Body)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.RaceClass);

            Node(left)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => data.InLevelUpMode ? ArenaRetroPalette.ArenaGreen : ArenaRetroPalette.BrightGold)
                .TextShadowOffsetV((2f, 2f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => data.LevelLine);

            BuildAttributesList(left);
            BuildModifiersAndVitals(left);
        }
    }

    /// <summary>Mounts the center snowy-mountain full-height live paperdoll frame with classic green +AC readouts.</summary>
    public void BuildCenterPaperdoll(EntMut columns)
    {
        Node(columns, out var center)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0.30f, 1f))
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .PaddingV((4f, 4f, 4f, 4f))
            .InnerSizingV(InnerSizing.None);
        ArenaRetroStyle.AddSolidBorder(center, ArenaRetroPalette.SlotGoldBorder, 3f);
        {
            Node(center)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Center)
                .SizeRelativeV(Vec2.Zero)
                .SizeF(() => ModernResponsiveLayout.FitAspect(center, ModernResponsiveLayout.PaperdollDisplayAspect, 8f, 8f))
                .TextureF(() => data.PaperdollTex);
        }
    }

    private void BuildAttributesList(EntMut left)
    {
        Node(left, out var box)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 232f))
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .PaddingV((12f, 8f, 12f, 8f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(3f);
        ArenaRetroStyle.AddSolidBorder(box, ArenaRetroPalette.SlotGoldBorder, 2f);
        {
            for (var i = 0; i < WorldPlayer.AttributeCount; i++)
                BuildAttrRow(box, i);
        }
    }

    private void BuildAttrRow(EntMut box, int index)
    {
        Node(box, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 24f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f);
        {
            Node(row)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((0f, 1f))
                .SizeV((58f, 0f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(16)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => style.ShowFocusHighlight && data.InLevelUpMode && data.SelectedAttr == index
                    ? ArenaRetroPalette.BrightGold
                    : ArenaRetroPalette.GoldText)
                .TextV(ModernCharSheetData.GetAttrName(index));

            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Mono)
                .FontSizeV(17)
                .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextColorF(() => ResolveAttrColor(data.GetAttrTone(index)))
                .TextF(() => data.GetAttrValue(index));

            AddLevelStepButton(row, "-", index, -1);
            AddLevelStepButton(row, "+", index, 1);
        }
    }

    private void AddLevelStepButton(EntMut row, string symbol, int attrIndex, int delta)
    {
        Node(row, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .IsDisabledF(() => !data.InLevelUpMode)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((24f, 22f))
            .TextV(symbol)
            .OnClickF(() => data.AdjustBonusAttr(attrIndex, delta));
        style.StoneButton(btn, attrIndex + (delta > 0 ? 1 : 0), () => false, isDanger: false);
        btn.Mutate().FontSizeV(14);
    }

    private void BuildModifiersAndVitals(EntMut left)
    {
        Node(left)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 20f))
            .FontV(style.Fonts.Mono)
            .FontSizeV(13)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.MutedGold)
            .TextF(() => data.ModLine1);

        Node(left)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 20f))
            .FontV(style.Fonts.Mono)
            .FontSizeV(13)
            .TextAlignmentV(Alignment.Left | Alignment.Vertical)
            .TextColorV(ArenaRetroPalette.MutedGold)
            .TextF(() => data.ModLine2);

        Node(left, out var vitals)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .ColorV(ArenaRetroPalette.RecessedBlack)
            .PaddingV((12f, 8f, 12f, 8f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(4f);
        ArenaRetroStyle.AddSolidBorder(vitals, ArenaRetroPalette.SlotGoldBorder, 2f);
        {
            AddVitalRow(vitals, "HEALTH", () => data.HpText, ArenaRetroPalette.HealthRed);
            AddVitalRow(vitals, "FATIGUE", () => data.FatigueText, ArenaRetroPalette.ArenaGreen);
            AddVitalRow(vitals, "SPELL PTS", () => data.SpText, ArenaRetroPalette.MagicBlue);
            AddVitalRow(vitals, "GOLD", () => data.GoldText, ArenaRetroPalette.BrightGold);
            AddVitalRow(vitals, "EXPERIENCE", () => data.XpText, ArenaRetroPalette.FocusText);
            AddVitalRow(vitals, "ENCUMBRANCE", () => data.WeightText, ArenaRetroPalette.MutedGold);
        }
    }

    private void AddVitalRow(EntMut parent, string label, Func<string> value, Vec4 valueColor)
    {
        Node(parent, out var row)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 23f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight);
        {
            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Heading)
                .FontSizeV(14)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.GoldText)
                .TextV(label);

            Node(row)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Mono)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextColorV(valueColor)
                .TextF(() => value());
        }
    }

    private static Vec4 ResolveAttrColor(int tone) =>
        tone > 0 ? ArenaRetroPalette.ArenaGreen : (tone < 0 ? ArenaRetroPalette.DangerRed : ArenaRetroPalette.FocusText);
}
