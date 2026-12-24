namespace ArenaRE;

/// <summary>Validates chosen province destinations, computes route summaries, and executes overland travel departure.</summary>
[World]
public class WorldTravelDestinationController(
    AppArenaContent content,
    AppTravelMapAssets travelAssets,
    WorldSession session,
    WorldTravelTextFormatter formatter,
    WorldTravelExecutor executor,
    WorldTravelMapRuntime runtime,
    WorldTravelMapTransitions transitions)
{
    private TravelMapCatalog TravelCat => content.Catalog.Tables.Domains.UiScreens.TravelMap;

    /// <summary>Selects a province slot by index and opens its Journey Summary parchment dialog.</summary>
    public void SelectProvinceDestinationByIndex(int locationIndex)
    {
        var prov = GetProvinceData(runtime.View.SelectedProvince);

        if (prov != null)
            SelectProvinceDestination(prov.Value, locationIndex, null);
    }

    /// <summary>Selects a province slot matched via Find and opens Journey Summary over the saved Find backdrop.</summary>
    public void SelectProvinceDestinationFromSearch(int locationIndex)
    {
        var prov = GetProvinceData(runtime.View.SelectedProvince);

        if (prov == null || (uint)locationIndex >= (uint)prov.Value.Locations.Count)
            return;

        var loc = prov.Value.Locations[locationIndex];

        if (!WorldTravelLocationRules.IsLocationVisibleOnMap(runtime.View.SelectedProvince, locationIndex, loc.Flags, loc.Name))
            return;

        if (!TryValidateAlreadyHere(loc, locationIndex, out var hereClicked))
            return;

        var destKind = WorldTravelLocationRules.ClassifyLocationKind(locationIndex);
        runtime.Destination = new()
        {
            Chosen = true,
            HereClicked = hereClicked,
            Province = runtime.View.SelectedProvince,
            LocationIdx = locationIndex,
            Kind = destKind,
            Name = loc.Name,
            LocalPos = loc.Position,
            Route = hereClicked
                ? new(0, 0, 0, 0, 0, session.Geography.Weather.ClimateCode)
                : ComputeRouteTo(loc.Position),
        };

        if (hereClicked)
        {
            StartTravelSequence();
            return;
        }

        var summary = formatter.BuildJourneySummaryText(
            prov.Value.Name, loc.Name, destKind, runtime.Destination.Province, runtime.Destination.Route);
        transitions.StartJourneySummaryDissolveFromBackdrop(summary);
    }

    /// <summary>Validates a selected location inside <paramref name="prov"/> and triggers return or Journey Summary.</summary>
    public void SelectProvinceDestination(ProvinceRecord prov, int locationIndex, int? dissolveFromHoveredIdx)
    {
        if ((uint)locationIndex >= (uint)prov.Locations.Count)
            return;

        var loc = prov.Locations[locationIndex];

        if (!WorldTravelLocationRules.IsLocationVisibleOnMap(runtime.View.SelectedProvince, locationIndex, loc.Flags, loc.Name))
            return;

        if (!TryValidateAlreadyHere(loc, locationIndex, out var hereClicked))
            return;

        var destKind = WorldTravelLocationRules.ClassifyLocationKind(locationIndex);
        var previousDestination = runtime.Destination;
        runtime.Destination = new()
        {
            Chosen = true,
            HereClicked = hereClicked,
            Province = runtime.View.SelectedProvince,
            LocationIdx = locationIndex,
            Kind = destKind,
            Name = loc.Name,
            LocalPos = loc.Position,
            Route = hereClicked
                ? new(0, 0, 0, 0, 0, session.Geography.Weather.ClimateCode)
                : ComputeRouteTo(loc.Position),
        };

        if (hereClicked)
        {
            StartTravelSequence();
            return;
        }

        var summary = formatter.BuildJourneySummaryText(
            prov.Name, loc.Name, destKind, runtime.Destination.Province, runtime.Destination.Route);
        transitions.StartJourneySummaryDissolve(dissolveFromHoveredIdx, in previousDestination, summary);
    }

    /// <summary>Checks destination selection, death, and unwell status before initiating overland travel.</summary>
    public void TryExecuteSelectedTravel()
    {
        if (!runtime.Destination.Chosen || runtime.Destination.Province < 0 || runtime.Destination.LocationIdx < 0)
        {
            ShowProvinceNotice(TravelCat.RouteFormats.SelectDestMessage);
            return;
        }

        if (session.Player.IsDead)
        {
            runtime.Modal.NoticeText = formatter.ResolveGuardMessage(TravelGuardFailure.PlayerDead);
            runtime.Modal.NoticeReturnsToLevel = true;
            runtime.View.Phase = TravelPhase.RefusalNotice;
            return;
        }

        if (!runtime.Destination.HereClicked && (session.Player.Status.StatusFlags & WorldTravelRouteRules.PlayerUnwellMask) != 0)
        {
            runtime.Modal.NoticeText = TravelCat.GuardMessages.UnwellPrompt;
            runtime.View.Phase = TravelPhase.UnwellConfirm;
            return;
        }

        StartTravelSequence();
    }

    /// <summary>Starts the immediate return or overland horse-animation travel sequence.</summary>
    public void StartTravelSequence()
    {
        if (runtime.Destination.HereClicked)
        {
            ExecuteAndFinishArrival(0);
            return;
        }

        travelAssets.LoadTravelAnimationAsset();
        transitions.StartOverlandFadeAndExecute(() => ExecuteAndFinishArrival(runtime.Destination.Route.Days));
    }

    private bool TryValidateAlreadyHere(CityLocationRecord loc, int locationIndex, out bool hereClicked)
    {
        hereClicked = false;
        var geo = session.Geography;

        if (locationIndex < WorldTravelLocationRules.ProvincePlaceCount)
        {
            var encodedIdLow = (byte)(((runtime.View.SelectedProvince << 5) + locationIndex) & 0xFF);

            if (encodedIdLow == (byte)(geo.Location.LocationId & 0xFF)
                && geo.Location.LocationKind != WorldGeography.LocationKindDungeon
                && runtime.View.SelectedProvince == geo.Location.ProvinceIndex)
            {
                if (geo.Location.AreaKind == ArenaAreaKind.Wilderness)
                {
                    hereClicked = true;
                    return true;
                }

                ShowAlreadyHereNotice(geo.Location.LocationName);
                return false;
            }
        }
        else if (geo.Location.LocationKind == WorldGeography.LocationKindDungeon
            && runtime.View.SelectedProvince == geo.Location.ProvinceIndex
            && WorldTravelLocationRules.ResolveCurrentLocationCoords(geo, session.ActiveCityData) == loc.Position)
        {
            ShowAlreadyHereNotice(geo.Location.LocationName);
            return false;
        }

        return true;
    }

    private void ShowAlreadyHereNotice(string locationName)
    {
        runtime.ClearChosenDestination();
        ShowProvinceNotice(formatter.FormatAlreadyHereText(locationName));
    }

    private TravelRouteResult ComputeRouteTo(Vec2i destLocalPos)
    {
        var geo = session.Geography;
        var hereCoords = WorldTravelLocationRules.ResolveCurrentLocationCoords(geo, session.ActiveCityData);
        return WorldTravelRouteRules.ComputeExactTravelDays(
            session.ActiveCityData,
            travelAssets.TerrainImgRaw,
            geo.Weather.WeatherByRegion,
            session.Clock.TotalMinutes,
            geo.Location.ProvinceIndex,
            hereCoords.X,
            hereCoords.Y,
            runtime.View.SelectedProvince,
            destLocalPos.X,
            destLocalPos.Y,
            session.Player.Identity.ClassByte,
            (byte)session.Player.Identity.Level,
            content.Catalog.Tables,
            false,
            false);
    }

    private void ExecuteAndFinishArrival(ushort baseRouteDays)
    {
        if (travelAssets.TravelHorseDfa is { Frames.Count: > 0 } horse)
        {
            session.State.Carryover.Render.CaptureScratchTierWindowForTransition(
                horse.Frames[0], WorldRenderCarryover.TravelHorseTierOffset);
        }

        var d = runtime.Destination;
        var request = new TravelDestinationRequest(
            d.Province, d.LocationIdx, d.Kind, d.Name, d.LocalPos, d.HereClicked, d.Route.DestinationClimate);
        var arrival = executor.ExecuteJourney(in request, baseRouteDays);
        transitions.FinishArrivalTransition(in arrival);
    }

    private void ShowProvinceNotice(string message) => transitions.StartProvinceNoticeDissolve(message);

    private ProvinceRecord? GetProvinceData(int provinceIndex)
    {
        var table = session.ActiveCityData;
        return table != null && (uint)provinceIndex < (uint)table.Provinces.Count ? table.Provinces[provinceIndex] : null;
    }
}
