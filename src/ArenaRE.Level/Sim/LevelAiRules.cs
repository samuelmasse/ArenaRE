namespace ArenaRE;

/// <summary>Pure AI constants, spatial tables, dice/XP formulas, and view-sector calculations.</summary>
public static class LevelAiRules
{
    /// <summary>Maximum concurrent active combat/encounter creature slots.</summary>
    public const int MaxActiveCreatures = 8;

    /// <summary>Maximum concurrent street townsfolk slots.</summary>
    public const int MaxTownsfolkSlots = 15;

    /// <summary>Number of street townsfolk spawned in inhabited wilderness quarters.</summary>
    public const int WildTownsfolkCount = 7;

    /// <summary>Minimum daytime sky-time value permitting outdoor townsfolk return spawning.</summary>
    public const int TownsfolkReturnDayMin = 0x0110;

    /// <summary>Maximum daytime sky-time value permitting outdoor townsfolk return spawning.</summary>
    public const int TownsfolkReturnDayMax = 0x02F0;

    /// <summary>Maximum total actor occupancy slots.</summary>
    public const int MaxActorSlots = MaxTownsfolkSlots + MaxActiveCreatures;

    /// <summary>Lazy wake and active chase range for creatures in world units.</summary>
    public const int CreatureActiveRadius = 800;

    /// <summary>Active range for street townsfolk before respawn or despawn.</summary>
    public const int TownsfolkActiveRadius = 3072;

    /// <summary>Melee attack reach threshold in world units.</summary>
    public const int MeleeAttackRange = 170;

    /// <summary>Distance at which non-hostile townsfolk stop to greet the player.</summary>
    public const int IdleGreetRange = 200;

    /// <summary>Delayed guard arrival countdown in 18.2 Hz ticks.</summary>
    public const int GuardDelayTicks = 15;

    /// <summary>Elemental creature aura proximity radius.</summary>
    public const int CreatureAuraRadius = 200;

    /// <summary>Bitmask wrapping 0..511 heading units.</summary>
    public const int HeadingMask = 0x01FF;

    /// <summary>Sidestep heading offset in 0..511 heading units.</summary>
    public const int SidestepAngleDelta = 0x0064;

    /// <summary>Sentinel coordinate indicating an unavailable sidestep candidate.</summary>
    public const int NoSidestepSentinel = 0x6000;

    /// <summary>Minimum sub-tile coordinate for townsfolk corner turning.</summary>
    public const int IdleTurnBandMin = 0x0032;

    /// <summary>Maximum sub-tile coordinate for townsfolk corner turning.</summary>
    public const int IdleTurnBandMax = 0x004E;

    /// <summary>Minimum townsfolk respawn distance in world units.</summary>
    public const int RespawnRangeMin = 0x0800;

    /// <summary>Random mask added to townsfolk respawn distance.</summary>
    public const int RespawnRangeMask = 0x03FF;

    /// <summary>Maximum townsfolk respawn search attempts.</summary>
    public const int MaxRespawnAttempts = 512;

    /// <summary>Wilderness quadrant boundary coordinate.</summary>
    public const int WildQuarterBoundary = 0x2000;

    /// <summary>Modulus controlling hostile actor spellcast frequency.</summary>
    public const int SpellCastChanceModulus = 22;

    /// <summary>Base SP threshold numerator for humanoid spellcasting.</summary>
    public const int NpcSpellCostDivisorBase = 200;

    /// <summary>Maximum RNG roll allowing ambient nearby creature vocalization.</summary>
    public const int AmbientSoundRollMax = 2000;

    /// <summary>Default bit-shift spread when searching free spawn squares near the player.</summary>
    public const int PlacementDefaultSpread = 6;

    /// <summary>Maximum candidate rolls per spread level during spawn placement.</summary>
    public const int PlacementMaxTriesPerSpread = 40;

    /// <summary>Maximum capped encounter level used for matrix lookups.</summary>
    public const int EncounterMaxCappedLevel = 20;

    /// <summary>Highest valid row index in the encounter matrix.</summary>
    public const int MaxEncounterRow = 12;

    /// <summary>First holiday day-of-year with elevated night encounter chance.</summary>
    public const int HolidayDayFirst = 243;

    /// <summary>Second holiday day-of-year with elevated night encounter chance.</summary>
    public const int HolidayDaySecond = 283;

    /// <summary>Holiday nighttime encounter percentage.</summary>
    public const int HolidayNightEncounterChance = 25;

    /// <summary>Maximum RNG roll yielding pocket gold during pickpocketing.</summary>
    public const int StealMaxGoldThreshold = 20000;

