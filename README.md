# ArenaRE

Pure C# / .NET 11 reimplementation of **The Elder Scrolls: Arena** (CD-ROM v1.07) built on [AlvorKit](../AlvorKit/README.md) and Vulkan 1.3 across Windows, macOS, and Linux.

## Data Requirements (Bring Your Own Game Files)

`ArenaRE` contains no copyrighted Bethesda assets, text strings, or executables. At startup it locates a legal Elder Scrolls: Arena CD-ROM v1.07 installation (`ACD.EXE` and `GLOBAL.BSA`, plus loose overrides) from:

1. `--game-data <path>`, `ARENARE_GAME_DATA`, or `GameData` in `Config.toml`
2. `Documents/My Games/ArenaRE/GameData/`
3. Local Steam libraries via `SteamLibraryLocator` (AppID `1812290` / `The Elder Scrolls Arena/ARENA`) on Windows, macOS, and Linux

Run `ArenaRE --help` or `ArenaRE --dump-config` to inspect launch flags (`--skip-intro`, `--quick-start`, `--frame-delay` / `-e`, `--config`) and effective configuration sources.

At runtime, `ArenaRE.Data` verifies and unpacks `ACD.EXE` (PKLITE v1.12 `-e`) into typed read-only catalogs and mounts loose overrides over `GLOBAL.BSA`.

## Project Layout

- `lib/ArenaRE.Data`: pure C# format library (PKLITE unpacker, `ExeDataCatalog`, `GLOBAL.BSA` + loose VFS, LZHUF/LZSS/RLE codecs, `.COL`, `.LGT`, `.IMG`, `.CIF`, `.DFA`, `.FLC`, `.SET`, `.DAT` bitmap fonts, `.MIF`, `.INF`, `CITYDATA`, `TEMPLATE.DAT`, `DosSaveCodec`).
- `lib/ArenaRE.Audio`: pure C# `.VOC`, `.XMI`/`.XFM`, and YM3812 OPL2 FM synthesis library.
- `src/ArenaRE.App`: pure application scope (`AppScope`), install discovery, user paths, and loaded content catalog.
- `src/ArenaRE.App.Frontend`: Vulkan 1.3 `320x200` Classic indexed-color presenter (`AppVulkanPresenter`), `ClassicFramebuffer`, software cursor, bitmap text, UI toolkit, paperdoll, FLIC playback, palette fades, and audio driver.
- `src/ArenaRE.World`: pure playthrough state (`ArenaRng`, `WorldClock`, `WorldPlayer`, `InventoryItem`, `WorldGeography`, `WorldQuests`, `WorldTextEngine`, `SpellmakerEngine`, `HaggleEngine`, `ShopStockGenerator`, save catalogs).
- `src/ArenaRE.Level`: pure headless AlvorKit ECS level simulation (voxel grids, MIF/city/wilderness/procedural dungeon generators, movement physics, doors/riddles/triggers, combat, 25-opcode magic, AI/encounters/guards, loot/artifacts, clock/rest, sound queue).
- `src/ArenaRE.Level.Frontend`: Classic `320x200` software 3D voxel/quad/light/sky/weather/fog renderer, HUD renderer, and classic input controller.
- `src/ArenaRE.Menus`: all gameplay and menu `State` screens (`IntroSequenceState`, `TitleMenuState`, `OpeningStoryState`, `CharCreationState`, `VisionState`, `LevelPlayState`, `AutomapState`, `CharSheetState`, `LogbookState`, `TravelMapState`, `NpcTalkState`, `ShopServiceState`, `LoadSaveState`, `EndingSequenceState`) and `AppWorldLifecycle`.
- `src/ArenaRE`: release client (`WinExe`).
- `scripts/ArenaRE.Dev`: development client with AlvorKit engine bridge.
- `scripts/ArenaRE.Inspect`: headless asset verifier for `ACD.EXE` and all `GLOBAL.BSA` + loose game assets.
- `scripts/ArenaRE.AudioVerify`: headless `.VOC`, `.XMI`/`.XFM`, `SAMPLE.OPL`, and offline OPL2 audio mixer verifier.

## Build & Run

```powershell
# Generate local solution and build Release
dotnet run --project ..\AlvorKit\scripts\AlvorKit.Script.Solution -- --repo-root .
dotnet build ArenaRE.slnx -c Release --nologo

# Inspect local game assets or audit audio decoders
dotnet run --project scripts\ArenaRE.Inspect
dotnet run --project scripts\ArenaRE.AudioVerify

# Launch the development or release client
dotnet run --project scripts\ArenaRE.Dev
dotnet run --project src\ArenaRE
```
