namespace ArenaRE;

/// <summary>Applies break-in interior mutations to the active level grid and ECS flats.</summary>
[Level]
public class LevelBreakInRules(LevelVoxelGrid grid, LevelEntArena arena, LevelFlatBag flatBag)
{
    private const int KeeperFlatItemId = 15;

    /// <summary>Clears shopkeeper flat sprites from the wall plane and disposes their ECS Ents during an after-hours break-in.</summary>
    public void ClearBreakInShopkeeperFlats()
    {
        var inf = grid.Meta.Inf;

        if (inf == null || !inf.ItemFlats.TryGetValue(KeeperFlatItemId, out var keeperFlat))
            return;

        var walls = grid.WallPlane;

        for (var i = 0; i < walls.Length; i++)
        {
            if (LevelVoxelGrid.ClassifyWall(walls[i]) == VoxelWallKind.FlatSprite && (walls[i] & 0xFF) == keeperFlat)
                walls[i] = 0;
        }

        var flats = flatBag.Ents;
        var toDispose = new List<EntMutIdx>();

        for (var i = 0; i < flats.Length; i++)
        {
            if (flats[i].FlatIndex == keeperFlat)
                toDispose.Add(flats[i]);
        }

        for (var i = 0; i < toDispose.Count; i++)
            arena.TryDispose(toDispose[i]);
    }
}
