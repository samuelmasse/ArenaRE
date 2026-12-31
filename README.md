<p align="center">
  <img src="res/Icon.png" alt="ArenaRE" width="128" />
</p>

<h1 align="center">ArenaRE</h1>

<p align="center">
  <a href="https://github.com/samuelmasse/ArenaRE/actions/workflows/ci.yml"><img src="https://github.com/samuelmasse/ArenaRE/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <img src="https://img.shields.io/badge/.NET-11-512BD4" alt=".NET 11" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue" alt="MIT License" /></a>
</p>

ArenaRE is a C# / .NET 11 reimplementation of **The Elder Scrolls: Arena** (CD-ROM v1.07) built on [AlvorKit](https://github.com/samuelmasse/AlvorKit) and Vulkan 1.3 across Windows, macOS, and Linux.

It runs the complete game with byte-exact Classic DOS v1.07 parity alongside a native-resolution widescreen Vulkan 1.3 3D renderer, rebuilt modern UI and menus, full mouselook, controller support, and dual YM3812 OPL2 FM / General MIDI audio. You can switch between Classic and Modern rendering (`F5`), Classic and Modern UI (`F6`), and OPL2 FM or General MIDI music (`F7`) live without reloading.

This repository contains no copyrighted Bethesda assets, text strings, or executables. Supply your own legal CD-ROM v1.07 installation (`ACD.EXE` and `GLOBAL.BSA`), including the free Steam release.

| Classic (`320x200` DOS software)                               | Modern Vulkan 1.3 + Classic UI (`F5`)                                           | Modern Vulkan 1.3 + Modern UI (`F5` + `F6`)                       |
| :------------------------------------------------------------- | :------------------------------------------------------------------------------ | :---------------------------------------------------------------- |
| ![Solitude Classic Renderer](docs/images/solitude-classic.png) | ![Solitude Modern Vulkan Classic UI](docs/images/solitude-modern-classicui.png) | ![Solitude Modern Vulkan and UI](docs/images/solitude-modern.png) |

https://github.com/user-attachments/assets/9592bbf1-0734-425d-9407-bff61f657fbd

_Live 60 fps Vulkan 1.3 gameplay capture with synchronized YM3812 OPL2 music and `.VOC` combat/UI audio: Imperial Palace (`IMPPAL.MIF`) exploration, Fireball and directional Longsword combat, and live `F5` / `F6` switching, snowy night exploration in Solitude, candlelit 3D Mages Guild walk with Spellmaker, Equipment Store, and NPC dialogue, and Rimmen sunset exploration with the radial Quick Menu, Character Sheet, Unified Parchment Scroll (`Local Map` -> `Tamriel` -> `Skyrim`), Pause Menu, and KBM/Controller Controls._

## DOS v1.07 parity and TAS verification

In Classic mode, ArenaRE targets exact parity with the original DOS CD-ROM v1.07 executable (`ACD.EXE`) across all 87 gameplay modules. Every frame of the pure-input tool-assisted speedruns (TAS) shown below is checked against real DOS `ACD.EXE` v1.07 on all `64,000` `320x200` VGA Mode 13h pixels, all `768` 6-bit VGA DAC palette bytes, the 32-bit LCG RNG seed, `70 Hz` VGA retrace and `18.2 Hz` PIT clock cadence, actor/world state, and audio cues.

As far as every TAS campaign shown here runs, ArenaRE achieves **0-pixel, 0-palette, 0-RNG, and 0-audio diff** against original DOS `ACD.EXE`.

Both timelapse videos below run the exact same pure-input tapes in frame-for-frame lockstep: **original DOS `ACD.EXE` v1.07 (`320x200` 4:3) on the left**, and **ArenaRE Modern Vulkan 1.3 (`16:9` widescreen, Classic UI) on the right**.

### Full main quest glitchless TAS (2h 39m real time, 573,094 frames)

