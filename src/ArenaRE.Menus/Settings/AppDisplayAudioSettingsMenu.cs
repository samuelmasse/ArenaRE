namespace ArenaRE;

/// <summary>Child Blend UI section exposing ArenaRE classic 3D detail distance, music synthesizer, and volume controls.</summary>
[App]
public class AppDisplayAudioSettingsMenu(RootBlendUi bl, AppStyle s, AppDisplaySettingsActions actions)
{
    /// <summary>Mounts the ArenaRE rendering and audio controls under <paramref name="root"/>.</summary>
    public void Create(EntMut root)
    {
        Node(root, out var section)
            .SizeRelativeV((1f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(8f);
        {
            Node(section)
                .Mutate(bl.S.MutedLabel)
                .TextV("RENDERING & AUDIO");

            Node(section, out var rendererRow)
                .Mutate(s.SettingRow);
            {
                Node(rendererRow)
                    .Mutate(s.SettingLabel)
                    .TextV("Renderer")
                    .TooltipV("3D Renderer Mode (F5)\nToggle instantaneously between Modern widescreen Vulkan 3D and Classic 320x200 DOS.");

                Node(rendererRow)
                    .Mutate(n => s.TogglePill(n, () => actions.IsModernRenderer))
                    .TextV("Modern (F5)")
                    .OnClickF(() => actions.SetRenderMode(ArenaRenderMode.Modern))
                    .TooltipV("Modern Vulkan 3D\nNative-resolution widescreen hardware 3D with smooth sub-tick interpolation.");

                Node(rendererRow)
                    .Mutate(n => s.TogglePill(n, () => !actions.IsModernRenderer))
                    .TextV("Classic (F5)")
                    .OnClickF(() => actions.SetRenderMode(ArenaRenderMode.Classic))
                    .TooltipV("Classic Software 3D\nAuthentic 320x200 4:3 CD-ROM v1.07 software raycaster.");
            }

            Node(section, out var uiRow)
                .Mutate(s.SettingRow);
            {
                Node(uiRow)
                    .Mutate(s.SettingLabel)
                    .TextV("UI Mode")
                    .TooltipV("UI Mode (F6)\nToggle between Modern 16:9 retro-textured UI and Classic 320x200 UI (Modern Renderer only).");

                Node(uiRow)
                    .Mutate(n => s.TogglePill(n, () => actions.IsModernUi))
                    .TextV("Modern (F6)")
                    .IsInputDisabledF(() => !actions.IsModernRenderer)
                    .OnClickF(() => actions.SetUiMode(ArenaUiMode.Modern))
                    .TooltipV("Modern Retro UI\nFull-height 16:9 viewport, native OS cursor, reorganized HUD, and KBM + Controller menus.");

                Node(uiRow)
                    .Mutate(n => s.TogglePill(n, () => !actions.IsModernUi))
                    .TextV("Classic (F6)")
                    .OnClickF(() => actions.SetUiMode(ArenaUiMode.Classic))
                    .TooltipV("Classic 320x200 UI\nOriginal bottom HUD bar, pixel cursor, and authentic 4:3 screens.");
            }

            Node(section, out var scaleRow)
                .Mutate(s.SettingRow);
            {
                Node(scaleRow)
                    .Mutate(s.SettingLabel)
                    .TextV("Render Scale")
                    .TooltipV("Modern Render Scale\nScales the 3D scene buffer from 25% (retro) to 200% (supersampled).");

                Node(scaleRow)
                    .Mutate(bl.S.Button)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("-")
                    .IsInputDisabledF(() => !actions.IsModernRenderer)
                    .OnClickF(() => actions.StepRenderScale(-1));

                Node(scaleRow)
                    .Mutate(bl.S.Field)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((76f, bl.S.Metrics.ButtonHeight))
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(bl.S.Palette.Text)
                    .TextF(actions.FormatRenderScaleLabel);

                Node(scaleRow)
                    .Mutate(bl.S.Button)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("+")
                    .IsInputDisabledF(() => !actions.IsModernRenderer)
                    .OnClickF(() => actions.StepRenderScale(1));
            }

            Node(section, out var detailRow)
                .Mutate(s.SettingRow);
            {
                Node(detailRow)
                    .Mutate(s.SettingLabel)
                    .TextV("3D Detail")
                    .TooltipV("Classic 3D Detail Distance\nAdjusts classic raycast view rings (synced with - / =, F2, and OP.IMG).");

                Node(detailRow)
                    .Mutate(bl.S.Button)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("-")
                    .OnClickF(() => actions.StepDetailRings(-1))
                    .TooltipV("Decrease classic 3D view distance by 1 ring.");

                Node(detailRow)
                    .Mutate(bl.S.Field)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((124f, bl.S.Metrics.ButtonHeight))
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(bl.S.Palette.Text)
                    .TextF(actions.FormatDetailLabel);

                Node(detailRow)
                    .Mutate(bl.S.Button)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("+")
                    .OnClickF(() => actions.StepDetailRings(1))
                    .TooltipV("Increase classic 3D view distance by 1 ring.");
            }

            Node(section, out var synthRow)
                .Mutate(s.SettingRow);
            {
                Node(synthRow)
                    .Mutate(s.SettingLabel)
                    .TextV("Music Synth")
                    .TooltipV("Music Synthesizer (F7)\nSwitch live between native General MIDI and YM3812 OPL2 FM synthesis.");

                Node(synthRow)
                    .Mutate(n => s.TogglePill(n, () => actions.IsGeneralMidi))
                    .TextV("General MIDI")
                    .IsInputDisabledF(() => !actions.HasGeneralMidi)
                    .OnClickF(() =>
                    {
                        if (!actions.IsGeneralMidi && actions.HasGeneralMidi)
                            actions.ToggleMusicBackend();
                    })
                    .TooltipV("General MIDI\nNative system MIDI synthesizer playback (when available).");

                Node(synthRow)
                    .Mutate(n => s.TogglePill(n, () => !actions.IsGeneralMidi))
                    .TextV("OPL2 FM")
                    .OnClickF(() =>
                    {
                        if (actions.IsGeneralMidi)
                            actions.ToggleMusicBackend();
                    })
                    .TooltipV("YM3812 OPL2 FM\nBuilt-in AdLib / Sound Blaster FM synthesizer using SAMPLE.OPL.");
            }

            Node(section, out var volumeRow)
                .Mutate(s.SettingRow);
            {
                Node(volumeRow)
                    .Mutate(s.SettingLabel)
                    .TextV("Volumes")
                    .TooltipV("Classic Audio Volumes\nAdjusts SFX and Music percentages (synced with OP.IMG sliders).");

                Node(volumeRow)
                    .Mutate(bl.S.MutedLabel)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .AlignmentV(Alignment.Vertical)
                    .TextV("SFX");

                Node(volumeRow)
                    .Mutate(bl.S.Button)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("-")
                    .OnClickF(() => actions.StepSfxVolume(-1));

                Node(volumeRow)
                    .Mutate(bl.S.Field)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((52f, bl.S.Metrics.ButtonHeight))
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(bl.S.Palette.Text)
                    .TextF(actions.FormatSfxVolumeLabel);

                Node(volumeRow)
                    .Mutate(bl.S.Button)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("+")
                    .OnClickF(() => actions.StepSfxVolume(1));

                Node(volumeRow)
                    .Mutate(bl.S.MutedLabel)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .AlignmentV(Alignment.Vertical)
                    .TextV("Music");

                Node(volumeRow)
                    .Mutate(bl.S.Button)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("-")
                    .OnClickF(() => actions.StepMusicVolume(-1));

                Node(volumeRow)
                    .Mutate(bl.S.Field)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .SizeRelativeV(Vec2.Zero)
                    .SizeV((52f, bl.S.Metrics.ButtonHeight))
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(bl.S.Palette.Text)
                    .TextF(actions.FormatMusicVolumeLabel);

                Node(volumeRow)
                    .Mutate(bl.S.Button)
                    .SizeWeightTypeV(SizeWeightType.Self)
                    .TextV("+")
                    .OnClickF(() => actions.StepMusicVolume(1));
            }
        }
    }
}
