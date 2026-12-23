namespace ArenaRE;

/// <summary>Renders the 17 interactive classic Spellmaker parameter forms and computes their control hitboxes.</summary>
[Level]
public class LevelShopSpellmakerFormRenderer(AppMenuHost menuHost, LevelShopModalRenderer modals)
{
    private const int CostRestoreWidth = 26;
    private const int CostRestoreHeight = 12;

    private string? lastCostFormName;
    private int lastCostSlotIndex = -1;
    private readonly List<string> previousCostTexts = [];

    /// <summary>Renders an active Spellmaker parameter form centered on screen and writes its control hitboxes.</summary>
    public void DrawEffectForm(
        WorldSpellmaker engine,
        in ShopSpellmakerFormView formView,
        Vec2i cursorPos,
        ref ShopFormHits hits)
    {
        var framebuffer = menuHost.Screen;
        var ui = menuHost.Ui;
        var form = formView.Form;

        if (!string.Equals(lastCostFormName, form.FormPictureName, StringComparison.Ordinal)
            || lastCostSlotIndex != formView.SlotIndex)
        {
            lastCostFormName = form.FormPictureName;
            lastCostSlotIndex = formView.SlotIndex;
            previousCostTexts.Clear();
        }

        var img = !string.IsNullOrWhiteSpace(form.FormPictureName)
            ? menuHost.Assets.TryGetImage(form.FormPictureName)
            : null;
        var imgW = img != null ? img.Size.X : 220;
        var imgH = img != null ? img.Size.Y : Math.Clamp(64 + form.Controls.Count * 18, 96, 176);
        var fx = 160 - (imgW >> 1);
        var fy = 100 - (imgH >> 1);
        hits.Origin = new(fx, fy);

        if (img != null)
            framebuffer.DrawImageAt(img, hits.Origin, true);
        else ui.DrawNineSliceBox(framebuffer, ui.SpellPartsTiles ?? ui.MarbleTiles, fx, fy, imgW, imgH);

        var font = ui.ArenaFont ?? ui.TeenyFont;

        if (font != null)
            framebuffer.DrawTextCentered(font, formView.EffectTitle, fx + (imgW >> 1), fy + 10, 0xFF);

        hits.ControlRects = DrawControls(framebuffer, font, engine, in formView, img == null, fx, fy);

        if (font != null)
        {
            var costX = formView.CostRelativePos.X > 0 ? fx + formView.CostRelativePos.X : fx + imgW - 44;
            var costY = formView.CostRelativePos.Y > 0 ? fy + formView.CostRelativePos.Y : fy + imgH - 22;
            var costText = formView.DisplayedSlotCost.ToString();
            DrawCostWithClassicRestoreStrip(framebuffer, img, font, fx, fy, costX, costY, costText);
        }

        DrawDoneButton(in formView, cursorPos, fx, fy, imgW, imgH, ref hits);
    }

    private void DrawCostWithClassicRestoreStrip(
        ClassicFramebuffer framebuffer,
        ImgGraphic? formImg,
        ArenaFont font,
        int fx,
        int fy,
        int costX,
        int costY,
        string costText)
    {
        if (!menuHost.IsModernUiActive && formImg != null && previousCostTexts.Count > 0)
        {
            for (var i = 0; i < previousCostTexts.Count; i++)
            {
                framebuffer.DrawText(font, previousCostTexts[i], new(costX, costY), 0xFF);
                RestoreFormRect(framebuffer, formImg, fx, fy, costX - fx - 2, costY - fy);
            }
        }

        framebuffer.DrawText(font, costText, new(costX, costY), 0xFF);

        if (previousCostTexts.Count == 0 || !string.Equals(previousCostTexts[^1], costText, StringComparison.Ordinal))
            previousCostTexts.Add(costText);
    }

    private static void RestoreFormRect(
        ClassicFramebuffer framebuffer,
        ImgGraphic formImg,
        int fx,
        int fy,
        int relX,
        int relY)
    {
        var stride = formImg.Size.X;
        var srcPixels = formImg.Pixels;
        var dstPixels = framebuffer.Pixels;

        for (var row = 0; row < CostRestoreHeight; row++)
        {
            var sy = relY + row;
            var dy = fy + sy;

            if ((uint)sy >= (uint)formImg.Size.Y || (uint)dy >= ClassicFramebuffer.Height)
                continue;

            for (var col = 0; col < CostRestoreWidth; col++)
            {
                var sx = relX + col;
                var dx = fx + sx;

                if ((uint)sx >= (uint)stride || (uint)dx >= ClassicFramebuffer.Width)
                    continue;

                dstPixels[dy * ClassicFramebuffer.Width + dx] = srcPixels[sy * stride + sx];
            }
        }
    }

    private static Box2i[] DrawControls(
        ClassicFramebuffer framebuffer,
        ArenaFont? font,
        WorldSpellmaker engine,
        in ShopSpellmakerFormView formView,
        bool drawFallbackArrows,
        int fx,
        int fy)
    {
        var controls = formView.Form.Controls;
        var rects = new Box2i[controls.Count];

        for (var i = 0; i < controls.Count; i++)
        {
            var ctrl = controls[i];
            var value = engine.Draft.ReadSlotWord(formView.SlotIndex, ctrl.FieldOffset);
            rects[i] = ctrl.IsCheckbox
                ? DrawCheckboxControl(framebuffer, in ctrl, value, fx, fy)
                : DrawNumericControl(framebuffer, font, in ctrl, value, drawFallbackArrows, fx, fy);
        }

        return rects;
    }

