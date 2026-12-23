namespace ArenaRE;

/// <summary>Event notification hub owned by <see cref="LevelMagicState"/> for magic visual and UI hooks.</summary>
public class MagicEventHub
{
    private string? pendingCastErrorMessage;

    /// <summary>Raised when Passwall or Create Wall modifies a map wall tile.</summary>
    public event Action<int, int, bool, int>? OnTempWallChanged;

    /// <summary>Raised when the player casts a spell with its 0..4 element index.</summary>
    public event Action<int>? OnPlayerSpellCast;

    /// <summary>Raised when Oghma Infinium is read, passing the permanent +50 attribute bonus points.</summary>
    public event Action<int>? OnOghmaInfiniumUsed;

    /// <summary>Gets or sets a pending spellbook cast error message awaiting modal display.</summary>
    public string? PendingCastErrorMessage
    {
        get => pendingCastErrorMessage;
        set => pendingCastErrorMessage = value;
    }

    /// <summary>Consumes and clears any pending spellbook cast error message.</summary>
    public string? ConsumePendingCastErrorMessage()
    {
        var message = pendingCastErrorMessage;
        pendingCastErrorMessage = null;
        return message;
    }

    /// <summary>Raises <see cref="OnTempWallChanged"/>.</summary>
    public void RaiseTempWallChanged(int tileX, int tileY, bool isCreateWall, int durationTicks) =>
        OnTempWallChanged?.Invoke(tileX, tileY, isCreateWall, durationTicks);

    /// <summary>Raises <see cref="OnPlayerSpellCast"/>.</summary>
    public void RaisePlayerSpellCast(int element) => OnPlayerSpellCast?.Invoke(element);

    /// <summary>Raises <see cref="OnOghmaInfiniumUsed"/> and returns whether a subscriber handled it.</summary>
    public bool TryRaiseOghmaInfiniumUsed(int bonusPoints)
    {
        if (OnOghmaInfiniumUsed == null)
            return false;

        OnOghmaInfiniumUsed.Invoke(bonusPoints);
        return true;
    }
}
