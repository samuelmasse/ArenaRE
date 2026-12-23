namespace ArenaRE;

/// <summary>Level-scoped queue collecting .VOC sound events with priority classification and 8-channel eviction.</summary>
[Level]
public class LevelSoundQueue
{
    /// <summary>Simultaneous SFX channel cap enforced by queue arbitration (8).</summary>
    public const int MaxSimultaneousSfxChannels = LevelSoundRules.MaxSimultaneousSfxChannels;
    /// <summary>Sentinel priority instructing the queue to classify priority from the .VOC asset name.</summary>
    public const int AutoPriority = LevelSoundRules.AutoPriority;
    /// <summary>Default priority for unclassified ambient or UI sound effects (50).</summary>
    public const int DefaultPriority = LevelSoundRules.DefaultPriority;
    /// <summary>Priority for footsteps and swimming strokes (5).</summary>
    public const int PriorityFootstep = LevelSoundRules.PriorityFootstep;
    /// <summary>Indexed sound ID for creature death fall (0x14).</summary>
    public const int CreatureDeathSoundId = LevelSoundRules.CreatureDeathSoundId;
    /// <summary>Indexed sound ID for creature ambient/battle roar (0x20).</summary>
    public const int CreatureAmbientSoundId = LevelSoundRules.CreatureAmbientSoundId;
    /// <summary>Player timed spell flag bit for Levitation / Water Walking muting footsteps.</summary>
    public const ushort TimedSpellFlagLevitate = LevelSoundRules.TimedSpellFlagLevitate;

    private readonly List<LevelSoundEvent> queue = [];
    private int totalEmitted;
    private int totalEvicted;
    private int totalDropped;
    private int totalMutedFootsteps;
    private int activePriority;
    private int boatStrokeParity = 1;
    private ushort classicListenerTilePos;

    /// <summary>Gets total sound events accepted into the queue since this level loaded.</summary>
    public int TotalEmitted => totalEmitted;
    /// <summary>Gets total lower-priority queued events evicted to make room for higher-priority sounds.</summary>
    public int TotalEvicted => totalEvicted;
    /// <summary>Gets total incoming sound events dropped when all channels hold equal-or-higher priority sounds.</summary>
    public int TotalDropped => totalDropped;
    /// <summary>Gets total footsteps suppressed by levitation, jumping, or boat stroke cadence.</summary>
    public int TotalMutedFootsteps => totalMutedFootsteps;
    /// <summary>Gets the number of sound events currently pending in the queue.</summary>
    public int QueuedCount => queue.Count;
    /// <summary>Gets the highest priority among currently queued sounds.</summary>
    public int ActivePriority => activePriority;
    /// <summary>Gets the packed classic listener tile word captured before simulation steps.</summary>
    public ushort ClassicListenerTilePos => classicListenerTilePos;

    /// <summary>Packs world coordinates into Arena's 16-bit tile word ((row &lt;&lt; 8) | (col &lt;&lt; 1)).</summary>
    public static ushort PackTileWord(Vec3i worldPosition) =>
        (ushort)((((worldPosition.Y >> 7) & 0xFF) << 8) | (((worldPosition.X >> 7) & 0x7F) << 1));

    /// <summary>Snapshots the active classic listener tile coordinate for enqueue-time attenuation.</summary>
    public void SetClassicListenerPosition(Vec3i worldPosition) =>
        classicListenerTilePos = PackTileWord(worldPosition);

    /// <summary>Enqueues a player-centered sound effect at full volume with auto-classified priority.</summary>
    public void Enqueue(string vocName) =>
        Enqueue(vocName, 1f, AutoPriority, -1, 0);

    /// <summary>Enqueues a player-centered sound effect at <paramref name="volumeScale"/> with auto-classified priority.</summary>
    public void Enqueue(string vocName, float volumeScale) =>
        Enqueue(vocName, volumeScale, AutoPriority, -1, 0);

    /// <summary>Enqueues a player-centered sound effect with explicit priority, sound ID, and packed tile word.</summary>
    public void Enqueue(string vocName, float volumeScale, int priority, int dosSoundId, int dosTilePos)
    {
        if (string.IsNullOrEmpty(vocName))
            return;

        var resolvedPriority = priority < 0 ? LevelSoundRules.ClassifyPriority(vocName) : Math.Clamp(priority, 0, 255);
        var resolvedSoundId = dosSoundId >= 0 ? dosSoundId : LevelSoundRules.InferDosSoundId(vocName);
        var tileWord = dosTilePos != 0 ? dosTilePos : (resolvedSoundId >= 0 ? classicListenerTilePos : 0);
        TryEnqueueEvent(new(
            vocName,
            default,
            false,
            Math.Clamp(volumeScale, 0f, 1.5f),
            resolvedPriority,
            resolvedSoundId,
            tileWord,
            classicListenerTilePos));
    }

    /// <summary>Enqueues a world-positioned sound played at the player's square in Classic mode and spatialized in Modern.</summary>
    public void EnqueueAtPlayer(string vocName, Vec3i worldPosition, float volumeScale) =>
        EnqueueAtPlayer(vocName, worldPosition, volumeScale, AutoPriority, -1);

