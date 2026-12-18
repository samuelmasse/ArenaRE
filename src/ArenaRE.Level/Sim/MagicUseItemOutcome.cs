namespace ArenaRE;

/// <summary>Outcome returned by <see cref="LevelMagicSystem.TryUseInventoryItem"/>.</summary>
public enum MagicUseItemOutcome : byte
{
    /// <summary>Item spell or artifact power was invoked successfully.</summary>
    Used = 0,

    /// <summary>Potion was consumed and its effect was applied.</summary>
    Drunk = 1,

    /// <summary>Item ran out of charges or durability and broke or vanished.</summary>
    Broke = 2,

    /// <summary>Charged item divisor was zero.</summary>
    DivideByZero = 3,

    /// <summary>Item category is invalid for activation.</summary>
    InvalidCategory = 4,

    /// <summary>Item has no usable active effect or slot is unoccupied.</summary>
    NoEffect = 5,

    /// <summary>Daily artifact charm was already used today.</summary>
    AlreadyUsedToday = 6,

    /// <summary>Oghma Infinium granted permanent +50 attribute bonus points and vanished.</summary>
    OghmaUsed = 7,
}
