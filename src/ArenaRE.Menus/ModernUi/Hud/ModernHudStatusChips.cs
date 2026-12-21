namespace ArenaRE;

/// <summary>
/// Builds the dynamic active-only retro-2D status/toggle chip strip docked directly above the
/// bottom-right portrait plaque (weapon drawn, pilfer armed, targeted spell/wall charges, active buffs).
/// </summary>
public static class ModernHudStatusChips
{
    /// <summary>Mounts the right-aligned active-state chip strip under <paramref name="parent"/>.</summary>
    public static void Build(EntMut parent, ArenaRetroStyle style, ModernHudData data)
    {
        Node(parent, out var strip)
            .IsFloatingV(true)
            .IsDisabledF(() => !data.HasAnyStateChip)
            .AlignmentV(Alignment.Bottom | Alignment.Right)
            .OffsetV((-18f, -178f))
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(6f);
        {
            AddTextChip(strip, style, () => data.BuffLabel.Length > 0, () => data.BuffLabel, ArenaRetroPalette.MagicBlue);
            AddIconTextChip(
                strip,
                style,
                data,
                () => data.SpellModeLabel.Length > 0,
                4,
                () => data.SpellModeLabel,
                ArenaRetroPalette.MagicBlue,
                ArenaRetroPalette.FocusGoldLight);
            AddIconTextChip(
                strip,
                style,
                data,
                () => data.IsPilferingArmed,
                2,
                () => data.PilferChipLabel,
                ArenaRetroPalette.BrightGold,
                ArenaRetroPalette.FocusGoldLight);
            AddIconOnlyChip(strip, style, data, () => data.IsWeaponDrawn, 0, ArenaRetroPalette.SlotGoldBorder);
        }
    }

    private static void AddIconOnlyChip(
        EntMut strip,
        ArenaRetroStyle style,
        ModernHudData data,
        Func<bool> visible,
        int iconIdx,
        Vec4 borderColor)
    {
        Node(strip, out var chip)
            .IsDisabledF(() => !visible())
            .SizeRelativeV(Vec2.Zero)
            .SizeV((40f, 36f))
            .PaddingV((5f, 4f, 5f, 4f));
        style.GranitePanel(chip, addRivets: false);
        ArenaRetroStyle.AddSolidBorder(chip, borderColor, 2f);
        {
            Node(chip)
                .SizeRelativeV((1f, 1f))
                .TextureF(() => style.Sprites.GetHudButton(iconIdx, data.CanCastSpells));
        }
    }

    private static void AddIconTextChip(
        EntMut strip,
        ArenaRetroStyle style,
        ModernHudData data,
        Func<bool> visible,
        int iconIdx,
        Func<string> label,
        Vec4 textColor,
        Vec4 borderColor)
    {
        Node(strip, out var chip)
            .IsDisabledF(() => !visible())
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((6f, 4f, 10f, 4f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSpacingV(7f);
        style.GranitePanel(chip, addRivets: false);
        ArenaRetroStyle.AddSolidBorder(chip, borderColor, 2f);
        {
            Node(chip)
                .AlignmentV(Alignment.Vertical)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((28f, 26f))
                .TextureF(() => style.Sprites.GetHudButton(iconIdx, data.CanCastSpells));

            Node(chip)
                .AlignmentV(Alignment.Vertical)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(13)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(textColor)
                .TextShadowOffsetV((1f, 1f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => label());
        }
    }

    private static void AddTextChip(
        EntMut strip,
        ArenaRetroStyle style,
        Func<bool> visible,
        Func<string> label,
        Vec4 textColor)
    {
        Node(strip, out var chip)
            .IsDisabledF(() => !visible())
            .SizeRelativeV(Vec2.Zero)
            .SizeInnerSumRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .PaddingV((10f, 4f, 10f, 4f));
        style.MarbleSlab(chip);
        ArenaRetroStyle.AddSolidBorder(chip, ArenaRetroPalette.SlotGoldBorder, 2f);
        {
            Node(chip)
                .AlignmentV(Alignment.Vertical)
                .SizeRelativeV(Vec2.Zero)
                .SizeTextRelativeV((1f, 0f))
                .SizeV((0f, 22f))
                .FontV(style.Fonts.Heading)
                .FontSizeV(13)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(textColor)
                .TextShadowOffsetV((1f, 1f))
                .TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => label());
        }
    }
}
