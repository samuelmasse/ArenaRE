namespace ArenaRE;

/// <summary>Sub-phase within an active classic haggle negotiation.</summary>
public enum ShopHagglePhase
{
    /// <summary>Displaying merchant opening or counter-offer line with <c>NEGOTBUT.IMG</c> or <c>YESNO.IMG</c>.</summary>
    Menu = 0,

    /// <summary>Prompting for typed numeric counter-offer inside <c>MENUSCRN.IMG</c> with cursor hidden.</summary>
    EnterOffer = 1,

    /// <summary>Displaying merchant deal confirmation line with <c>YESNO.IMG</c> (<c>YES / NO / CANCEL</c>).</summary>
    Confirm = 2,

    /// <summary>Displaying refusal or last-word message awaiting any click or keypress.</summary>
    PressKey = 3,
}
