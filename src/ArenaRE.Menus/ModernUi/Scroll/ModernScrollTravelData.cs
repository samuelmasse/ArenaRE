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
    private TravelState state = new()
    {
        Header = "PROVINCES OF TAMRIEL",
        ModalTitle = string.Empty,
        ModalBody = string.Empty,
    };

    /// <summary>Gets the live 320x200 Tamriel or Province map texture.</summary>
    public Texture2D? MapTexture => state.MapTexture;
    /// <summary>Gets the sidebar header text.</summary>
    public string Header => state.Header;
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
    public bool IsInProvinceView => state.IsInProvinceView;
    /// <summary>Gets whether a travel dialog (Journey Summary, Search, Notice, Unwell, Arrival) is visible.</summary>
    public bool HasModal => state.HasModal;
    /// <summary>Gets whether the active travel dialog offers a Confirm action.</summary>
    public bool ModalCanConfirm => state.ModalCanConfirm;
    /// <summary>Gets the active travel dialog heading.</summary>
    public string ModalTitle => state.ModalTitle;
    /// <summary>Gets the active travel dialog body text.</summary>
    public string ModalBody => state.ModalBody;

    /// <summary>Gets the display label for row <paramref name="slot"/>.</summary>
    public string GetLabel(int slot) => (uint)slot < (uint)labels.Length ? labels[slot] ?? string.Empty : string.Empty;

    /// <summary>Refreshes travel map data and optionally handles Modern navigation/tab switches.</summary>
    public void Update(TravelMapState travel, Action<ModernScrollTab> switchTab, bool pollInput = true)
    {
        state.Travel = travel;
        travel.ModernDrawPixels();
        state.MapTexture = dynamicSprites.UpdateClassicViewTexture(appFramebuffer.Screen);

        var rt = travel.Runtime;
        var phase = rt.View.Phase;

        if (phase != state.LastPhase || rt.View.SelectedProvince != state.LastProvince)
        {
            state.LastPhase = phase;
            state.LastProvince = rt.View.SelectedProvince;
            listScroll.Reset(MaxVisibleRows);
        }

        state.IsInProvinceView = phase is TravelPhase.ProvinceMap
            or TravelPhase.SearchInput
            or TravelPhase.SearchList
            or TravelPhase.JourneySummary
            or TravelPhase.UnwellConfirm;
        BuildRows(rt);
        BuildModal(rt);

        if (!pollInput || travel.IsDissolving || phase == TravelPhase.SearchInput)
            return;

        if (state.HasModal)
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
        else if (state.IsInProvinceView && modernControls.MenuSecondary.WasPressed)
            travel.ModernBeginSearch();
        else if (state.IsInProvinceView && modernControls.MenuTertiary.WasPressed)
            travel.ModernExecuteTravel();
    }

    /// <summary>Activates sidebar row <paramref name="slot"/> (opens province or selects city).</summary>
    public void ActivateRow(int slot)
    {
        if (state.Travel == null || (uint)slot >= (uint)listScroll.VisibleCount)
            return;

        listScroll.SelectedSlot = slot;
        var target = indices[slot];
        var phase = state.Travel.Runtime.View.Phase;

        if (phase == TravelPhase.WorldMap)
            state.Travel.ModernOpenProvince(target);
        else if (phase is TravelPhase.ProvinceMap or TravelPhase.SearchList)
            state.Travel.ModernSelectDestination(target);
    }

    /// <summary>Scrolls the Travel sidebar list by <paramref name="delta"/> rows.</summary>
    public void ScrollBy(int delta)
    {
        if (listScroll.ScrollBy(delta) && state.Travel != null)
            BuildRows(state.Travel.Runtime);
    }

    /// <summary>Applies mouse wheel scrolling to the Travel sidebar list.</summary>
    public void ScrollByWheel(float wheelY)
    {
        if (listScroll.ScrollByWheel(wheelY) && state.Travel != null)
            BuildRows(state.Travel.Runtime);
    }

    /// <summary>Sets the Travel sidebar scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetScrollFraction(float fraction)
    {
        if (listScroll.SetFraction(fraction) && state.Travel != null)
            BuildRows(state.Travel.Runtime);
    }

    /// <summary>Updates map hover highlights at classic 320x200 coordinates <paramref name="classicPt"/>.</summary>
    public void HoverMap(Vec2i classicPt)
    {
        if (state.Travel == null || state.HasModal)
            return;

        var phase = state.Travel.Runtime.View.Phase;

        if (phase == TravelPhase.WorldMap)
            state.Travel.ModernHoverWorldProvince(state.Travel.ModernHitTestWorldProvince(classicPt));
        else if (phase == TravelPhase.ProvinceMap)
            state.Travel.ModernHoverProvinceLocation(state.Travel.ModernHitTestProvinceLocation(classicPt));
    }

    /// <summary>Handles a left click on the Tamriel or Province map canvas at classic 320x200 <paramref name="classicPt"/>.</summary>
    public void ClickMap(Vec2i classicPt)
    {
        if (state.Travel == null || state.HasModal)
            return;

        var phase = state.Travel.Runtime.View.Phase;

        if (phase == TravelPhase.WorldMap)
        {
            var prov = state.Travel.ModernHitTestWorldProvince(classicPt);

            if (prov >= 0)
                state.Travel.ModernOpenProvince(prov);
        }
        else if (phase == TravelPhase.ProvinceMap)
        {
            var loc = state.Travel.ModernHitTestProvinceLocation(classicPt);

            if (loc >= 0)
                state.Travel.ModernSelectDestination(loc);
        }
    }

    /// <summary>Dispatches Travel Find (0), Travel (1), Back to Tamriel (2), Confirm Modal (3), or Cancel Modal (4).</summary>
    public void TriggerAction(int actionKind)
    {
        if (state.Travel == null)
            return;

        switch (actionKind)
        {
            case 0: state.Travel.ModernBeginSearch(); break;
            case 1: state.Travel.ModernExecuteTravel(); break;
            case 2: state.Travel.ModernCloseProvince(); break;
            case 3:
                if (state.Travel.Runtime.View.Phase == TravelPhase.SearchInput)
                    state.Travel.ModernSubmitSearch();
                else state.Travel.ModernConfirmActivePhase();
                break;
            case 4: state.Travel.ModernCancelActivePhase(); break;
        }
    }

    /// <summary>Closes the travel map back to live 3D gameplay.</summary>
    public void CloseToLevel() => state.Travel?.ModernCloseToLevel();

    /// <summary>Clears cached travel references when unmounting.</summary>
    public void Reset()
    {
        state.Travel = null;
        state.HasModal = false;
        state.LastProvince = -1;
        listScroll.Reset(MaxVisibleRows);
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
            state.Header = "PROVINCES OF TAMRIEL";
            listScroll.SyncTotal(ProvinceNames.Length, MaxVisibleRows);

            for (var i = 0; i < listScroll.VisibleCount; i++)
            {
                var idx = listScroll.ScrollOffset + i;
                indices[i] = idx;
                labels[i] = ProvinceNames[idx];
            }

            return;
        }

        var session = lifecycle.ActiveWorld?.Get<WorldSession>();
        var provTable = session?.ActiveCityData;
        var provIdx = Math.Clamp(rt.View.SelectedProvince, 0, ProvinceNames.Length - 1);
        state.Header = ProvinceNames[provIdx].ToUpperInvariant();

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
        state.Header = "SEARCH RESULTS";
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
        state.HasModal = true;
        state.ModalCanConfirm = true;

        switch (rt.View.Phase)
        {
            case TravelPhase.RefusalNotice:
                state.ModalTitle = "CANNOT FAST TRAVEL"; state.ModalBody = rt.Modal.NoticeText; state.ModalCanConfirm = false; break;
            case TravelPhase.SearchInput:
                state.ModalTitle = "FIND LOCATION"; state.ModalBody = $"Type city or dungeon name:\n> {rt.Modal.SearchQuery}_"; break;
            case TravelPhase.JourneySummary:
                state.ModalTitle = $"JOURNEY TO {rt.Destination.Name.ToUpperInvariant()}"; state.ModalBody = rt.Modal.NoticeText; break;
            case TravelPhase.UnwellConfirm:
                state.ModalTitle = "TRAVEL WHILE UNWELL?"; state.ModalBody = rt.Modal.NoticeText; break;
            case TravelPhase.ArrivalNotice:
                state.ModalTitle = "ARRIVAL"; state.ModalBody = rt.Modal.ArrivalText; break;
            case TravelPhase.DungeonSplash:
                state.ModalTitle = "QUEST LOCATION"; state.ModalBody = string.Join('\n', rt.Modal.SplashLines); break;
            default:
                state.HasModal = false; break;
        }
    }

    private struct TravelState
    {
        public TravelMapState? Travel;
        public Texture2D? MapTexture;
        public string Header;
        public string ModalTitle;
        public string ModalBody;
        public TravelPhase LastPhase;
        public int LastProvince;
        public bool IsInProvinceView;
        public bool HasModal;
        public bool ModalCanConfirm;
    }
}
