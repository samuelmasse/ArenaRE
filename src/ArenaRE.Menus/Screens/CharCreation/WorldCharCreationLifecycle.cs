namespace ArenaRE;

/// <summary>Manages character creation wizard start, cancellation, stat rolling, and finalization into the intro vision.</summary>
[World]
public class WorldCharCreationLifecycle(
    Log log,
    AppArenaContent content,
    AppAudio audio,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    WorldCharacterGenerator generator,
    WorldCharCreationQuizSession quizSession,
    WorldCharCreationRuntime runtime)
{
    private const int InitialBlackHoldRetraces = 27;

    /// <summary>Resets wizard state, loads quiz data, starts the initial black-hold fade, and plays creation music.</summary>
    public void BeginWizard(bool awaitingMouseRelease)
    {
        runtime.Reset(awaitingMouseRelease);
        session.Clock.SetTotalMinutes(WorldClock.StartingTotalMinutes);
        quizSession.LoadAssets();
        runtime.Fade.StartBlackHold(
            InitialBlackHoldRetraces,
            () => runtime.Fade.StartFadeIn(
                1,
                ClassicPaletteFade.FastFadeRetraces,
                () => runtime.Transitions.HideInitialMenuDuringFade = false));
        audio.PlayMusic("SHEET.XMI");
        log.Info("Entered Character Creation wizard.");
    }

    /// <summary>Stops creation music and fades back to the title menu.</summary>
    public void CancelToTitle()
    {
        audio.StopMusic();
        runtime.Fade.StartFadeOut(lifecycle.ReturnToTitleMenu);
    }

    /// <summary>Finalizes the created character into the world session and fades into the opening intro vision.</summary>
    public void CommitCharacter()
    {
        audio.StopMusic();
        runtime.Fade.StartFadeOut(() =>
        {
            generator.FinalizeCharacter(runtime.Draft, session.Player);
            session.Clock.SetTotalMinutes(WorldClock.StartingTotalMinutes);
            session.Geography.EnterStartDungeon();
            var raceName = content.Catalog.Characters.Races[session.Player.Identity.RaceIndex].Name;
            var className = content.Catalog.Characters.Classes[session.Player.Identity.ClassIndex].Name;
            log.Info(
                $"Created '{session.Player.Identity.Name}' ({raceName} {className}, "
                + $"HP {session.Player.Vitals.MaxHp}, SP {session.Player.Vitals.MaxSp}).");
            runtime.Flow.Completed = true;
            lifecycle.EnterIntroVision();
        });
    }

    /// <summary>Rolls fresh attributes, bonus points, gold, and HP into the active draft.</summary>
    public void RollStats() => generator.RollStats(runtime.Draft);

    /// <summary>Rolls stats if the active draft has not yet rolled base attributes.</summary>
    public void RollStatsIfUnrolled()
    {
        if (runtime.Draft.BasePercent[0] == 0)
            generator.RollStats(runtime.Draft);
    }

    /// <summary>Toggles between active music playback backends.</summary>
    public void ToggleMusicBackend() => audio.ToggleMusicBackend();
}
