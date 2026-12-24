namespace ArenaRE;

/// <summary>Interactive NPC conversation state for greetings, <c>Where is...</c> directions, and rumors.</summary>
[Level]
public class NpcTalkState(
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

    /// <summary>Gets the heading for the currently active NPC dialogue choice panel.</summary>
    public string ModernGetMenuTitle() => runtime.Menu.Mode switch
    {
        NpcTalkMenuMode.MainMenu => renderer.GetMainMenuTitle(),
        NpcTalkMenuMode.WhereIsCategory => "WHERE IS...",
        NpcTalkMenuMode.WhereIsSpecific => runtime.SpecificList.Title,
        NpcTalkMenuMode.RumorsMenu => renderer.GetRumorMenuTitle(),
        _ => "RESPONSE",
    };

    /// <summary>Populates <paramref name="dst"/> with the currently selectable dialogue choices.</summary>
    public void ModernGetChoices(List<string> dst)
    {
        dst.Clear();

        switch (runtime.Menu.Mode)
        {
            case NpcTalkMenuMode.MainMenu:
                dst.AddRange(renderer.GetMainMenuOptions());
                break;
            case NpcTalkMenuMode.WhereIsCategory:
                dst.AddRange(controller.Dialogue.GetWhereIsCategoryLabels(in runtime.Flags));
                break;
            case NpcTalkMenuMode.WhereIsSpecific:
                dst.AddRange(runtime.SpecificList.Labels);
                break;
            case NpcTalkMenuMode.RumorsMenu:
                dst.AddRange(renderer.GetRumorMenuOptions());
                break;
            case NpcTalkMenuMode.TextReply:
                dst.Add(runtime.Menu.CloseAfterReply ? "End Conversation" : "Continue");
                break;
        }
    }

    /// <summary>Executes choice <paramref name="index"/> immediately for Modern UI without classic pixel dissolves.</summary>
    public void ModernSelectChoice(int index)
    {
        host.Dissolve.Cancel();

        switch (runtime.Menu.Mode)
        {
            case NpcTalkMenuMode.MainMenu:
                controller.ExecuteMainMenuOption(index);
                host.Dissolve.Cancel();
                break;
            case NpcTalkMenuMode.WhereIsCategory:
                SelectWhereIsCategory(index);
                break;
            case NpcTalkMenuMode.WhereIsSpecific:
                SelectWhereIsSpecific(index);
                break;
            case NpcTalkMenuMode.RumorsMenu:
                var cat = index == 0 ? NpcRumorCategory.General : NpcRumorCategory.Work;
                var rumor = controller.Dialogue.ResolveRumor(in runtime.Identity, in runtime.Flags, cat);
                runtime.Menu.DialogueText = rumor.Text;
                runtime.Menu.CloseAfterReply = false;
                runtime.Menu.Mode = NpcTalkMenuMode.TextReply;
                break;
            case NpcTalkMenuMode.TextReply:
                if (runtime.Menu.CloseAfterReply)
                    controller.CloseDialogueToLevel();
                else controller.ContinueTalkMenu();
                break;
        }
    }

    /// <summary>Steps back one sub-menu or closes dialogue to the live street for Modern UI.</summary>
    public void ModernBack()
    {
        host.Dissolve.Cancel();

        switch (runtime.Menu.Mode)
        {
            case NpcTalkMenuMode.WhereIsSpecific:
                runtime.Menu.Mode = NpcTalkMenuMode.WhereIsCategory;
                break;
            case NpcTalkMenuMode.WhereIsCategory:
            case NpcTalkMenuMode.RumorsMenu:
                controller.ContinueTalkMenu();
                break;
            case NpcTalkMenuMode.TextReply:
                if (runtime.Menu.CloseAfterReply)
                    controller.CloseDialogueToLevel();
                else controller.ContinueTalkMenu();
                break;
            default:
                controller.CloseDialogueToLevel();
                break;
        }
    }

    /// <summary>Configures dialogue against a live <see cref="LevelEntKind.Townsfolk"/> Ent in the active level.</summary>
    public void Configure(EntMutIdx npcActor) => controller.Configure(npcActor);

    /// <summary>Configures dialogue against a stationary indoor/city patron flat sprite.</summary>
    public void ConfigureFlatPerson(Vec2i tile, int flatKind) => controller.ConfigureFlatPerson(tile, flatKind);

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

        runtime.Menu.CursorPos = host.CursorPosition;

        if (renderer.StepDissolve(delta))
            return;

        if (host.Overlay.IsModernUiOwningScreen)
            return;

        if (runtime.Menu.Mode == NpcTalkMenuMode.TextReply)
        {
            controller.UpdateTextReply();
            return;
        }

        var secondaryClick = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (host.Controls.MenuCancel.WasPressed || secondaryClick)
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

    private void SelectWhereIsCategory(int picked)
    {
        var labels = controller.Dialogue.GetWhereIsCategoryLabels(in runtime.Flags);

        if ((uint)picked >= (uint)labels.Length)
            return;

        var category = (NpcWhereIsCategory)picked;

        if (category is NpcWhereIsCategory.SpecificInn or NpcWhereIsCategory.SpecificTemple or NpcWhereIsCategory.SpecificStore)
        {
            if (controller.Dialogue.CheckWildernessNoIdea(out var wildMsg))
            {
                runtime.Menu.DialogueText = wildMsg;
                runtime.Menu.CloseAfterReply = false;
                runtime.Menu.Mode = NpcTalkMenuMode.TextReply;
                return;
            }

            var bldgKind = category switch
            {
                NpcWhereIsCategory.SpecificInn => WorldGeography.BuildingKindTavern,
                NpcWhereIsCategory.SpecificTemple => WorldGeography.BuildingKindTemple,
                _ => WorldGeography.BuildingKindEquipmentStore,
            };

            if (controller.OpenSpecificBuildingPicker(bldgKind, labels[picked]))
                return;
        }

        var res = controller.Directions.ResolveWhereIsCategory(in runtime.Identity, category);
        runtime.Menu.DialogueText = res.ResponseText;
        runtime.Menu.CloseAfterReply = false;
        runtime.Menu.Mode = NpcTalkMenuMode.TextReply;
    }

    private void SelectWhereIsSpecific(int picked)
    {
        var list = runtime.SpecificList;

        if ((uint)picked >= (uint)list.Labels.Count)
            return;

        var chosen = list.ResolveChoice(picked);
        var res = controller.Directions.TellWayToSquare(in runtime.Identity, chosen.Tile.X, chosen.Tile.Y, chosen.GeneratedName);
        runtime.Menu.DialogueText = res.ResponseText;
        runtime.Menu.CloseAfterReply = false;
        runtime.Menu.Mode = NpcTalkMenuMode.TextReply;
    }
}