From cold boot and Imperial Dungeon escape through every clue dungeon, riddle, key, and all 8 Staff of Chaos dungeons legitimately (no Passwall skips, no OOB clips, no 0-SP overflow spells), ending with the 4-floor Imperial Palace assault, Jagar Tharn, the Jewel of Fire, and Emperor Uriel Septim VII's epilogue:

https://github.com/user-attachments/assets/a5ab6627-ce52-44a0-9e64-fe8fe5b64725

_Left: Original DOS `ACD.EXE` v1.07 (`320x200`). Right: ArenaRE Modern Vulkan 1.3 (`16:9` widescreen, Classic UI). Sped-up replay of `573,094` frames across all 9 acts (`0` parity diffs across all `2,702` sampled frames), scored with `EVLINTRO.XFM` via `ArenaRE.Audio` YM3812 OPL2._

### Artifact quests TAS (Oghma Infinium, Ring of Khajiit, King Orgnum's Coffer)

Complete pure-input runs of three legendary Tamrielic artifact quests: street rumors, tavern informant haggling, 4-floor Map Dungeons, 4-floor Artifact Dungeons, claiming the **Oghma Infinium** (+50 permanent Intelligence), claiming and equipping the **Ring of Khajiit**, and claiming **King Orgnum's Coffer** followed by a live multi-day demonstration of its daily gold generation, same-day cooldown refusal, and midnight calendar reset:

https://github.com/user-attachments/assets/082bd012-4c80-4f8f-bf7b-8f1de488f667

_Left: Original DOS `ACD.EXE` v1.07 (`320x200`). Right: ArenaRE Modern Vulkan 1.3 (`16:9` widescreen, Classic UI). Sped-up replay of `101,432` frames (`28m 10s` real time, `0` parity diffs across all `1,830` sampled frames), scored with `PERCNTRO.XFM` via `ArenaRE.Audio` YM3812 OPL2._

### Verified TAS coverage

| Run                                 | Scope                                                                              | 60 fps frames | Real-time length | Classic vs. DOS |
| :---------------------------------- | :--------------------------------------------------------------------------------- | ------------: | ---------------: | :-------------- |
| **Opener (`shared_bard_opener`)**   | Cold boot, chargen, Ria vision, Imperial Dungeon escape                            |         6,188 |           1m 43s | 0-diff          |
| **Main Quest Act 1**                | Rihad Palace, Stonekeep, Fang Lair (Staff Piece 1)                                 |        64,834 |          18m 01s | 0-diff          |
| **Main Quest Act 2**                | Winterhold, Fortress of Ice, Labyrinthian (Staff Piece 2)                          |        57,431 |          15m 57s | 0-diff          |
| **Main Quest Act 3**                | Eldenroot, Selene's Web, Elden Grove (Staff Piece 3)                               |        51,262 |          14m 14s | 0-diff          |
| **Main Quest Act 4**                | Rimmen, Mines of Khuras, Halls of Colossus (Staff Piece 4)                         |        86,132 |          23m 56s | 0-diff          |
| **Main Quest Act 5**                | Lillandril, Temple of Mad God, Crystal Tower (Staff Piece 5)                       |        66,674 |          18m 31s | 0-diff          |
| **Main Quest Act 6**                | Camlorn, Crypt of Hearts (Staff Piece 6)                                           |        87,528 |          24m 19s | 0-diff          |
| **Main Quest Act 7**                | Gideon, Black Gate, Murkwood (Staff Piece 7)                                       |        32,870 |           9m 08s | 0-diff          |
| **Main Quest Act 8**                | Ebonheart, Dagoth Ur (Staff Piece 8)                                               |       105,686 |          29m 21s | 0-diff          |
| **Main Quest Finale**               | Imperial Palace (4 floors), Jagar Tharn, Jewel of Fire, Victory                    |        14,489 |           4m 01s | 0-diff          |
| **Artifacts: Oghma + Khajiit**      | Oghma Infinium (+50 INT) and Ring of Khajiit full chains                           |        63,567 |          17m 39s | 0-diff          |
| **Artifacts: King Orgnum's Coffer** | Rumor, Mines of Yeker, Catacombs of Nordre, multi-day gold power                   |        37,865 |          10m 31s | 0-diff          |
| **29-Stage Full-Systems Baseline**  | Intro, chargen, dungeons, city services, shops, Spellmaker, saves, weather, ending |        66,869 |          18m 35s | 0-diff          |

