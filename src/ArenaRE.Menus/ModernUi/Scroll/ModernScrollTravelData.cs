namespace ArenaRE;

/// <summary>
/// Manages Tamriel World Map and 9-Province fast-travel list data, modal dialogs,
/// and Modern KBM/Controller navigation inside the Unified Parchment Scroll.
/// </summary>
[App]
public class ModernScrollTravelData(
    AppWorldLifecycle lifecycle,
    AppFramebuffer appFramebuffer,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus,
    ArenaRetroDynamicSprites dynamicSprites)
{
    /// <summary>Maximum visible Tamriel province or city rows in the Travel sidebar.</summary>
    public const int MaxVisibleRows = 10;

    private static readonly string[] ProvinceNames =
    [
        "High Rock", "Hammerfell", "Skyrim", "Morrowind", "Black Marsh",
        "Elsweyr", "Valenwood", "Summerset Isle", "Imperial Province",
    ];

    private readonly string[] labels = new string[MaxVisibleRows];
    private readonly int[] indices = new int[MaxVisibleRows];
    private ModernListScroll listScroll;
    private TravelViewState view = new() { Header = "PROVINCES OF TAMRIEL" };
    private TravelModalState modal = new() { ModalTitle = string.Empty, ModalBody = string.Empty };

    /// <summary>Gets the live 320x200 Tamriel or Province map texture.</summary>
    public Texture2D? MapTexture => view.MapTexture;
    /// <summary>Gets the sidebar header text.</summary>
    public string Header => view.Header;
    /// <summary>Gets the count of visible rows in the sidebar list.</summary>
    public int RowCount => listScroll.VisibleCount;
    /// <summary>Gets the currently selected row index.</summary>
    public int SelectedRow => listScroll.SelectedSlot;
    /// <summary>Gets the live scroll state for the Travel sidebar list.</summary>
    public ModernListScroll ListScroll => listScroll;
    /// <summary>Gets whether the Travel sidebar list exceeds one page.</summary>
    public bool CanScroll => listScroll.CanScroll;
    /// <summary>Gets the visible range badge (e.g. <c>1-10 / 32</c>) for the Travel sidebar.</summary>
    public string RangeLabel => listScroll.FormatRange();
    /// <summary>Gets whether the player is currently viewing a Province map.</summary>
    public bool IsInProvinceView => view.IsInProvinceView;
    /// <summary>Gets whether a travel dialog (Journey Summary, Search, Notice, Unwell, Arrival) is visible.</summary>
    public bool HasModal => modal.HasModal;
    /// <summary>Gets whether the active travel dialog offers a Confirm action.</summary>
    public bool ModalCanConfirm => modal.ModalCanConfirm;
    /// <summary>Gets the active travel dialog heading.</summary>
    public string ModalTitle => modal.ModalTitle;
    /// <summary>Gets the active travel dialog body text.</summary>
    public string ModalBody => modal.ModalBody;

    /// <summary>Gets the display label for row <paramref name="slot"/>.</summary>
    public string GetLabel(int slot) => (uint)slot < (uint)labels.Length ? labels[slot] ?? string.Empty : string.Empty;

    /// <summary>Refreshes travel map data and handles Modern navigation/tab switches.</summary>
    public void Update(TravelMapState travel, Action<ModernScrollTab> switchTab) => Update(travel, switchTab, true);

    /// <summary>Refreshes travel map data and optionally handles Modern navigation/tab switches.</summary>
    public void Update(TravelMapState travel, Action<ModernScrollTab> switchTab, bool pollInput)
    {
        view.Travel = travel;
        travel.ModernDrawPixels();
        view.MapTexture = dynamicSprites.UpdateClassicViewTexture(appFramebuffer.Screen);

        var rt = travel.Runtime;
        var phase = rt.View.Phase;

        if (phase != view.LastPhase || rt.View.SelectedProvince != view.LastProvince)
        {
            view.LastPhase = phase;
            view.LastProvince = rt.View.SelectedProvince;
            listScroll.Reset(MaxVisibleRows);
        }

        view.IsInProvinceView = phase is TravelPhase.ProvinceMap or TravelPhase.SearchInput
            or TravelPhase.SearchList or TravelPhase.JourneySummary or TravelPhase.UnwellConfirm;
        BuildRows(rt);
        BuildModal(rt);

        if (pollInput && !travel.IsDissolving && phase != TravelPhase.SearchInput)
            PollControls(travel, rt, switchTab);
    }

    /// <summary>Activates sidebar row <paramref name="slot"/> (opens province or selects city).</summary>
    public void ActivateRow(int slot)
    {
        if (view.Travel == null || (uint)slot >= (uint)listScroll.VisibleCount)
            return;

        listScroll.SelectedSlot = slot;
        var target = indices[slot];
        var phase = view.Travel.Runtime.View.Phase;

        if (phase == TravelPhase.WorldMap)
            view.Travel.ModernOpenProvince(target);
        else if (phase is TravelPhase.ProvinceMap or TravelPhase.SearchList)
            view.Travel.ModernSelectDestination(target);
    }

    /// <summary>Scrolls the Travel sidebar list by <paramref name="delta"/> rows.</summary>
    public void ScrollBy(int delta) => RefreshIfMoved(listScroll.ScrollBy(delta));

    /// <summary>Applies mouse wheel scrolling to the Travel sidebar list.</summary>
    public void ScrollByWheel(float wheelY) => RefreshIfMoved(listScroll.ScrollByWheel(wheelY));

    /// <summary>Sets the Travel sidebar scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetScrollFraction(float fraction) => RefreshIfMoved(listScroll.SetFraction(fraction));

    /// <summary>Updates map hover highlights at classic 320x200 coordinates <paramref name="classicPt"/>.</summary>
    public void HoverMap(Vec2i classicPt)
    {
        if (view.Travel == null || modal.HasModal)
            return;

        var phase = view.Travel.Runtime.View.Phase;

        if (phase == TravelPhase.WorldMap)
            view.Travel.ModernHoverWorldProvince(view.Travel.ModernHitTestWorldProvince(classicPt));
        else if (phase == TravelPhase.ProvinceMap)
            view.Travel.ModernHoverProvinceLocation(view.Travel.ModernHitTestProvinceLocation(classicPt));
    }

    /// <summary>Handles a left click on the Tamriel or Province map canvas at classic 320x200 <paramref name="classicPt"/>.</summary>
    public void ClickMap(Vec2i classicPt)
    {
        if (view.Travel == null || modal.HasModal)
            return;

        var phase = view.Travel.Runtime.View.Phase;

        if (phase == TravelPhase.WorldMap)
        {
            var prov = view.Travel.ModernHitTestWorldProvince(classicPt);

            if (prov >= 0)
                view.Travel.ModernOpenProvince(prov);
        }
        else if (phase == TravelPhase.ProvinceMap)
        {
            var loc = view.Travel.ModernHitTestProvinceLocation(classicPt);

            if (loc >= 0)
                view.Travel.ModernSelectDestination(loc);
        }
    }

    /// <summary>Dispatches Travel Find (0), Travel (1), Back to Tamriel (2), Confirm Modal (3), or Cancel Modal (4).</summary>
    public void TriggerAction(int actionKind)
    {
        if (view.Travel == null)
            return;

        switch (actionKind)
        {
            case 0: view.Travel.ModernBeginSearch(); break;
            case 1: view.Travel.ModernExecuteTravel(); break;
            case 2: view.Travel.ModernCloseProvince(); break;
            case 3:
                if (view.Travel.Runtime.View.Phase == TravelPhase.SearchInput)
                    view.Travel.ModernSubmitSearch();
                else view.Travel.ModernConfirmActivePhase();
                break;
            case 4: view.Travel.ModernCancelActivePhase(); break;
        }
    }

    /// <summary>Closes the travel map back to live 3D gameplay.</summary>
    public void CloseToLevel() => view.Travel?.ModernCloseToLevel();

    /// <summary>Clears cached travel references when unmounting.</summary>
    public void Reset()
    {
        view.Travel = null;
        modal.HasModal = false;
        view.LastProvince = -1;
        listScroll.Reset(MaxVisibleRows);
    }

    private void RefreshIfMoved(bool moved)
    {
        if (moved && view.Travel != null)
            BuildRows(view.Travel.Runtime);
    }

    private void PollControls(TravelMapState travel, WorldTravelMapRuntime rt, Action<ModernScrollTab> switchTab)
    {
        if (modal.HasModal)
        {
            if (modernControls.MenuConfirm.WasPressed) travel.ModernConfirmActivePhase();
            else if (modernControls.MenuCancel.WasPressed) travel.ModernCancelActivePhase();
            return;
        }

        if (modernControls.MenuCancel.WasPressed) { travel.ModernCancelActivePhase(); return; }
        if (modernControls.MenuTabPrev.WasPressed) { switchTab(ModernScrollTab.LocalMap); return; }
        if (modernControls.MenuTabNext.WasPressed) { switchTab(ModernScrollTab.Journal); return; }

        var nav = modernControls.MenuNavigate.DigitalStep;
        var listChanged = (nav.Y != 0 && menuFocus.StepList(ref listScroll, nav.Y))
            | listScroll.ScrollByStick(modernControls.MenuScroll.Value.Y, 1f / 60f);

        if (listChanged)
            BuildRows(rt);

        if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight && listScroll.VisibleCount > 0)
            ActivateRow(listScroll.SelectedSlot);
        else if (view.IsInProvinceView && modernControls.MenuSecondary.WasPressed)
            travel.ModernBeginSearch();
        else if (view.IsInProvinceView && modernControls.MenuTertiary.WasPressed)
            travel.ModernExecuteTravel();
    }

    private void BuildRows(WorldTravelMapRuntime rt)
    {
        if (rt.View.Phase == TravelPhase.SearchList)
        {
            BuildSearchListRows(rt);
            return;
        }

        if (rt.View.Phase == TravelPhase.WorldMap || rt.View.SelectedProvince < 0)
        {
            view.Header = "PROVINCES OF TAMRIEL";
            listScroll.SyncTotal(ProvinceNames.Length, MaxVisibleRows);

            for (var i = 0; i < listScroll.VisibleCount; i++)
            {
                var idx = listScroll.ScrollOffset + i;
                indices[i] = idx;
                labels[i] = ProvinceNames[idx];
            }

            return;
        }

        BuildProvinceRows(rt);
    }

    private void BuildProvinceRows(WorldTravelMapRuntime rt)
    {
        var session = lifecycle.ActiveWorld?.Get<WorldSession>();
        var provTable = session?.ActiveCityData;
        var provIdx = Math.Clamp(rt.View.SelectedProvince, 0, ProvinceNames.Length - 1);
        view.Header = ProvinceNames[provIdx].ToUpperInvariant();

        if (provTable == null || (uint)provIdx >= (uint)provTable.Provinces.Count)
        {
            listScroll.SyncTotal(0, MaxVisibleRows);
            return;
        }

        var prov = provTable.Provinces[provIdx];
        var total = 0;

        for (var i = 0; i < prov.Locations.Count; i++)
        {
            if (WorldTravelLocationRules.IsLocationVisibleOnMap(provIdx, i, prov.Locations[i].Flags, prov.Locations[i].Name))
                total++;
        }

        listScroll.SyncTotal(total, MaxVisibleRows);
        var seen = 0;
        var count = 0;

        for (var i = 0; i < prov.Locations.Count && count < listScroll.VisibleCount; i++)
        {
            var loc = prov.Locations[i];

            if (!WorldTravelLocationRules.IsLocationVisibleOnMap(provIdx, i, loc.Flags, loc.Name))
                continue;

            if (seen >= listScroll.ScrollOffset)
            {
                indices[count] = i;
                labels[count] = loc.Name;
                count++;
            }

            seen++;
        }
    }

    private void BuildSearchListRows(WorldTravelMapRuntime rt)
    {
        view.Header = "SEARCH RESULTS";
        var count = Math.Min(rt.SearchListIndices.Count, rt.SearchListLabels.Count);
        listScroll.SyncTotal(count, MaxVisibleRows);

        for (var i = 0; i < listScroll.VisibleCount; i++)
        {
            var idx = listScroll.ScrollOffset + i;
            indices[i] = rt.SearchListIndices[idx];
            labels[i] = rt.SearchListLabels[idx];
        }
    }

    private void BuildModal(WorldTravelMapRuntime rt)
    {
        modal.HasModal = true;
        modal.ModalCanConfirm = true;

        switch (rt.View.Phase)
        {
            case TravelPhase.RefusalNotice:
                modal.ModalTitle = "CANNOT FAST TRAVEL"; modal.ModalBody = rt.Modal.NoticeText; modal.ModalCanConfirm = false; break;
            case TravelPhase.SearchInput:
                modal.ModalTitle = "FIND LOCATION"; modal.ModalBody = $"Type city or dungeon name:\n> {rt.Modal.SearchQuery}_"; break;
            case TravelPhase.JourneySummary:
                modal.ModalTitle = $"JOURNEY TO {rt.Destination.Name.ToUpperInvariant()}"; modal.ModalBody = rt.Modal.NoticeText; break;
            case TravelPhase.UnwellConfirm:
                modal.ModalTitle = "TRAVEL WHILE UNWELL?"; modal.ModalBody = rt.Modal.NoticeText; break;
            case TravelPhase.ArrivalNotice:
                modal.ModalTitle = "ARRIVAL"; modal.ModalBody = rt.Modal.ArrivalText; break;
            case TravelPhase.DungeonSplash:
                modal.ModalTitle = "QUEST LOCATION"; modal.ModalBody = string.Join('\n', rt.Modal.SplashLines); break;
            default:
                modal.HasModal = false; break;
        }
    }

    private struct TravelViewState
    {
        public TravelMapState? Travel;
        public Texture2D? MapTexture;
        public string Header;
        public TravelPhase LastPhase;
        public int LastProvince;
        public bool IsInProvinceView;
    }

    private struct TravelModalState
    {
        public string ModalTitle;
        public string ModalBody;
        public bool HasModal;
        public bool ModalCanConfirm;
    }
}
