namespace ArenaRE;

/// <summary>Captures pre-tick camera, door, actor, and projectile states for smooth sub-tick Modern rendering.</summary>
[Level]
public class LevelRenderSnapshot(
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelClassicRasterizer rasterizer,
    LevelActorBag actorBag,
    LevelProjectileBag projectileBag)
{
    private const float HeadingToRadians = (float)(2.0 * Math.PI / 512.0);
    private const float SnapThresholdUnits = 256f;

    private readonly Dictionary<EntMutIdx, Vec3i> prevActorPositions = [];
    private readonly Dictionary<EntMutIdx, Vec3i> prevProjectilePositions = [];
    private readonly Dictionary<int, byte> prevDoorProgress = [];
    private CameraPoseState prevCamera;
    private bool hasSnapshot;

    /// <summary>Resets all captured interpolation history (call on level load, floor change, or teleport).</summary>
    public void Reset()
    {
        prevActorPositions.Clear();
        prevProjectilePositions.Clear();
        prevDoorProgress.Clear();
        hasSnapshot = false;
    }

    /// <summary>Snapshots current camera pose, doors, actors, and projectiles before an 18.2 Hz tick runs.</summary>
    public void CapturePreTick()
    {
        prevCamera = ReadCurrentCameraPose();
        CaptureEntBagPositions(actorBag.Ents, prevActorPositions);
        CaptureEntBagPositions(projectileBag.Ents, prevProjectilePositions);
        CaptureOpenDoors();
        hasSnapshot = true;
    }

    /// <summary>Computes the smoothly interpolated Modern camera pose for sub-tick fraction <paramref name="alpha"/>.</summary>
    public InterpolatedCameraPose ComputeInterpolatedCamera(float alpha)
    {
        var cur = ReadCurrentCameraPose();
        var t = Math.Clamp(alpha, 0f, 1f);

        if (!hasSnapshot || ShouldSnapCamera(in prevCamera, in cur))
        {
            return new(
                cur.CamX,
                cur.CamZ,
                cur.EyeHeight + cur.WaterBobOffset * 0.5f,
                cur.Heading * HeadingToRadians,
                cur.Heading);
        }

        var camX = prevCamera.CamX + (cur.CamX - prevCamera.CamX) * t;
        var camZ = prevCamera.CamZ + (cur.CamZ - prevCamera.CamZ) * t;
        var prevEye = prevCamera.EyeHeight + prevCamera.WaterBobOffset * 0.5f;
        var curEye = cur.EyeHeight + cur.WaterBobOffset * 0.5f;
        var eyeUp = prevEye + (curEye - prevEye) * t;
        var dHeading = ShortestHeadingDelta(prevCamera.Heading, cur.Heading);
        var heading = WrapHeading(prevCamera.Heading + dHeading * t);
        return new(camX, camZ, eyeUp, heading * HeadingToRadians, heading);
    }

    /// <summary>Interpolates an actor Ent position smoothly across <paramref name="alpha"/>.</summary>
    public Vec3 LerpActorPosition(EntMutIdx ent, float alpha) =>
        LerpEntPosition(ent, prevActorPositions, alpha);

    /// <summary>Interpolates a projectile Ent position smoothly across <paramref name="alpha"/>.</summary>
    public Vec3 LerpProjectilePosition(EntMutIdx ent, float alpha) =>
        LerpEntPosition(ent, prevProjectilePositions, alpha);

    /// <summary>Interpolates a MAP1 door open progress (0..8) smoothly across <paramref name="alpha"/>.</summary>
    public float LerpDoorProgress(int cellIdx, int currentProgress, float alpha)
    {
        if (!hasSnapshot || !prevDoorProgress.TryGetValue(cellIdx, out var prev))
            return currentProgress;

        if (Math.Abs(currentProgress - prev) > 2)
            return currentProgress;

        return prev + (currentProgress - prev) * Math.Clamp(alpha, 0f, 1f);
    }

    private CameraPoseState ReadCurrentCameraPose()
    {
        var heading = motor.Heading & 0x01FF;
        var rawX = motor.Position.X;
        var rawZ = motor.Position.Y;

        if (motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics))
        {
            var opposite = (heading + 0x0100) & 0x01FF;
            var (dx, dz) = rasterizer.ComputeEyeBehindOffset(opposite);
            rawX = (ushort)(rawX + dx);
            rawZ = (ushort)(rawZ + dz);
        }

        return new()
        {
            CamX = rawX,
            CamZ = rawZ,
            EyeHeight = motor.Position.Z,
            Heading = heading,
            WaterBobOffset = motor.Bob.WaterBobOffset,
        };
    }

    private void CaptureOpenDoors()
    {
        prevDoorProgress.Clear();
        var mapW = Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim);
        var mapD = Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim);
        var wallPlane = grid.WallPlane;

        for (var row = 0; row < mapD; row++)
        {
            var rowBase = row << 7;

            for (var col = 0; col < mapW; col++)
            {
                var cellIdx = rowBase | col;
                var word = wallPlane[cellIdx];

                if ((word >> 12) == 0xB)
                    prevDoorProgress[cellIdx] = (byte)((word >> 9) & 0x07);
            }
        }
    }

    private static void CaptureEntBagPositions(ReadOnlySpan<EntMutIdx> ents, Dictionary<EntMutIdx, Vec3i> destination)
    {
        destination.Clear();

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive)
                destination[ent] = ent.Position;
        }
    }

    private Vec3 LerpEntPosition(EntMutIdx ent, Dictionary<EntMutIdx, Vec3i> prevMap, float alpha)
    {
        var cur = ent.Position;

        if (!hasSnapshot || !prevMap.TryGetValue(ent, out var prev))
            return new(cur.X, cur.Y, cur.Z);

        var dx = cur.X - prev.X;
        var dy = cur.Y - prev.Y;
        var dz = cur.Z - prev.Z;

        if (MathF.Abs(dx) > SnapThresholdUnits || MathF.Abs(dy) > SnapThresholdUnits || MathF.Abs(dz) > SnapThresholdUnits)
            return new(cur.X, cur.Y, cur.Z);

        var t = Math.Clamp(alpha, 0f, 1f);
        return new(prev.X + dx * t, prev.Y + dy * t, prev.Z + dz * t);
    }

    private static bool ShouldSnapCamera(in CameraPoseState a, in CameraPoseState b) =>
        MathF.Abs(b.CamX - a.CamX) > SnapThresholdUnits
        || MathF.Abs(b.CamZ - a.CamZ) > SnapThresholdUnits
        || MathF.Abs(b.EyeHeight - a.EyeHeight) > SnapThresholdUnits;

    private static float ShortestHeadingDelta(float from, float to)
    {
        var diff = to - from;

        if (diff > 256f)
            diff -= 512f;
        else if (diff < -256f)
            diff += 512f;

        return diff;
    }

    private static float WrapHeading(float heading)
    {
        var wrapped = heading % 512f;
        return wrapped < 0f ? wrapped + 512f : wrapped;
    }

    private struct CameraPoseState
    {
        public float CamX;
        public float CamZ;
        public float EyeHeight;
        public float Heading;
        public float WaterBobOffset;
    }
}

/// <summary>Smoothly interpolated world camera pose for Modern Vulkan 3D rendering.</summary>
public readonly record struct InterpolatedCameraPose(
    float CamX,
    float CamZ,
    float EyeUp,
    float HeadingRad,
    float HeadingSteps);
