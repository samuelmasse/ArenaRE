namespace ArenaRE;

/// <summary>Orchestrates rendering for city shops, taverns, temples, Mages Guild, palaces, haggling, and Spellmaker.</summary>
[Level]
public class LevelShopServiceRenderer(
    AppMenuHost menuHost,
    LevelShopBackdropRenderer backdrop,
    LevelShopModalRenderer modals,
    LevelShopHaggleRenderer haggleRenderer,
    LevelShopSpellmakerRenderer spellmaker)
{
    private ShopRenderHits hits;

    /// <summary>Gets the cached hit-test layout produced by the last render pass.</summary>
    public ref readonly ShopRenderHits Hits => ref hits;

    /// <summary>Renders the clean <c>MENUSCRN.IMG</c> shop backdrop used as a dissolve target.</summary>
    public void RenderCleanBackdrop(in ShopRenderModel model, string? lingeringHaggleButtonsImg) =>
        backdrop.RenderCleanBackdrop(in model, lingeringHaggleButtonsImg);

    /// <summary>Renders the complete active shop, haggle, prompt, spell preview, or Spellmaker frame.</summary>
    public void Render(in ShopRenderModel model)
    {
        hits.Reset();

        if (model.Overlay == ShopOverlayKind.Spellmaker && model.Payloads.Spellmaker is { } sm)
        {
            spellmaker.DrawFullSpellmaker(in sm, model.CursorPos, ref hits);

            if (!model.Chrome.HideCursor)
                menuHost.Ui.DrawCursor(menuHost.Screen, ResolveSpellmakerCursorDrawPos(in model, in sm));

            return;
        }

        if (model.Overlay == ShopOverlayKind.SpellPreview && model.Payloads.SpellPreview is { } preview)
        {
            spellmaker.DrawSpellPreview(in preview);

            if (!model.Chrome.HideCursor)
                menuHost.Ui.DrawCursor(menuHost.Screen, model.CursorPos);

            return;
        }

        backdrop.DrawBanner(model.Chrome.Title);
        var suppressDialogue = LevelShopBackdropRenderer.ShouldSuppressBaseDialogue(in model);
        backdrop.DrawMenuScreenBase(suppressDialogue ? string.Empty : model.Chrome.Dialogue, model.Chrome.ShowGoldLeft);
        backdrop.DrawLingeringButtons(model.Payloads.LingeringButtonsImg);
        DrawForegroundOverlay(in model);

        if (!model.Chrome.HideCursor)
            menuHost.Ui.DrawCursor(menuHost.Screen, ResolveCursorDrawPos(in model));
    }

    /// <summary>Resolves the classic cursor draw position, clamping to active stacked menu bounds when required.</summary>
    public Vec2i ResolveCursorDrawPos(in ShopRenderModel model)
    {
        if (menuHost.IsModernUiActive)
            return model.CursorPos;

        if (model.Overlay == ShopOverlayKind.None && hits.MenuRects.Length > 0)
        {
            return ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                model.CursorPos, model.StackedMenuOpenCursor, hits.MenuRects[0], hits.MenuRects[^1]);
        }

        var isStackedQuestYn = model.Overlay == ShopOverlayKind.YesNo && model.Payloads.YesNo is { IsStackedPrompt: true };
        var hasYnRects = hits.Modals.YesRect.Size.X > 0 && hits.Modals.NoRect.Size.X > 0;

        if (isStackedQuestYn && hasYnRects && model.Payloads.YesNo is { } stackedYn)
        {
            return ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                model.CursorPos, stackedYn.OpenedCursorPos, hits.Modals.YesRect, hits.Modals.NoRect);
        }

        return model.CursorPos;
    }

    private Vec2i ResolveSpellmakerCursorDrawPos(in ShopRenderModel model, in ShopSpellmakerView sm)
    {
        var isActionMenu = !menuHost.IsModernUiActive
            && sm.SubOverlay is SpellmakerSubOverlayKind.EffectsActionMenu or SpellmakerSubOverlayKind.ClearConfirmMenu;

        if (isActionMenu && hits.MenuRects.Length > 0)
        {
            return ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                model.CursorPos, model.StackedMenuOpenCursor, hits.MenuRects[0], hits.MenuRects[^1]);
        }

        return model.CursorPos;
    }

    private void DrawForegroundOverlay(in ShopRenderModel model)
    {
        var ui = menuHost.Ui;
        var framebuffer = menuHost.Screen;

        switch (model.Overlay)
        {
            case ShopOverlayKind.List when model.Payloads.List.Items != null:
                DrawListOverlay(in model);
                break;
            case ShopOverlayKind.Haggle when model.Payloads.Haggle is { } haggle:
                haggleRenderer.DrawHaggleModal(in haggle, model.CursorPos, ref hits.Haggle);
                break;
            case ShopOverlayKind.NumericInput when model.Payloads.NumericInput is { } num:
                modals.DrawNumericInputModal(in num, model.CursorPos, ref hits.Modals);
                break;
            case ShopOverlayKind.YesNo when model.Payloads.YesNo is { } yn:
                modals.DrawYesNoModal(in yn, model.CursorPos, ref hits.Modals);
                break;
            case ShopOverlayKind.MessageBox when model.Payloads.MessageBox is { } msgBox && !string.IsNullOrEmpty(msgBox.Text):
                ui.DrawMessageBox(
                    framebuffer, ui.MarbleTiles, msgBox.UseFontA ? ui.FontA : ui.ArenaFont, msgBox.Text,
                    msgBox.Color, 5, true, true, 0, 0, 0, ClassicFramebuffer.Height, true);
                break;
            case ShopOverlayKind.StripMessage when model.Payloads.MessageBox is { } stripBox && !string.IsNullOrEmpty(stripBox.Text):
                modals.DrawStripMessage(stripBox.Text, stripBox.StripTextX);
                break;
            default:
                var menuTitle = string.IsNullOrWhiteSpace(model.Chrome.MenuTitle) ? "MENU OPTIONS" : model.Chrome.MenuTitle;
                hits.MenuRects = ui.DrawStackedMenu(
                    framebuffer, ui.MarbleTiles, ui.FontA, menuTitle,
                    model.Chrome.MenuOptions, model.CursorPos, 0x60, 0xC0, 5, ClassicFramebuffer.Height);
                break;
        }
    }

    private void DrawListOverlay(in ShopRenderModel model)
    {
        var ui = menuHost.Ui;
        var list = model.Payloads.List;
        var titledFont = list.Kind == ArenaListKind.TitledPopup
            && model.Chrome.Kind != ArenaShopKind.Tavern
            ? ui.ArenaFont
            : null;
        var isStoreTeenPop = model.Chrome.Kind == ArenaShopKind.EquipmentStore && list.Title != "REPAIR TERMS";
        var useTeenyNewPop = list.Kind == ArenaListKind.NewPopList && (model.Chrome.Kind == ArenaShopKind.MagesGuild || isStoreTeenPop);
        var listFontOverride = titledFont ?? (useTeenyNewPop ? ui.TeenyFont : null);
        hits.ListLayout = ui.DrawListWindow(
            menuHost.Screen,
            list.Kind,
            list.Title,
            list.Items!,
            list.Scroll,
            list.Selected,
            model.CursorPos,
            fontOverride: listFontOverride,
            titleFontOverride: titledFont);
    }
}
