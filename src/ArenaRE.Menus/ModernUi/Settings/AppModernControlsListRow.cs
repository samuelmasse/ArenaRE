namespace ArenaRE;

/// <summary>Represents one visible KBM Controls list row (either an action row or an expanded composite sub-row).</summary>
/// <param name="Definition">The backing input action definition.</param>
/// <param name="StepIndex">Zero-based composite step index (0..3), or <c>-1</c> for a top-level action row.</param>
/// <param name="StepLabel">Plain-English sub-row label (for example <c>Move Forward</c>), or empty for action rows.</param>
/// <param name="IsExpandable">Whether this action row supports expanding directional composite sub-rows.</param>
/// <param name="IsExpanded">Whether this action row is currently expanded.</param>
public readonly record struct AppModernControlsListRow(
    InputActionDefinition Definition,
    int StepIndex,
    string StepLabel,
    bool IsExpandable,
    bool IsExpanded)
{
    /// <summary>Gets whether this row is an indented composite direction sub-row.</summary>
    public bool IsSubRow => StepIndex >= 0;
}
