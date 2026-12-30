<h1 align="center">ArenaRE</h1>

<p align="center">
  <a href="https://github.com/samuelmasse/ArenaRE/actions/workflows/ci.yml"><img src="https://github.com/samuelmasse/ArenaRE/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <img src="https://img.shields.io/badge/.NET-11-512BD4" alt=".NET 11" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue" alt="MIT License" /></a>
</p>

ArenaRE is a C# / .NET 11 reimplementation of **The Elder Scrolls: Arena** (CD-ROM v1.07) built on [AlvorKit](https://github.com/samuelmasse/AlvorKit) and Vulkan 1.3 across Windows, macOS, and Linux.

It pairs a faithful `320x200` DOS Classic mode with a native-resolution widescreen Vulkan 1.3 3D renderer, modernized UX and menus, an 8-direction radial Quick Menu wheel, full keyboard/mouse mouselook, and native controller support with Xbox, PlayStation, and Nintendo glyph prompts. You can switch between Classic and Modern rendering (`F5`), Classic and Modern UI (`F6`), and OPL2 FM or General MIDI music (`F7`) live without reloading.

This repository contains no copyrighted Bethesda assets, text strings, or executables. Supply your own legal CD-ROM v1.07 installation (`ACD.EXE` and `GLOBAL.BSA`), including the free Steam release.

| Classic renderer (`320x200` DOS software)                        | Modern Vulkan 1.3 renderer and Modern UI (`F5` / `F6`)             |
| :--------------------------------------------------------------- | :----------------------------------------------------------------- |
| ![Solitude Classic Renderer](docs/images/solitude-classic.png)   | ![Solitude Modern Vulkan and UI](docs/images/solitude-modern.png)  |
| **8-direction radial Quick Menu (`Tab` / `B` / `LB`)**           | **Native controller bindings and glyph prompts**                   |
| ![Radial Quick Menu Wheel](docs/images/radial-wheel-gamepad.png) | ![Controller Bindings Screen](docs/images/controller-bindings.png) |

https://github.com/user-attachments/assets/d05c2458-f73c-4d6d-b03f-c1375814773c

_Live capture in Solitude: Classic `320x200` DOS -> `F5` Modern Vulkan 1.3 -> `F6` Modern UI -> twin-stick controller movement -> 8-direction radial Quick Menu sweep -> Local Map and Empire of Tamriel travel scroll -> Controller bindings and settings, with live YM3812 OPL2 audio (`SQUARE.XFM`)._

## Three live presentation modes

Both renderers and both UI stacks stay resident in memory so mode switches take effect immediately without leaving the current map.

| Mode                       | Hotkeys                   | Behavior                                                                                                                                                                                        |
| :------------------------- | :------------------------ | :---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Classic**                | `F5` Classic              | Faithful `320x200` indexed-color software voxel/quad/light/sky/weather/fog renderer, original DOS HUD, palette fades, pixel dissolves, frame-delay pacing, and classic controls.                |
| **Modern 3D + Classic UI** | `F5` Modern, `F6` Classic | Native-resolution widescreen Vulkan 1.3 3D viewport (25% to 200% internal render scale, sub-tick camera interpolation) while preserving every classic DOS HUD, modal, fade, and dissolve quirk. |
| **Modern 3D + Modern UI**  | `F5` Modern, `F6` Modern  | Full-height widescreen Vulkan 1.3 viewport with true 3D vertical pitch, retro-styled `AlvorKit.UI` menus, mouselook, controller support, and zero artificial DOS fade/dissolve delays.          |

## Modernized UX, radial wheel, and controller support

Classic _Arena_ hides core actions behind mouse-only HUD buttons, slow palette fades, and keyboard-heavy nested modals. Modern UI (`F6`) rebuilds every gameplay and menu screen in `AlvorKit.UI` using the original textures, paperdoll sprites, and granite/parchment palette while removing all artificial DOS transition waits.

| Unified Parchment Scroll (`Local Map`, `Tamriel`, `Journal`) | Modern Character Sheet and Equipment                       |
| :----------------------------------------------------------- | :--------------------------------------------------------- |
| ![Tamriel World Travel Map](docs/images/tamriel-map.png)     | ![Modern Character Sheet](docs/images/character-sheet.png) |

