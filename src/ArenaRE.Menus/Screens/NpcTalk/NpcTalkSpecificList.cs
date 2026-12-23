namespace ArenaRE;

/// <summary>Sorted building entries populated when opening the <c>Where is...</c> specific named place picker.</summary>
public class NpcTalkSpecificList
{
    private readonly List<CityBuildingInfo> choices = [];
    private readonly List<string> labels = [];
    private readonly List<int> order = [];
    private string title = string.Empty;

    /// <summary>Gets the unsorted matching city building records.</summary>
    public List<CityBuildingInfo> Choices => choices;

    /// <summary>Gets the alphabetically sorted building display labels.</summary>
    public List<string> Labels => labels;

    /// <summary>Gets the index mapping from sorted label position back into <see cref="Choices"/>.</summary>
    public List<int> Order => order;

    /// <summary>Gets a writable reference to the heading displayed on the specific named building picker.</summary>
    public ref string Title => ref title;

    /// <summary>Clears all cached building choices, sorted labels, and heading title.</summary>
    public void Clear()
    {
        choices.Clear();
        labels.Clear();
        order.Clear();
        title = string.Empty;
    }
}
