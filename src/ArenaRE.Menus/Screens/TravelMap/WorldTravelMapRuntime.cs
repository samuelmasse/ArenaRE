namespace ArenaRE;

/// <summary>World-scoped mutable state shared across travel map renderers, transitions, search, and input controllers.</summary>
[World]
public class WorldTravelMapRuntime
{
    private readonly ClassicPaletteFade fade = new();
    private readonly List<int> searchListIndices = [];
    private readonly List<string> searchListLabels = [];
    private readonly Queue<TravelExpiryNotice> pendingExpiryNotices = [];
    private TravelArrivalResult? pendingArrivalAfterExpiry;
    private TravelMapViewState view;
    private TravelDestinationState destination;
    private TravelModalState modal;
    private TravelTransitionState transition;
    private TravelMapUiHits hits;

    /// <summary>Gets the classic palette fade controller.</summary>
    public ClassicPaletteFade Fade => fade;

    /// <summary>Gets the visible province location indices populating the search picker.</summary>
    public List<int> SearchListIndices => searchListIndices;

    /// <summary>Gets the visible province location display labels populating the search picker.</summary>
    public List<string> SearchListLabels => searchListLabels;

    /// <summary>Gets queued daily quest expiration notices displayed over the traveling screen.</summary>
    public Queue<TravelExpiryNotice> PendingExpiryNotices => pendingExpiryNotices;

    /// <summary>Gets or sets the deferred arrival result waiting for overland quest expiration notices to finish.</summary>
    public TravelArrivalResult? PendingArrivalAfterExpiry
    {
        get => pendingArrivalAfterExpiry;
        set => pendingArrivalAfterExpiry = value;
    }

    /// <summary>Gets a reference to the active phase, province, hover, blink, and cursor state.</summary>
    public ref TravelMapViewState View => ref view;

    /// <summary>Gets a reference to the chosen fast-travel destination and route summary.</summary>
    public ref TravelDestinationState Destination => ref destination;

    /// <summary>Gets a reference to modal message, search query, and dungeon splash caption state.</summary>
    public ref TravelModalState Modal => ref modal;

    /// <summary>Gets a reference to fade, dissolve, black-VRAM hold, and travel animation state.</summary>
    public ref TravelTransitionState Transition => ref transition;

    /// <summary>Gets a reference to cached stacked-menu and search-list hit rectangles.</summary>
    public ref TravelMapUiHits Hits => ref hits;

    /// <summary>Resets all travel map state for a fresh opening while preserving the indoor override flag.</summary>
    public void ResetForLoad(TravelGuardFailure guard, string noticeText, Vec2i cursorPos, bool awaitingMouseRelease)
    {
        var allowIndoor = view.AllowIndoorOverride;
        searchListIndices.Clear();
        searchListLabels.Clear();
        pendingExpiryNotices.Clear();
        pendingArrivalAfterExpiry = null;
        fade.Reset();
        view = new()
        {
            Phase = guard != TravelGuardFailure.None ? TravelPhase.RefusalNotice : TravelPhase.WorldMap,
            SelectedProvince = -1,
            HoveredProvince = -1,
            HoveredLocationIdx = 0,
            CursorPos = cursorPos,
            AllowIndoorOverride = allowIndoor,
        };
        destination = new()
        {
            Province = -1,
            LocationIdx = -1,
            Name = string.Empty,
        };
        modal = new()
        {
            NoticeText = noticeText,
            NoticeReturnsToLevel = guard != TravelGuardFailure.None,
            ArrivalText = string.Empty,
            SplashImageName = string.Empty,
            SplashLines = [],
            SearchQuery = string.Empty,
        };
        transition = new()
        {
            AwaitingModalMouseRelease = awaitingMouseRelease,
            FadeOutCursorPos = cursorPos,
        };
        hits = new() { StackedMenuRects = [] };
    }

    /// <summary>Clears any currently chosen destination and blinking marker.</summary>
    public void ClearChosenDestination()
    {
        destination.Chosen = false;
        destination.HereClicked = false;
        destination.Province = -1;
        destination.LocationIdx = -1;
        destination.Name = string.Empty;
    }
}
