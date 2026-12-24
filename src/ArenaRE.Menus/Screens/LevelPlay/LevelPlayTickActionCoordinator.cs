namespace ArenaRE;

/// <summary>Coordinates floor changes, transitions, viewport clicks, UI actions, field rest, and post-tick events.</summary>
[Level]
public class LevelPlayTickActionCoordinator(
    AppScreenHandoffState handoff,
    LevelPlaySimulationHub sim,
    LevelPlayFloorChanger floorChanger,
    LevelPlayTransitionController transitions,
    LevelPlayViewportClickController viewportClick,
    LevelPlayUiActionController uiActions,
    LevelPlayFieldRestRunner fieldRest,
    LevelPlayPostTickController postTick)
{
    /// <summary>Gets the shared cross-screen handoff container.</summary>
    public AppScreenHandoffState Handoff => handoff;

    /// <summary>Attempts an in-place dungeon floor change; returns true if handled without fading.</summary>
    public bool TryPerformInPlaceFloorChange(LevelTransitionKind kind) => floorChanger.TryPerformInPlaceFloorChange(kind);

    /// <summary>Dispatches a level transition request.</summary>
    public void HandleLevelTransition(LevelTransitionRequest req) => transitions.HandleLevelTransition(req);

    /// <summary>Fades directly into the defeat ending sequence when the player dies mid-tick.</summary>
    public void FadeToDeathEnding() => transitions.FadeToEnding(false, ClassicPaletteFade.DefaultFadeInSteps, 0);

    /// <summary>Processes a physics-phase viewport click or Modern interact.</summary>
    public bool HandlePhysicsPhaseViewportClick(Vec2i clickPos, bool fromModernInteract) =>
        viewportClick.HandlePhysicsPhaseViewportClick(clickPos, fromModernInteract);

    /// <summary>Returns whether a deferred click position hits a rendered sprite, actor, or static flat.</summary>
    public bool HasDeferredSpriteHit(Vec2i clickPos) => viewportClick.HasDeferredSpriteHit(clickPos);

    /// <summary>Processes a deferred actor, corpse, key, or flat click.</summary>
    public bool HandleDeferredActorOrObjectClick(Vec2i clickPos) =>
        viewportClick.HandleDeferredActorOrObjectClick(clickPos);

    /// <summary>Dispatches a HUD button or gameplay hotkey action.</summary>
    public void HandleUiAction(LevelUiAction action) => uiActions.HandleUiAction(action, false);

    /// <summary>Dispatches a HUD button or gameplay hotkey action with source metadata.</summary>
    public void HandleUiAction(LevelUiAction action, bool fromHudBar) => uiActions.HandleUiAction(action, fromHudBar);

    /// <summary>
    /// Steps one field-rest slice before dispatching a same-tick keyboard UI action; returns true if the tick ended early.
    /// </summary>
    public bool TryStepFieldRestBeforeUiAction(LevelUiAction uiAction, bool deferClockMinuteTick)
    {
        var consumed = fieldRest.TryStepFieldRestBeforeUiAction(uiAction, deferClockMinuteTick, out var died);

        if (died)
            postTick.CheckPostTickEvents();

        return consumed;
    }

    /// <summary>Steps one pending tavern bedroom rest tick.</summary>
    public void StepPendingTavernRestTick() => fieldRest.StepPendingTavernRestTick();

    /// <summary>Steps one active real-time field rest tick and runs post-tick checks if the player died.</summary>
    public void StepActiveFieldRestFrame()
    {
        if (fieldRest.StepActiveFieldRestFrame())
            postTick.CheckPostTickEvents();
    }

    /// <summary>Evaluates post-tick endings, death, guard alerts, Jagar warnings, riddles, level-ups, and transitions.</summary>
    public void CheckPostTickEvents() => postTick.CheckPostTickEvents();

    /// <summary>Consumes any pending transition queued by <see cref="LevelDoorSystem"/>.</summary>
    public LevelTransitionRequest? ConsumePendingTransition() => sim.Doors.ConsumePendingTransition();
}