## World, dungeons, and atmosphere

Both the `320x200` software renderer and the native-resolution Vulkan 1.3 renderer stay loaded in memory so `F5` switches between them immediately without leaving the map.

| Imperial Dungeon (`START.MIF`)                                         | Night lighting and heavy snow (`22:30`)                           |
| :--------------------------------------------------------------------- | :---------------------------------------------------------------- |
| ![Imperial Dungeon Gate and Loot](docs/images/imperial-dungeon.png)    | ![Solitude Night Heavy Snow](docs/images/solitude-night-snow.png) |
| **Overcast rain and 3D volumetric fog**                                | **3D Mages Guild interior**                                       |
| ![Solitude Rain and Volumetric Fog](docs/images/solitude-rain-fog.png) | ![Mages Guild 3D Interior](docs/images/mages-guild-interior.png)  |

Three live presentation modes cover every preference:

- **Classic (`F5` Classic):** Faithful `320x200` indexed-color software voxel/quad/light/sky/weather/fog renderer, original DOS HUD, palette fades, pixel dissolves, frame-delay pacing, and classic controls.
- **Modern 3D + Classic UI (`F5` Modern, `F6` Classic):** Native-resolution widescreen Vulkan 1.3 3D viewport (25% to 200% internal render scale, sub-tick camera interpolation) while preserving every classic DOS HUD, modal, fade, and dissolve quirk.
- **Modern 3D + Modern UI (`F5` Modern, `F6` Modern):** Full-height widescreen Vulkan 1.3 viewport with true 3D vertical pitch, dynamic point lights, 5 Slang shaders (`ArenaWorld`, `ArenaSprite`, `ArenaSky`, `ArenaOverlay`, `ArenaPresent`), rebuilt `AlvorKit.UI` menus, mouselook, controller support, and zero artificial DOS transition delays.

## Modernized UI and menus

Classic _Arena_ hides core actions behind mouse-only HUD buttons, slow palette fades, and keyboard-heavy nested modals. Modern UI (`F6`) rebuilds every gameplay and menu screen in `AlvorKit.UI` using the original game's textures, paperdoll sprites, and granite/parchment palette while stripping artificial DOS fades, dissolves, and hold timers so every screen opens immediately.

### Title and character creation

| Modern Title Menu                                  | Character Creation: 18 Classes                                    | Character Creation: Tamriel Homeland                                 |
| :------------------------------------------------- | :---------------------------------------------------------------- | :------------------------------------------------------------------- |
| ![Modern Title Menu](docs/images/modern-title.png) | ![Character Creation Class Picker](docs/images/chargen-class.png) | ![Character Creation Homeland Map](docs/images/chargen-homeland.png) |

### Maps, character sheet, and quick access

| Unified Parchment Scroll: Local Automap                    | Unified Parchment Scroll: Empire of Tamriel                      |
| :--------------------------------------------------------- | :--------------------------------------------------------------- |
| ![Local Automap Scroll](docs/images/local-automap.png)     | ![Tamriel World Travel Map](docs/images/tamriel-map.png)         |
| **Modern Character Sheet and Equipment**                   | **8-Direction Radial Quick Menu (`Tab` / `B` / `LB`)**           |
| ![Modern Character Sheet](docs/images/character-sheet.png) | ![Radial Quick Menu Wheel](docs/images/radial-wheel-gamepad.png) |

### Shops, dialogue, and in-game settings

