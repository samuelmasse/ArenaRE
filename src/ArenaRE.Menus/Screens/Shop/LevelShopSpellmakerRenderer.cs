namespace ArenaRE;

/// <summary>Renders Mages Guild standard spell previews (<c>BUYSPELL.IMG</c>) and the interactive <c>SPELLMKR.IMG</c> canvas.</summary>
[Level]
public class LevelShopSpellmakerRenderer(
    AppMenuHost menuHost,
    WorldSession session,
    LevelShopSpellmakerFormRenderer formRenderer)
{
    private readonly byte[] smCleanBackdrop = new byte[ClassicFramebuffer.PixelCount];
    private bool hasSmCleanBackdrop;

    /// <summary>Renders the read-only standard spell inspection screen over <c>BUYSPELL.IMG</c>.</summary>
    public void DrawSpellPreview(in ShopSpellPreviewView preview)
    {
        var framebuffer = menuHost.Screen;
        var bg = menuHost.Assets.TryGetImage("BUYSPELL.IMG") ?? menuHost.Assets.TryGetImage("SPELLMKR.IMG");

        if (bg != null)
        {
            if (bg.Palette != null)
                framebuffer.SetPalette(bg.Palette);

            framebuffer.DrawImage(bg);
        }
        else framebuffer.Clear(0);

        var font = menuHost.Ui.ArenaFont ?? menuHost.Ui.TeenyFont;

        if (font == null)
            return;

        var p = session.Player;
        framebuffer.DrawText(font, p.Identity.Name, new(45, 23), 0xA0);
        framebuffer.DrawText(font, p.Status.Gold.ToString(), new(240, 23), 0xA0);
        framebuffer.DrawText(font, (p.Identity.Level + 1).ToString(), new(46, 33), 0xA0);
        framebuffer.DrawText(font, preview.GoldPrice.ToString(), new(250, 33), 0xA0);
        framebuffer.DrawText(font, preview.SpellName, new(69, 47), 0xA0);
        framebuffer.DrawText(font, preview.ElementName, new(244, 48), 0xA0);
        framebuffer.DrawText(font, preview.TargetName, new(50, 59), 0xA0);
        framebuffer.DrawText(font, preview.CastingSpCost.ToString(), new(260, 59), 0xA0);

        var y = 82;

        for (var i = 0; i < preview.DescriptionLines.Count && y < 174; i++)
        {
            framebuffer.DrawText(font, preview.DescriptionLines[i], new(18, y), 0xA0);
            y += 10;
        }
    }

    /// <summary>Renders the interactive <c>SPELLMKR.IMG</c> canvas and any active sub-overlay.</summary>
    public void DrawFullSpellmaker(in ShopSpellmakerView sm, Vec2i cursorPos, ref ShopRenderHits hits)
    {
        var framebuffer = menuHost.Screen;
        var bg = menuHost.Assets.TryGetImage("SPELLMKR.IMG");

        if (bg != null)
        {
            if (bg.Palette != null)
                framebuffer.SetPalette(bg.Palette);

            if (sm.SubOverlay == SpellmakerSubOverlayKind.EffectForm && hasSmCleanBackdrop)
            {
                smCleanBackdrop.CopyTo(framebuffer.Pixels);

                if (sm.ActiveForm is { } formOverlay)
                    formRenderer.DrawEffectForm(sm.Engine, in formOverlay, cursorPos, ref hits.Form);

                return;
            }

            framebuffer.DrawImage(bg);
        }
        else framebuffer.Clear(0);

        var font = menuHost.Ui.ArenaFont ?? menuHost.Ui.TeenyFont;

        if (font == null)
            return;

        DrawHeaderAndEffects(framebuffer, font, in sm);

        if (sm.SubOverlay == SpellmakerSubOverlayKind.None)
        {
            framebuffer.Pixels.CopyTo(smCleanBackdrop);
            hasSmCleanBackdrop = true;
        }

        DrawSubOverlay(in sm, font, cursorPos, ref hits);
    }

    private void DrawHeaderAndEffects(ClassicFramebuffer framebuffer, ArenaFont font, in ShopSpellmakerView sm)
    {
        var p = session.Player;
        var draft = sm.Engine.Draft;
        var summary = sm.Engine.ComputeCostSummary();
        var goldPrice = summary?.GoldCreationPrice ?? 0u;
        var spCost = summary?.CastingSpCost ?? 0;

        framebuffer.DrawText(font, p.Identity.Name, new(45, 23), 0xA0);
        framebuffer.DrawText(font, p.Status.Gold.ToString(), new(240, 23), 0xA0);
        framebuffer.DrawText(font, (p.Identity.Level + 1).ToString(), new(46, 33), 0xA0);
        framebuffer.DrawText(font, goldPrice.ToString(), new(250, 33), 0xA0);

        if (!string.IsNullOrEmpty(sm.SpellNameInput))
            framebuffer.DrawText(font, sm.SpellNameInput, new(69, sm.NameDrawnAtEditY ? 48 : 47), 0xA0);

        if (sm.ShowNameCaret)
            DrawSpellNameXorCaret(framebuffer, font, sm.SpellNameInput);

        framebuffer.DrawText(font, FormatElementName(sm.Engine, draft.Element), new(244, 48), 0xA0);
        framebuffer.DrawText(font, FormatTargetName(sm.Engine, draft.TargetType), new(50, 59), 0xA0);
        framebuffer.DrawText(font, spCost.ToString(), new(260, 59), 0xA0);

        var y = 82;

        for (var slot = 0; slot < SpellmakerDraft.MaxEffectSlots; slot++)
        {
            if (draft.GetEffectId(slot) == SpellmakerDraft.EmptySlot)
                continue;

            var effTitle = sm.Engine.FormatEffectName(slot);

            if (!string.IsNullOrEmpty(effTitle) && y < 174)
            {
                framebuffer.DrawText(font, effTitle, new(18, y), 0xA0);
                y += 10;
            }

            var descLines = sm.Engine.FormatEffectDescription(slot);

            for (var l = 0; l < descLines.Count && y < 174; l++)
            {
                framebuffer.DrawText(font, descLines[l], new(18, y), 0xA0);
                y += 10;
            }
        }
    }

    private void DrawSubOverlay(in ShopSpellmakerView sm, ArenaFont font, Vec2i cursorPos, ref ShopRenderHits hits)
    {
        var ui = menuHost.Ui;
        var framebuffer = menuHost.Screen;

        switch (sm.SubOverlay)
        {
            case SpellmakerSubOverlayKind.EffectsActionMenu or SpellmakerSubOverlayKind.ClearConfirmMenu
                when sm.Picker.SubMenuOptions != null:
            {
                var isClearConfirm = sm.SubOverlay == SpellmakerSubOverlayKind.ClearConfirmMenu;
                var titleColor = isClearConfirm ? sm.ClearConfirmTextColor : (byte)0xD6;
                var itemColor = isClearConfirm ? sm.ClearConfirmTextColor : (byte)0xD8;
                hits.MenuRects = ui.DrawStackedMenu(
                    framebuffer, ui.SpellPartsTiles ?? ui.MarbleTiles, ui.ArenaFont ?? font,
                    sm.Picker.SubMenuTitle ?? string.Empty, sm.Picker.SubMenuOptions,
                    cursorPos, titleColor, itemColor, 5, ClassicFramebuffer.Height);
                break;
            }
            case SpellmakerSubOverlayKind.PickerList when sm.Picker.SubListItems != null:
                hits.ListLayout = ui.DrawListWindow(
                    framebuffer, ArenaListKind.Spellmaker, sm.Picker.SubListTitle,
                    sm.Picker.SubListItems, sm.Picker.SubListScroll, sm.Picker.SubListSelected, cursorPos);
                break;
            case SpellmakerSubOverlayKind.EffectForm when sm.ActiveForm is { } formView:
                formRenderer.DrawEffectForm(sm.Engine, in formView, cursorPos, ref hits.Form);
                break;
            case SpellmakerSubOverlayKind.MessageBox when !string.IsNullOrEmpty(sm.MessageBoxText):
                ui.DrawMessageBox(
                    framebuffer, ui.SpellPartsTiles ?? ui.MarbleTiles, ui.ArenaFont, sm.MessageBoxText,
                    0xD6, 5, true, true, 0, 0, 0, ClassicFramebuffer.Height);
                break;
        }
    }

    private static void DrawSpellNameXorCaret(ClassicFramebuffer framebuffer, ArenaFont font, string name)
    {
        var caretX = 69 + (string.IsNullOrEmpty(name) ? 0 : font.MeasureText(name));
        var caretW = font.SpaceWidth;
        var caretH = Math.Max(1, font.Height - 1);
        var pixels = framebuffer.Pixels;

        for (var row = 0; row < caretH; row++)
        {
            var py = 48 + row;

            if ((uint)py >= ClassicFramebuffer.Height)
                continue;

            var rowBase = py * ClassicFramebuffer.Width;

            for (var col = 0; col < caretW; col++)
            {
                var px = caretX + col;

                if ((uint)px < ClassicFramebuffer.Width)
                    pixels[rowBase + px] ^= 0xA0;
            }
        }
    }

    private static string FormatElementName(WorldSpellmaker engine, SpellmakerElement element)
    {
        if (!engine.IsElementRequired())
            return "None";

        var opts = engine.GetElementOptions();

        for (var i = 0; i < opts.Count; i++)
        {
            if (opts[i].Element == element)
                return opts[i].Name;
        }

        return element.ToString();
    }

    private static string FormatTargetName(WorldSpellmaker engine, SpellmakerTargetType target)
    {
        var opts = engine.GetTargetOptions();

        for (var i = 0; i < opts.Count; i++)
        {
            if (opts[i].TargetType == target)
                return opts[i].Name;
        }

        return target.ToString();
    }
}
