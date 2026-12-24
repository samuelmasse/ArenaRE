namespace ArenaRE;

/// <summary>Handles pilfering/lockpick mode, lock level rolling, Open spell checks, key messages, and guard alarms.</summary>
[Level]
public class LevelLockService(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelDoorState doorState)
{
    private const int LockedMessageTicks = 15;
    private const int PilferStickyMessageTicks = 0xFFFC;
    private bool pendingGuardAlert;

    /// <summary>Gets whether pilfering / lockpicking is currently armed.</summary>
    public bool IsPilferingArmed => (session.State.Flags.PendingFlags & LevelDoorRules.PendingLockpickArmedFlag) != 0;

    /// <summary>Arms pilfering/lockpicking mode and displays the prompt banner.</summary>
    public void ArmPilfering()
    {
        session.State.Flags.PendingFlags |= LevelDoorRules.PendingLockpickArmedFlag;
        var msg = content.IsLoaded ? content.Catalog.Tables.Domains.LevelSim.Doors.PilferMessage : string.Empty;

        if (msg.Length > 0)
            motor.ShowMessage(msg, PilferStickyMessageTicks);
    }

    /// <summary>Disarms pilfering/lockpicking mode and clears the active HUD banner.</summary>
    public void DisarmLockpick()
    {
        var pending = session.State.Flags.PendingFlags;
        session.State.Flags.PendingFlags = (ushort)(pending & ~LevelDoorRules.PendingLockpickArmedFlag);
        motor.Messages.ClearHudMessage();
    }

    /// <summary>Gets and clears whether a witnessed break-in triggered a city guard alert.</summary>
    public bool ConsumePendingGuardAlert()
    {
        var alerted = pendingGuardAlert;
        pendingGuardAlert = false;
        return alerted;
    }

    /// <summary>Shows a timed HUD notification via <see cref="LevelPlayerMotor"/>.</summary>
    public void ShowHudMessage(string text, int ticks) => motor.ShowMessage(text, ticks);

    /// <summary>Displays the catalog action-fail message for <paramref name="ticks"/> ticks.</summary>
    public void ShowActionFailMessage(int ticks)
    {
        var failMsg = content.IsLoaded ? content.Catalog.Tables.Domains.LevelSim.Doors.ActionFailText : string.Empty;

        if (failMsg.Length > 0)
            motor.ShowMessage(failMsg, ticks);
    }

    /// <summary>Displays the catalog action-success message for <paramref name="ticks"/> ticks.</summary>
    public void ShowActionSuccessMessage(int ticks)
    {
        var okMsg = content.IsLoaded ? content.Catalog.Tables.Domains.LevelSim.Doors.ActionSuccessText : string.Empty;

        if (okMsg.Length > 0)
            motor.ShowMessage(okMsg, ticks);
    }

    /// <summary>Returns whether the player's current tile is recorded in the failed lockpick list.</summary>
    public bool HasPickFailedAtPlayerTile() =>
        session.Player.Pack.HasPickFailedAt(new(motor.TileX, motor.TileY));

    /// <summary>Displays the catalog chest-opened message for <paramref name="ticks"/> ticks.</summary>
    public void ShowChestOpenedMessage(int ticks)
    {
        var msg = content.IsLoaded
            ? content.Catalog.Tables.Domains.UiScreens.NpcTalk.Messages.ChestOpened
            : "The chest opens...";

        if (msg.Length > 0)
            motor.ShowMessage(msg, ticks);
    }

    /// <summary>Records a pending key modal message on <see cref="LevelDoorState"/>.</summary>
    public void SetPendingModalMessage(string message) => doorState.PendingModalMessage = message;

    /// <summary>Rolls a deterministic building door lock level in [1, maxLevel] seeded from packed square.</summary>
    public byte? RollLockLevel(ushort pickedSquare) => RollLockLevel(pickedSquare, LevelDoorRules.DefaultMaxLockLevel);

    /// <summary>Rolls a deterministic building door lock level in [1, <paramref name="maxLevel"/>].</summary>
    public byte? RollLockLevel(ushort pickedSquare, int maxLevel)
    {
        if (maxLevel <= 0)
            return null;

        var savedSeed = session.Rng.Seed;
        session.Rng.Seed = ((uint)pickedSquare << 16) | pickedSquare;
        var rolled = session.Rng.Range(0, maxLevel);
        session.Rng.Seed = savedSeed;
        return (byte)((rolled & 0xFF) + 1);
    }