    /// <summary>Enqueues a world-positioned sound played at the player's square in Classic mode with explicit priority and ID.</summary>
    public void EnqueueAtPlayer(string vocName, Vec3i worldPosition, float volumeScale, int priority, int dosSoundId)
    {
        if (string.IsNullOrEmpty(vocName))
            return;

        var resolvedPriority = priority < 0 ? LevelSoundRules.ClassifyPriority(vocName) : Math.Clamp(priority, 0, 255);
        var resolvedSoundId = dosSoundId >= 0 ? dosSoundId : LevelSoundRules.InferDosSoundId(vocName);
        TryEnqueueEvent(new(
            vocName,
            worldPosition,
            true,
            Math.Clamp(volumeScale, 0f, 1.5f),
            resolvedPriority,
            resolvedSoundId,
            classicListenerTilePos,
            classicListenerTilePos));
    }

    /// <summary>Enqueues a world-space sound effect at full volume with auto-classified priority.</summary>
    public void EnqueueSpatial(string vocName, Vec3i worldPosition) =>
        EnqueueSpatial(vocName, worldPosition, 1f, AutoPriority, -1, 0);

    /// <summary>Enqueues a world-space sound effect at <paramref name="volumeScale"/> with auto-classified priority.</summary>
    public void EnqueueSpatial(string vocName, Vec3i worldPosition, float volumeScale) =>
        EnqueueSpatial(vocName, worldPosition, volumeScale, AutoPriority, -1, 0);

    /// <summary>Enqueues a world-space sound effect with explicit priority, sound ID, and packed tile word.</summary>
    public void EnqueueSpatial(
        string vocName,
        Vec3i worldPosition,
        float volumeScale,
        int priority,
        int dosSoundId,
        int dosTilePos)
    {
        if (string.IsNullOrEmpty(vocName))
            return;

        var resolvedPriority = priority < 0 ? LevelSoundRules.ClassifyPriority(vocName) : Math.Clamp(priority, 0, 255);
        var resolvedSoundId = dosSoundId >= 0 ? dosSoundId : LevelSoundRules.InferDosSoundId(vocName);
        var tileWord = dosTilePos != 0
            ? dosTilePos
            : PackTileWord(worldPosition);
        TryEnqueueEvent(new(
            vocName,
            worldPosition,
            true,
            Math.Clamp(volumeScale, 0f, 1.5f),
            resolvedPriority,
            resolvedSoundId,
            tileWord,
            classicListenerTilePos));
    }

    /// <summary>Enqueues a dry-ground player footstep applying levitation and boat-stroke cadence rules.</summary>
    public bool EnqueueFootstep(
        string vocName,
        Vec3i worldPos,
        ushort timedSpellFlags,
        bool isLevitating,
        bool isInBoat) =>
        EnqueueFootstep(vocName, worldPos, timedSpellFlags, isLevitating, isInBoat, false, false, 0.48f);

    /// <summary>Enqueues a player footstep or swimming stroke applying levitation, jump, boat, and water rules.</summary>
    public bool EnqueueFootstep(
        string vocName,
        Vec3i worldPos,
        ushort timedSpellFlags,
        bool isLevitating,
        bool isInBoat,
        bool isInWater,
        bool isJumping,
        float volumeScale)
    {
        if (string.IsNullOrEmpty(vocName))
            return false;

        if (isJumping || LevelSoundRules.IsFootstepMuted(timedSpellFlags, isLevitating))
        {
            totalMutedFootsteps++;
            return false;
        }

        var effectiveVoc = vocName;

        if (isInBoat)
        {
            boatStrokeParity ^= 1;

            if (boatStrokeParity != 0)
            {
                totalMutedFootsteps++;
                return false;
            }

            effectiveVoc = "SWIMMING.VOC";
        }
        else if (isInWater)
        {
            effectiveVoc = "SWIMMING.VOC";
        }

        var soundId = LevelSoundRules.InferDosSoundId(effectiveVoc);
        return TryEnqueueEvent(new(
            effectiveVoc,
            worldPos,
            true,
            Math.Clamp(volumeScale, 0f, 1.5f),
            PriorityFootstep,
            soundId,
            classicListenerTilePos,
            classicListenerTilePos));
    }

    /// <summary>Moves all queued sound events into <paramref name="destination"/> and clears the queue.</summary>
    public void Drain(List<LevelSoundEvent> destination)
    {
        for (var i = 0; i < queue.Count; i++)
            destination.Add(queue[i]);

        queue.Clear();
        activePriority = 0;
    }

    private bool TryEnqueueEvent(LevelSoundEvent ev)
    {
        if (queue.Count < MaxSimultaneousSfxChannels)
        {
            queue.Add(ev);
            totalEmitted++;

            if (ev.Priority > activePriority)
                activePriority = ev.Priority;

            return true;
        }

        var lowestIdx = 0;
        var lowestPriority = queue[0].Priority;

        for (var i = 1; i < queue.Count; i++)
        {
            var prio = queue[i].Priority;

            if (prio < lowestPriority)
            {
                lowestPriority = prio;
                lowestIdx = i;
            }
        }

        if (ev.Priority <= lowestPriority)
        {
            totalDropped++;
            return false;
        }

        queue.RemoveAt(lowestIdx);
        queue.Add(ev);
        totalEvicted++;
        totalEmitted++;
        RecomputeActivePriority();
        return true;
    }

    private void RecomputeActivePriority()
    {
        var max = 0;

        for (var i = 0; i < queue.Count; i++)
        {
            if (queue[i].Priority > max)
                max = queue[i].Priority;
        }

        activePriority = max;
    }
}