| Equipment Store Catalog                                        | NPC Dialogue Overlay                                         |
| :------------------------------------------------------------- | :----------------------------------------------------------- |
| ![Equipment Store Weapons Table](docs/images/shop-weapons.png) | ![NPC Dialogue Over Live 3D](docs/images/npc-dialogue.png)   |
| **Pause Menu and Live Quick Options**                          | **Display and Audio Settings**                               |
| ![Modern Pause Menu](docs/images/pause-menu.png)               | ![Display and Audio Settings](docs/images/display-audio.png) |

### Keyboard, mouse, and controller controls

| Keyboard & Mouse (`Modern` / `Classic` profiles) | Controller (`Buttons & Sticks`)                             | Controller Settings & Glyph Prompts                         |
| :----------------------------------------------- | :---------------------------------------------------------- | :---------------------------------------------------------- |
| ![KBM Controls](docs/images/controls-kbm.png)    | ![Controller Bindings](docs/images/controller-bindings.png) | ![Controller Settings](docs/images/controller-settings.png) |

Highlights across the Modern UI suite:

- **Rebuilt RPG screens:** Title Menu, 5-step Character Creation wizard (quiz or direct 18-class picker, identity, interactive Tamriel homeland map, stats, portrait), Character Sheet and Equipment with paperdoll, Unified Parchment Scroll (`Local Map` with custom map notes, `Tamriel` fast-travel map, and `Journal`), NPC Dialogue, Shops and Haggling, Mages Guild and Spellmaker, Save/Load slots, Pause Menu with live Quick Options, and Display & Audio settings.
- **8-direction radial Quick Menu:** Hold `Tab` (KBM) or `B` / `LB` (Controller) in gameplay to open the wheel (`Character`, `Journal`, `Map`, `Status`, `Camp`, `Pilfer`, `Magic`, `Use Item`) with mouse-flick or stick selection and center-deadzone cancel.
- **Full keyboard/mouse and controller support:** Separate `Modern` KBM, `Classic` DOS, and `Controller` profiles persisted in `Controls.toml`, with press-to-bind capture, conflict handling, `Standard` / `Southpaw` stick swap, sensitivity and axis inversion, automatic or manual glyph sets (`Auto`, `Xbox`, `PlayStation`, `Nintendo`, `Generic`), and an on-screen virtual keyboard for character names, save labels, and map notes.

## Data unpacking, simulation, and audio

### Runtime `ACD.EXE` unpacking and format library

`lib/ArenaRE.Data` is an independently consumable pure C# format library with zero hardcoded Bethesda content tables:

- Verifies and unpacks `ACD.EXE` (PKLITE v1.12 `-e`: `305,520` bytes unpacked, `4,044` relocations) at startup into typed read-only catalogs (`ExeDataCatalog`: 18 classes, 8 races, 128 spells, 40 character-creation questions, 683 `TEMPLATE.DAT` entries, calendar and holidays, menu hitboxes, and audio tables).
- Mounts loose file overrides over `GLOBAL.BSA` (`2,441` BSA entries + `387` loose files, `2,813` assets total verified by `ArenaRE.Inspect` with zero failures).
- Decodes `LZHUF`, `LZSS`, and `RLE` compression alongside `.COL`, `.LGT`, `.IMG`, `.CIF`, `.DFA`, `.CFA`, `.FLC`, `.SET`, `.RMD`, `.DAT` bitmap fonts, `.MIF`, `.INF`, and `CITYDATA`.
- Includes `DosSaveCodec` for bi-directional binary compatibility with original DOS `SAVEGAME` and `SAVEENGN` save files.

### Simulation

- `ArenaRE.World` holds deterministic playthrough state (`ArenaRng`, `WorldClock`, `WorldPlayer`, inventory, geography, quests, text macros, `SpellmakerEngine`, `HaggleEngine`, and shop stock generation).
- `ArenaRE.Level` runs pure headless AlvorKit ECS simulation (`LevelEntArena`) covering voxel grids, `.MIF` dungeons, procedural dungeons, walled cities, streaming wilderness, movement physics, doors/riddles/triggers, melee and ranged combat, 25-opcode magic, creature AI and guards, loot/artifacts, and rest/clock ticks.