    /// <summary>Raw Warrior class byte assigned to city guards.</summary>
    public const byte GuardClassByte = 0x10;

    /// <summary>Longsword weapon type assigned to city guards.</summary>
    public const byte GuardWeaponType = 5;

    /// <summary>Zero-based class index for Archers.</summary>
    public const int ArcherClassIndex = 13;

    /// <summary>Long Bow weapon type assigned to Archers.</summary>
    public const byte ArcherWeaponType = 17;

    /// <summary>Medusa creature type ID.</summary>
    public const byte MedusaCreatureType = 21;

    /// <summary>Raw Sorcerer class byte.</summary>
    public const byte SorcererClassByte = 0x23;

    /// <summary>Player timed flag bit for invisibility.</summary>
    public const ushort PlayerTimedFlagInvisible = 0b0000_0000_0000_0001;

    /// <summary>Player timed flag bit for Sanctuary.</summary>
    public const ushort PlayerTimedFlagSanctuary = 0b0000_0000_0000_0010;

    /// <summary>Player status flag bit for paralysis.</summary>
    public const ushort PlayerStatusParalyzed = 0b0000_0000_0100_0000;

    /// <summary>Player status flag bit for death.</summary>
    public const ushort PlayerStatusDead = 0b0000_0001_0000_0000;

    /// <summary>Player status flag bit for Magic Shield.</summary>
    public const ushort PlayerStatusMagicShield = 0b0000_0100_0000_0000;

    /// <summary>Base aura damage dealt per minute by aura-bearing creatures.</summary>
    public const int AuraBaseDamage = 3;

    /// <summary>Element code used by creature auras (Magic).</summary>
    public const int AuraElement = 4;

    /// <summary>Willpower divisor for elemental damage reduction.</summary>
    public const int WillpowerDivisor = 26;

    /// <summary>Base text ID for Jagar Tharn main-quest encounter warnings.</summary>
    public const int JagarBaseTextId = 0x0570;

    /// <summary>Cardinal ahead tile deltas indexed by <c>(heading &gt;&gt; 7) &amp; 3</c>.</summary>
    public static readonly (int Dx, int Dy)[] AheadTileDeltas = [(0, 1), (1, 0), (0, -1), (-1, 0)];

    /// <summary>Cardinal idle walk step deltas indexed by <c>(heading &gt;&gt; 7) &amp; 3</c>.</summary>
    public static readonly (int Dx, int Dy)[] IdleWalkSteps = [(0, 16), (16, 0), (0, -16), (-16, 0)];

    /// <summary>3x3 surrounding tile search deltas for releasing flat creatures.</summary>
    public static readonly (int Dx, int Dy)[] AroundTileDeltas =
    [
        (-1, -1), (0, -1), (1, -1),
        (-1, 0), (0, 0), (1, 0),
        (-1, 1), (0, 1), (1, 1),
    ];

    /// <summary>Packs world coordinates into a 14-bit tile square key.</summary>
    public static int PackTileSquare(int worldX, int worldY) => ((worldY >> 7) << 7) | (worldX >> 7);

    /// <summary>Computes octagonal approximate distance between two 3D points on XY.</summary>
    public static int ApproxDist(Vec3i a, Vec3i b)
    {
        var dx = Math.Abs(a.X - b.X);
        var dy = Math.Abs(a.Y - b.Y);
        return Math.Max(dx, dy) + (Math.Min(dx, dy) >> 2);
    }

    /// <summary>Computes octagonal approximate distance from the origin.</summary>
    public static int ApproxDistOrigin(int x, int y)
    {
        var ax = Math.Abs(x);
        var ay = Math.Abs(y);
        return Math.Max(ax, ay) + (Math.Min(ax, ay) >> 2);
    }

    /// <summary>Computes a folded capped dice roll used by encounter level selection.</summary>
    public static int RollFoldedDice(ArenaRng rng, int maxHalf, int foldPivot)
    {
        var rolled = rng.RollCappedDice(maxHalf << 1);

        if (rolled > foldPivot)
            rolled = foldPivot - (rolled - foldPivot);

        return Math.Max(0, rolled);
    }

    /// <summary>Returns the canonical encounter creature type ID for a monster or humanoid Ent.</summary>
    public static int GetEncounterCreatureType(EntMutIdx ent) =>
        (ent.Flags & LevelEntFlags.Humanoid) != 0
            ? (ArenaCreatureCatalog.FirstHumanoidCreatureType + ent.NpcClassId) & 0xFF
            : ent.CreatureTypeId;

