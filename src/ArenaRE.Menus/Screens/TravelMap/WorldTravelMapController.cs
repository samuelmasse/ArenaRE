namespace ArenaRE;

/// <summary>Handles world map, province map, notice modal, unwell confirmation, and dungeon splash input.</summary>
[World]
public class WorldTravelMapController(
    AppMenuHost host,
    AppTravelMapAssets travelAssets,
    WorldSession session,
    WorldTravelTextFormatter formatter,
    WorldTravelMapRuntime runtime,
    WorldTravelMapTransitions transitions,
    WorldTravelDestinationController destinations)
{
    /// <summary>Loads menu masks/terrain, evaluates pre-flight guards, resets runtime state, and starts the opening fade.</summary>
    public void InitializeOnLoad()
    {
        transitions.CancelDissolve();
        travelAssets.LoadMenuMasksAndTerrain();
        var guard = transitions.EvaluateActiveTravelGuard(session);
        var notice = guard != TravelGuardFailure.None ? formatter.ResolveGuardMessage(guard) : string.Empty;
        var awaitingRelease = host.Mouse.IsMainDown() || host.Mouse.IsSecondaryDown();
        runtime.ResetForLoad(guard, notice, host.CursorPosition, awaitingRelease);
        transitions.StartOpeningFade(guard == TravelGuardFailure.None);
    }

    /// <summary>Selects a province location by index and opens its Journey Summary dialog.</summary>
    public void SelectProvinceDestinationByIndex(int locationIndex) =>
        destinations.SelectProvinceDestinationByIndex(locationIndex);

    /// <summary>Selects a province location matched via Find and opens Journey Summary over the Find backdrop.</summary>
    public void SelectProvinceDestinationFromSearch(int locationIndex) =>
        destinations.SelectProvinceDestinationFromSearch(locationIndex);

    /// <summary>Opens province map <paramref name="provinceIndex"/> from Modern UI.</summary>
    public void OpenProvince(int provinceIndex) => transitions.OpenProvinceMap(provinceIndex, GetProvinceData);

    /// <summary>Hit-tests a classic 320x200 world map point against the 9 Tamriel province masks (-1 if none).</summary>
    public int HitTestWorldProvince(Vec2i classicPt)
    {
        var region = travelAssets.HitTestWorldRegion(classicPt);
        return region is >= 0 and <= 8 ? region : -1;
    }

    /// <summary>Updates the hovered world-map province highlight for Modern UI.</summary>
    public void HoverWorldProvince(int provinceIndex) =>
        runtime.View.HoveredProvince = provinceIndex is >= 0 and <= 8 ? provinceIndex : -1;

    /// <summary>Hit-tests a classic 320x200 province map point against the bottom buttons (1 Travel, 2 Exit, 3 Find).</summary>
    public int HitTestProvinceButton(Vec2i classicPt) => travelAssets.HitTestProvinceButton(classicPt);

    /// <summary>Hit-tests a classic 320x200 province map point against visible locations (-1 if none).</summary>
    public int HitTestProvinceLocation(Vec2i classicPt)
    {
        var prov = GetProvinceData(runtime.View.SelectedProvince);

        if (prov == null)
            return -1;

        var nearest = WorldTravelLocationRules.FindNearestVisibleLocation(
            prov.Value, runtime.View.SelectedProvince, classicPt.X, classicPt.Y);
        return nearest.LocationIndex;
    }

    /// <summary>Updates the hovered province-map location highlight for Modern UI.</summary>
    public void HoverProvinceLocation(int locationIndex) => runtime.View.HoveredLocationIdx = locationIndex;

    /// <summary>Executes overland travel to the chosen destination from Modern UI.</summary>
    public void ExecuteSelectedTravel() => destinations.TryExecuteSelectedTravel();

    /// <summary>Confirms or dismisses the active travel modal phase from Modern UI.</summary>
    public void ConfirmActivePhase()
    {
        switch (runtime.View.Phase)
        {
            case TravelPhase.RefusalNotice:
                if (runtime.Modal.NoticeReturnsToLevel)
                    transitions.ReturnToCurrentLevel();
                else runtime.View.Phase = runtime.View.SelectedProvince < 0 ? TravelPhase.WorldMap : TravelPhase.ProvinceMap;
                break;
            case TravelPhase.JourneySummary:
                transitions.StartJourneySummaryDismiss();
                break;
            case TravelPhase.UnwellConfirm:
                destinations.StartTravelSequence();
                break;
            case TravelPhase.ArrivalNotice:
                if (runtime.PendingArrivalAfterExpiry.HasValue)
                    transitions.DismissTravelExpiryNotice();
                else transitions.EnterDestinationLevel();
                break;
            case TravelPhase.DungeonSplash:
                transitions.ExitDungeonSplashToLevel();
                break;
        }
    }

    /// <summary>Cancels or backs out of the active travel phase from Modern UI.</summary>
    public void CancelActivePhase()
    {
        switch (runtime.View.Phase)
        {
            case TravelPhase.WorldMap:
                transitions.ReturnToCurrentLevel();
                break;
            case TravelPhase.ProvinceMap:
                transitions.CloseProvinceMap();
                break;
            case TravelPhase.SearchInput:
            case TravelPhase.SearchList:
            case TravelPhase.UnwellConfirm:
                runtime.View.Phase = TravelPhase.ProvinceMap;
                break;
            default:
                ConfirmActivePhase();
                break;
        }
    }

    /// <summary>Handles dismissing a guard refusal or already-here modal notice.</summary>
    public void UpdateNoticeModal(bool clicked)
    {
        var controls = host.Controls;

        if (!clicked
            && !(host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed())
            && !controls.MenuCancel.WasPressed
            && !controls.MenuConfirm.WasPressed
            && !controls.MenuAdvance.WasPressed)
            return;

        if (runtime.Modal.NoticeReturnsToLevel)
            transitions.ReturnToCurrentLevel();
        else if (runtime.View.SelectedProvince >= 0)
            transitions.StartJourneySummaryDismiss();
        else runtime.View.Phase = TravelPhase.WorldMap;
    }

    /// <summary>Handles Tamriel world map hover, province selection, and Exit back to the level.</summary>
    public void UpdateWorldMap(bool clicked)
    {
        var hitRegion = travelAssets.HitTestWorldRegion(runtime.View.CursorPos);
        runtime.View.HoveredProvince = hitRegion is >= 0 and <= 8 ? hitRegion : -1;

        var controls = host.Controls;

        if (controls.MenuCancel.WasPressed
            || controls.MenuTravel.WasPressed
            || (host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed())
            || (clicked && hitRegion == 9))
        {
            transitions.ReturnToCurrentLevel();
            return;
        }

        for (var i = 0; i < CityDataTable.ProvinceCount; i++)
        {
            if (host.Keyboard.IsKeyPressed(Keys.D1 + i))
            {
                transitions.OpenProvinceMap(i, GetProvinceData);
                return;
            }
        }

        if (clicked && hitRegion is >= 0 and <= 8)
            transitions.OpenProvinceMap(hitRegion, GetProvinceData);
    }

    /// <summary>Handles province map clicks, hotkeys, and returns true if the user requested the Find prompt.</summary>
    public bool UpdateProvinceMap(bool clicked)
    {
        var controls = host.Controls;
        var btnHit = travelAssets.HitTestProvinceButton(runtime.View.CursorPos);
        var prov = GetProvinceData(runtime.View.SelectedProvince);
        var prevHoveredLocationIdx = runtime.View.HoveredLocationIdx;

        if (controls.MenuCancel.WasPressed
            || (host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed())
            || (clicked && btnHit == 2))
        {
            CloseProvinceWithHoverSync(prov);
            return false;
        }

        if (prov == null)
            return false;

        if (controls.MenuFind.WasPressed || (clicked && btnHit == 3))
            return true;

        if (controls.MenuTravel.WasPressed || (clicked && btnHit == 1))
        {
            destinations.TryExecuteSelectedTravel();
            return false;
        }

        UpdateProvinceSelection(prov.Value, btnHit, prevHoveredLocationIdx, clicked);
        return false;
    }

    private void CloseProvinceWithHoverSync(ProvinceRecord? prov)
    {
        if (prov != null && runtime.View.SelectedProvince != WorldTravelLocationRules.ImperialProvinceIndex)
        {
            var exitNearest = WorldTravelLocationRules.FindNearestVisibleLocation(
                prov.Value, runtime.View.SelectedProvince, runtime.View.CursorPos.X, runtime.View.CursorPos.Y);
            runtime.View.HoveredLocationIdx = exitNearest.LocationIndex;
        }

        runtime.View.BlinkCounter++;
        transitions.CloseProvinceMap();
    }

    private void UpdateProvinceSelection(ProvinceRecord prov, int btnHit, int prevHoveredLocationIdx, bool clicked)
    {
        var controls = host.Controls;
        var isImperial = runtime.View.SelectedProvince == WorldTravelLocationRules.ImperialProvinceIndex;

        if (!isImperial)
        {
            var nearest = WorldTravelLocationRules.FindNearestVisibleLocation(
                prov, runtime.View.SelectedProvince, runtime.View.CursorPos.X, runtime.View.CursorPos.Y);
            runtime.View.HoveredLocationIdx = nearest.LocationIndex;
        }

        var nav = controls.MenuNavigate.DigitalStep;

        if (nav.X > 0 || nav.Y > 0)
            StepVisibleLocation(prov, 1);
        else if (nav.X < 0 || nav.Y < 0)
            StepVisibleLocation(prov, -1);

        var targetIdx = isImperial ? 0 : runtime.View.HoveredLocationIdx;

        if (clicked && btnHit < 0)
            destinations.SelectProvinceDestination(prov, targetIdx, prevHoveredLocationIdx);
        else if (controls.MenuConfirm.WasPressed)
            destinations.SelectProvinceDestination(prov, targetIdx, targetIdx);
    }

    /// <summary>Handles dismissing the Journey Summary parchment box.</summary>
    public void UpdateJourneySummary(bool clicked)
    {
        var controls = host.Controls;
        var secondaryClick = host.CanAcceptRawClick && !runtime.Transition.AwaitingModalMouseRelease && host.Mouse.IsSecondaryPressed();

        if (!clicked
            && !secondaryClick
            && !controls.MenuAdvance.WasPressed
            && !controls.MenuConfirm.WasPressed
            && !controls.MenuCancel.WasPressed)
            return;

        transitions.StartJourneySummaryDismiss();
    }

    /// <summary>Handles the Yes/No confirmation prompt when departing while diseased, poisoned, or cursed.</summary>
    public void UpdateUnwellConfirm(bool clicked)
    {
        var controls = host.Controls;

        if (controls.MenuCancel.WasPressed
            || controls.MenuNo.WasPressed
            || (host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed()))
        {
            runtime.View.Phase = TravelPhase.ProvinceMap;
            return;
        }

        if (controls.MenuYes.WasPressed || controls.MenuConfirm.WasPressed)
        {
            destinations.StartTravelSequence();
            return;
        }

        if (!clicked)
            return;

        var rects = runtime.Hits.StackedMenuRects;

        if (rects.Length >= 1 && AppMenuHost.ContainsInclusive(rects[0], runtime.View.CursorPos))
            destinations.StartTravelSequence();
        else if (rects.Length >= 2 && AppMenuHost.ContainsInclusive(rects[1], runtime.View.CursorPos))
            runtime.View.Phase = TravelPhase.ProvinceMap;
    }

    /// <summary>Handles dismissing the arrival notice and entering the destination level.</summary>
    public void UpdateArrivalNotice(bool clicked)
    {
        var controls = host.Controls;

        if (!clicked
            && !(host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed())
            && !controls.MenuConfirm.WasPressed
            && !controls.MenuAdvance.WasPressed
            && !controls.MenuCancel.WasPressed)
            return;

        if (runtime.PendingArrivalAfterExpiry.HasValue)
        {
            transitions.DismissTravelExpiryNotice();
            return;
        }

        transitions.EnterDestinationLevel();
    }

    /// <summary>Handles dismissing a main-quest dungeon splash screen via Escape, right-click, or the EXIT button.</summary>
    public void UpdateDungeonSplash(bool clicked)
    {
        var cancelled = (host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed()) || host.Controls.MenuCancel.WasPressed;
        var hitExit = clicked
            && runtime.View.CursorPos.X >= 0x0110
            && runtime.View.CursorPos.X <= 0x013A
            && runtime.View.CursorPos.Y >= 0x00B7
            && runtime.View.CursorPos.Y <= 0x00C3;

        if (cancelled || hitExit)
            transitions.ExitDungeonSplashToLevel();
    }

    private void StepVisibleLocation(ProvinceRecord prov, int delta)
    {
        var count = prov.Locations.Count;

        if (count == 0)
            return;

        var cur = Math.Clamp(runtime.View.HoveredLocationIdx, 0, count - 1);

        for (var step = 1; step <= count; step++)
        {
            var next = (cur + delta * step + count * 2) % count;
            var loc = prov.Locations[next];

            if (WorldTravelLocationRules.IsLocationVisibleOnMap(runtime.View.SelectedProvince, next, loc.Flags, loc.Name))
            {
                runtime.View.HoveredLocationIdx = next;
                return;
            }
        }
    }

    private ProvinceRecord? GetProvinceData(int provinceIndex)
    {
        var table = session.ActiveCityData;
        return table != null && (uint)provinceIndex < (uint)table.Provinces.Count ? table.Provinces[provinceIndex] : null;
    }
}
