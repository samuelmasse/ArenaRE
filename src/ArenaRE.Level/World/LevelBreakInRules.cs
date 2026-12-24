namespace ArenaRE;

/// <summary>Applies break-in interior mutations to the active level grid and ECS flats.</summary>
[Level]
public class LevelBreakInRules(LevelVoxelGrid grid, LevelEntArena arena, LevelFlatBag flatBag)
{
    private const int KeeperFlatItemId = 15;
    private const int SayingFlatItemIdBase = 83;
    private const int SayingFlatItemCount = 8;

    /// <summary>Clears shopkeeper and patron flat sprites from the wall plane and disposes their ECS Ents during an after-hours break-in.</summary>
    public void ClearBreakInShopkeeperFlats()
    {
        var inf = grid.Meta.Inf;

        if (inf == null || inf.ItemFlats.Count == 0)
            return;

        Span<bool> clearFlat = stackalloc bool[256];
        var anyClearFlat = false;

        if (inf.ItemFlats.TryGetValue(KeeperFlatItemId, out var keeperFlat) && (uint)keeperFlat < 256u)
        {
            clearFlat[keeperFlat] = true;
            anyClearFlat = true;
        }

        for (var itemId = SayingFlatItemIdBase; itemId < SayingFlatItemIdBase + SayingFlatItemCount; itemId++)
        {
            if (inf.ItemFlats.TryGetValue(itemId, out var flatIdx) && (uint)flatIdx < 256u)
            {
                clearFlat[flatIdx] = true;
                anyClearFlat = true;
            }
        }

        if (!anyClearFlat)
            return;

        var walls = grid.WallPlane;

        for (var i = 0; i < walls.Length; i++)
        {
            if (LevelVoxelGrid.ClassifyWall(walls[i]) == VoxelWallKind.FlatSprite && clearFlat[walls[i] & 0xFF])
                walls[i] = 0;
        }

        var flats = flatBag.Ents;
        var toDispose = new List<EntMutIdx>();

        for (var i = 0; i < flats.Length; i++)
        {
            var flatIdx = flats[i].FlatIndex;

            if ((uint)flatIdx < 256u && clearFlat[flatIdx])
                toDispose.Add(flats[i]);
        }

        for (var i = 0; i < toDispose.Count; i++)
            arena.TryDispose(toDispose[i]);
    }
}
