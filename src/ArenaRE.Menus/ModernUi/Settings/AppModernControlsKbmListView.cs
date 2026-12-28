namespace ArenaRE;

/// <summary>Builds the KBM <c>KEYBINDINGS</c> list view with category tabs, search, modified filter, and scrollable marble slab.</summary>
[App]
public class AppModernControlsKbmListView(
    ArenaRetroStyle style,
    ArenaRetroScrollbar scrollbar,
    AppModernControlsData data,
    AppModernControlsKbmRowBuilder rowBuilder)
{
    /// <summary>Mounts the KBM Keybindings body under <paramref name="parent"/>.</summary>
    public void Build(EntMut parent)
    {
        var lastRev = -1L;
        EntMut listContainer = default;

        Node(parent, out var root)
            .IsDisabledF(() => data.IsControllerScreen || data.IsSettingsTab)
            .SizeRelativeV((1f, 1f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(8f)
            .OnUpdateF(() =>
            {
                if (data.IsControllerScreen || data.IsSettingsTab)
                    return;

                if (lastRev != data.CombinedRevision)
                {
                    lastRev = data.CombinedRevision;
                    rowBuilder.RebuildRows(listContainer);
                }
            });
        {
            BuildFilterBar(root);
            BuildScrollableList(root, out listContainer);
            BuildBottomRow(root);
        }
    }

    private void BuildFilterBar(EntMut root)
    {
        Node(root, out var bar)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(6f);
        {
            for (var i = 0; i < AppModernControlsCatalog.KbmCategoryLabels.Length; i++)
                AddCategoryTab(bar, i, AppModernControlsCatalog.KbmCategoryLabels[i]);

            BuildSearchBox(bar);
            BuildModifiedToggle(bar);
            BuildPresetControl(bar);
        }
    }

    private void AddCategoryTab(EntMut bar, int idx, string label)
    {
        var width = idx == 0 ? 58f : 102f;
        Node(bar, out var tab)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((width, 34f))
            .TextV(label)
            .OnClickF(() => data.SetKbmCategory(idx));
        style.RetroTab(tab, idx + 1, () => data.KbmCategoryIndex == idx);
        tab.Mutate().FontSizeV(13);
    }

    private void BuildSearchBox(EntMut bar)
    {
        Node(bar, out var box)
            .SizeRelativeV((0f, 1f))
            .SizeWeightV(1f)
            .IsSelectableV(true)
            .CursorF(() => CursorShape.Text)
            .PaddingV((10f, 0f, 6f, 0f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .TooltipV("Click to filter actions by name or bound key. Esc or Enter finishes typing.")
            .OnClickF(data.FocusSearch);
        style.GoldFramedBox(box, () => false, () => data.IsSearchFocused || box.IsHoveredR);
        {
            Node(box)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .FontV(style.Fonts.Body)
                .FontSizeV(15)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorF(() => data.SearchQuery.Length > 0 || data.IsSearchFocused
                    ? ArenaRetroPalette.FocusText
                    : ArenaRetroPalette.DimLogGold)
                .TextF(() => data.IsSearchFocused
                    ? $"{data.SearchQuery}_"
                    : (data.SearchQuery.Length > 0 ? data.SearchQuery : "Search action or key..."));

            Node(box)
                .IsDisabledF(() => data.SearchQuery.Length == 0)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((24f, 34f))
                .IsSelectableV(true)
                .CursorF(() => CursorShape.Hand)
                .FontV(style.Fonts.Glyph)
                .FontSizeV(13)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextV("x")
                .TooltipV("Clear search filter.")
                .OnClickF(() => { data.SetSearchQuery(string.Empty); data.BlurSearch(); });
        }
    }

    private void BuildModifiedToggle(EntMut bar)
    {
        Node(bar, out var modBtn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((112f, 34f))
            .TextF(() => data.OnlyModified ? "* MODIFIED" : "MODIFIED")
            .TooltipV("Show only actions changed from defaults.")
            .OnClickF(data.ToggleOnlyModified);
        style.RetroTab(modBtn, 6, () => data.OnlyModified);
        modBtn.Mutate().FontSizeV(13);
    }

    private void BuildPresetControl(EntMut bar)
    {
        if (data.Menu.Actions.Presets.Count == 0)
            return;

        Node(bar, out var presetBtn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((164f, 34f))
            .TextF(() => $"PRESET: {data.Menu.Actions.ActivePreset.ToUpperInvariant()}")
            .TooltipV("Cycle registered control presets.")
            .OnClickF(CyclePreset);
        style.StoneButton(presetBtn, 7, () => false, false);
        presetBtn.Mutate().FontSizeV(12);
    }

    private void BuildScrollableList(EntMut root, out EntMut listContainer)
    {
        Node(root, out var slab)
            .SizeRelativeV((1f, 0f))
            .SizeWeightV(1f)
            .PaddingV((12f, 8f, 10f, 8f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(8f)
            .IsScrollableV(true)
            .OnScrollF(w => data.ScrollKbmWheel(w.Y));
        style.MarbleSlab(slab);
        {
            Node(slab, out listContainer)
                .SizeRelativeV((0f, 1f))
                .SizeWeightV(1f)
                .InnerLayoutV(InnerLayout.VerticalList)
                .InnerSpacingV(5f);

            scrollbar.AddVertical(
                slab,
                ArenaRetroScrollbar.BindList(() => data.KbmScroll, data.StepKbmScroll, data.SetKbmScrollFraction),
                false);
        }
    }

    private void BuildBottomRow(EntMut root)
    {
        Node(root, out var row)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 36f))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10f);
        {
            Node(row)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((160f, 36f))
                .FontV(style.Fonts.Mono)
                .FontSizeV(14)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(FormatVisibleRange);

            Node(row).SizeRelativeV((0f, 1f)).SizeWeightV(1f);

            Node(row, out var reset)
                .SizeWeightTypeV(SizeWeightType.Self)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((262f, 36f))
                .TextF(() => data.IsModernProfile ? "RESET MODERN DEFAULTS" : "RESET CLASSIC DEFAULTS")
                .OnClickF(() => data.Modals.RequestReset(AppModernControlsResetKind.KbmBindings));
            style.StoneButton(reset, 4, () => false, true);
            reset.Mutate().FontSizeV(14);
        }
    }

    private ReadOnlySpan<char> FormatVisibleRange()
    {
        var scroll = data.KbmScroll;
        return scroll.TotalCount == 0
            ? "0 / 0"
            : $"{scroll.ScrollOffset + 1} - {scroll.ScrollOffset + scroll.VisibleCount} / {scroll.TotalCount}";
    }

    private void CyclePreset()
    {
        var names = new List<string> { "Default" };

        foreach (var preset in data.Menu.Actions.Presets.Values)
            names.Add(preset.Name);

        var idx = names.FindIndex(n => n.Equals(data.Menu.Actions.ActivePreset, StringComparison.OrdinalIgnoreCase));
        data.Menu.SelectPreset(names[(idx + 1 + names.Count) % names.Count]);
    }
}
