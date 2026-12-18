namespace ArenaRE;

/// <summary>Complete per-frame render parameters passed to <see cref="AppCharCreationRenderer"/>.</summary>
public struct CharCreationRenderFrame
{
    /// <summary>Active wizard stage.</summary>
    public CharCreationStage Stage;
    /// <summary>Active modal overlay or animation sub-phase.</summary>
    public CharCreationOverlayKind Overlay;
    /// <summary>Mutable character creation draft.</summary>
    public CharacterCreationDraft Draft;
    /// <summary>World text engine for expanding <c>TEMPLATE.DAT</c> racial lore.</summary>
    public WorldTextEngine TextEngine;
    /// <summary>Quiz roller, glow, and archetype movie render inputs.</summary>
    public CharCreationQuizView Quiz;
    /// <summary>Stage list, attribute, bio, and unroll animation render inputs.</summary>
    public CharCreationUiView Ui;
    /// <summary>Caret, cursor, and backdrop-only render flags.</summary>
    public CharCreationEditView Edit;
}
