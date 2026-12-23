namespace ArenaRE;

/// <summary>Pure Arena sound priority classification, sound-ID inference, footstep muting, and attenuation math.</summary>
public static class LevelSoundRules
{
    /// <summary>Maximum attenuated volume level (0x7F = 127).</summary>
    public const int MaxAttenuation = 0x7F;
    /// <summary>Minimum attenuated volume floor (0x14 = 20).</summary>
    public const int MinAttenuation = 0x14;
    /// <summary>Maximum gentle stereo panning magnitude in Modern UI mode (0.68).</summary>
    public const float ModernMaxStereoPan = 0.68f;
    /// <summary>Tile distance where Modern linear attenuation transitions into smooth fade-out (13).</summary>
    public const int ModernAttenLinearEndTiles = 13;
    /// <summary>Tile distance where Modern spatial attenuation smoothly reaches silence (24).</summary>
    public const int ModernAttenFadeOutEndTiles = 24;
    /// <summary>Gentle footstep volume trim applied only in Modern UI mode (0.75).</summary>
    public const float ModernFootstepVolumeScale = 0.75f;
    /// <summary>Simultaneous SFX channel cap enforced by queue arbitration (8).</summary>
    public const int MaxSimultaneousSfxChannels = 8;
    /// <summary>Sentinel priority instructing the queue to classify priority from the .VOC asset name.</summary>
    public const int AutoPriority = -1;
    /// <summary>Default priority for unclassified ambient or UI sound effects (50).</summary>
    public const int DefaultPriority = 50;
    /// <summary>Priority for footsteps and swimming strokes (5).</summary>
    public const int PriorityFootstep = 5;
    /// <summary>Priority for ambient drips, drums, wind, birds, eerie sounds, and UI clicks (50).</summary>
    public const int PriorityAmbient = 50;
    /// <summary>Priority for doors, portcullises, locks, and water splash (80).</summary>
    public const int PriorityDoorOrLock = 80;
    /// <summary>Priority for melee swings and enemy hits (85).</summary>
    public const int PriorityCombatSwingOrHit = 85;
    /// <summary>Priority for creature ambient/battle vocalizations (86).</summary>
    public const int PriorityCreatureVoice = 86;
    /// <summary>Priority for player hurt, armor clank, and door bashing (90).</summary>
    public const int PriorityHeavyCombatHit = 90;
    /// <summary>Priority for spell projectile casts and bow fire (95).</summary>
    public const int PrioritySpellOrRanged = 95;
    /// <summary>Priority for outdoor thunderstorm thunderclaps (96).</summary>
    public const int PriorityThunder = 96;
    /// <summary>Priority for spell explosions and bursts (98).</summary>
    public const int PriorityExplosion = 98;
    /// <summary>Priority for creature death falls (100).</summary>
    public const int PriorityDeath = 100;
    /// <summary>Priority for interrupting voice clips, guard shouts, player death, and fanfares (255).</summary>
    public const int PriorityCriticalVoice = 255;
    /// <summary>Indexed sound ID for swimming/rowing strokes substituted for footsteps in water (0x16).</summary>
    public const int SwimmingSoundId = 0x16;
    /// <summary>Indexed sound ID for creature death fall (0x14).</summary>
    public const int CreatureDeathSoundId = 0x14;
    /// <summary>Indexed sound ID for lock break or unlock (0x15).</summary>
    public const int LockBreakSoundId = 0x15;
    /// <summary>Indexed sound ID for creature ambient/battle roar (0x20).</summary>
    public const int CreatureAmbientSoundId = 0x20;
    /// <summary>Player status flag bit for Silence / attribute drained.</summary>
    public const ushort StatusFlagSilenced = WorldPlayer.StatusFlagDrained;
    /// <summary>Player timed spell flag bit for Invisibility.</summary>
    public const ushort TimedSpellFlagInvisible = 0b0000_0000_0000_0001;
    /// <summary>Player timed spell flag bit for Levitation / Water Walking muting footsteps.</summary>
    public const ushort TimedSpellFlagLevitate = 0b0000_0000_1000_0000;
    /// <summary>Player timed spell flag bit for Silence spell.</summary>
    public const ushort TimedSpellFlagSilenced = 0b0000_0010_0000_0000;

