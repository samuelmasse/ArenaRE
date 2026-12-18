namespace ArenaRE;

/// <summary>Tracks dungeon area music selection, animated flat stepping, and static flat removal.</summary>
[Level]
public class LevelSimulationAtmosphere(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelEntArena arena,
    LevelFlatBag flats)
{
    private int lastDungeonSongLevel = -1;
    private string? activeDungeonSongTrack;

    /// <summary>Gets the canonical <c>.XMI</c> filename corresponding to <see cref="ActiveDungeonSongTrack"/>.</summary>
    public string? ActiveDungeonXmiTrack =>
        activeDungeonSongTrack is { Length: >= 2 } s && s[1] is >= '1' and <= '5'
            ? $"DUNGEON{s[1]}.XMI"
            : null;

    /// <summary>Gets or sets the selected dungeon music track code (e.g. <c>F2KZZ</c>).</summary>
    public string? ActiveDungeonSongTrack
    {
        get => activeDungeonSongTrack;
        set => activeDungeonSongTrack = value;
    }

    /// <summary>Gets or sets the cached dungeon floor level index used for music selection (-1 = none).</summary>
    public int LastDungeonSongLevel
    {
        get => lastDungeonSongLevel;
        set => lastDungeonSongLevel = value;
    }

    /// <summary>Rolls a dungeon track selection whenever entering a new dungeon floor.</summary>
    public void UpdateAreaMusic()
    {
        if (grid.Meta.AreaKind is not (ArenaAreaKind.StartDungeon or ArenaAreaKind.Dungeon))
            return;

        var curLevel = session.Geography.Place.CurrentFloorLevel;

        if (curLevel == lastDungeonSongLevel)
            return;

        lastDungeonSongLevel = curLevel;
        var roll = session.Rng.Next();
        var digit = (char)(((roll & 0xFF) % 5) + '1');

        if (string.IsNullOrEmpty(activeDungeonSongTrack))
            activeDungeonSongTrack = $"F{digit}KZZ";
    }

    /// <summary>Advances animated non-effect flats every fourth gameplay tick.</summary>
    public void StepAnimatedFlats(int tickCounter)
    {
        if ((tickCounter & 0x03) != 0)
            return;

        var ents = flats.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if ((ent.Flags & LevelEntFlags.Animated) != 0 && (ent.Flags & LevelEntFlags.EffectFlat) == 0)
                ent.AnimFrame++;
        }
    }

    /// <summary>Removes any static flat Ent at (<paramref name="tx"/>, <paramref name="ty"/>, <paramref name="flatIndex"/>).</summary>
    public bool RemoveStaticFlat(int tx, int ty, int flatIndex)
    {
        List<EntMutIdx>? toDispose = null;
        var ents = flats.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.Kind != LevelEntKind.StaticFlat || ent.FlatIndex != flatIndex)
                continue;

            if ((ent.Position.X >> 7) == tx && (ent.Position.Y >> 7) == ty)
            {
                toDispose ??= [];
                toDispose.Add(ent);
            }
        }

        if (toDispose == null)
            return false;

        for (var i = 0; i < toDispose.Count; i++)
            arena.TryDispose(toDispose[i]);

        return true;
    }
}
