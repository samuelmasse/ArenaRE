namespace ArenaRE;

/// <summary>Sorted building entries populated when opening the <c>Where is...</c> specific named place picker.</summary>
public class NpcTalkSpecificList
{
    private readonly List<CityBuildingInfo> choices = [];
    private readonly List<string> labels = [];
    private readonly List<int> order = [];

    /// <summary>Gets the unsorted matching city building records.</summary>
    public List<CityBuildingInfo> Choices => choices;

    /// <summary>Gets the alphabetically sorted building display labels.</summary>
    public List<string> Labels => labels;

    /// <summary>Gets the index mapping from sorted label position back into <see cref="Choices"/>.</summary>
    public List<int> Order => order;

    /// <summary>Clears all cached building choices and sorted labels.</summary>
    public void Clear()
    {
        choices.Clear();
        labels.Clear();
        order.Clear();
    }
}
