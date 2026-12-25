namespace ArenaRE;

/// <summary>Configures NPC dialogue sessions and handles menu, list, rumor, and text-reply interactions.</summary>
[Level]
public class LevelNpcTalkController(
    AppArenaContent content,
    AppMenuHost host,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    LevelNpcDialogueService dialogue,
    LevelNpcDirectionsService directions,
    LevelNpcTalkRuntime runtime,
    LevelNpcTalkRenderer renderer)
{
    private const ushort GameFlagTalkDisabled = 0x4000;
    private const ushort ClickedFlatRecordOffset = 0x3D96;

    /// <summary>Gets the NPC dialogue and directions resolution services.</summary>
    public LevelNpcDialogueService Dialogue => dialogue;
    /// <summary>Gets the NPC directions resolution service.</summary>
    public LevelNpcDirectionsService Directions => directions;

    /// <summary>Configures dialogue against a live <see cref="LevelEntKind.Townsfolk"/> Ent.</summary>
    public void Configure(EntMutIdx npcActor)
    {
        var hasEnt = npcActor.IsAlive;
        var playerTile = dialogue.CurrentPlayerTile;
        var tileX = hasEnt ? npcActor.Position.X >> 7 : playerTile.X;
        var tileY = hasEnt ? npcActor.Position.Y >> 7 : playerTile.Y;
        var seed = ResolveActorSeed(hasEnt, npcActor, tileX, tileY);
        var dosSlotOffset = hasEnt && npcActor.HasActorSlot
            ? (ushort)(0x0AB3 + npcActor.ActorSlot * 0x1C)
            : (ushort)0;

        runtime.Identity = new()
        {
            NpcActor = hasEnt ? npcActor : default,
            NpcSeed = seed,
            ClickedActorSlotOffset = dosSlotOffset,
            NpcIsFemale = hasEnt && (npcActor.Flags & LevelEntFlags.Female) != 0,
            NpcRaceIndex = Math.Clamp(session.Geography.Location.ProvinceIndex, 0, 7),
            NpcClassIndex = hasEnt ? Math.Clamp(npcActor.NpcClassId, 0, 17) : 0,
            NpcTile = new(tileX, tileY),
            FlatKind = -1,
        };
        var hasGenRumor = hasEnt && (npcActor.PaletteSeed & 0x0008) != 0;
        var hasGreeted = hasEnt && (npcActor.Flags & LevelEntFlags.Greeted) != 0;
        InitializeFlagsAndMenu(hasGenRumor, hasEnt, hasGreeted);
    }

    /// <summary>Configures dialogue against a stationary indoor/city patron flat.</summary>
    public void ConfigureFlatPerson(Vec2i tile, int flatKind)
    {
        var worldX = (ushort)((tile.X << 7) + 0x40);
        var worldY = (ushort)((tile.Y << 7) + 0x40);
        var flatKey = (ushort)(((worldX >> 8) | (worldX << 8)) + worldY);
        var seed = (ushort)(flatKey & 0x7FFF);
        runtime.Identity = new()
        {
            NpcActor = default,
            NpcSeed = seed == 0 ? (ushort)1 : seed,
            ClickedActorSlotOffset = ClickedFlatRecordOffset,
            NpcRaceIndex = Math.Clamp(session.Geography.Location.ProvinceIndex, 0, 7),
            NpcTile = tile,
            FlatKind = flatKind,
        };
        InitializeFlagsAndMenu(false, false, false);
    }

    /// <summary>Configures dialogue from explicit NPC identity parameters.</summary>
    public void Configure(ushort npcSeed, bool isFemale, int raceIndex, int classIndex)
    {
        runtime.Identity = new()
        {
            NpcActor = default,
            NpcSeed = npcSeed == 0 ? (ushort)1 : npcSeed,
            NpcIsFemale = isFemale,
            NpcRaceIndex = Math.Clamp(raceIndex, 0, 7),
            NpcClassIndex = Math.Clamp(classIndex, 0, 17),
            NpcTile = dialogue.CurrentPlayerTile,
            FlatKind = -1,
        };
        InitializeFlagsAndMenu(true, true, false);
    }

    /// <summary>Prepares the backdrop, saved RNG seed, and optional armed-pilfering immediate pickpocket on state load.</summary>
    public void InitializeOnLoad(bool isPilferingArmed, Action disarmLockpick)
    {
        dialogue.EnsureTextEngineLoaded();

        if (runtime.Identity.NpcSeed == 0)
            Configure(0x1024, false, Math.Clamp(session.Geography.Location.ProvinceIndex, 0, 7), 0);

        renderer.CaptureBackdrop();
        runtime.Flags.SavedRngSeed = session.Rng.Seed;
        runtime.Menu = new()
        {
            Mode = NpcTalkMenuMode.MainMenu,
            CursorPos = host.CursorPosition,
            OpenedCursorPos = host.CursorPosition,
            DialogueText = string.Empty,
        };
        runtime.SpecificList.Title = string.Empty;

        if (isPilferingArmed)
        {
            disarmLockpick();
            var pp = dialogue.TryPickpocket(in runtime.Identity);

            if (pp.Succeeded)
                renderer.ShowTextReply(pp.Message, true, false);
            else CloseDialogueToLevel();
        }
        else if (runtime.Identity.FlatKind >= 0 && (session.State.Flags.GameFlags & GameFlagTalkDisabled) != 0)
        {
            var msg = content.Catalog.Tables.Domains.UiScreens.NpcTalk.Messages.WildNoIdea;
            renderer.ShowTextReply(msg, true, false);
        }
    }

    /// <summary>Handles dismissing a modal text reply back to the top-level menu or out of dialogue.</summary>
    public void UpdateTextReply()
    {
        var controls = host.Controls;
        var mouseDismiss = host.CanAcceptRawClick && (host.Mouse.IsMainPressed() || host.Mouse.IsSecondaryPressed());

        if (!controls.MenuAdvance.WasPressed
            && !controls.MenuConfirm.WasPressed
            && !controls.MenuCancel.WasPressed
            && !mouseDismiss)
            return;

        renderer.StartDissolveOutToBackdrop(() =>
        {
            if (runtime.Menu.CloseAfterReply)
            {
                runtime.Menu.CloseAfterReply = false;
                CloseDialogueToLevel();
            }
            else ContinueTalkMenu();
        }, false);
    }

    /// <summary>Handles Escape or secondary click across the stacked menus and scrollable lists.</summary>
    public void HandleBackOrExit()
    {
        if (runtime.Menu.Mode == NpcTalkMenuMode.WhereIsSpecific)
        {
            if (!host.IsModernUiActive) { CloseDialogueToLevel(); return; }
            runtime.Menu.Mode = NpcTalkMenuMode.WhereIsCategory;
            runtime.Menu.ListScroll = 0;
            runtime.Menu.ListSelected = 0;
            return;
        }

        if (runtime.Menu.Mode == NpcTalkMenuMode.WhereIsCategory)
        {
            if (!host.IsModernUiActive) CloseDialogueToLevel();
            else ContinueTalkMenu();
            return;
        }

        if (runtime.Menu.Mode == NpcTalkMenuMode.RumorsMenu)
        {
            renderer.StartDissolveOutToBackdrop(host.IsModernUiActive ? ContinueTalkMenu : CloseDialogueToLevel, true);
            return;
        }

        renderer.StartDissolveOutToBackdrop(CloseDialogueToLevel, true);
    }

    /// <summary>Handles input on the top-level 4-item <c>ASK ABOUT ?</c> stacked menu.</summary>
    public void UpdateMainMenu()
    {
        var opts = renderer.GetMainMenuOptions();
        var chosen = NpcTalkInputHelper.ReadStackedMenuSelection(
            host, ref runtime.Menu, runtime.Hits.LastMenuRects, opts.Length, [Keys.W, Keys.H, Keys.R, Keys.E]);

        if (chosen < 0)
            return;

        runtime.Menu.SelectedMenuIndex = chosen;
        var selectedIdx = chosen;
        renderer.StartDissolveOutToBackdrop(() => ExecuteMainMenuOption(selectedIdx), true);
    }

    /// <summary>Handles input on the scrollable <c>Where is...</c> category list.</summary>
    public void UpdateWhereIsCategoryList()
    {
        var labels = dialogue.GetWhereIsCategoryLabels(in runtime.Flags);
        if (labels.Length <= 0) { ContinueTalkMenu(); return; }

        var picked = NpcTalkInputHelper.UpdateScrollableList(host, ref runtime.Menu, runtime.Hits.LastListLayout, labels.Length);
        if (picked < 0) return;

        var category = (NpcWhereIsCategory)picked;

        if (category is NpcWhereIsCategory.SpecificInn or NpcWhereIsCategory.SpecificTemple or NpcWhereIsCategory.SpecificStore)
        {
            if (dialogue.CheckWildernessNoIdea(out var wildMsg))
            {
                renderer.ShowTextReply(wildMsg, false, false);
                return;
            }

            var bldgKind = category == NpcWhereIsCategory.SpecificInn
                ? WorldGeography.BuildingKindTavern
                : category == NpcWhereIsCategory.SpecificTemple
                    ? WorldGeography.BuildingKindTemple
                    : WorldGeography.BuildingKindEquipmentStore;

            if (OpenSpecificBuildingPicker(bldgKind, labels[picked]))
                return;
        }

        var res = directions.ResolveWhereIsCategory(in runtime.Identity, category);
        renderer.ShowTextReply(res.ResponseText, false, true);
    }

    /// <summary>Handles input on the specific named Tavern, Temple, or Equipment Store picker.</summary>
    public void UpdateWhereIsSpecificList()
    {
        var list = runtime.SpecificList;
        if (list.Labels.Count <= 0) { ContinueTalkMenu(); return; }

        var picked = NpcTalkInputHelper.UpdateScrollableList(host, ref runtime.Menu, runtime.Hits.LastListLayout, list.Labels.Count);
        if (picked < 0) return;

        var chosen = list.ResolveChoice(picked);
        var res = directions.TellWayToSquare(in runtime.Identity, chosen.Tile.X, chosen.Tile.Y, chosen.GeneratedName);
        renderer.ShowTextReply(res.ResponseText, false, true);
    }

    /// <summary>Handles input on the 2-item <c>Rumor Type</c> stacked menu.</summary>
    public void UpdateRumorsMenu()
    {
        var opts = renderer.GetRumorMenuOptions();
        var chosen = NpcTalkInputHelper.ReadStackedMenuSelection(
            host, ref runtime.Menu, runtime.Hits.LastMenuRects, opts.Length, [Keys.G, Keys.W]);
        if (chosen < 0) return;

        var category = chosen == 0 ? NpcRumorCategory.General : NpcRumorCategory.Work;
        renderer.StartDissolveOutToBackdrop(() =>
        {
            var res = dialogue.ResolveRumor(in runtime.Identity, in runtime.Flags, category);
            renderer.ShowTextReply(res.Text, false, false);
        }, true);
    }

    private void InitializeFlagsAndMenu(bool hasGeneralRumor, bool hasWorkRumor, bool hasGreeted)
    {
        runtime.Flags = new()
        {
            HasGeneralRumor = hasGeneralRumor,
            HasWorkRumor = hasWorkRumor,
            HasGreeted = hasGreeted,
            SavedRngSeed = session.Rng.Seed,
            NpcDisplayName = string.Empty,
        };
        runtime.Menu = new()
        {
            Mode = NpcTalkMenuMode.MainMenu,
            CursorPos = new(160, 100),
            OpenedCursorPos = new(160, 100),
            DialogueText = string.Empty,
        };
        runtime.SpecificList.Title = string.Empty;
        runtime.Flags.NpcDisplayName = dialogue.ResolveNpcDisplayName(in runtime.Identity);
    }

    /// <summary>Executes top-level talk option <paramref name="idx"/> directly.</summary>
    public void ExecuteMainMenuOption(int idx)
    {
        if (idx == 3) { CloseDialogueToLevel(); return; }
        switch (idx)
        {
            case 0:
                var reply = dialogue.TalkGreeting(ref runtime.Identity, ref runtime.Flags);
                if (runtime.Identity.NpcActor.IsAlive && runtime.Flags.HasGreeted)
                    runtime.Identity.NpcActor.Flags |= LevelEntFlags.Greeted;
                renderer.ShowTextReply(reply, false, false);
                break;
            case 1:
                runtime.Menu.Mode = NpcTalkMenuMode.WhereIsCategory;
                runtime.Menu.ListScroll = 0;
                runtime.Menu.ListSelected = 0;
                break;
            case 2:
                dialogue.SeedRumorsFromPitTicks();
                runtime.Menu.Mode = NpcTalkMenuMode.RumorsMenu;
                runtime.Menu.SelectedMenuIndex = 0;
                runtime.Menu.OpenedCursorPos = host.CursorPosition;
                break;
        }
    }

    /// <summary>Returns to the top-level <c>ASK ABOUT ?</c> menu.</summary>
    public void ContinueTalkMenu()
    {
        runtime.Menu.Mode = NpcTalkMenuMode.MainMenu;
        runtime.Menu.SelectedMenuIndex = 0;
        runtime.Menu.OpenedCursorPos = host.CursorPosition;
    }

    /// <summary>Ends dialogue, restores RNG seed, and resumes the active level.</summary>
    public void CloseDialogueToLevel()
    {
        dialogue.EndDialogue(runtime.Flags.SavedRngSeed);

        if (!host.IsModernUiActive)
            lifecycle.Handoff.HoldCursorUntilNextTickOnResume = true;

        lifecycle.ResumeCurrentLevel();
    }

    /// <summary>Populates and opens the specific building list for <paramref name="buildingKind"/>.</summary>
    public bool OpenSpecificBuildingPicker(int buildingKind, string title)
    {
        var list = runtime.SpecificList;
        list.Clear();
        var matches = directions.CollectBuildingsOfKind(buildingKind);
        if (matches.Count == 0) return false;
        list.Populate(matches, title);
        runtime.Menu.Mode = NpcTalkMenuMode.WhereIsSpecific;
        runtime.Menu.ListScroll = 0;
        runtime.Menu.ListSelected = 0;
        return true;
    }

    private static ushort ResolveActorSeed(bool hasEnt, EntMutIdx npcActor, int tileX, int tileY)
    {
        ushort seed;

        if (hasEnt && npcActor.HasPaletteSeed && npcActor.PaletteSeed != 0)
            seed = npcActor.PaletteSeed;
        else if (hasEnt)
            seed = (ushort)((tileX * 131) ^ (tileY * 37) ^ (npcActor.FlatIndex * 17) ^ 0x1357);
        else seed = 0x1234;

        return seed == LevelNpcTalkRules.InvalidSentinel || seed == 0 ? (ushort)0x0001 : seed;
    }
}