### Dual-backend audio (YM3812 OPL2 and General MIDI)

`lib/ArenaRE.Audio` is a standalone pure C# audio library supporting all `249` `.VOC` sound effects (including Ria Silmane CD-ROM speech), `33` `.XMI` sequences, and `33` `.XFM` FM arrangements:

- **YM3812 OPL2 FM synthesis:** 18-voice `49,716 Hz` OPL2 synthesizer driven by `SAMPLE.OPL` (`128` melodic patches and `53` percussion patches) mixed through `AlvorKit.Audio`.
- **General MIDI playback:** Native Windows General MIDI playback for `.XMI` tracks with live `F7` switching between MIDI and OPL2, classic 800 ms linear fade-outs, 30-frame combat hold logic, and stereo multi-voice SFX pooling in Modern UI.

## Game files and user data

`ArenaRE` locates a legal CD-ROM v1.07 installation (`ACD.EXE` and `GLOBAL.BSA`, plus loose overrides) in three places in order:

1. Explicit override via `--game-data <path>`, `ARENARE_GAME_DATA`, or `GameData` in `Config.toml`.
2. `Documents/My Games/ArenaRE/GameData/`.
3. Local Steam libraries via `SteamLibraryLocator` (AppID `1812290` / `The Elder Scrolls Arena/ARENA`) on Windows, macOS, and Linux.

User data lives under `Documents/My Games/ArenaRE/`:

```text
Documents/My Games/ArenaRE/
├── GameData/      optional copy of the retail ARENA folder
├── Saves/         DOS-compatible SAVEGAME / SAVEENGN slots
├── Config.toml    optional startup configuration overrides
├── Controls.toml  separate Classic, Modern KBM, and Controller bindings
└── Window.toml    persisted window mode, monitor, VSync, and FPS cap
```

## Set up and build

