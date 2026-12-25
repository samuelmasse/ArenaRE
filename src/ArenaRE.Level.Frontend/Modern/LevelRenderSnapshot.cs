namespace ArenaRE;

/// <summary>Captures staged and presented pre-tick camera, light, voxel, door, actor, flat, loot, and projectile states.</summary>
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

    private static readonly List<ActorFrameSnapshot> EmptyActors = [];
    private static readonly List<FlatFrameSnapshot> EmptyFlats = [];
    private static readonly List<LootFrameSnapshot> EmptyLoot = [];
    private static readonly List<ProjectileFrameSnapshot> EmptyProjectiles = [];

    private SnapshotSlot staged;
    private SnapshotSlot presented;
    private LiveLookState liveLook;

    /// <summary>Gets whether the player's weapon is currently drawn.</summary>
    public bool IsWeaponDrawn => motor.IsWeaponDrawn;

    /// <summary>Gets the live post-physics player heading in 0..511 steps for Classic UI compass matching.</summary>
    public int LiveCompassHeading => motor.Heading & 0x01FF;

    /// <summary>Gets whether a pre-tick snapshot is available for frame-synced Modern rendering.</summary>
    public bool HasPreTickSnapshot => presented.Valid || staged.Valid;

    /// <summary>Gets whether the active pre-tick snapshot includes a captured lighting snapshot.</summary>
    public bool HasLightSnapshot => presented.Valid ? presented.HasLight : staged.HasLight;

    /// <summary>Gets the active pre-tick lighting snapshot when <see cref="HasLightSnapshot"/> is true.</summary>
    public ModernLightSnapshot ActiveLightSnapshot => presented.Valid ? presented.Light : staged.Light;

    /// <summary>Gets the pre-tick actor snapshots captured for the active presented frame.</summary>
    public IReadOnlyList<ActorFrameSnapshot> PreTickActors => GetActiveSlot().Ents.Actors ?? EmptyActors;

    /// <summary>Gets the pre-tick static and effect flat snapshots captured for the active presented frame.</summary>
    public IReadOnlyList<FlatFrameSnapshot> PreTickFlats => GetActiveSlot().Ents.Flats ?? EmptyFlats;

    /// <summary>Gets the pre-tick loot pile snapshots captured for the active presented frame.</summary>
    public IReadOnlyList<LootFrameSnapshot> PreTickLoot => GetActiveSlot().Ents.Loot ?? EmptyLoot;

    /// <summary>Gets the pre-tick projectile snapshots captured for the active presented frame.</summary>
    public IReadOnlyList<ProjectileFrameSnapshot> PreTickProjectiles => GetActiveSlot().Ents.Projectiles ?? EmptyProjectiles;

    /// <summary>Gets the pre-tick animated flat tick counter captured for the active presented frame.</summary>
    public uint ActiveAnimTick => GetActiveSlot().Ents.AnimTick;

    /// <summary>Rotates a relative world-space (X, Z) delta by 0..511 heading using Classic fixed-point trig tables.</summary>
    public (short X, short Z) RotateXZ(int heading, short dx, short dz) => rasterizer.RotateXZ(heading, dx, dz);

    /// <summary>Sets or clears zero-latency Modern UI camera yaw and true 3D vertical pitch angle in radians.</summary>
    public void SetLiveCameraLook(float? headingSteps, float pitchRad)
    {
        liveLook.HeadingSteps = headingSteps.HasValue ? LevelRenderSnapshotCapture.WrapHeading(headingSteps.Value) : null;
        liveLook.PitchRad = pitchRad;
    }

    /// <summary>Resets captured interpolation history and clears vertical pitch.</summary>
    public void Reset() => Reset(true);

    /// <summary>Resets captured interpolation history, optionally preserving vertical pitch on subscreen return.</summary>
    public void Reset(bool resetPitch)
    {
        staged.Valid = false;
        staged.HasLight = false;
        staged.HasPreDrawEnts = false;
        presented.Valid = false;
        presented.HasLight = false;
        presented.HasPreDrawEnts = false;
        liveLook.HeadingSteps = null;

        if (resetPitch)
            liveLook.PitchRad = 0f;
    }

    /// <summary>Captures pre-draw actor, flat, and projectile frames before Classic world rendering advances effects.</summary>
    public void StagePreDrawEnts(ReadOnlySpan<EntMutIdx> flats, bool suppressLiveCreatures)
    {
        EnsureSlotInitialized(ref staged);
        LevelRenderSnapshotCapture.CaptureActorSnapshots(actorBag.Ents, staged.Ents.Actors, suppressLiveCreatures);
        LevelRenderSnapshotCapture.CaptureFlatSnapshots(flats, staged.Ents.Flats);
        LevelRenderSnapshotCapture.CaptureProjectileSnapshots(projectileBag.Ents, staged.Ents.Projectiles);
        staged.HasPreDrawEnts = true;
    }

    /// <summary>Stages pre-tick camera, light, ents, doors, voxel planes, and temp walls right after Classic world draw.</summary>
    public void StagePreTick(
        in ModernLightSnapshot light,
        ReadOnlySpan<TempWallEntry> tempWalls,
        int activeTempWallCount,
        IReadOnlyList<TempWallShadeLeak>? leakedWallShades,
        IReadOnlyList<ClassicSolidCapRecord>? solidWallCaps,
        ReadOnlySpan<EntMutIdx> flats,
        ReadOnlySpan<EntMutIdx> loot,
        uint animTick,
        bool suppressLiveCreatures)
    {
        EnsureSlotInitialized(ref staged);
        staged.Camera = ReadCurrentCameraPose();
        staged.Light = light;
        staged.HasLight = true;
        staged.Ents.AnimTick = animTick;
        LevelRenderSnapshotCapture.CaptureLootSnapshots(loot, staged.Ents.Loot);

        if (!staged.HasPreDrawEnts)
        {
            LevelRenderSnapshotCapture.CaptureActorSnapshots(actorBag.Ents, staged.Ents.Actors, suppressLiveCreatures);
            LevelRenderSnapshotCapture.CaptureFlatSnapshots(flats, staged.Ents.Flats);
            LevelRenderSnapshotCapture.CaptureProjectileSnapshots(projectileBag.Ents, staged.Ents.Projectiles);
        }

        staged.HasPreDrawEnts = false;
        LevelRenderSnapshotCapture.CaptureOpenDoors(grid, staged.DoorProgress);
        CaptureVoxelPlanes(ref staged.Voxels, tempWalls, activeTempWallCount, leakedWallShades, solidWallCaps);
        staged.Valid = true;
    }

    /// <summary>Synchronizes the staged fog-overlay-applied flag right before committing a presented draw page.</summary>
    public void SyncStagedFogOverlayApplied(bool applied)
    {
        if (!staged.Valid || !staged.HasLight)
            return;

        staged.Light = staged.Light with { Fog = staged.Light.Fog with { IsFogOverlayApplied = applied } };
    }

    /// <summary>Marks deferred outdoor fog as applied on the active presented snapshot.</summary>
    public void MarkPresentedFogOverlayApplied()
    {
        if (presented.Valid && presented.HasLight)
            presented.Light = presented.Light with { Fog = presented.Light.Fog with { IsFogOverlayApplied = true } };
    }

    /// <summary>Promotes the most recently staged pre-tick snapshot into the active presented slot once DrawPage is presented.</summary>
    public void CommitPresented()
    {
        if (!staged.Valid)
            return;

        (presented, staged) = (staged, presented);
        staged.Valid = false;
    }

    /// <summary>Returns whether voxel planes and static ents should use the pre-tick snapshot for <paramref name="alpha"/>.</summary>
    public bool ShouldUseSnapshotVoxels(float alpha)
    {
        if (!HasPreTickSnapshot)
            return false;

        if (alpha <= 0f)
            return true;

        var cur = ReadCurrentCameraPose();
        return ShouldSnapCamera(in GetActiveSlot().Camera, in cur);
    }

    /// <summary>Returns the active voxel planes and dissolving temp walls matching <paramref name="alpha"/>.</summary>
    public ModernVoxelPlanes ResolveVoxelPlanes(float alpha, ReadOnlySpan<TempWallEntry> liveTempWalls, int liveTempWallCount)
    {
        if (ShouldUseSnapshotVoxels(alpha))
        {
            ref readonly var slot = ref GetActiveSlot();
            return new(
                slot.Voxels.WallPlane,
                slot.Voxels.FloorPlane,
                slot.Voxels.CeilingPlane,
                slot.Voxels.TempWalls,
                slot.Voxels.ActiveTempWallCount,
                CollectionsMarshal.AsSpan(slot.Voxels.LeakedWallShades),
                CollectionsMarshal.AsSpan(slot.Voxels.SolidWallCaps));
        }

        return new(grid.WallPlane, grid.FloorPlane, grid.CeilingPlane, liveTempWalls, liveTempWallCount, [], []);
    }

    /// <summary>Returns the active MAP1 wall plane matching <paramref name="alpha"/>.</summary>
    public ReadOnlySpan<ushort> ResolveWallPlane(float alpha) =>
        ShouldUseSnapshotVoxels(alpha) ? GetActiveSlot().Voxels.WallPlane : grid.WallPlane;

    /// <summary>Returns the active MAP0 floor plane matching <paramref name="alpha"/>.</summary>
    public ReadOnlySpan<ushort> ResolveFloorPlane(float alpha) =>
        ShouldUseSnapshotVoxels(alpha) ? GetActiveSlot().Voxels.FloorPlane : grid.FloorPlane;

    /// <summary>Returns the active MAP2 ceiling plane matching <paramref name="alpha"/>.</summary>
    public ReadOnlySpan<ushort> ResolveCeilingPlane(float alpha) =>
        ShouldUseSnapshotVoxels(alpha) ? GetActiveSlot().Voxels.CeilingPlane : grid.CeilingPlane;

    /// <summary>Computes the smoothly interpolated Modern camera pose for sub-tick fraction <paramref name="alpha"/>.</summary>
    public InterpolatedCameraPose ComputeInterpolatedCamera(float alpha)
    {
        var cur = ReadCurrentCameraPose();
        var t = Math.Clamp(alpha, 0f, 1f);

        if (!HasPreTickSnapshot)
        {
            var snapHeading = liveLook.HeadingSteps ?? cur.Heading;
            return new(cur.CamX, cur.CamZ, cur.EyeHeight, snapHeading * HeadingToRadians, snapHeading, liveLook.PitchRad);
        }

        ref readonly var prev = ref GetActiveSlot().Camera;

        if (t == 0f || ShouldSnapCamera(in prev, in cur))
        {
            var zeroHeading = liveLook.HeadingSteps ?? prev.Heading;
            return new(prev.CamX, prev.CamZ, prev.EyeHeight, zeroHeading * HeadingToRadians, zeroHeading, liveLook.PitchRad);
        }

        var camX = prev.CamX + (cur.CamX - prev.CamX) * t;
        var camZ = prev.CamZ + (cur.CamZ - prev.CamZ) * t;
        var eyeUp = prev.EyeHeight + (cur.EyeHeight - prev.EyeHeight) * t;
        var heading = liveLook.HeadingSteps
            ?? LevelRenderSnapshotCapture.WrapHeading(
                prev.Heading + LevelRenderSnapshotCapture.ShortestHeadingDelta(prev.Heading, cur.Heading) * t);
        return new(camX, camZ, eyeUp, heading * HeadingToRadians, heading, liveLook.PitchRad);
    }

    /// <summary>Interpolates a pre-tick actor snapshot smoothly across <paramref name="alpha"/>.</summary>
    public Vec3 InterpolateActorPosition(in ActorFrameSnapshot prev, float alpha)
    {
        var t = Math.Clamp(alpha, 0f, 1f);

        if (t == 0f || !prev.Ent.IsAlive || prev.Ent.CreatureTypeId != prev.CreatureTypeId)
            return new(prev.Position.X, prev.Position.Y, prev.Position.Z);

        return LevelRenderSnapshotCapture.LerpWithinThreshold(prev.Position, prev.Ent.Position, t, SnapThresholdUnits);
    }

    /// <summary>Interpolates a pre-tick projectile snapshot smoothly across <paramref name="alpha"/>.</summary>
    public Vec3 InterpolateProjectilePosition(in ProjectileFrameSnapshot prev, float alpha)
    {
        var t = Math.Clamp(alpha, 0f, 1f);

        if (t == 0f || !prev.Ent.IsAlive || prev.Ent.FlatIndex != prev.FlatIndex || prev.Ent.SpellId != prev.SpellId)
            return new(prev.Position.X, prev.Position.Y, prev.Position.Z);

        return LevelRenderSnapshotCapture.LerpWithinThreshold(prev.Position, prev.Ent.Position, t, SnapThresholdUnits);
    }

    /// <summary>Interpolates a MAP1 door open progress (0..8) smoothly across <paramref name="alpha"/>.</summary>
    public float LerpDoorProgress(int cellIdx, int currentProgress, float alpha)
    {
        if (!HasPreTickSnapshot)
            return currentProgress;

        ref readonly var slot = ref GetActiveSlot();

        if (!slot.DoorProgress.TryGetValue(cellIdx, out var prev))
            return currentProgress;

        var t = Math.Clamp(alpha, 0f, 1f);

        if (t == 0f)
            return prev;

        if (Math.Abs(currentProgress - prev) > 2)
            return currentProgress;

        return prev + (currentProgress - prev) * t;
    }

    private ref readonly SnapshotSlot GetActiveSlot() => ref (presented.Valid ? ref presented : ref staged);

    private void EnsureSlotInitialized(ref SnapshotSlot slot)
    {
        slot.Ents.Actors ??= [];
        slot.Ents.Flats ??= [];
        slot.Ents.Loot ??= [];
        slot.Ents.Projectiles ??= [];
        slot.DoorProgress ??= [];
        slot.Voxels.WallPlane ??= new ushort[grid.WallPlane.Length];
        slot.Voxels.FloorPlane ??= new ushort[grid.FloorPlane.Length];
        slot.Voxels.CeilingPlane ??= new ushort[grid.CeilingPlane.Length];
        slot.Voxels.TempWalls ??= new TempWallEntry[LevelRenderConstants.MaxTempWallAnims];
        slot.Voxels.LeakedWallShades ??= [];
        slot.Voxels.SolidWallCaps ??= [];
    }

    private void CaptureVoxelPlanes(
        ref VoxelPlaneSnapshot dst, ReadOnlySpan<TempWallEntry> tempWalls, int activeTempWallCount,
        IReadOnlyList<TempWallShadeLeak>? leakedWallShades, IReadOnlyList<ClassicSolidCapRecord>? solidWallCaps) =>
        LevelRenderSnapshotCapture.CaptureVoxelPlaneBuffers(
            grid, dst.WallPlane, dst.FloorPlane, dst.CeilingPlane, dst.TempWalls, tempWalls, activeTempWallCount,
            out dst.ActiveTempWallCount, dst.LeakedWallShades, leakedWallShades, dst.SolidWallCaps, solidWallCaps);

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

        return new() { CamX = rawX, CamZ = rawZ, EyeHeight = motor.Position.Z, Heading = heading };
    }

    private static bool ShouldSnapCamera(in CameraPoseState a, in CameraPoseState b) =>
        MathF.Abs(b.CamX - a.CamX) > SnapThresholdUnits
        || MathF.Abs(b.CamZ - a.CamZ) > SnapThresholdUnits
        || MathF.Abs(b.EyeHeight - a.EyeHeight) > SnapThresholdUnits;

    private struct CameraPoseState
    {
        public float CamX;
        public float CamZ;
        public float EyeHeight;
        public float Heading;
    }

    private struct LiveLookState
    {
        public float? HeadingSteps;
        public float PitchRad;
    }

    private struct EntBagSnapshot
    {
        public List<ActorFrameSnapshot> Actors;
        public List<FlatFrameSnapshot> Flats;
        public List<LootFrameSnapshot> Loot;
        public List<ProjectileFrameSnapshot> Projectiles;
        public uint AnimTick;
    }

    private struct VoxelPlaneSnapshot
    {
        public ushort[] WallPlane;
        public ushort[] FloorPlane;
        public ushort[] CeilingPlane;
        public TempWallEntry[] TempWalls;
        public int ActiveTempWallCount;
        public List<TempWallShadeLeak> LeakedWallShades;
        public List<ClassicSolidCapRecord> SolidWallCaps;
    }

    private struct SnapshotSlot
    {
        public bool Valid;
        public bool HasLight;
        public bool HasPreDrawEnts;
        public CameraPoseState Camera;
        public ModernLightSnapshot Light;
        public EntBagSnapshot Ents;
        public Dictionary<int, byte> DoorProgress;
        public VoxelPlaneSnapshot Voxels;
    }
}
