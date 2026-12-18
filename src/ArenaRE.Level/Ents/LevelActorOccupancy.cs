namespace ArenaRE;

/// <summary>Tracks the 8 active creature tile occupancy squares synced by <see cref="LevelAiSystem"/>.</summary>
[Level]
public class LevelActorOccupancy(LevelActorBag actors)
{
    public const int ActiveSlotCount = 8;

    private readonly int[] activeSquares = [-1, -1, -1, -1, -1, -1, -1, -1];
    private bool hasActiveSquares;

    /// <summary>Gets or sets whether <see cref="ActiveSquares"/> is actively synced by AI.</summary>
    public bool HasActiveSquares
    {
        get => hasActiveSquares;
        set => hasActiveSquares = value;
    }

    /// <summary>Gets the 8 active creature tile keys (<c>(tileY &lt;&lt; 7) | tileX</c>, or <c>-1</c> when empty).</summary>
    public ReadOnlySpan<int> ActiveSquares => activeSquares;

    /// <summary>Updates creature occupancy slot <paramref name="index"/> (<c>0..7</c>).</summary>
    public void SetActiveSquare(int index, int packedSquare)
    {
        if ((uint)index < (uint)activeSquares.Length)
            activeSquares[index] = packedSquare;
    }

    /// <summary>Clears all 8 creature occupancy entries to <c>-1</c>.</summary>
    public void ClearActiveSquares() => activeSquares.AsSpan().Fill(-1);

    /// <summary>Tests whether a live creature occupies the map tile at (<paramref name="worldX"/>, <paramref name="worldY"/>).</summary>
    public bool IsCreatureBlocking(int worldX, int worldY)
    {
        var tileX = worldX >> 7;
        var tileY = worldY >> 7;

        if (hasActiveSquares)
        {
            var packed = (tileY << 7) | tileX;

            for (var i = 0; i < activeSquares.Length; i++)
            {
                if (activeSquares[i] == packed)
                    return true;
            }

            return false;
        }

        var ents = actors.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.Kind != LevelEntKind.Creature || (ent.Flags & LevelEntFlags.Dead) != 0 || ent.Hp <= 0)
                continue;

            if ((ent.Position.X >> 7) == tileX && (ent.Position.Y >> 7) == tileY)
                return true;
        }

        return false;
    }
}
