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
    public int RowCount => state.RowCount;
    /// <summary>Gets the currently selected row index.</summary>
    public int SelectedRow => state.SelectedRow;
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
            if (modernControls.MenuConfirm.WasPressed)
                travel.ModernConfirmActivePhase();
            else if (modernControls.MenuCancel.WasPressed)
                travel.ModernCancelActivePhase();

            return;
        }

        if (modernControls.MenuCancel.WasPressed)
        {
            travel.ModernCancelActivePhase();
            return;
        }

        if (modernControls.MenuTabPrev.WasPressed)
        {
            switchTab(ModernScrollTab.LocalMap);
            return;
        }

        if (modernControls.MenuTabNext.WasPressed)
        {
            switchTab(ModernScrollTab.Journal);
            return;
        }

        var nav = modernControls.MenuNavigate.DigitalStep;

        if (nav.Y != 0 && state.RowCount > 0)
            StepSelection(nav.Y);

        if (modernControls.MenuConfirm.WasPressed && state.RowCount > 0)
            ActivateRow(state.SelectedRow);
        else if (state.IsInProvinceView && modernControls.MenuSecondary.WasPressed)
            travel.ModernBeginSearch();
        else if (state.IsInProvinceView && modernControls.MenuTertiary.WasPressed)
            travel.ModernExecuteTravel();
    }

    /// <summary>Activates sidebar row <paramref name="slot"/> (opens province or selects city).</summary>
    public void ActivateRow(int slot)
    {
        if (state.Travel == null || (uint)slot >= (uint)state.RowCount)
            return;

        state.SelectedRow = slot;
        var target = indices[slot];
        var phase = state.Travel.Runtime.View.Phase;

        if (phase == TravelPhase.WorldMap)
            state.Travel.ModernOpenProvince(target);
        else if (phase is TravelPhase.ProvinceMap or TravelPhase.SearchList)
            state.Travel.ModernSelectDestination(target);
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
            case 3: state.Travel.ModernConfirmActivePhase(); break;
            case 4: state.Travel.ModernCancelActivePhase(); break;
        }
    }

    /// <summary>Closes the travel map back to live 3D gameplay.</summary>
    public void CloseToLevel() => state.Travel?.ModernCloseToLevel();

    /// <summary>Clears cached travel references when unmounting.</summary>
    public void Reset()
    {
        state.Travel = null;
        state.ScrollOffset = 0;
        state.SelectedRow = 0;
        state.HasModal = false;
    }

    private void BuildRows(WorldTravelMapRuntime rt)
    {
        if (rt.View.Phase == TravelPhase.WorldMap || rt.View.SelectedProvince < 0)
        {
            state.Header = "PROVINCES OF TAMRIEL";
            state.RowCount = ProvinceNames.Length;

            for (var i = 0; i < ProvinceNames.Length; i++)
            {
                indices[i] = i;
                labels[i] = ProvinceNames[i];
            }

            state.SelectedRow = Math.Clamp(state.SelectedRow, 0, Math.Max(0, state.RowCount - 1));
            return;
        }

        var session = lifecycle.ActiveWorld?.Get<WorldSession>();
        var provTable = session?.ActiveCityData;
        var provIdx = Math.Clamp(rt.View.SelectedProvince, 0, ProvinceNames.Length - 1);
        state.Header = ProvinceNames[provIdx].ToUpperInvariant();

        if (provTable == null || (uint)provIdx >= (uint)provTable.Provinces.Count)
        {
            state.RowCount = 0;
            return;
        }

        var prov = provTable.Provinces[provIdx];
        var total = 0;

        for (var i = 0; i < prov.Locations.Count; i++)
        {
            if (WorldTravelLocationRules.IsLocationVisibleOnMap(provIdx, i, prov.Locations[i].Flags, prov.Locations[i].Name))
                total++;
        }

        state.ScrollOffset = Math.Clamp(state.ScrollOffset, 0, Math.Max(0, total - MaxVisibleRows));
        var seen = 0;
        var count = 0;

        for (var i = 0; i < prov.Locations.Count && count < MaxVisibleRows; i++)
        {
            var loc = prov.Locations[i];

            if (!WorldTravelLocationRules.IsLocationVisibleOnMap(provIdx, i, loc.Flags, loc.Name))
                continue;

            if (seen >= state.ScrollOffset)
            {
                indices[count] = i;
                labels[count] = loc.Name;
                count++;
            }

            seen++;
        }

        state.RowCount = count;
        state.SelectedRow = Math.Clamp(state.SelectedRow, 0, Math.Max(0, count - 1));
    }

    private void StepSelection(int deltaY)
    {
        var next = state.SelectedRow + deltaY;

        if (next < 0)
        {
            state.ScrollOffset = Math.Max(0, state.ScrollOffset - 1);
            state.SelectedRow = 0;
        }
        else if (next >= state.RowCount)
        {
            state.ScrollOffset++;
            state.SelectedRow = Math.Max(0, state.RowCount - 1);
        }
        else state.SelectedRow = next;
    }

    private void BuildModal(WorldTravelMapRuntime rt)
    {
        state.HasModal = true;
        state.ModalCanConfirm = true;

        switch (rt.View.Phase)
        {
            case TravelPhase.RefusalNotice:
                state.ModalTitle = "CANNOT FAST TRAVEL";
                state.ModalBody = rt.Modal.NoticeText;
                state.ModalCanConfirm = false;
                break;
            case TravelPhase.SearchInput:
                state.ModalTitle = "FIND LOCATION";
                state.ModalBody = $"Type city or dungeon name:\n> {rt.Modal.SearchQuery}_";
                break;
            case TravelPhase.JourneySummary:
                state.ModalTitle = $"JOURNEY TO {rt.Destination.Name.ToUpperInvariant()}";
                state.ModalBody = rt.Modal.NoticeText;
                break;
            case TravelPhase.UnwellConfirm:
                state.ModalTitle = "TRAVEL WHILE UNWELL?";
                state.ModalBody = rt.Modal.NoticeText;
                break;
            case TravelPhase.ArrivalNotice:
                state.ModalTitle = "ARRIVAL";
                state.ModalBody = rt.Modal.ArrivalText;
                break;
            case TravelPhase.DungeonSplash:
                state.ModalTitle = "QUEST LOCATION";
                state.ModalBody = string.Join('\n', rt.Modal.SplashLines);
                break;
            default:
                state.HasModal = false;
                break;
        }
    }

    private struct TravelState
    {
        public TravelMapState? Travel;
        public Texture2D? MapTexture;
        public string Header;
        public string ModalTitle;
        public string ModalBody;
        public int RowCount;
        public int SelectedRow;
        public int ScrollOffset;
        public bool IsInProvinceView;
        public bool HasModal;
        public bool ModalCanConfirm;
    }
}