    /// <summary>Evaluates lockpick probability and rolls d100 against the player's class divisor and attributes.</summary>
    public LockpickRollResult RollLockpick(int lockLevel)
    {
        var player = session.Player;
        var divisor = GetClassLockpickDivisor(player.Identity.ClassIndex);
        var chance = LevelDoorRules.ComputeLockpickChance(
            lockLevel,
            player.Attributes.Attrs256[(int)PlayerAttribute.Intelligence],
            player.Attributes.Attrs256[(int)PlayerAttribute.Agility],
            player.Identity.Level,
            divisor);
        var roll = session.Rng.RollExclusive(100);
        return new(roll <= chance, chance, roll);
    }

    /// <summary>Rolls d100 &lt; (100 - <paramref name="chance"/>) to determine whether a failed break-in was witnessed.</summary>
    public bool WasCrimeSeen(int chance)
    {
        var seenThreshold = (ushort)(100 - chance);
        var roll = (ushort)(session.Rng.Next() % 100u);
        return roll < seenThreshold;
    }

    /// <summary>Consumes an active Open spell against <paramref name="lockOrKind"/>.</summary>
    public bool TryOpenSpell(int lockOrKind)
    {
        var power = doorState.OpenSpellPower;

        if (power == 0)
            return false;

        doorState.OpenSpellPower = 0;

        if (power == LevelDoorRules.OpenSpellAlwaysPower)
            return lockOrKind < LevelDoorRules.OpenSpellAlwaysMaxLock;

        var levelDiff = (sbyte)(byte)(session.Player.Identity.Level + 1 - lockOrKind);
        var threshold = (short)(levelDiff * 5 + (short)power);
        var roll = (short)(session.Rng.Next() % 100u);
        return roll <= threshold;
    }

    /// <summary>Displays the lock difficulty or magic-lock banner message for <paramref name="lockLevel"/>.</summary>
    public void ShowLockedDoorMessage(int lockLevel)
    {
        if (!content.IsLoaded)
            return;

        var doors = content.Catalog.Tables.Domains.LevelSim.Doors;

        if (motor.Messages.HudMessageTicks > 0
            && string.Equals(motor.Messages.HudMessage, doors.ActionFailText, StringComparison.Ordinal))
        {
            return;
        }

        var roll = RollLockpick(lockLevel);
        var lockMsgs = doors.LockMessages;

        if (lockLevel >= LevelDoorRules.MagicLockMinLevel)
        {
            if (lockMsgs.LockedMagicMessage.Length > 0)
                motor.ShowMessage(lockMsgs.LockedMagicMessage, LockedMessageTicks);

            return;
        }

        var msgIdx = Math.Clamp((roll.Chance / 5) - 6, 0, lockMsgs.LockedSkillMessages.Length - 1);
        var msg = lockMsgs.LockedSkillMessages[msgIdx];

        if (msg.Length > 0)
            motor.ShowMessage(msg, LockedMessageTicks);
    }

    /// <summary>Formats the key pickup or door-unlock message from catalog tables.</summary>
    public string FormatKeyMessage(int keyId, bool isFound)
    {
        if (!content.IsLoaded)
            return string.Empty;

        return LevelDoorRules.FormatKeyMessage(
            keyId,
            isFound,
            content.Catalog.Tables.Items.KeyNames,
            content.Catalog.Tables.Domains.LevelSim.Doors);
    }

    /// <summary>Arms the pending city guard alert after a witnessed break-in.</summary>
    public void TriggerGuardAlarm(Vec2i triggerTile) => pendingGuardAlert = true;

    private byte GetClassLockpickDivisor(int classIndex)
    {
        var idx = Math.Clamp(classIndex, 0, 17);

        if (!content.IsLoaded)
            return 8;

        var table = content.Catalog.Tables.Items.ClassLockpickDivisors;
        return (uint)idx < (uint)table.Length && table[idx] > 0 ? table[idx] : (byte)8;
    }
}
