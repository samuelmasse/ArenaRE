namespace ArenaRE;

/// <summary>Static 16x16 sub-tile collision shape masks, neighbor stamp offsets, and shape stamping.</summary>
internal static class VoxelCollisionShapes
{
    private static readonly byte[] ShapeSolid = BuildSolidShape();
    private static readonly byte[] ShapeFlat = BuildFlatShape();
    private static readonly byte[] ShapeHalfA = BuildHalfAShape();
    private static readonly byte[] ShapeHalfB = BuildHalfBShape();

    internal static readonly (int Dx, int Dy)[] AheadTileDeltas = [(0, 1), (1, 0), (0, -1), (-1, 0)];
    internal static readonly NeighborStamp[] PlayerNeighbors = CreateNeighborStamps(11);
    internal static readonly NeighborStamp[] CreatureNeighbors = CreateNeighborStamps(13);

    /// <summary>Stamps a 16x16 collision shape into <paramref name="mask256"/> shifted by col/row offsets.</summary>
    internal static void StampCollisionShape(Span<byte> mask256, int colShift, int rowShift, int shapeKind, byte fillByte)
    {
        var shape = GetShapeBytes(shapeKind);

        if (shape == null || mask256.Length < VoxelCollisionRules.CollisionMaskBytes)
            return;

        var rowOffset = rowShift << 4;
        var srcRowOff = 0;

        for (var row = 0; row < VoxelCollisionRules.CollisionMaskDim; row++)
        {
            if (rowOffset >= 0 && rowOffset < VoxelCollisionRules.CollisionMaskBytes)
                StampMaskRow(mask256, shape, rowOffset, srcRowOff, colShift, fillByte);

            srcRowOff += VoxelCollisionRules.CollisionMaskDim;
            rowOffset += VoxelCollisionRules.CollisionMaskDim;
        }
    }

    private static void StampMaskRow(
        Span<byte> mask256,
        byte[] shape,
        int rowOffset,
        int srcRowOff,
        int colShift,
        byte fillByte)
    {
        var dstOff = rowOffset;
        var srcOff = srcRowOff;
        var copyCount = VoxelCollisionRules.CollisionMaskDim;

        if (colShift > 0)
        {
            dstOff += colShift;
            copyCount = VoxelCollisionRules.CollisionMaskDim - colShift;
        }
        else if (colShift < 0)
        {
            copyCount = VoxelCollisionRules.CollisionMaskDim + colShift;
            srcOff -= colShift;
        }

        for (var col = 0; col < copyCount; col++)
        {
            if (shape[srcOff + col] != 0)
                mask256[dstOff + col] = fillByte;
        }
    }

    private static byte[]? GetShapeBytes(int shapeKind) => shapeKind switch
    {
        VoxelCollisionRules.ShapeKindSolid => ShapeSolid,
        VoxelCollisionRules.ShapeKindFlat => ShapeFlat,
        VoxelCollisionRules.ShapeKindHalfA => ShapeHalfA,
        VoxelCollisionRules.ShapeKindHalfB => ShapeHalfB,
        _ => null,
    };

    private static NeighborStamp[] CreateNeighborStamps(int shiftMagnitude)
    {
        var stamps = new NeighborStamp[9];
        var idx = 0;

        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                stamps[idx] = new(dx, dy, dx * shiftMagnitude, dy * shiftMagnitude, (byte)(9 - idx));
                idx++;
            }
        }

        return stamps;
    }

    private static byte[] BuildSolidShape()
    {
        var shape = new byte[VoxelCollisionRules.CollisionMaskBytes];
        shape.AsSpan().Fill(0xFF);
        return shape;
    }

    private static byte[] BuildFlatShape()
    {
        var shape = new byte[VoxelCollisionRules.CollisionMaskBytes];

        for (var r = 4; r <= 11; r++)
        {
            var dist = r <= 7 ? 7 - r : r - 8;

            for (var c = 4 + dist; c <= 11 - dist; c++)
                shape[(r << 4) | c] = 0xFF;
        }

        return shape;
    }

    private static byte[] BuildHalfAShape()
    {
        var shape = new byte[VoxelCollisionRules.CollisionMaskBytes];

        for (var r = 0; r < VoxelCollisionRules.CollisionMaskDim; r++)
        {
            for (var c = 0; c < VoxelCollisionRules.CollisionMaskDim; c++)
            {
                if (Math.Abs(c - r) <= 3)
                    shape[(r << 4) | c] = 0xFF;
            }
        }

        return shape;
    }

    private static byte[] BuildHalfBShape()
    {
        var shape = new byte[VoxelCollisionRules.CollisionMaskBytes];

        for (var r = 0; r < VoxelCollisionRules.CollisionMaskDim; r++)
        {
            for (var c = 0; c < VoxelCollisionRules.CollisionMaskDim; c++)
            {
                if (Math.Abs(c + r - 15) <= 3)
                    shape[(r << 4) | c] = 0xFF;
            }
        }

        return shape;
    }

    internal readonly record struct NeighborStamp(int Dx, int Dy, int ColShift, int RowShift, byte DefaultFill);
}
