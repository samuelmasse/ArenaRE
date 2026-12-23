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

    /// <summary>Populates and alphabetically sorts <paramref name="matches"/> under <paramref name="heading"/>.</summary>
    public void Populate(IReadOnlyList<CityBuildingInfo> matches, string heading)
    {
        Clear();
        var rawNames = new string[matches.Count];

        for (var i = 0; i < matches.Count; i++)
        {
            choices.Add(matches[i]);
            rawNames[i] = matches[i].GeneratedName;
        }

        var (sortedNames, perm) = LevelNpcTalkRules.SortPackedNames(rawNames, true);

        for (var i = 0; i < sortedNames.Length; i++)
        {
            labels.Add(sortedNames[i]);
            order.Add(perm[i]);
        }

        title = heading;
    }

    /// <summary>Resolves sorted row index <paramref name="picked"/> back to its <see cref="CityBuildingInfo"/>.</summary>
    public CityBuildingInfo ResolveChoice(int picked)
    {
        var origIdx = picked < order.Count && (uint)order[picked] < (uint)choices.Count ? order[picked] : picked;
        return choices[origIdx];
    }
}
