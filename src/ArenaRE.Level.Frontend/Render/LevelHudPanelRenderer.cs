namespace ArenaRE;

/// <summary>Renders the bottom classic HUD panel, vitals bars, character portrait, status backdrop, and cursor.</summary>
[Level]
public class LevelHudPanelRenderer(
    AppAssetCache assets,
    AppUiToolkit ui,
    AppPaperdollRenderer paperdoll,
    WorldSession session,
    LevelTextureBank textures,
    LevelHudState state)
{
    /// <summary>Draws the bottom HUD panel, HP/Fatigue/SP bars, portrait, and character name.</summary>
    public void DrawHudPanelAndBars(ClassicFramebuffer framebuffer)
    {
        DrawHudPanel(framebuffer);
        DrawStatusBars(framebuffer);
        DrawPortraitAndName(framebuffer);
    }

    /// <summary>Draws the classic directional viewport arrow or sword mouse cursor onto <paramref name="framebuffer"/>.</summary>
    public void DrawCursorOverlay(ClassicFramebuffer framebuffer, Vec2i cursorPos, int viewportCursorRegion)
    {
        if (viewportCursorRegion >= 0)
        {
            var arrows = assets.TryGetCif("ARROWS.CIF");

            if (arrows != null && (uint)viewportCursorRegion < (uint)arrows.Frames.Count)
            {
                var frame = arrows.Frames[viewportCursorRegion];
                var clipH = Math.Min(frame.Size.Y, LevelClassicHudRenderer.HudTopY - 1 - cursorPos.Y);

                if (clipH > 0)
                    framebuffer.DrawBufferAt(frame.Pixels, new(frame.Size.X, clipH), cursorPos, true);

                return;
            }
        }

        ui.DrawCursor(framebuffer, cursorPos);
    }

    private void DrawHudPanel(ClassicFramebuffer framebuffer)
    {
        if (textures.HudPanel != null)
            framebuffer.DrawImageAt(textures.HudPanel, new(0, LevelClassicHudRenderer.HudTopY), false);
        else
        {
            var rect = new Box2i(
                new(0, LevelClassicHudRenderer.HudTopY),
                new(ClassicFramebuffer.Width, ClassicFramebuffer.Height));
            framebuffer.FillRect(rect, 16);
        }

        if (!session.Player.Identity.CanCastSpells && textures.NoSpellPatch != null)
            framebuffer.DrawImageAt(textures.NoSpellPatch, new(91, 177), false);
    }

    /// <summary>Draws the vertical HP, Fatigue, and Spell Points status bars onto <paramref name="framebuffer"/>.</summary>
    public void DrawStatusBars(ClassicFramebuffer framebuffer)
    {
        var p = session.Player;
        LevelHudPortraitRules.DrawVerticalBar(framebuffer, 57, p.Vitals.Hp, p.Vitals.MaxHp, 0x1A);
        LevelHudPortraitRules.DrawVerticalBar(framebuffer, 67, p.Vitals.Fatigue, Math.Max(1, p.Vitals.Derived.Tiers.MaxFatigue), 0x9F);
        LevelHudPortraitRules.DrawVerticalBar(framebuffer, 77, p.Vitals.Sp, p.Vitals.MaxSp, 0x3E);
    }

    /// <summary>
    /// Copies the three vertical HUD status bar columns from <paramref name="sourcePixels"/> onto <paramref name="framebuffer"/>.
    /// </summary>
    public void CopyStatusBarsFrom(ClassicFramebuffer framebuffer, ReadOnlySpan<byte> sourcePixels)
    {
        if (sourcePixels.Length < ClassicFramebuffer.PixelCount)
        {
            DrawStatusBars(framebuffer);
            return;
        }

        CopyStatusBarColumns(sourcePixels, framebuffer.Pixels);
    }

    /// <summary>
    /// Copies only the three vertical HUD status bar columns (HP, Fatigue, SP) between classic pixel buffers.
    /// </summary>
    public static void CopyStatusBarColumns(ReadOnlySpan<byte> sourcePixels, Span<byte> destinationPixels)
    {
        if (sourcePixels.Length < ClassicFramebuffer.PixelCount || destinationPixels.Length < ClassicFramebuffer.PixelCount)
            return;

        for (var y = 168; y < 194; y++)
        {
            var rowBase = y * ClassicFramebuffer.Width;
            sourcePixels.Slice(rowBase + 57, 4).CopyTo(destinationPixels.Slice(rowBase + 57, 4));
            sourcePixels.Slice(rowBase + 67, 4).CopyTo(destinationPixels.Slice(rowBase + 67, 4));
            sourcePixels.Slice(rowBase + 77, 4).CopyTo(destinationPixels.Slice(rowBase + 77, 4));
        }
    }

    private void DrawPortraitAndName(ClassicFramebuffer framebuffer)
    {
        var p = session.Player;
        DrawStatusConditionPortraitBackdrop(framebuffer, p);
        paperdoll.DrawHudPortrait(framebuffer, p.Identity.RaceIndex, p.Identity.IsFemale, p.Identity.FaceIndex, 0);

        if (ui.TeenyFont != null)
            framebuffer.DrawText(ui.TeenyFont, p.Identity.FirstName, new(17, 154), 0xF0);
    }

    private void DrawStatusConditionPortraitBackdrop(ClassicFramebuffer framebuffer, WorldPlayer player)
    {
        ref var display = ref state.Display;
        HudPortraitStatus status;

        if (!display.LastDrawnPortraitStatus.HasValue || player.Hud.HudPortraitDirty)
        {
            status = LevelHudPortraitRules.ResolvePortraitStatus(player);

            if (display.FreezePortraitRecovery
                && display.LastDrawnPortraitStatus == HudPortraitStatus.LowHp
                && status == HudPortraitStatus.Normal)
            {
                status = HudPortraitStatus.LowHp;
            }

            display.LastDrawnPortraitStatus = status;
            player.Hud.HudPortraitDirty = false;
        }
        else status = display.LastDrawnPortraitStatus.Value;

        var statusCif = assets.TryGetCif("STATUS.CIF");

        if (statusCif == null || statusCif.Frames.Count == 0)
            return;

        var frameIdx = Math.Clamp(LevelHudPortraitRules.ResolveStatusCifFrameIndex(status), 0, statusCif.Frames.Count - 1);
        var frame = statusCif.Frames[frameIdx];
        var drawPos = frame.Offset.X > 0 || frame.Offset.Y > 0 ? frame.Offset : new Vec2i(14, 166);
        framebuffer.DrawCifFrame(statusCif, frameIdx, drawPos, true);
    }
}
