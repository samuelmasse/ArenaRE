namespace ArenaRE;

/// <summary>Active haggle target, quantity, title, merchant dialogue, and informant dungeon name.</summary>
public struct ShopHaggleModalState
{
    /// <summary>Transaction kind being negotiated.</summary>
    public ShopHagglePurpose Purpose;

    /// <summary>Target stock or inventory slot index.</summary>
    public int TargetIndex;

    /// <summary>Batch quantity or stay duration in days.</summary>
    public int Quantity;

    /// <summary>Heading title for the haggle dialog.</summary>
    public string Title;

    /// <summary>Current merchant dialogue line.</summary>
    public string Dialogue;

    /// <summary>Expanded artifact dungeon name preserved across informant haggling.</summary>
    public string InformantDungeonName;
}
