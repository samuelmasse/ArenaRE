namespace ArenaRE;

/// <summary>
/// Builds the floating parchment Homeland selector, interactive full-screen Tamriel map hit-area,
/// and bottom confirmation banner for <see cref="CharCreationStage.SelectProvince"/>.
/// </summary>
internal static class ModernCharGenProvincePanel
{
    /// <summary>Mounts the unencapsulated Tamriel province selection UI under <paramref name="root"/>.</summary>
    public static void Build(EntMut root, ArenaRetroStyle style, ModernCharGenData data, RootUi ui)
    {
        Node(root, out var layer)
            .IsFloatingV(true)
            .IsDisabledF(() => data.Stage != CharCreationStage.SelectProvince)
            .SizeRelativeV((1f, 1f))
            .InnerSizingV(InnerSizing.None);
        {
            Node(layer, out var mapHit)
                .IsFloatingV(true)
                .SizeRelativeV((1f, 1f))
                .IsSelectableV(true)
                .CursorF(() => data.HoveredMapProvince >= 0 ? CursorShape.Hand : CursorShape.Default)
                .OnUpdateF(() => UpdateMapHover(mapHit, data, ui))
                .OnClickF(() => HandleMapClick(mapHit, data, ui));

            BuildSidebar(layer, style, data);
            BuildConfirmBanner(layer, style, data);
        }
    }

    private static void BuildSidebar(EntMut layer, ArenaRetroStyle style, ModernCharGenData data)
    {
        Node(layer, out var side)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Left | Alignment.Vertical)
            .OffsetV((16f, 0f))
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitSize(layer, 264f, 496f, 32f, 96f))
            .PaddingV((16f, 12f, 16f, 14f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(6f);
        style.Parchment.ParchmentFrame(side);
        {
            Node(side)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 36f))
                .FontV(style.Fonts.Signboard)
                .FontSizeV(24)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextV("Homeland");

            for (var i = 0; i < ModernCharGenData.RaceCount; i++)
            {
                var raceIdx = i;
                Node(side, out var row)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV((1f, 0f))
                    .SizeV((0f, 40f))
                    .TextPaddingV((10f, 0f, 8f, 0f))
                    .TextF(() => data.GetRaceLabel(raceIdx))
                    .OnClickF(() => data.ClickProvince(raceIdx));
                style.Parchment.ParchmentSelectionRow(row, raceIdx, () => data.SelectedIndex == raceIdx);
                row.Mutate().FontSizeV(15);
            }

            Node(side)
                .SizeRelativeV((1f, 0f))
                .SizeWeightV(1f);

            Node(side, out var back)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 38f))
                .TextV("BACK")
                .OnClickF(data.TriggerBackProvince);
            style.Parchment.ParchmentButton(back, 2, () => false, isDanger: false);
            back.Mutate().FontSizeV(15);
        }
    }

    private static void BuildConfirmBanner(EntMut layer, ArenaRetroStyle style, ModernCharGenData data)
    {
        Node(layer, out var bar)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Horizontal)
            .OffsetF(() => ModernResponsiveLayout.FitProvinceConfirmOffset(layer, 288f, 760f, -54f))
            .SizeRelativeV(Vec2.Zero)
            .SizeF(() => ModernResponsiveLayout.FitProvinceConfirmSize(layer, 288f, 760f, 68f))
            .PaddingV((20f, 8f, 18f, 8f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(12f);
        style.Parchment.ParchmentFrame(bar);
        {
            Node(bar)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.ParchmentHeading)
                .TextF(() => data.ProvinceBannerText);

            AddConfirmBtn(bar, style, data, "CONFIRM", 126f, 0, true);
            AddConfirmBtn(bar, style, data, "CANCEL", 106f, 1, false);
        }
    }

    private static void AddConfirmBtn(
        EntMut bar, ArenaRetroStyle style, ModernCharGenData data, string label, float width, int variant, bool accept)
    {
        Node(bar, out var btn)
            .IsDisabledF(() => data.Overlay != CharCreationOverlayKind.ProvinceConfirm)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, 40f))
            .TextV(label)
            .OnClickF(() => data.TriggerConfirmProvince(accept));
        style.Parchment.ParchmentButton(btn, variant, () => accept, isDanger: false);
        btn.Mutate().FontSizeV(16);
    }

    private static void UpdateMapHover(EntMut mapHit, ModernCharGenData data, RootUi ui)
    {
        if (data.Stage != CharCreationStage.SelectProvince || !mapHit.IsHoveredR)
        {
            data.UpdateMapHover(-1);
            return;
        }

        var hit = ModernCharGenSnap.TryMapScreenToClassic(mapHit, ui.Mouse.Position, out var pt)
            ? data.HitTestProvince(pt)
            : -1;
        data.UpdateMapHover(hit);
    }

    private static void HandleMapClick(EntMut mapHit, ModernCharGenData data, RootUi ui)
    {
        if (data.Stage != CharCreationStage.SelectProvince)
            return;

        if (!ModernCharGenSnap.TryMapScreenToClassic(mapHit, ui.Mouse.Position, out var pt))
            return;

        var hit = data.HitTestProvince(pt);

        if (hit >= 0)
            data.ClickProvince(hit);
    }
}