- **8-direction radial Quick Menu:** Hold `Tab` (KBM) or `B` / `LB` (Controller) during gameplay to pop open the radial wheel (`Character`, `Journal`, `Map`, `Status`, `Camp`, `Pilfer`, `Magic`, `Use Item`). Flick the mouse or tilt either analog stick to highlight a sector, release to open it immediately, or return to the center deadzone to cancel.
- **Native controller support:** Play end to end on a gamepad with twin-stick movement and camera look, trigger melee and spellcasting (`RT` / `LT`), context interact (`A`), weapon draw (`X`), jump (`Y`), radial wheel (`B` / `LB`), D-Pad screen shortcuts, and an on-screen virtual keyboard for character naming, save slots, and map notes.
- **Dedicated Controls screen:** Keyboard & Mouse (separate `Modern` and `Classic` profiles) and Controller (`Buttons & Sticks` and `Settings`) each have their own remapping screens backed by `Controls.toml`, with per-action press-to-bind capture, conflict handling, `Standard (LS Move)` / `Southpaw (RS Move)` stick layout swapping, look sensitivity and axis inversion, and automatic or manual glyph sets (`Auto`, `Xbox`, `PlayStation`, `Nintendo`, `Generic`).
- **Rebuilt game screens:** Unified Parchment Scroll (`Local Map` with custom notes, `Tamriel` world travel map, and `Journal`), Character Sheet and Equipment, Title Menu, Character Creation, NPC dialogue, Shops and Spellmaker, Save/Load manager, Pause Menu with live Quick Options (`F5` / `F6` / `F7`, volumes, detail rings), and Display & Audio settings.

## Engine, data formats, and audio

### Runtime `ACD.EXE` unpacking and data libraries

`lib/ArenaRE.Data` is an independently consumable pure C# format library with zero hardcoded Bethesda content tables:

- Verifies and unpacks `ACD.EXE` (PKLITE v1.12 `-e`: `305,520` bytes unpacked, `4,044` relocations) at startup into typed read-only catalogs (`ExeDataCatalog`: 18 classes, 8 races, 128 spells, 40 character-creation questions, 683 `TEMPLATE.DAT` entries, calendar and holidays, menu hitboxes, and audio tables).
- Mounts loose file overrides over `GLOBAL.BSA` (`2,441` BSA entries + `387` loose files, `2,813` assets total verified by `ArenaRE.Inspect` with zero failures).
- Decodes `LZHUF`, `LZSS`, and `RLE` compression alongside `.COL`, `.LGT`, `.IMG`, `.CIF`, `.DFA`, `.CFA`, `.FLC`, `.SET`, `.RMD`, `.DAT` bitmap fonts, `.MIF`, `.INF`, and `CITYDATA`.
- Includes `DosSaveCodec` for bi-directional binary compatibility with original DOS `SAVEGAME` and `SAVEENGN` save files.

### Simulation and Vulkan 1.3 rendering

- `ArenaRE.World` holds deterministic playthrough state (`ArenaRng`, `WorldClock`, `WorldPlayer`, inventory, geography, quests, text macros, `SpellmakerEngine`, `HaggleEngine`, and shop stock generation).
- `ArenaRE.Level` runs pure headless AlvorKit ECS simulation (`LevelEntArena`) covering voxel grids, `.MIF` dungeons, procedural dungeons, walled cities, streaming wilderness, movement physics, doors/riddles/triggers, melee and ranged combat, 25-opcode magic, creature AI and guards, loot/artifacts, and rest/clock ticks.
- `ArenaRE.Level.Frontend` runs both the `320x200` software renderer and the native-resolution Vulkan 1.3 renderer (`LevelModernRenderer` + 5 Slang shaders: `ArenaWorld`, `ArenaSprite`, `ArenaSky`, `ArenaOverlay`, `ArenaPresent`) with dynamic point lights, day/night sky cycles, clouds, rain/snow weather, fog, and sub-tick interpolation.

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
