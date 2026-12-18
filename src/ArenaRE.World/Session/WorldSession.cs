namespace ArenaRE;

/// <summary>Playthrough-scoped world facade exposing core world services, static loading, and active CITYDATA.</summary>
[World]
public class WorldSession(
    AppArenaContent content,
    ArenaRng rng,
    WorldClock clock,
    WorldPlayer player,
    WorldGeography geography,
    WorldTextEngine textEngine,
    WorldQuests quests,
    WorldSessionState state)
{
    /// <summary>Gets the verified Arena application content catalog and archive.</summary>
    public AppArenaContent Content => content;
    /// <summary>Gets the active RNG stream.</summary>
    public ArenaRng Rng => rng;
    /// <summary>Gets the active Tamriel clock.</summary>
    public WorldClock Clock => clock;
    /// <summary>Gets the active player state.</summary>
    public WorldPlayer Player => player;
    /// <summary>Gets the active Tamriel geography state.</summary>
    public WorldGeography Geography => geography;
    /// <summary>Gets the TEMPLATE.DAT text macro expander.</summary>
    public WorldTextEngine TextEngine => textEngine;
    /// <summary>Gets the Main Quest and sidequest tracker.</summary>
    public WorldQuests Quests => quests;
    /// <summary>Gets grouped session state (archive, flags, carryover, and save staging).</summary>
    public WorldSessionState State => state;
    /// <summary>Gets the active CITYDATA table, preferring save-loaded CITYDATA over static CITYDATA.65.</summary>
    public CityDataTable? ActiveCityData => state.Save.Meta.SavedCityData ?? geography.CityData;

    /// <summary>Sets or clears the save-persisted CITYDATA override holding discovered dungeon flags.</summary>
    public void SetActiveCityData(CityDataTable? cityData) => state.Save.Meta.SavedCityData = cityData;

    /// <summary>Loads static world data (CITYDATA, TEMPLATE.DAT, SPELLS.LST) from the mounted archive.</summary>
    public void LoadStaticData()
    {
        geography.LoadCityData();
        textEngine.Load();
        state.Archive.StandardSpells.Clear();
        state.Archive.CustomSpells.Clear();
        state.Save.Meta.SavedCityData = null;

        if (!content.IsLoaded)
            return;

        if (content.Archive.TryReadAllBytes("SPELLS.LST", out var spellBytes)
            || content.Archive.TryReadAllBytes("SPELLSG.65", out spellBytes))
            state.Archive.StandardSpells.AddRange(SpellListDat.Parse(spellBytes));
    }
}
