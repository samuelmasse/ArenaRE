namespace ArenaRE;

/// <summary>Groups mutable numeric prompt, Yes/No prompt, message box, spell preview, and Spellmaker state.</summary>
[Level]
public class LevelShopSubmodalData
{
    private readonly ShopSpellmakerListsState spellmakerLists = new();
    private ShopNumericPromptState numeric = new()
    {
        Title = string.Empty,
        Prompt = string.Empty,
        MaxDigits = 6,
    };
    private ShopYesNoPromptState yesNo = new()
    {
        Title = string.Empty,
        Body = string.Empty,
        YesLabel = "Yes",
        NoLabel = "No",
        AuxText = string.Empty,
    };
    private ShopMessageBoxState messageBox = new()
    {
        Text = string.Empty,
        Color = 0x60,
        PreviewSpellOptionIndex = -1,
    };
    private ShopSpellmakerEditorState spellmakerEditor = new()
    {
        PendingEffectId = -1,
        FormSlotIndex = -1,
    };
    private ShopRepairQuoteState repairQuote = new()
    {
        InventorySlot = -1,
        ItemName = string.Empty,
    };
    private TemplateDat? rawTemplates;

    /// <summary>Gets the mutable Spellmaker picker list and message buffers.</summary>
    public ShopSpellmakerListsState SpellmakerLists => spellmakerLists;

    /// <summary>Gets a mutable reference to the numeric input modal state.</summary>
    public ref ShopNumericPromptState Numeric => ref numeric;

    /// <summary>Gets a mutable reference to the Yes/No confirmation modal state.</summary>
    public ref ShopYesNoPromptState YesNo => ref yesNo;

    /// <summary>Gets a mutable reference to the centered message box and standard spell preview state.</summary>
    public ref ShopMessageBoxState MessageBox => ref messageBox;

    /// <summary>Gets a mutable reference to the Spellmaker editor flags and active form state.</summary>
    public ref ShopSpellmakerEditorState SpellmakerEditor => ref spellmakerEditor;

    /// <summary>Gets a mutable reference to the active Equipment Store repair quote state.</summary>
    public ref ShopRepairQuoteState RepairQuote => ref repairQuote;

    /// <summary>Gets a mutable reference to the lazily parsed raw <c>TEMPLATE.DAT</c> table.</summary>
    public ref TemplateDat? RawTemplates => ref rawTemplates;
}
