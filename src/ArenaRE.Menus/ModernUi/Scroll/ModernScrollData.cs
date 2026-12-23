namespace ArenaRE;

/// <summary>
/// Live data model and input controller for the Unified Parchment Scroll uniting
/// <see cref="AutomapState"/>, <see cref="TravelMapState"/>, and <see cref="LogbookState"/>.
/// </summary>
[App]
public class ModernScrollData(
    AppWorldLifecycle lifecycle,
    AppFramebuffer appFramebuffer,
    AppModernControls modernControls,
    RootUiCursor uiCursor,
    ArenaRetroDynamicSprites dynamicSprites,
    ModernScrollTravelData travelData)
{
    /// <summary>Maximum visible map note cards in the Automap sidebar.</summary>
    public const int MaxVisibleNotes = 6;
    /// <summary>Maximum visible journal lines rendered per parchment page.</summary>
    public const int MaxVisibleJournalLines = LogbookDocument.LinesPerPage;

    private readonly ModernScrollNoteList noteList = new();
    private readonly string[] journalLines = new string[MaxVisibleJournalLines];
    private readonly bool[] journalHeaders = new bool[MaxVisibleJournalLines];
    private ScrollBindState bind;
    private ScrollTextState text = new()
    {
        LocationTitle = string.Empty,
        DateSubtitle = string.Empty,
        NoteDraftDisplay = string.Empty,
        JournalPageLabel = "Page 1 / 1",
    };

    /// <summary>Gets the active parchment tab.</summary>
    public ModernScrollTab ActiveTab => bind.ActiveTab;
    /// <summary>Gets the Tamriel World &amp; Province Travel sub-model.</summary>
    public ModernScrollTravelData Travel => travelData;
    /// <summary>Gets whether a gamepad is currently active for adaptive footer prompts.</summary>
    public bool IsGamepadActive => bind.IsGamepadActive;
    /// <summary>Gets the active area or province heading shown in the scroll header.</summary>
    public string LocationTitle => text.LocationTitle;
    /// <summary>Gets the formatted Tamriel date/time subtitle shown in the scroll header.</summary>
    public string DateSubtitle => text.DateSubtitle;
    /// <summary>Gets the live cropped 180x126 Automap or 320x200 Tamriel/Province texture.</summary>
    public Texture2D? MapTexture => bind.ActiveTab == ModernScrollTab.Tamriel ? travelData.MapTexture : bind.AutomapTexture;
    /// <summary>Gets whether Automap notes are permitted in the current area.</summary>
    public bool NotesAllowed => bind.NotesAllowed;
    /// <summary>Gets whether inline Automap note text entry is active.</summary>
    public bool IsEditingNote => bind.IsEditingNote;
    /// <summary>Gets the live inline Automap note draft text with caret.</summary>
    public string NoteDraftDisplay => text.NoteDraftDisplay;
    /// <summary>Gets the number of visible note cards in the Automap sidebar.</summary>
    public int NoteCount => noteList.VisibleCount;
    /// <summary>Gets the scroll state for the Automap notes list.</summary>
    public ModernListScroll NoteScroll => noteList.Scroll;
    /// <summary>Gets whether the Automap notes list exceeds one visible window.</summary>
    public bool CanScrollNotes => noteList.CanScroll;
    /// <summary>Gets the formatted visible range label for Automap notes.</summary>
    public string NotesRangeLabel => noteList.RangeLabel;
    /// <summary>Gets the current formatted Journal page indicator.</summary>
    public string JournalPageLabel => text.JournalPageLabel;
    /// <summary>Gets the count of visible wrapped lines on the current Journal page.</summary>
    public int JournalLineCount => text.JournalLineCount;

    /// <summary>Gets the visible text for Automap note card <paramref name="slot"/>.</summary>
    public string GetNoteLabel(int slot) => noteList.GetLabel(slot);
    /// <summary>Gets the visible text for Journal line <paramref name="slot"/>.</summary>
    public string GetJournalLine(int slot) => (uint)slot < (uint)journalLines.Length ? journalLines[slot] ?? string.Empty : string.Empty;
    /// <summary>Gets whether Journal line <paramref name="slot"/> is styled as a section header.</summary>
    public bool IsJournalHeader(int slot) => (uint)slot < (uint)journalHeaders.Length && journalHeaders[slot];

    /// <summary>Updates the scroll model from the active <see cref="State"/> and polls Modern controls.</summary>
    public void Update(State activeState, double delta) => Update(activeState, delta, true);

    /// <summary>Updates the scroll model from the active <see cref="State"/> and optionally polls Modern controls.</summary>
    public void Update(State activeState, double delta, bool pollInput)
    {
        bind.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        RefreshHeaderMetadata();

        if (activeState is AutomapState automap)
            UpdateAutomap(automap, delta, pollInput);
        else if (activeState is TravelMapState travel)
        {
            bind.ActiveTab = ModernScrollTab.Tamriel;
            bind.Automap = null;
            bind.Logbook = null;
            bind.IsEditingNote = false;
            travelData.Update(travel, SwitchTab, pollInput);
        }
        else if (activeState is LogbookState logbook)
            UpdateLogbook(logbook, pollInput);
    }

    /// <summary>Switches the active scroll tab via <see cref="AppWorldLifecycle"/>.</summary>
    public void SwitchTab(ModernScrollTab tab)
    {
        if (tab == bind.ActiveTab || !lifecycle.HasActiveWorld)
            return;

        if (tab == ModernScrollTab.LocalMap)
            lifecycle.OpenAutomap();
        else if (tab == ModernScrollTab.Tamriel)
            lifecycle.OpenTravelMap();
        else lifecycle.OpenLogbook();
    }

    /// <summary>Closes the active scroll screen and resumes live 3D gameplay.</summary>
    public void CloseActive()
    {
        if (bind.Automap != null)
            bind.Automap.ModernClose();
        else if (bind.ActiveTab == ModernScrollTab.Tamriel)
            travelData.CloseToLevel();
        else if (bind.Logbook != null)
            bind.Logbook.ModernClose();
    }

    /// <summary>Pans the local Automap by <paramref name="dx"/> / <paramref name="dy"/>.</summary>
    public void PanAutomap(int dx, int dy) => bind.Automap?.ModernPan(dx, dy);
    /// <summary>Recenters the local Automap on the player.</summary>
    public void CenterAutomap() => bind.Automap?.ModernCenter();
    /// <summary>Opens the inline Automap note editor.</summary>
    public void BeginAddNote() => bind.Automap?.ModernBeginAddNote();

    /// <summary>Opens or edits an Automap note at classic screen coordinates <paramref name="sx"/>, <paramref name="sy"/>.</summary>
    public void BeginNoteAtScreenPos(int sx, int sy) => bind.Automap?.ModernBeginNoteAtScreenPos(sx, sy);

    /// <summary>Opens the inline editor for note slot <paramref name="slot"/>.</summary>
    public void EditNoteSlot(int slot)
    {
        var idx = noteList.GetNoteIndex(slot);

        if (bind.Automap != null && idx >= 0)
            bind.Automap.ModernEditNote(idx);
    }

    /// <summary>Scrolls the Automap notes list by <paramref name="delta"/> rows.</summary>
    public void ScrollNotesBy(int delta) => noteList.ScrollBy(delta, bind.Automap);

    /// <summary>Applies mouse wheel scrolling to the Automap notes list.</summary>
    public void ScrollNotesWheel(float wheelY) => noteList.ScrollWheel(wheelY, bind.Automap);

    /// <summary>Sets Automap notes scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetNotesScrollFraction(float fraction) => noteList.SetFraction(fraction, bind.Automap);

    /// <summary>Commits or cancels the inline Automap note editor.</summary>
    public void FinishNoteEdit(bool commit)
    {
        if (commit)
            bind.Automap?.ModernCommitNote();
        else bind.Automap?.ModernCancelNote();
    }

    /// <summary>Steps the Journal page forward or backward by <paramref name="delta"/>.</summary>
    public void StepJournalPage(int delta)
    {
        if (bind.Logbook != null)
            bind.Logbook.SetPage(bind.Logbook.PageIndex + delta);
    }

    /// <summary>Turns Journal pages via mouse wheel delta (<paramref name="wheelY"/> &gt; 0 previous page).</summary>
    public void ScrollJournalWheel(float wheelY)
    {
        if (MathF.Abs(wheelY) < 0.001f || bind.Logbook == null)
            return;

        text.JournalWheelRem -= wheelY;
        var steps = (int)MathF.Truncate(text.JournalWheelRem);

        if (steps == 0)
            return;

        text.JournalWheelRem -= steps;
        StepJournalPage(steps);
    }

    /// <summary>Clears cached references when unmounting the scroll view.</summary>
    public void Reset()
    {
        bind.Automap = null;
        bind.Logbook = null;
        text.JournalWheelRem = 0f;
        noteList.Reset();
        travelData.Reset();
    }

    private void RefreshHeaderMetadata()
    {
        var session = lifecycle.ActiveWorld?.Get<WorldSession>();

        if (session == null)
            return;

        var loc = session.Geography.Location;
        text.LocationTitle = !string.IsNullOrWhiteSpace(loc.LocationName)
            ? loc.LocationName
            : (!session.Quests.EscapedStartDungeon ? "Imperial Dungeons" : "Tamriel");
        var day = (int)((session.Clock.TotalMinutes % WorldClock.MinutesPerMonth) / WorldClock.MinutesPerDay) + 1;
        var hour24 = session.Clock.Hour;
        var minute = session.Clock.MinuteOfDay % WorldClock.MinutesPerHour;
        var hour12 = hour24 % 12 == 0 ? 12 : hour24 % 12;
        var amPm = hour24 < 12 ? "AM" : "PM";
        text.DateSubtitle = $"Day {day} - {hour12}:{minute:D2} {amPm}";
    }

    private void UpdateAutomap(AutomapState automap, double delta, bool pollInput)
    {
        bind.ActiveTab = ModernScrollTab.LocalMap;
        bind.Automap = automap;
        bind.Logbook = null;
        travelData.Reset();
        bind.NotesAllowed = automap.AreNotesAllowed;
        bind.IsEditingNote = automap.Runtime.NoteEdit.EditingNote;
        text.NoteDraftDisplay = bind.IsEditingNote ? $"{automap.Runtime.NoteEdit.DraftNote}_" : string.Empty;

        noteList.Populate(automap);
        automap.ModernDrawPixels();
        bind.AutomapTexture = dynamicSprites.UpdateCroppedClassicView(
            appFramebuffer.Screen,
            AutomapRules.ViewportOriginX,
            AutomapRules.ViewportOriginY,
            AutomapRules.ViewCols * AutomapRules.CellPixels,
            AutomapRules.ViewRows * AutomapRules.CellPixels);

        if (!pollInput || bind.IsEditingNote)
            return;

        noteList.ScrollStick(modernControls.MenuScroll.Value.Y, (float)delta, automap);

        if (modernControls.AutomapClose.WasPressed || modernControls.MenuCancel.WasPressed) { automap.ModernClose(); return; }
        if (modernControls.MenuTabNext.WasPressed) { SwitchTab(ModernScrollTab.Tamriel); return; }
        if (modernControls.MenuTabPrev.WasPressed) { SwitchTab(ModernScrollTab.Journal); return; }

        if (modernControls.AutomapCenter.WasPressed) automap.ModernCenter();
        else if (modernControls.AutomapAddNote.WasPressed) automap.ModernBeginAddNote();

        StepAutomapPan(automap, delta);
    }

    private void StepAutomapPan(AutomapState automap, double delta)
    {
        var panStep = modernControls.AutomapPan.DigitalStep;

        if (panStep.X != 0 || panStep.Y != 0)
        {
            automap.ModernPan(panStep.X, panStep.Y);
            text.PanTimer = 0.0;
            return;
        }

        var panVec = modernControls.AutomapPan.Value;

        if (MathF.Abs(panVec.X) < 0.35f && MathF.Abs(panVec.Y) < 0.35f)
        {
            text.PanTimer = 0.0;
            return;
        }

        text.PanTimer += delta;

        if (text.PanTimer < 0.08)
            return;

        text.PanTimer = 0.0;
        var dx = panVec.X > 0.35f ? 1 : (panVec.X < -0.35f ? -1 : 0);
        var dy = panVec.Y > 0.35f ? 1 : (panVec.Y < -0.35f ? -1 : 0);
        automap.ModernPan(dx, dy);
    }

    private void UpdateLogbook(LogbookState logbook, bool pollInput)
    {
        bind.ActiveTab = ModernScrollTab.Journal;
        bind.Automap = null;
        bind.Logbook = logbook;
        bind.IsEditingNote = false;
        travelData.Reset();
        text.JournalPageLabel = $"Page {logbook.PageIndex + 1} / {logbook.PageCount}";

        var lines = logbook.WrappedLines;
        var start = logbook.PageIndex * MaxVisibleJournalLines;
        var count = 0;

        for (var i = 0; i < MaxVisibleJournalLines; i++)
        {
            var idx = start + i;

            if (idx < lines.Count)
            {
                journalLines[i] = lines[idx].Text;
                journalHeaders[i] = lines[idx].Color != 0xC6 && lines[idx].Color != 0x00 && lines[idx].Color < 0xC0;
                count++;
            }
            else
            {
                journalLines[i] = string.Empty;
                journalHeaders[i] = false;
            }
        }

        text.JournalLineCount = count;

        if (!pollInput)
            return;

        if (modernControls.MenuCancel.WasPressed) { logbook.ModernClose(); return; }
        if (modernControls.MenuTabPrev.WasPressed) { SwitchTab(ModernScrollTab.Tamriel); return; }
        if (modernControls.MenuTabNext.WasPressed) { SwitchTab(ModernScrollTab.LocalMap); return; }

        var nav = modernControls.MenuNavigate.DigitalStep;
        var adj = modernControls.MenuAdjust.DigitalStep;

        if (nav.X > 0 || adj > 0)
            StepJournalPage(1);
        else if (nav.X < 0 || adj < 0)
            StepJournalPage(-1);
    }

    private struct ScrollBindState
    {
        public ModernScrollTab ActiveTab;
        public AutomapState? Automap;
        public LogbookState? Logbook;
        public Texture2D? AutomapTexture;
        public bool IsGamepadActive;
        public bool NotesAllowed;
        public bool IsEditingNote;
    }

    private struct ScrollTextState
    {
        public string LocationTitle;
        public string DateSubtitle;
        public string NoteDraftDisplay;
        public string JournalPageLabel;
        public int JournalLineCount;
        public float JournalWheelRem;
        public double PanTimer;
    }
}