    /// <summary>Rolls hit points for a humanoid NPC or guard across <c>level + 1</c> hit dice plus 25.</summary>
    public static int RollNpcHitPoints(int level, int hitDie, ArenaRng rng)
    {
        var total = 25;
        var rolls = Math.Max(1, level + 1);

        for (var i = 0; i < rolls; i++)
            total += Math.Max(1, rng.RollCappedDice(hitDie));

        return total;
    }

    /// <summary>Computes NPC XP award from raw class byte, level, and the encounter XP multiplier table.</summary>
    public static uint ComputeNpcXpValue(byte classByte, int level, byte[] npcXpMultipliers)
    {
        var groupIdx = classByte < 6 ? 0 : classByte < 12 ? 1 : 2;
        var mult = (uint)groupIdx < (uint)npcXpMultipliers.Length ? npcXpMultipliers[groupIdx] : (byte)10;
        var lvlSq = (ushort)(level * level);
        return (ushort)(lvlSq * mult);
    }

    /// <summary>Updates an actor's 0..4 view sector and horizontal mirror flag relative to the camera.</summary>
    public static void UpdateActorViewSector(EntMutIdx ent, Vec3i cameraPos)
    {
        var toPlayerSector = (LevelCombatMath.ComputeHeading(ent.Position.X, ent.Position.Y, cameraPos.X, cameraPos.Y) + 0x20) >> 6;
        var facingSector = ((ent.Heading & HeadingMask) + 0x20) >> 6;
        var diff = toPlayerSector - facingSector;
        var beh = ent.ActorBehavior;
        var mirror = false;

        if (diff == 0)
            beh.ViewSector = 0;
        else if (diff < 0)
        {
            var absDiff = -diff;
            mirror = absDiff <= 4;
            beh.ViewSector = (byte)(absDiff > 4 ? 8 - absDiff : absDiff);
        }
        else if (diff <= 4)
            beh.ViewSector = (byte)diff;
        else
        {
            mirror = true;
            beh.ViewSector = (byte)(8 - diff);
        }

        ent.ActorBehavior = beh;

        if (mirror)
            ent.ActorFlags |= ActorBehaviorFlags.IsMirror;
        else ent.ActorFlags &= ~ActorBehaviorFlags.IsMirror;
    }

    /// <summary>Synchronizes the Ent render flags (<c>Busy</c>, <c>Mirror</c>) from <c>ActorFlags</c>.</summary>
    public static void SyncActorRenderFlags(EntMutIdx ent)
    {
        var flags = ent.ActorFlags;

        if ((flags & ActorBehaviorFlags.IsBusy) != 0)
            ent.Flags |= LevelEntFlags.Busy;
        else ent.Flags &= ~LevelEntFlags.Busy;

        if ((flags & ActorBehaviorFlags.IsMirror) != 0)
            ent.Flags |= LevelEntFlags.Mirror;
        else ent.Flags &= ~LevelEntFlags.Mirror;
    }

    /// <summary>Finds the actor slot index occupying <paramref name="packedTile"/> among living <paramref name="ents"/>.</summary>
    public static ushort FindOccupantSlot(ReadOnlySpan<EntMutIdx> ents, int packedTile)
    {
        for (var a = 0; a < ents.Length; a++)
        {
            var ent = ents[a];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Dead) != 0)
                continue;

            if (PackTileSquare(ent.Position.X, ent.Position.Y) == packedTile)
                return ent.HasActorSlot ? (ushort)ent.ActorSlot : (ushort)0;
        }

        return 0;
    }

    /// <summary>Searches the 3x3 neighborhood around (<paramref name="tx"/>, <paramref name="ty"/>) for an open wall square.</summary>
    public static bool TryFindFreeSquareAround(
        ReadOnlySpan<ushort> wallPlane, Vec2i mapSize, int tx, int ty, out int freeX, out int freeY)
    {
        if (IsOpenTile(wallPlane, mapSize, tx, ty))
        {
            freeX = tx;
            freeY = ty;
            return true;
        }

        for (var i = 0; i < AroundTileDeltas.Length; i++)
        {
            var nx = tx + AroundTileDeltas[i].Dx;
            var ny = ty + AroundTileDeltas[i].Dy;

            if (IsOpenTile(wallPlane, mapSize, nx, ny))
            {
                freeX = nx;
                freeY = ny;
                return true;
            }
        }

        freeX = tx;
        freeY = ty;
        return false;
    }

    private static bool IsOpenTile(ReadOnlySpan<ushort> wallPlane, Vec2i mapSize, int tx, int ty) =>
        (uint)tx < (uint)mapSize.X && (uint)ty < (uint)mapSize.Y && wallPlane[(ty << 7) | tx] == 0;
}