    /// <summary>Maps well-known Arena .VOC asset names to their canonical indexed sound IDs (0..34).</summary>
    public static int InferDosSoundId(string vocName)
    {
        if (string.IsNullOrWhiteSpace(vocName))
            return -1;

        var upper = vocName.Trim().ToUpperInvariant();
        return upper switch
        {
            "DIRTL.VOC" or "SNOWL.VOC" or "MUDSTE.VOC" or "MUDSTEP.VOC" => 0,
            "DIRTR.VOC" or "SNOWR.VOC" => 1,
            "ARROWFR.VOC" => 2,
            "CLANK.VOC" or "NHIT.VOC" or "UMPH.VOC" => 4,
            "CLOSDOOR.VOC" => 5,
            "OPENDOOR.VOC" or "OPENALT.VOC" => 6,
            "SLOWBALL.VOC" => 7,
            "EXPLODE.VOC" or "ARROWHT.VOC" => 8,
            "UHIT.VOC" => 9,
            "EHIT.VOC" or "ESWISH.VOC" => 10,
            "SWISH.VOC" => 11,
            "GRIND.VOC" => 14,
            "PORTC.VOC" => 15,
            "DRIP1.VOC" => 16,
            "DRIP2.VOC" => 17,
            "DRUMS.VOC" => 18,
            "WIND.VOC" => 19,
            "BODYFALL.VOC" => 20,
            "LOCK.VOC" => 21,
            "SWIMMING.VOC" => 22,
            "SPLASH.VOC" => 23,
            "BIRDS.VOC" => 24,
            "CLICKS.VOC" => 25,
            "DEEPCHOI.VOC" => 26,
            "BASH.VOC" => 27,
            "FIREDAEM.VOC" or "GHOST.VOC" or "GHOUL.VOC" or "GROWL.VOC" or "GROWL1.VOC" or "GROWL2.VOC"
                or "HOMO.VOC" or "ICEGOLEM.VOC" or "IRONGOLS.VOC" or "LICH.VOC" or "LIZARDST.VOC"
                or "MEDUSA.VOC" or "MINOTAUR.VOC" or "MONSTER.VOC" or "MOON.VOC" or "ORC.VOC"
                or "RATS.VOC" or "SKELETON.VOC" or "SNARL2.VOC" or "STONEGOL.VOC" or "TROLL.VOC"
                or "VAMPIRE.VOC" or "WHINE.VOC" or "WOLF.VOC" or "WRAITH.VOC" or "ZOMBIE.VOC" => 32,
            _ => -1,
        };
    }

    /// <summary>Returns whether <paramref name="dosSoundId"/> is a player footstep or swimming stroke sound.</summary>
    public static bool IsFootstepSoundId(int dosSoundId) => dosSoundId is 0 or 1 or SwimmingSoundId;

    /// <summary>Returns whether footsteps are muted by active levitation or timed spell flags.</summary>
    public static bool IsFootstepMuted(ushort timedSpellFlags, bool isLevitating) =>
        isLevitating || (timedSpellFlags & TimedSpellFlagLevitate) != 0;

