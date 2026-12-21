namespace ArenaRE;

/// <summary>Pure portrait status priority, gauntlet lookup, vitals bar, and viewport-clipped blitting rules.</summary>
public static class LevelHudPortraitRules
{
    private const int BarBottomY = 194;
    private const int BarMaxHeight = 26;
    private const int BarWidth = 4;

    /// <summary>Resolves the highest-priority portrait overlay condition for <paramref name="player"/>.</summary>
    public static HudPortraitStatus ResolvePortraitStatus(WorldPlayer player)
    {
        var flags = player.Status.StatusFlags;

        if (player.IsDead || player.Vitals.Hp <= 0 || (flags & WorldPlayer.StatusFlagDead) != 0)
            return HudPortraitStatus.Dead;

        if ((flags & WorldPlayer.StatusFlagParalyzed) != 0)
            return HudPortraitStatus.Paralyzed;

        if ((flags & WorldPlayer.StatusFlagDiseased) != 0 || player.Status.ActiveDiseaseId >= 0)
            return HudPortraitStatus.Diseased;

        if ((flags & WorldPlayer.StatusFlagPoisoned) != 0)
            return HudPortraitStatus.Poisoned;

        if ((flags & WorldPlayer.StatusFlagDrunk) != 0)
            return HudPortraitStatus.Drunk;

        if (player.Vitals.MaxHp > 0 && player.Vitals.Hp <= player.Vitals.MaxHp / 10)
            return HudPortraitStatus.LowHp;

        if (HasActiveSpellForPortrait(player))
            return HudPortraitStatus.ActiveSpell;

        return HudPortraitStatus.Normal;
    }

    /// <summary>Maps <paramref name="status"/> to its classic <c>STATUS.CIF</c> frame index (0..4).</summary>
    public static int ResolveStatusCifFrameIndex(HudPortraitStatus status) => status switch
    {
        HudPortraitStatus.Dead => 3,
        HudPortraitStatus.Paralyzed => 4,
        HudPortraitStatus.Diseased => 1,
        HudPortraitStatus.Poisoned => 2,
        HudPortraitStatus.Drunk => 2,
        HudPortraitStatus.LowHp => 3,
        HudPortraitStatus.ActiveSpell => 4,
        _ => 0,
    };

    /// <summary>Returns equipped gauntlet armor kind (0=Plate, 1=Chain, 2=Leather), or -1 if bare-handed.</summary>
    public static int GetEquippedGauntletKind(WorldPlayer player)
    {
        var inv = player.Pack.Inventory;

        for (var i = 0; i < inv.Length; i++)
        {
            var item = inv[i];

            if (item.IsOccupied
                && item.IsEquipped
                && item.DosCategory == InventoryItem.DosCategoryArmor
                && item.ResolveBaseType() == 1)
            {
                return Math.Clamp((int)item.ArmorKind, 0, 2);
            }
        }

        return -1;
    }

    /// <summary>Draws a vertical HUD vitals bar (HP, Fatigue, or Spell Points) onto <paramref name="framebuffer"/>.</summary>
    public static void DrawVerticalBar(ClassicFramebuffer framebuffer, int x, int value, int max, byte color)
    {
        var clamped = Math.Clamp(value, 0, Math.Max(0, max));
        var filledRows = 0;

        if (max > 0)
        {
            var scaledRatio = ((uint)clamped << 8) / (uint)max;
            filledRows = (int)((scaledRatio * (uint)BarMaxHeight) >> 8);
        }

        var emptyRows = BarMaxHeight - filledRows;
        var topY = BarBottomY - BarMaxHeight;

        if (emptyRows > 0)
            framebuffer.FillRect(new(new(x, topY), new(x + BarWidth, topY + emptyRows)), 0x00);

        if (filledRows > 0)
            framebuffer.FillRect(new(new(x, topY + emptyRows), new(x + BarWidth, BarBottomY)), color);
    }

    /// <summary>Blits a transparent sprite clipped strictly above <see cref="LevelClassicHudRenderer.HudTopY"/>.</summary>
    public static void BlitViewportClipped(
        ClassicFramebuffer framebuffer,
        ReadOnlySpan<byte> src,
        Vec2i size,
        Vec2i position,
        bool mirrorX)
    {
        if (size.X <= 0 || size.Y <= 0)
            return;

        var startX = Math.Max(0, position.X);
        var startY = Math.Max(0, position.Y);
        var endX = Math.Min(ClassicFramebuffer.Width, position.X + size.X);
        var endY = Math.Min(LevelClassicHudRenderer.HudTopY, position.Y + size.Y);

        if (startX >= endX || startY >= endY)
            return;

        var dst = framebuffer.Pixels;

        for (var y = startY; y < endY; y++)
        {
            var srcRow = (y - position.Y) * size.X;
            var dstRow = y * ClassicFramebuffer.Width;

            if (!mirrorX)
            {
                for (var x = startX; x < endX; x++)
                {
                    var px = src[srcRow + (x - position.X)];

                    if (px != 0)
                        dst[dstRow + x] = px;
                }
            }
            else
            {
                var maxCol = size.X - 1;

                for (var x = startX; x < endX; x++)
                {
                    var px = src[srcRow + (maxCol - (x - position.X))];

                    if (px != 0)
                        dst[dstRow + x] = px;
                }
            }
        }
    }

    /// <summary>Substitutes a single <c>%d</c> placeholder in <paramref name="fmt"/> with <paramref name="value"/>.</summary>
    public static string FormatCountString(string fmt, int value)
    {
        var idx = fmt.IndexOf("%d", StringComparison.Ordinal);
        return idx >= 0 ? $"{fmt[..idx]}{value}{fmt[(idx + 2)..]}" : fmt;
    }

    private static bool HasActiveSpellForPortrait(WorldPlayer player)
    {
        if (player.Status.TimedSpellFlags != 0 || player.Vitals.MagicShield > 0)
            return true;

        var suppressMask = WorldPlayer.StatusFlagDiseased | WorldPlayer.StatusFlagPoisoned | WorldPlayer.StatusFlagDrunk;

        if ((player.Status.StatusFlags & suppressMask) != 0)
            return false;

        var slots = player.Attributes.ActiveEffects;

        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i].Identity.IsActive
                && slots[i].Identity.Phase != ActiveEffectSlot.FreeSentinel
                && (slots[i].Target.Offset == ActiveEffectSlot.PlayerTargetOffset
                    || slots[i].Target.Segment == ActiveEffectSlot.PlayerTargetSegment))
            {
                return true;
            }
        }

        return false;
    }
}
