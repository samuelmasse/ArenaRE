namespace ArenaRE;

/// <summary>Handles province-map Find text input and the fallback visible-location search list picker.</summary>
[World]
public class WorldTravelMapSearchController(
    AppArenaContent content,
    AppMenuHost host,
    WorldSession session,
    WorldTravelMapRuntime runtime,
    WorldTravelMapTransitions transitions,
    WorldTravelMapOverlayRenderer overlays)
{
    /// <summary>Maximum characters accepted in the province map Find search input.</summary>
    public const int SearchMaxChars = 20;

    private readonly ClassicLineEdit searchEdit = new(SearchMaxChars, false, true);

    /// <summary>Gets the live Find-location classic line editor.</summary>
    public ClassicLineEdit SearchEdit => searchEdit;

    /// <summary>Opens the Find-location text prompt over the active province map.</summary>
    public void BeginSearchPrompt()
    {
        searchEdit.Reset(string.Empty, SearchMaxChars, false, true);
        searchEdit.SeedCarriedBlinkCounter(0x0087);
        runtime.Modal.SearchQuery = string.Empty;
        var prompt = content.Catalog.Tables.Domains.UiScreens.TravelMap.GuardMessages.SearchPrompt;
        transitions.StartSearchInputDissolve(prompt);
    }

    /// <summary>Updates Find text input and invokes <paramref name="onLocationMatched"/> after dissolve-out if a place matches.</summary>
    public void UpdateSearchInput(Action<int> onLocationMatched)
    {
        if (host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed())
        {
            transitions.StartSearchInputDismiss(() => overlays.DrawSearchInputEdit(searchEdit, true), null);
            return;
        }

        if (runtime.Modal.SearchQuery != searchEdit.Text)
            searchEdit.Text = runtime.Modal.SearchQuery;

        var res = searchEdit.PollKeyboard(host.Keyboard);
        runtime.Modal.SearchQuery = searchEdit.Text;

        if (res == ClassicLineEditResult.Cancelled)
        {
            transitions.StartSearchInputDismiss(() => overlays.DrawSearchInputEdit(searchEdit, true), null);
            return;
        }

        if (res == ClassicLineEditResult.Submitted)
        {
            var query = searchEdit.Text;
            transitions.StartSearchInputDismiss(
                () => overlays.DrawSearchInputEdit(searchEdit, true),
                () => FinishSearchQuery(query, onLocationMatched));
            return;
        }
    }

    /// <summary>Submits the current search query, returning a matched location index or opening the fallback list.</summary>
    public int SubmitSearchQuery()
    {
        var prov = GetSelectedProvince();

        if (prov == null)
        {
            runtime.View.Phase = TravelPhase.ProvinceMap;
            return -1;
        }

        var matched = WorldTravelLocationRules.FindMatchingLocation(
            prov.Value, runtime.View.SelectedProvince, runtime.Modal.SearchQuery);

        if (matched >= 0)
            return matched;

        OpenSearchListPicker(prov.Value);
        return -1;
    }

    private void FinishSearchQuery(string query, Action<int> onLocationMatched)
    {
        runtime.Modal.SearchQuery = query;
        var matched = SubmitSearchQuery();

        if (matched >= 0)
            onLocationMatched(matched);
    }

    /// <summary>Updates the scrollable visible-location search list and returns the chosen 0..47 location index, or -1.</summary>
    public int UpdateSearchList(bool clicked)
    {
        if (host.Controls.MenuCancel.WasPressed || (host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed()))
        {
            runtime.View.Phase = TravelPhase.ProvinceMap;
            return -1;
        }

        var count = runtime.SearchListIndices.Count;

        if (count == 0)
        {
            runtime.View.Phase = TravelPhase.ProvinceMap;
            return -1;
        }

        var layout = runtime.Hits.SearchListLayout;
        var vis = Math.Max(1, layout.VisibleRows);
        ApplySearchListKeyboard(count, vis);
        var pickedRow = ReadSearchListPick(layout, count, vis, clicked);
        ClampSearchListScroll(vis);

        if ((uint)pickedRow >= (uint)count)
            return -1;

        var locIdx = runtime.SearchListIndices[pickedRow];

        if (GetSelectedProvince() == null)
        {
            runtime.View.Phase = TravelPhase.ProvinceMap;
            return -1;
        }

        return locIdx;
    }

    private void OpenSearchListPicker(ProvinceRecord prov)
    {
        runtime.SearchListIndices.Clear();
        runtime.SearchListLabels.Clear();

        for (var i = 0; i < prov.Locations.Count; i++)
        {
            var loc = prov.Locations[i];

            if (!WorldTravelLocationRules.IsLocationVisibleOnMap(runtime.View.SelectedProvince, i, loc.Flags, loc.Name))
                continue;

            runtime.SearchListIndices.Add(i);
            runtime.SearchListLabels.Add(loc.Name);
        }

        if (runtime.SearchListIndices.Count == 0)
        {
            runtime.View.Phase = TravelPhase.ProvinceMap;
            return;
        }

        runtime.Modal.SearchListScroll = 0;
        runtime.Modal.SearchListSelected = 0;
        runtime.View.Phase = TravelPhase.SearchList;
    }

    private void ApplySearchListKeyboard(int count, int vis)
    {
        var controls = host.Controls;
        var stepY = controls.MenuNavigate.DigitalStep.Y;
        var pageStep = controls.MenuPage.DigitalStep;

        if (stepY < 0 && runtime.Modal.SearchListSelected > 0)
            runtime.Modal.SearchListSelected--;
        else if (stepY > 0 && runtime.Modal.SearchListSelected + 1 < count)
            runtime.Modal.SearchListSelected++;
        else if (pageStep < 0)
            runtime.Modal.SearchListSelected = Math.Max(0, runtime.Modal.SearchListSelected - vis);
        else if (pageStep > 0)
            runtime.Modal.SearchListSelected = Math.Min(count - 1, runtime.Modal.SearchListSelected + vis);
    }

    private int ReadSearchListPick(ArenaListWindowLayout layout, int count, int vis, bool clicked)
    {
        if (clicked)
        {
            if (AppMenuHost.ContainsInclusive(layout.UpRect, runtime.View.CursorPos) && runtime.Modal.SearchListScroll > 0)
                runtime.Modal.SearchListScroll--;
            else if (AppMenuHost.ContainsInclusive(layout.DownRect, runtime.View.CursorPos)
                && runtime.Modal.SearchListScroll + vis < count)
                runtime.Modal.SearchListScroll++;
            else
            {
                var row = layout.HitTestRow(runtime.View.CursorPos);

                if (row >= 0 && runtime.Modal.SearchListScroll + row < count)
                    return runtime.Modal.SearchListScroll + row;
            }

            return -1;
        }

        return host.Controls.MenuConfirm.WasPressed ? runtime.Modal.SearchListSelected : -1;
    }

    private void ClampSearchListScroll(int vis)
    {
        if (runtime.Modal.SearchListSelected < runtime.Modal.SearchListScroll)
            runtime.Modal.SearchListScroll = runtime.Modal.SearchListSelected;
        else if (runtime.Modal.SearchListSelected >= runtime.Modal.SearchListScroll + vis)
            runtime.Modal.SearchListScroll = runtime.Modal.SearchListSelected - vis + 1;
    }

    private ProvinceRecord? GetSelectedProvince()
    {
        var table = session.ActiveCityData;
        var idx = runtime.View.SelectedProvince;
        return table != null && (uint)idx < (uint)table.Provinces.Count ? table.Provinces[idx] : null;
    }
}