    /// <summary>Classifies an Arena .VOC filename into its classic playback priority tier.</summary>
    public static int ClassifyPriority(string vocName)
    {
        if (string.IsNullOrWhiteSpace(vocName))
            return DefaultPriority;

        var normalized = vocName.Replace('\\', '/').TrimStart('/').ToUpperInvariant();

        if (normalized.StartsWith("SPEECH/", StringComparison.Ordinal))
            return PriorityCriticalVoice;

        var slash = normalized.LastIndexOf('/');
        var file = slash >= 0 ? normalized[(slash + 1)..] : normalized;

        return file switch
        {
            "FDIE.VOC" or "MDIE.VOC" or "HALT.VOC" or "STPTHIEF.VOC"
                or "FANFARE1.VOC" or "FANFARE2.VOC" => PriorityCriticalVoice,
            "BODYFALL.VOC" => PriorityDeath,
            "EXPLODE.VOC" or "BURST5.VOC" => PriorityExplosion,
            "THUNDER.VOC" => PriorityThunder,
            "SLOWBALL.VOC" or "ARROWFR.VOC" => PrioritySpellOrRanged,
            "UHIT.VOC" or "CLANK.VOC" or "BASH.VOC" or "UMPH.VOC" => PriorityHeavyCombatHit,
            "EHIT.VOC" or "NHIT.VOC" or "ARROWHT.VOC" or "SWISH.VOC" => PriorityCombatSwingOrHit,
            "FIREDAEM.VOC" or "GHOST.VOC" or "GHOUL.VOC" or "GROWL.VOC" or "GROWL1.VOC" or "GROWL2.VOC"
                or "HOMO.VOC" or "ICEGOLEM.VOC" or "IRONGOLS.VOC" or "LICH.VOC" or "LIZARDST.VOC"
                or "MEDUSA.VOC" or "MINOTAUR.VOC" or "MONSTER.VOC" or "MOON.VOC" or "ORC.VOC"
                or "RATS.VOC" or "SKELETON.VOC" or "SNARL2.VOC" or "STONEGOL.VOC" or "TROLL.VOC"
                or "VAMPIRE.VOC" or "WHINE.VOC" or "WOLF.VOC" or "WRAITH.VOC" or "ZOMBIE.VOC" => PriorityCreatureVoice,
            "OPENDOOR.VOC" or "OPENALT.VOC" or "CLOSDOOR.VOC" or "GRIND.VOC" or "PORTC.VOC"
                or "LOCK.VOC" or "SPLASH.VOC" => PriorityDoorOrLock,
            "DIRTL.VOC" or "DIRTR.VOC" or "SNOWL.VOC" or "SNOWR.VOC"
                or "MUDSTE.VOC" or "MUDSTEP.VOC" or "SWIMMING.VOC" => PriorityFootstep,
            _ => PriorityAmbient,
        };
    }

    /// <summary>Returns the sound priority byte for <paramref name="soundId"/> from <paramref name="soundCatalog"/>.</summary>
    public static byte GetSoundIdPriority(int soundId, SoundEffectCatalog soundCatalog)
    {
        var priorities = soundCatalog.Priorities;
        return (uint)soundId < (uint)priorities.Length ? priorities[soundId] : (byte)DefaultPriority;
    }

    /// <summary>Computes normalized spatial volume and stereo pan at full volume scale.</summary>
    public static (float Volume, float Pan) ComputeSpatialMix(
        Vec3i listenerPos,
        (double Fx, double Fy) forward,
        Vec3i sourcePos) =>
        ComputeSpatialMix(listenerPos, forward, sourcePos, 1f);

    /// <summary>Computes authentic Classic mono DOS attenuation in [20/127..1] with no distance cutoff.</summary>
    public static float ComputeClassicMix(Vec3i listenerPos, Vec3i sourcePos) =>
        ComputeDosSoundVolume(listenerPos, sourcePos, 100) / (float)MaxAttenuation;

