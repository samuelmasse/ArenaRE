namespace ArenaRE;

/// <summary>Contributes ArenaRE level, ECS Ent, active renderer mode, and audio rows to <see cref="RootPerf"/>.</summary>
[App]
public class AppPerfSection(AppScopeMount mount, AppRenderSettings renderSettings, AppAudio audio, RootText text) : IPerfSection
{
    private const string AreaTooltip = "Active Arena Area\nCurrent MIF map filename, area kind, and dungeon floor.";
    private const string ViewTooltip = "3D Camera & Renderer (F5)\nPlayer tile, 0..511 heading, renderer mode, and scale/rings.";
    private const string EntsTooltip = "Active ECS Ents\nLive Actor, Loot, and Projectile Ent counts in LevelEntArena.";
    private const string AudioTooltip = "Audio Synthesis & Track\nActive music backend (GM or OPL2 via F6) and playing .XMI song.";
    private const string StateTooltip = "Active Engine State\nCurrent screen state (F5 Renderer, F10 Display Settings).";

    /// <inheritdoc />
    public void WriteRows(PerfRowBuffer rows)
    {
        var level = mount.ActiveLevel;
        var world = mount.ActiveWorld;

        if (level != null && world != null)
        {
            WriteLevelRows(rows, world, level);
            return;
        }

        rows.SetBadge(renderSettings.IsModern ? "Menu  Modern" : "Menu  Classic");
        rows.AddRow(text.Format("Screen {0}", mount.CurrentState.GetType().Name), StateTooltip);
        WriteAudioRow(rows);
    }

    private void WriteLevelRows(PerfRowBuffer rows, WorldScope world, LevelScope level)
    {
        var geo = world.Get<WorldSession>().Geography;
        var motor = level.Get<LevelPlayerMotor>();
        var renderer = level.Get<LevelClassic3DRenderer>();
        var actorBag = level.Get<LevelActorBag>();
        var lootBag = level.Get<LevelLootBag>();
        var projBag = level.Get<LevelProjectileBag>();
        var mif = string.IsNullOrEmpty(geo.Location.ActiveMifName) ? "(none)" : geo.Location.ActiveMifName;

        rows.SetBadge(renderSettings.IsModern
            ? text.Format("Modern {0}%", renderSettings.RenderScale)
            : text.Format("Classic {0}r", renderer.DetailRings));
        rows.AddRow(
            text.Format("Area {0} ({1} F{2})", mif, geo.Location.AreaKind, geo.Place.CurrentFloorLevel + 1),
            AreaTooltip);
        rows.AddRow(
            renderSettings.IsModern
                ? text.Format("Pos ({0},{1}) H:{2}  Modern {3}%", motor.TileX, motor.TileY, motor.Heading, renderSettings.RenderScale)
                : text.Format("Pos ({0},{1}) H:{2}  320x200 {3}r", motor.TileX, motor.TileY, motor.Heading, renderer.DetailRings),
            ViewTooltip);
        rows.AddRow(
            text.Format("Ents Act:{0} Loot:{1} Proj:{2}", actorBag.Ents.Length, lootBag.Ents.Length, projBag.Ents.Length),
            EntsTooltip);
        WriteAudioRow(rows);
    }

    private void WriteAudioRow(PerfRowBuffer rows)
    {
        var backend = audio.MusicBackend == ArenaMusicBackend.GeneralMidi ? "GM" : "OPL2";
        var song = string.IsNullOrEmpty(audio.ActiveSongName) ? "Silent" : audio.ActiveSongName;
        rows.AddRow(
            text.Format("Audio {0}  {1}  SFX:{2}% MUS:{3}%", backend, song, audio.SfxVolumeLevel, audio.MusicVolumeLevel),
            AudioTooltip);
    }
}
