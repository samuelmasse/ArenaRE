namespace ArenaRE;

/// <summary>Interactive NPC conversation state for greetings, <c>Where is...</c> directions, and rumors.</summary>
[Level]
public class NpcTalkState(
    AppAudio audio,
    AppMenuHost host,
    LevelDoorSystem doors,
    LevelNpcTalkRuntime runtime,
    LevelNpcTalkRenderer renderer,
    LevelNpcTalkController controller) : State
{
    /// <summary>Gets whether an LCG pixel dissolve transition is currently active.</summary>
    public bool IsDissolving => host.Dissolve.IsActive;

    /// <summary>Gets the active dialogue sub-menu screen.</summary>
    public NpcTalkMenuMode CurrentMode => runtime.Menu.Mode;

    /// <summary>Gets the latest NPC dialogue or direction text displayed in the dialogue box.</summary>
    public string DialogueText => runtime.Menu.DialogueText;

    /// <summary>Gets the resolved display name of the NPC currently in conversation.</summary>
    public string NpcDisplayName => runtime.Flags.NpcDisplayName;

    /// <summary>Configures dialogue against a live <see cref="LevelEntKind.Townsfolk"/> Ent in the active level.</summary>
    public void Configure(EntMutIdx npcActor) => controller.Configure(npcActor);

    /// <summary>Configures dialogue from explicit NPC identity parameters.</summary>
    public void Configure(ushort npcSeed, bool isFemale, int raceIndex, int classIndex) =>
        controller.Configure(npcSeed, isFemale, raceIndex, classIndex);

    /// <inheritdoc />
    public override void Load() => controller.InitializeOnLoad(doors.IsPilferingArmed, doors.DisarmLockpick);

    /// <inheritdoc />
    public override void Update(double delta)
    {
        if (host.IsOverlayCapturingInput)
            return;

        if (host.Keyboard.IsKeyPressed(Keys.F6))
            audio.ToggleMusicBackend();

        runtime.Menu.CursorPos = host.CursorPosition;

        if (renderer.StepDissolve(delta))
            return;

        if (runtime.Menu.Mode == NpcTalkMenuMode.TextReply)
        {
            controller.UpdateTextReply();
            return;
        }

        var secondaryClick = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (host.Keyboard.IsKeyPressed(Keys.Escape) || secondaryClick)
        {
            controller.HandleBackOrExit();
            return;
        }

        switch (runtime.Menu.Mode)
        {
            case NpcTalkMenuMode.MainMenu:
                controller.UpdateMainMenu();
                break;

            case NpcTalkMenuMode.WhereIsCategory:
                controller.UpdateWhereIsCategoryList();
                break;

            case NpcTalkMenuMode.WhereIsSpecific:
                controller.UpdateWhereIsSpecificList();
                break;

            case NpcTalkMenuMode.RumorsMenu:
                controller.UpdateRumorsMenu();
                break;
        }
    }

    /// <inheritdoc />
    public override void Render() => renderer.RenderFrame();
}