    private static Box2i DrawNumericControl(
        ClassicFramebuffer framebuffer,
        ArenaFont? font,
        in SpellmakerControlDescriptor ctrl,
        ushort value,
        bool drawFallbackArrows,
        int fx,
        int fy)
    {
        var cx = fx + ctrl.CtrlPos.X;
        var cy = fy + ctrl.CtrlPos.Y;
        var rect = new Box2i(new(cx, cy), new(cx + 9, cy + 13));

        if (drawFallbackArrows)
        {
            framebuffer.DrawRect(rect, 0xFC);

            if (font != null)
            {
                framebuffer.DrawText(font, "+", new(rect.Min.X + 2, rect.Min.Y), 0xFE);
                framebuffer.DrawText(font, "-", new(rect.Min.X + 2, rect.Min.Y + 7), 0xFE);
            }
        }

        if (font != null)
        {
            var xPad = ctrl.MaxOrMask <= 100 ? 12 : 29;
            var valText = value.ToString();
            var tw = font.MeasureText(valText);
            framebuffer.DrawText(font, valText, new(fx + ctrl.ValPos.X + xPad - tw, fy + ctrl.ValPos.Y + 1), 0xFF);
        }

        return rect;
    }

    private static Box2i DrawCheckboxControl(
        ClassicFramebuffer framebuffer,
        in SpellmakerControlDescriptor ctrl,
        ushort value,
        int fx,
        int fy)
    {
        var cx = fx + ctrl.CtrlPos.X;
        var cy = fy + ctrl.CtrlPos.Y;
        var bitSet = (value & ctrl.MaxOrMask) != 0;
        var isSelected = bitSet == (ctrl.LinkWord < 0);

        if (ctrl.IsCheckmarkGlyph)
        {
            if (isSelected)
                DrawCheckmarkGlyph(framebuffer, cx, cy);

            return new Box2i(new(cx, cy), new(cx + 9, cy + 13));
        }

        var exactW = ctrl.ValPos.X - ctrl.CtrlPos.X;
        var exactH = ctrl.ValPos.Y - ctrl.CtrlPos.Y;

        if (isSelected && exactW > 0 && exactH > 0)
            HighlightCheckboxRegion(framebuffer, cx, cy, exactW, exactH);

        return new Box2i(new(cx, cy), new(cx + Math.Max(12, exactW), cy + Math.Max(10, exactH)));
    }

    private static void DrawCheckmarkGlyph(ClassicFramebuffer framebuffer, int cx, int cy)
    {
        framebuffer.FillRect(new(new(cx + 1, cy + 1), new(cx + 4, cy + 4)), 0x00);

        if (cx + 1 < 0 || cy + 1 < 0 || cx + 3 >= ClassicFramebuffer.Width || cy + 3 >= ClassicFramebuffer.Height)
            return;

        var pixels = framebuffer.Pixels;
        var row1 = (cy + 1) * ClassicFramebuffer.Width;
        var row2 = (cy + 2) * ClassicFramebuffer.Width;
        var row3 = (cy + 3) * ClassicFramebuffer.Width;
        pixels[row1 + cx + 1] = 0xFF;
        pixels[row1 + cx + 3] = 0xFF;
        pixels[row2 + cx + 2] = 0xFF;
        pixels[row3 + cx + 1] = 0xFF;
        pixels[row3 + cx + 3] = 0xFF;
    }

    private static void HighlightCheckboxRegion(ClassicFramebuffer framebuffer, int cx, int cy, int exactW, int exactH)
    {
        var xEnd = Math.Min(ClassicFramebuffer.Width, cx + exactW);
        var yEnd = Math.Min(ClassicFramebuffer.Height, cy + exactH);

        for (var py = Math.Max(0, cy); py < yEnd; py++)
        {
            var row = framebuffer.Pixels.Slice(py * ClassicFramebuffer.Width, ClassicFramebuffer.Width);

            for (var px = Math.Max(0, cx); px < xEnd; px++)
            {
                if (row[px] == 0xFF)
                    row[px] = 0xD5;
            }
        }
    }

    private void DrawDoneButton(
        in ShopSpellmakerFormView formView,
        Vec2i cursorPos,
        int fx,
        int fy,
        int imgW,
        int imgH,
        ref ShopFormHits hits)
    {
        var doneRel = formView.DoneRelativeRect;

        if (doneRel.Max.X > doneRel.Min.X && doneRel.Max.Y > doneRel.Min.Y)
        {
            hits.DoneRect = new(
                new(fx + doneRel.Min.X, fy + doneRel.Min.Y),
                new(fx + doneRel.Max.X, fy + doneRel.Max.Y));
            return;
        }

        hits.DoneRect = new(new(fx + (imgW >> 1) - 24, fy + imgH - 18), new(fx + (imgW >> 1) + 24, fy + imgH - 5));
        modals.DrawButton(hits.DoneRect, "Done", cursorPos, 0x48);
    }
}
