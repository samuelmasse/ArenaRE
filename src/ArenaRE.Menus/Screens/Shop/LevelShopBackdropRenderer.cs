namespace ArenaRE;

/// <summary>Renders the classic building banner, <c>MENUSCRN.IMG</c> bottom panel, and clean dissolve backdrops.</summary>
[Level]
public class LevelShopBackdropRenderer(AppMenuHost menuHost, WorldSession session)
{
    /// <summary>Top Y row of the opaque <c>MENUSCRN.IMG</c> building-service bottom panel.</summary>
    public const int MenuScreenTopY = 123;

    private const int BannerFallbackWidth = 280;

    /// <summary>Renders the clean <c>MENUSCRN.IMG</c> shop backdrop without foreground menus or cursor.</summary>
    public void RenderCleanBackdrop(in ShopRenderModel model, string? lingeringHaggleButtonsImg)
    {
        DrawBanner(model.Chrome.Title);
        var suppressBaseDialogue = ShouldSuppressBaseDialogue(in model);
        DrawMenuScreenBase(suppressBaseDialogue ? string.Empty : model.Chrome.Dialogue, model.Chrome.ShowGoldLeft);
        DrawLingeringButtons(lingeringHaggleButtonsImg);
    }

    /// <summary>Tests whether the active overlay or shop kind hides base status text inside <c>MENUSCRN.IMG</c>.</summary>
    public static bool ShouldSuppressBaseDialogue(in ShopRenderModel model) =>
        model.Chrome.Kind is ArenaShopKind.EquipmentStore or ArenaShopKind.MagesGuild
        || model.Overlay is ShopOverlayKind.Haggle or ShopOverlayKind.StripMessage
        || (model.Overlay == ShopOverlayKind.NumericInput && model.Payloads.NumericInput is { IsDosMenuScrnPrompt: true })
        || (model.Overlay == ShopOverlayKind.YesNo && model.Payloads.YesNo is { IsMenuScrnStrip: true });

    /// <summary>Draws the top wooden building sign banner centered on the classic screen.</summary>
    public void DrawBanner(string title)
    {
        var assets = menuHost.Assets;
        var ui = menuHost.Ui;
        var framebuffer = menuHost.Screen;
        var lft = assets.TryGetImage("MENU_LFT.IMG");
        var ctr = assets.TryGetImage("MENU_CTR.IMG");
        var rt = assets.TryGetImage("MENU_RT.IMG");
        var font = ui.FontC;
        var origW = font != null ? font.MeasureText(title) : title.Length * 7;
        var useSmall = font == null || origW > BannerFallbackWidth;

        if (useSmall)
            font = ui.ArenaFont ?? ui.FontA;

        var measuredW = font != null ? font.MeasureText(title) : origW;

        if (lft != null && ctr != null && rt != null)
        {
            var tileCount = (measuredW + 15) >> 4;
            var span = tileCount * 16;
            var left = 160 - (span >> 1);

            for (var i = 0; i < tileCount; i++)
                framebuffer.DrawImageAt(ctr, new(left + i * 16, 0), true);

            framebuffer.DrawImageAt(lft, new(left - 5, 0), true);
            framebuffer.DrawImageAt(rt, new(160 + (span >> 1), 0), true);
        }

        if (font != null)
            framebuffer.DrawTextCentered(font, title, 160, useSmall ? 4 : 3, 0x70);
    }

    /// <summary>Draws the bottom <c>MENUSCRN.IMG</c> panel with either gold balance or wrapped dialogue lines.</summary>
    public void DrawMenuScreenBase(string dialogue, bool showGoldLeft)
    {
        var framebuffer = menuHost.Screen;
        var ui = menuHost.Ui;
        var panel = menuHost.Assets.TryGetImage("MENUSCRN.IMG");

        if (panel != null)
            framebuffer.DrawImageAt(panel, new(0, 123), false);
        else ui.DrawNineSliceBox(framebuffer, ui.MarbleTiles, 0, 123, 320, 77);

        if (showGoldLeft && ui.FontA != null)
        {
            framebuffer.DrawTextCentered(ui.FontA, $"Gold left :  {session.Player.Status.Gold}", 160, 156, 0x41);
            return;
        }

        var font = ui.TeenyFont ?? ui.ArenaFont;

        if (font == null || string.IsNullOrWhiteSpace(dialogue))
            return;

        var lines = ClassicFramebuffer.WrapText(font, dialogue, 260);
        var maxLines = Math.Min(3, lines.Count);

        for (var i = 0; i < maxLines; i++)
            framebuffer.DrawText(font, lines[i], new(32, 145 + i * 9), 0xC0);
    }

    /// <summary>Draws lingering classic <c>YESNO.IMG</c> or <c>NEGOTBUT.IMG</c> buttons on <c>MENUSCRN.IMG</c>.</summary>
    public void DrawLingeringButtons(string? lingeringHaggleButtonsImg)
    {
        if (string.IsNullOrEmpty(lingeringHaggleButtonsImg))
            return;

        var assets = menuHost.Assets;
        var framebuffer = menuHost.Screen;

        if (lingeringHaggleButtonsImg == "YESNO+NEGOTBUT")
        {
            var yesNo = assets.TryGetImage("YESNO.IMG");

            if (yesNo != null)
                framebuffer.DrawImageAt(yesNo, new(89, 127), true);

            var negot = assets.TryGetImage("NEGOTBUT.IMG");

            if (negot != null)
                framebuffer.DrawImageAt(negot, new(89, 127), true);

            return;
        }

        var btnPic = assets.TryGetImage(lingeringHaggleButtonsImg);

        if (btnPic != null)
            framebuffer.DrawImageAt(btnPic, new(89, 127), true);
    }
}