Install the .NET 11 SDK and a Vulkan 1.3 driver. Clone `ArenaRE` and [AlvorKit](https://github.com/samuelmasse/AlvorKit) side by side so the `../AlvorKit` sibling reference in [Directory.Build.props](Directory.Build.props) resolves:

```text
workspace/
├── AlvorKit/
└── ArenaRE/
```

`ArenaRE.slnx` is gitignored and generated from the project graph:

```powershell
# Generate ArenaRE.slnx
dotnet run --project ../AlvorKit/scripts/AlvorKit.Script.Solution -- --repo-root .

# Build in Release
dotnet build ArenaRE.slnx -c Release

# Launch the release client
dotnet run --project src/ArenaRE -c Release

# Launch the AlvorBridge dev client
dotnet run --project scripts/ArenaRE.Dev

# Package self-contained single-file builds into dist/<rid>/
dotnet run --project scripts/ArenaRE.Package -c Release
```

## Command-line options

All startup options can also be configured through `Config.toml` (PascalCase keys) or `ARENARE_*` environment variables. Run `--help` or `--dump-config` to inspect active flags and configuration layers.

| Flag                               | Description                                                                                              |
| :--------------------------------- | :------------------------------------------------------------------------------------------------------- |
| `--game-data <path>`               | Explicit path to the retail Arena directory containing `ACD.EXE` and `GLOBAL.BSA` (`ARENARE_GAME_DATA`). |
| `--skip-intro`                     | Skip the intro sequence and open the Title Menu directly (`ARENARE_SKIP_INTRO`).                         |
| `--quick-start`                    | Fast-start a default hero directly into the Imperial Dungeon (`START.MIF`) (`ARENARE_QUICK_START`).      |
| `-e`, `--frame-delay <0..9>`       | Initial classic per-frame speed delay in extra 18.2 Hz ticks (`ARENARE_FRAME_DELAY`).                    |
| `--log-level <level>`              | Minimum log level (`Trace`, `Debug`, `Info`, `Warn`, `Error`) (`ARENARE_LOG_LEVEL`).                     |
| `--config <path>`, `--dump-config` | Load an explicit TOML override file, or print effective configuration provenance and exit.               |

## Controls

All bindings are saved in `Documents/My Games/ArenaRE/Controls.toml` and can be customized in-game under **Controls**.

| Action                                      | Modern KBM                   | Controller                                 | Classic DOS                          |
| :------------------------------------------ | :--------------------------- | :----------------------------------------- | :----------------------------------- |
| Move / Strafe                               | `W` `A` `S` `D`              | Left Stick                                 | `Up`/`Down`, `Ctrl` + `Left`/`Right` |
| Look / Turn                                 | Mouse Look                   | Right Stick                                | `Left` / `Right`                     |
| Melee / Bow Attack                          | Left Mouse                   | `RT`                                       | Right Mouse drag                     |
| Cast / Recast Spell                         | Right Mouse (`C`/`Q` picker) | `LT` (`RB` picker)                         | `C` / `Shift+C`                      |
| Interact / Talk / Loot                      | `E`                          | `A`                                        | Left Mouse click                     |
| Draw / Sheathe Weapon                       | `R`                          | `X`                                        | `A`                                  |
| Jump                                        | `Space`                      | `Y`                                        | `J`                                  |
| Radial Quick Menu                           | Hold `Tab`                   | Hold `B` or `LB`                           | -                                    |
| Character Sheet / Map / World Map / Journal | `I` / `M` / `Shift+M` / `J`  | `D-Right` / `LB+D-Right` / `D-Up` / `View` | `F1` / `M` / `Shift+M` / `L`         |
| Use Item / Camp / Pilfer / Status           | `U` / `T` / `P` / `K`        | `D-Down` / `D-Left` / `L3`                 | `U` / `R` / `P` / `S`                |
| Pause / Options                             | `Esc`                        | `Start`                                    | `Esc`                                |
| Toggle 3D Renderer / UI Mode / Music Synth  | `F5` / `F6` / `F7`           | Pause -> Quick Options                     | `F5` / `F6` / `F7`                   |
| Toggle Compass / Perf Overlay               | `F8` / `F9`                  | -                                          | `F8` / `F9`                          |

## Architecture and project layout

ArenaRE uses AlvorKit's `App -> World -> Level` scope hierarchy (`AppScope`, `WorldScope`, `LevelScope`), keeping deterministic game rules and ECS level simulation cleanly separated from Classic software presentation, Modern Vulkan 1.3 rendering, and `AlvorKit.UI` overlays.

```mermaid
flowchart TD
    Root["RootScope<br/>Engine loop"] --> App["AppScope<br/>App + Frontend"]
    App --> World["WorldScope<br/>World + Menus"]
    World --> Level["LevelScope<br/>Sim + Frontend"]

    App -.-> Data["ArenaRE.Data<br/>EXE + BSA"]
    App -.-> Audio["ArenaRE.Audio<br/>VOC + OPL2"]
```

| Path                                                       | Purpose                                                                                                                                                                                                                                                                       |
| :--------------------------------------------------------- | :---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [lib/ArenaRE.Data](lib/ArenaRE.Data)                       | Pure C# format library: PKLITE v1.12 unpacker, `ExeDataCatalog`, `GLOBAL.BSA` + loose VFS, `LZHUF`/`LZSS`/`RLE`, graphics/FLIC/font/map decoders, and `DosSaveCodec`.                                                                                                         |
| [lib/ArenaRE.Audio](lib/ArenaRE.Audio)                     | Pure C# `.VOC` decoder, `.XMI`/`.XFM` parser, `SAMPLE.OPL` timbre loader, and 18-voice YM3812 OPL2 FM synthesizer.                                                                                                                                                            |
| [src/ArenaRE.App](src/ArenaRE.App)                         | Application scope (`AppScope`), Steam/My Games/CLI install discovery, launch config, user paths, and loaded content catalog.                                                                                                                                                  |
| [src/ArenaRE.App.Frontend](src/ArenaRE.App.Frontend)       | Vulkan 1.3 presenter and Slang shaders, `ClassicFramebuffer`, software cursor, FLIC playback, Classic and Modern input registries, General MIDI and OPL2 audio driver.                                                                                                        |
| [src/ArenaRE.World](src/ArenaRE.World)                     | Deterministic playthrough state (`ArenaRng`, `WorldClock`, `WorldPlayer`, geography, quests, text macros, Spellmaker, haggling, shops, save catalogs).                                                                                                                        |
| [src/ArenaRE.Level](src/ArenaRE.Level)                     | Headless AlvorKit ECS level simulation (`LevelEntArena`): voxel grids, MIF/city/wilderness/procedural dungeon generators, physics, combat, 25-opcode magic, AI, loot, and sound queue.                                                                                        |
| [src/ArenaRE.Level.Frontend](src/ArenaRE.Level.Frontend)   | Classic `320x200` software 3D voxel/sky/weather/light renderer, Modern Vulkan 1.3 3D renderer (`LevelModernRenderer`), HUD, and input controllers.                                                                                                                            |
| [src/ArenaRE.Menus](src/ArenaRE.Menus)                     | Game states (`IntroSequence`, `TitleMenu`, `CharCreation`, `Vision`, `LevelPlay`, `Automap`, `CharSheet`, `Logbook`, `TravelMap`, `NpcTalk`, `ShopService`, `LoadSave`, `EndingSequence`), `ModernUi` retro-styled screens, radial Quick Menu, and Controls/Display overlays. |
| [src/ArenaRE](src/ArenaRE)                                 | Console-free release executable (`WinExe`).                                                                                                                                                                                                                                   |
| [scripts/ArenaRE.Dev](scripts/ArenaRE.Dev)                 | Development client wired with `AlvorBridge` inspection sections and dev actions (`quick_start`, `exit_to_city`, `warp_mif`, `set_render_mode`, `set_clock`, `set_weather`, `teleport_tile`).                                                                                  |
| [scripts/ArenaRE.Inspect](scripts/ArenaRE.Inspect)         | Headless corpus auditor verifying `ACD.EXE`, all `2,813` archive/loose assets, `DosSaveCodec` round-trip, plus `mif`, `mif-grid`, `mif-path`, `mif-json`, `inf-json`, and `voxel-cell` subcommands.                                                                           |
| [scripts/ArenaRE.AudioVerify](scripts/ArenaRE.AudioVerify) | Headless verifier auditing all `249` `.VOC` clips, `33` `.XMI` + `33` `.XFM` tracks, `SAMPLE.OPL`, and offline YM3812 OPL2 + `AudioMixer` PCM output.                                                                                                                         |
| [scripts/ArenaRE.Package](scripts/ArenaRE.Package)         | Packages standalone self-contained single-file builds into `dist/<rid>/` (`win-x64`, `linux-x64`, `osx-arm64`).                                                                                                                                                               |

## Verification

Run the headless verification tools against your installed retail files:

```powershell
# Audit ACD.EXE unpacking, all 2,813 archive/loose assets, catalogs, and DOS save round-trip
dotnet run --project scripts/ArenaRE.Inspect

# Inspect a specific .MIF dungeon or city map
dotnet run --project scripts/ArenaRE.Inspect -- mif START.MIF
dotnet run --project scripts/ArenaRE.Inspect -- mif-grid START.MIF 0 0 0 32 32

# Audit all 249 .VOC files, 33 .XMI/.XFM tracks, SAMPLE.OPL, and offline OPL2 AudioMixer PCM
dotnet run --project scripts/ArenaRE.AudioVerify
```

## License and legal

ArenaRE source code is licensed under the [MIT License](LICENSE).

The Elder Scrolls, The Elder Scrolls: Arena, and their game assets are trademarks and copyrights of Bethesda Softworks LLC / ZeniMax Media Inc. ArenaRE is an independent engine reimplementation built on AlvorKit and includes no copyrighted game data.
