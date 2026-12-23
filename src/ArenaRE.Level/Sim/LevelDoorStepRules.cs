namespace ArenaRE;

/// <summary>Pure voxel door animation step transitions, wall-word packing, and occlusion helpers.</summary>
public static class LevelDoorStepRules
{
    public const int DoorNearRadius = 2;

    /// <summary>Returns whether a neighboring wall voxel occludes a door face during dual-face stepping.</summary>
    public static bool IsNeighborOccluding(ushort nbWord) =>
        (nbWord & 0xFF) == (nbWord >> 8) && ((short)nbWord > 0 || (nbWord >> 12) == 0xD);

    /// <summary>Packs updated door opening progress (0..7) and closing bit into a voxel door wall word.</summary>
    public static ushort PackDoorWallWord(ushort wall, int progress, bool closing) =>
        (ushort)((wall & 0xF0FF) | ((progress & 0x07) << 9) | (closing ? 0x0100 : 0));

    /// <summary>Encodes tile coordinates into classic DOS spatial sound tile-word format.</summary>
    public static int PackDoorSoundTileWord(Vec2i tile) =>
        ((tile.Y & 0xFF) << 8) | ((tile.X & 0x7F) << 1);

    /// <summary>Computes the next door progress, closing flag, step-sound flag, and close completion for one door step.</summary>
    public static (int NextProgress, bool NextClosing, bool PlayStepSound, bool JustClosed) AdvanceDoorStep(
        ushort wall, Vec2i tile, int playerCol, int playerRow)
    {
        var progress = (wall >> 9) & 0x07;
        var isClosing = (wall & 0x0100) != 0;
        var playerNear = Math.Abs(playerCol - tile.X) <= DoorNearRadius
            && Math.Abs(playerRow - tile.Y) <= DoorNearRadius;
        var stepDelta = playerNear || !isClosing ? 1 : -1;
        var nextClosing = !playerNear && isClosing;
        var playStepSound = !playerNear && !isClosing;
        var nextProgress = progress + stepDelta;

        if (nextProgress >= 7)
        {
            nextProgress = 7;

            if (!playerNear)
                nextClosing = true;
        }

        return (Math.Max(0, nextProgress), nextClosing, playStepSound, nextProgress <= 0);
    }
}
