namespace ArenaRE;

/// <summary>Renders the full 2-page Character Sheet including layered paperdoll, 7-location AC numbers, pages, and modals.</summary>
[Level]
public class LevelCharSheetRenderer(
    AppArenaContent content,
    AppPaperdollRenderer paperdoll,
    AppMenuHost host,
    WorldSession session,
    LevelCharSheetPage1Renderer page1,
    LevelCharSheetPage2Renderer page2)
{
    private Box2i[] lastConfirmRects = [];

    /// <summary>Gets the screen rectangles of the most recently drawn Yes/No confirmation menu options.</summary>
    public Box2i[] LastConfirmRects => lastConfirmRects;

    /// <summary>Renders the full 320x200 Character Sheet page for <paramref name="ctx"/>.</summary>
    public void Render(in CharSheetRenderContext ctx)
    {
        lastConfirmRects = [];
        var screen = host.Screen;

        if (ctx.Page.BackdropPanelOnly)
        {
            RenderBackdropPanelOnly(screen);
            return;
        }

        if (host.Overlay.IsModernUiOwningScreen)
        {
            CaptureCharStatArmorWindow();
            DrawPaperdoll(screen, showArmorNumbers: true);
            return;
        }

        if (ctx.Page.Page == 0 && (ctx.Bonus.InLevelUpMode || ctx.Bonus.BonusPoints > 0))
            CaptureCharStatArmorWindow();

        DrawPaperdoll(screen, ctx.Page.Page == 1);

        if (ctx.Page.Page == 0)
            page1.Draw(in ctx);
        else page2.Draw(in ctx);

        DrawOverlays(screen, ctx.Page.CursorPos, ctx.Overlays);

        if (ctx.Page.DrawCursor)
            host.Ui.DrawCursor(screen, ctx.Page.CursorPos);
    }

    /// <summary>Renders minimal level-up text, overlays, and cursor onto an already cleared framebuffer.</summary>
    public void RenderMinimalLevelUpText(in CharSheetRenderContext ctx, bool drawStatsText)
    {
        lastConfirmRects = [];
        var screen = host.Screen;

        if (drawStatsText)
            page1.DrawTextOnly(in ctx);

        DrawOverlays(screen, ctx.Page.CursorPos, ctx.Overlays);

        if (ctx.Page.DrawCursor)
            host.Ui.DrawCursor(screen, ctx.Page.CursorPos);
    }

    private void RenderBackdropPanelOnly(ClassicFramebuffer screen)
    {
        var pal = host.Assets.TryGetPalette("CHARSHT.COL") ?? host.Assets.WorldPalette;

        if (pal != null)
            screen.SetPalette(pal);

        screen.Clear(0);
        var statImg = host.Assets.TryGetImage("CHARSTAT.IMG");

        if (statImg != null)
        {
            screen.DrawImage(statImg);
            session.State.Carryover.Render.CaptureScratchArmorWindow(
                statImg.Pixels, WorldRenderCarryover.ScratchArmorBaseOffset);
        }

        var bonusImg = host.Assets.TryGetImage("BONUS.IMG");

        if (bonusImg != null)
            screen.DrawImage(bonusImg);
    }

    private void CaptureCharStatArmorWindow()
    {
        if (host.Assets.TryGetImage("CHARSTAT.IMG") is { } statImg)
            session.State.Carryover.Render.CaptureScratchArmorWindow(
                statImg.Pixels, WorldRenderCarryover.ScratchArmorBaseOffset);
    }

    private void DrawPaperdoll(ClassicFramebuffer screen, bool showArmorNumbers)
    {
        var p = session.Player;
        var cls = content.Catalog.Characters.Classes[p.Identity.ClassIndex];
        var itemTables = content.IsLoaded ? content.Catalog.Tables.Items : (ItemTables?)null;
        Span<PaperdollEquipEntry> equipped = stackalloc PaperdollEquipEntry[WorldPlayer.InventorySlotCount];
        var eqCount = CollectEquipped(p.Pack.Inventory, itemTables, equipped);
        Span<int> armorClasses = stackalloc int[WorldPlayer.HitLocationCount];

        for (var loc = 0; loc < WorldPlayer.HitLocationCount; loc++)
            armorClasses[loc] = p.ComputeArmorClassAt(loc);

        paperdoll.DrawPaperdoll(
            screen,
            p.Identity.RaceIndex,
            p.Identity.IsFemale,
            cls.CanCastMagic,
            p.Identity.FaceIndex,
            equipped[..eqCount],
            showArmorNumbers,
            armorClasses,
            host.Ui.ArenaFont);

        if (paperdoll.TryGetShirtImage(p.Identity.IsFemale, cls.CanCastMagic) is { } shirt)
            session.State.Carryover.Render.WriteScratchTierWindowFromImage(shirt.Pixels, WorldRenderCarryover.PaperdollShirtTierOffset);
    }

    private void DrawOverlays(ClassicFramebuffer screen, Vec2i cursorPos, in CharSheetOverlayView overlays)
    {
        if (!string.IsNullOrEmpty(overlays.ConfirmPrompt) && overlays.ConfirmOptions is { Count: > 0 })
        {
            var font = overlays.ConfirmPrompt.Length > 0x37 ? (host.Ui.TeenyFont ?? host.Ui.ArenaFont) : host.Ui.ArenaFont;
            lastConfirmRects = host.Ui.DrawStackedMenu(
                screen,
                host.Ui.Marble2Tiles ?? host.Ui.MarbleTiles,
                font,
                overlays.ConfirmPrompt,
                overlays.ConfirmOptions,
                cursorPos,
                CharSheetLayout.SheetTextBright,
                CharSheetLayout.ItemEquippedColor,
                6,
                200);
            return;
        }

        if (!string.IsNullOrEmpty(overlays.ModalMessage))
        {
            var lineCount = CountLines(overlays.ModalMessage);
            var font = lineCount > 5 ? (host.Ui.TeenyFont ?? host.Ui.ArenaFont) : (host.Ui.ArenaFont ?? host.Ui.TeenyFont);
            host.Ui.DrawMessageBox(
                screen,
                host.Ui.Marble2Tiles ?? host.Ui.MarbleTiles,
                font,
                overlays.ModalMessage,
                CharSheetLayout.SheetTextBright,
                6,
                true,
                true,
                0,
                0,
                168,
                196);
        }
    }

    private static int CollectEquipped(ReadOnlySpan<InventoryItem> inv, ItemTables? itemTables, Span<PaperdollEquipEntry> dst)
    {
        var count = 0;

        for (var i = 0; i < inv.Length && count < dst.Length; i++)
        {
            var item = inv[i];

            if (!item.IsOccupied || !item.IsEquipped)
                continue;

            var cat = item.DosCategory;

            if (cat is InventoryItem.DosCategoryWeapon or InventoryItem.DosCategoryArmor or InventoryItem.DosCategoryAccessory)
            {
                var baseType = itemTables.HasValue ? item.ResolveBaseType(itemTables.Value) : item.ResolveBaseType();
                var sub = baseType >= 0 ? (byte)(baseType & 0xFF) : item.SubType;
                dst[count++] = new(
                    cat == InventoryItem.DosCategoryWeapon,
                    sub,
                    item.Enchant.Material,
                    item.ArmorKind,
                    item.IsEnchanted,
                    cat == InventoryItem.DosCategoryAccessory,
                    item.RawType);
            }
        }

        return count;
    }

    private static int CountLines(string text)
    {
        var count = 1;

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is '\r' or '\n')
            {
                count++;

                if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
            }
        }

        return count;
    }
}
