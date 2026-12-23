namespace ArenaRE;

/// <summary>Manages the scrollable list of up to 64 occupied Automap notes for <see cref="ModernScrollData"/>.</summary>
internal class ModernScrollNoteList
{
    private readonly string[] labels = new string[ModernScrollData.MaxVisibleNotes];
    private readonly int[] indices = new int[ModernScrollData.MaxVisibleNotes];
    private ModernListScroll scroll;

    public int VisibleCount => scroll.VisibleCount;
    public ModernListScroll Scroll => scroll;
    public bool CanScroll => scroll.CanScroll;
    public string RangeLabel => scroll.FormatRange();

    public string GetLabel(int slot) => (uint)slot < (uint)labels.Length ? labels[slot] ?? string.Empty : string.Empty;

    public int GetNoteIndex(int slot) => (uint)slot < (uint)scroll.VisibleCount ? indices[slot] : -1;

    public void Reset() => scroll.Reset(ModernScrollData.MaxVisibleNotes);

    public bool ScrollBy(int delta, AutomapState? automap)
    {
        if (!scroll.ScrollBy(delta))
            return false;

        if (automap != null)
            Populate(automap);

        return true;
    }

    public bool ScrollWheel(float wheelY, AutomapState? automap)
    {
        if (!scroll.ScrollByWheel(wheelY))
            return false;

        if (automap != null)
            Populate(automap);

        return true;
    }

    public bool ScrollStick(float stickY, float delta, AutomapState? automap)
    {
        if (!scroll.ScrollByStick(stickY, delta))
            return false;

        if (automap != null)
            Populate(automap);

        return true;
    }

    public bool SetFraction(float fraction, AutomapState? automap)
    {
        if (!scroll.SetFraction(fraction))
            return false;

        if (automap != null)
            Populate(automap);

        return true;
    }

    public void Populate(AutomapState automap)
    {
        var notes = automap.Runtime.Notes;
        var total = 0;

        for (var i = 0; i < notes.Count; i++)
        {
            if (notes[i].IsOccupied)
                total++;
        }

        scroll.SyncTotal(total, ModernScrollData.MaxVisibleNotes);
        var seen = 0;
        var vis = 0;

        for (var i = 0; i < notes.Count && vis < scroll.VisibleCount; i++)
        {
            if (!notes[i].IsOccupied)
                continue;

            if (seen >= scroll.ScrollOffset)
            {
                indices[vis] = i;
                labels[vis] = notes[i].Text;
                vis++;
            }

            seen++;
        }
    }
}