    /// <summary>Computes normalized Modern spatial volume [0..1] and gentle stereo pan [-0.68..+0.68] with smooth rolloff.</summary>
    public static (float Volume, float Pan) ComputeSpatialMix(
        Vec3i listenerPos,
        (double Fx, double Fy) forward,
        Vec3i sourcePos,
        float volumeScale)
    {
        var dxTiles = Math.Abs((sourcePos.X >> 7) - (listenerPos.X >> 7));
        var dyTiles = Math.Abs((sourcePos.Y >> 7) - (listenerPos.Y >> 7));
        var minD = Math.Min(dxTiles, dyTiles);
        var maxD = Math.Max(dxTiles, dyTiles);
        var octDist = (minD >> 2) + maxD;

        if (octDist >= ModernAttenFadeOutEndTiles)
            return (0f, 0f);

        float attenNorm;

        if (octDist <= ModernAttenLinearEndTiles)
        {
            attenNorm = (MaxAttenuation - (octDist << 3)) / (float)MaxAttenuation;
        }
        else
        {
            var linearEndAtten = (MaxAttenuation - (ModernAttenLinearEndTiles << 3)) / (float)MaxAttenuation;
            var t = (ModernAttenFadeOutEndTiles - octDist) / (float)(ModernAttenFadeOutEndTiles - ModernAttenLinearEndTiles);
            attenNorm = linearEndAtten * t;
        }

        var volume = Math.Clamp(attenNorm * volumeScale, 0f, 1f);
        var dx = sourcePos.X - listenerPos.X;
        var dy = sourcePos.Y - listenerPos.Y;
        var dist = Math.Sqrt((double)dx * dx + (double)dy * dy);

        if (dist < 16.0)
            return (volume, 0f);

        var rightDot = (dx * forward.Fy - dy * forward.Fx) / Math.Max(128.0, dist);
        var pan = (float)Math.Clamp(rightDot, -ModernMaxStereoPan, ModernMaxStereoPan);
        return (volume, pan);
    }

    /// <summary>Computes classic distance-attenuated volume between packed map squares, or null on 8-bit overflow.</summary>
    public static byte? ComputeDosSoundVolume(ushort sourcePackedSquare, ushort playerPackedSquare, byte masterVolumePercent)
    {
        var attenuation = MaxAttenuation;

        if (sourcePackedSquare != playerPackedSquare)
        {
            var deltaCol = (byte)((sourcePackedSquare & 0xFF) - (playerPackedSquare & 0xFF));

            if ((deltaCol & 0x80) != 0)
                deltaCol = (byte)-(sbyte)deltaCol;

            var deltaRow = (byte)((sourcePackedSquare >> 8) - (playerPackedSquare >> 8));

            if ((deltaRow & 0x80) != 0)
                deltaRow = (byte)-(sbyte)deltaRow;

            if (deltaCol > deltaRow)
                (deltaCol, deltaRow) = (deltaRow, deltaCol);

            var octDist = (byte)((deltaCol >> 2) + deltaRow);
            var drop = (ushort)(octDist << 3);
            var remaining = (short)(MaxAttenuation - drop);
            attenuation = remaining < 0 ? MinAttenuation : remaining;
        }

        var quotient = ((byte)attenuation * masterVolumePercent) / 100;
        return quotient > 0xFF ? null : (byte)quotient;
    }

    /// <summary>Computes classic distance-attenuated volume between 3D world positions at 100% master volume.</summary>
    public static byte ComputeDosSoundVolume(Vec3i listenerPos, Vec3i sourcePos) =>
        ComputeDosSoundVolume(listenerPos, sourcePos, 100);

    /// <summary>Computes classic distance-attenuated volume between 3D world positions at <paramref name="masterVolumePercent"/>.</summary>
    public static byte ComputeDosSoundVolume(Vec3i listenerPos, Vec3i sourcePos, int masterVolumePercent)
    {
        var playerCol = (listenerPos.X >> 7) & 0x7F;
        var playerRow = (listenerPos.Y >> 7) & 0xFF;
        var srcCol = (sourcePos.X >> 7) & 0x7F;
        var srcRow = (sourcePos.Y >> 7) & 0xFF;
        var playerSq = (ushort)((playerRow << 8) | ((playerCol << 1) & 0xFF));
        var srcSq = (ushort)((srcRow << 8) | ((srcCol << 1) & 0xFF));
        var pct = (byte)Math.Clamp(masterVolumePercent, 0, 100);
        return ComputeDosSoundVolume(srcSq, playerSq, pct) ?? 0;
    }
}
