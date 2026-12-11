# cs2-hot-loader

**Hot reload for Cities: Skylines II code mods.** Rebuild your mod's DLL while the game is running: its ECS systems,
UI bindings and UI page are swapped in place, in about 40 ms, without restarting the game or reloading your city.

Also includes **`cs2dev`**, a small command-line tool for switching between your local dev build and the Paradox
Mods copy of your mod, and for launching the game.

> **Status: experimental, for development only.** Tested in game on Cities: Skylines II 1.7.0 (Steam, Windows),
> December 2026. It reaches into private game internals, so a game update can break it (the loader checks for that
> and switches itself off). Never ship it to players or make your mod depend on it.

- [Why](#why)
- [Quick start](#quick-start)
- [Make your mod hot-reloadable](#make-your-mod-hot-reloadable)
- [What reloads, and what doesn't](#what-reloads-and-what-doesnt)
- [When a build fails: rollback](#when-a-build-fails-rollback)
- [cs2dev: dev build or store copy](#cs2dev-dev-build-or-store-copy)
- [Folders, settings and logs](#folders-settings-and-logs)
- [Troubleshooting](#troubleshooting)
- [How it works](#how-it-works)
- [Roadmap and contributing](#roadmap-and-contributing)
- [License](#license)

## Why

Cities: Skylines II loads each mod's DLL once, at startup, and has no way to reload it. Every C# change means
quitting, rebuilding and waiting for the game and your city to load again: several minutes, many times a day.
(Cities: Skylines 1 could recompile and reload mods in game; CS2 can't. The game only live-reloads mod **UI**, with
`--uiDeveloperMode`.)

This loader stays loaded as an ordinary mod and watches a folder. When your rebuilt DLL lands there, it pauses the
simulation, tears down the old version's systems and bindings, loads the new version beside it, starts its systems,
reloads the UI page and resumes. You keep your city, camera and game state.

## Quick start

**You need:** Cities: Skylines II on Steam (Windows), and the [.NET SDK](https://dotnet.microsoft.com/download) 8 or
later. The projects compile against the game's own DLLs: from
`C:\Program Files (x86)\Steam\steamapps\common\Cities Skylines II\Cities2_Data\Managed` by default, or from
`CSII_MANAGEDPATH` if set (the official modding toolchain sets it).

1. **Build the loader**

   ```powershell
   dotnet build src/HotReload.Loader/HotReload.Loader.csproj
   ```

2. **Install it as a local mod.** The game must be closed.

   ```powershell
   $mods = "$env:USERPROFILE\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods\HotReloadLoader"
   New-Item -ItemType Directory -Force $mods | Out-Null
   Copy-Item src/HotReload.Loader/bin/Debug/HotReload.Loader.dll, src/HotReload.Loader/bin/Debug/HotReload.Loader.pdb $mods
   ```

3. **Start the game through Steam** (starting `Cities2.exe` directly fails) and load a city.
   `Logs\HotReload.log` in the game's user-data folder should say `Watching …\cs2dev\hot for hot modules`.

4. **Try it with the sample module.** With the city open:

   ```powershell
   dotnet build samples/HotReload.ToyModule/HotReload.ToyModule.csproj -p:HotDir="$env:LOCALAPPDATA\cs2dev\hot"
   dotnet build samples/HotReload.ToyModule/HotReload.ToyModule.csproj -p:HotDir="$env:LOCALAPPDATA\cs2dev\hot" -p:ToyVersion=v2
   ```

   The log shows v1 loading, then v1 being torn down and v2 taking over:

   ```
   Toy v1: OnDispose
   Toy v1: ToySystem destroyed
   Toy v2: OnLoad from assembly HotReload.ToyModule.hot2
   Reloaded HotReload.ToyModule.dll as HotReload.ToyModule.hot2 in 39 ms: destroyed 2 system(s), created 2; bindings 956 -> 954 -> 956
   ```

To uninstall, delete the `Mods\HotReloadLoader` folder.

## Make your mod hot-reloadable

Split the mod into two assemblies:

| | **Core** (never reloaded) | **Hot module** (reloaded on every build) |
|---|---|---|
| Loaded by | the game, from your mod folder | the loader in development; the game in release |
| Contains | component types, saved systems, settings, localization, anything else that must survive a reload | an `IMod`, your systems and UI systems, the logic you're iterating on |
| References | never the hot module | the core, freely |

The hot module's `IMod.OnLoad` registers its systems the usual way (`updateSystem.UpdateAt<MySystem>(…)`); the
loader calls it exactly as the game would.

**During development**, build the core into your mod folder as you do now, and send the hot module to the hot
folder only. Never put the hot module in your mod folder at the same time: the game would load it too, and the
loader refuses to load a second copy. One way, in the hot module's `.csproj`:

```xml
<Target Name="CopyToHotFolder" AfterTargets="Build" Condition="'$(Configuration)' == 'Debug'">
  <Copy SourceFiles="$(TargetPath)" DestinationFolder="$(LOCALAPPDATA)\cs2dev\hot" />
</Target>
```

**In release**, ship both DLLs in your mod folder. The game loads both normally; the loader isn't involved, and
your players never need it.

The loader **refuses** a hot module that declares component types (`IComponentData`, `IBufferElementData` and the
other component interfaces), unmanaged `ISystem` systems, or serialized types (`ISerializable`,
`IDefaultSerializable`, `IJobSerializable`), and tells you which type to move into the core.

## What reloads, and what doesn't

| Reloads | Keep in the core, or restart |
|---|---|
| Managed systems (`GameSystemBase`, `SystemBase`); ordering with `UpdateBefore`/`UpdateAfter` is handled but not yet tested in game | Component types: a reloaded component is a new type, and existing entities keep the old one |
| UI systems and their bindings; the UI page reloads so your JS re-subscribes | Systems saved with the city: saves store their assembly-qualified type name |
| Jobs, which run as **managed code** after a reload (no Burst) | Burst-compiled performance: the game can't swap a mod's Burst library, so benchmark in a normal build |
| Your `IMod.OnLoad` / `OnDispose` | Settings and localization (re-registering them is on the roadmap) |
| | Harmony patches (removing them on reload is on the roadmap) |

Things to know:

- A system created mid-game missed the city's load events. The loader replays `OnGameLoadingComplete` for every new
  system; `OnGameLoaded` and `OnGamePreload` are not replayed.
- Each reload is a new assembly (`YourMod.hot1`, `YourMod.hot2`, …), so static fields start fresh every time.
- Old versions stay in memory until you quit (.NET under Unity's Mono can't unload assemblies). A long session with
  hundreds of reloads uses more memory; restart now and then.
- The UI page reloads on every swap, so the UI flashes once.

## When a build fails: rollback

If the new build throws while loading (in `OnLoad`, in a system's `OnCreate`, or in the replayed
`OnGameLoadingComplete`), the loader tears down whatever it had created and loads the previous good build again. An
error pops up in game with the reason and the outcome:

```
Hot reload of MyMod.Hot.dll failed: InvalidOperationException: … Rolled back to the previous build
(MyMod.Hot.hot2, now loaded as MyMod.Hot.hot4).
```

A DLL that can't be read, or that breaks the rules above, is refused before anything is touched, so the running
version keeps working. Bindings registered by a system whose `OnCreate` threw are cleaned up too. Other side
effects of a failed `OnCreate` (event subscriptions, entities) can't be seen by the loader and stay until you quit;
see [docs/spike-findings.md](docs/spike-findings.md#rollback-added-2026-12-11).

Exceptions thrown later, in a system's `OnUpdate`, are not rolled back: the game catches and logs them as usual.

## cs2dev: dev build or store copy

If your mod is published on Paradox Mods and you're subscribed to it, the game would load both your local build and
the store copy. `cs2dev` keeps that straight:

```powershell
dotnet run --project src/Cs2Dev -- mode          # which copy of each local mod the game will load
dotnet run --project src/Cs2Dev -- mode store    # move your local builds (and the loader) to a stash: play the store versions
dotnet run --project src/Cs2Dev -- mode dev      # move them back
dotnet run --project src/Cs2Dev -- launch        # start the game through Steam
```

```
Active playset: Dev   other playsets: Default

Mod               Local build   Store copy (active playset)   Game loads
MyMod             in Mods       My Mod v5, disabled           local build
HotReloadLoader   in Mods       -                             local build
```

The store copy is switched off with a **playset**: create one (for example "Dev") with your published mods disabled,
and switch to it in the launcher or the game's Playsets menu before testing a dev build. `cs2dev` reads your playsets
(from a copy of the launcher's database) but never changes them. It never deletes a build (an older stashed copy is
kept as `Name.yyyyMMdd-HHmmss`), and it refuses to move anything while the game is running.

If a local build and its store copy do load together, the loader shows an error in game at startup.

## Folders, settings and logs

| What | Where | Override |
|---|---|---|
| Hot folder (watched by the loader) | `%LOCALAPPDATA%\cs2dev\hot` | `CS2_HOTRELOAD_DIR` |
| `cs2dev` stash | `%LOCALAPPDATA%\cs2dev\stash` | `--stash` or `CS2DEV_STASH` |
| Game user data (Mods, Logs, saves) | `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II` | `--user-data` or `CSII_USERDATAPATH` |
| Game DLLs used for building | `…\Cities Skylines II\Cities2_Data\Managed` | `CSII_MANAGEDPATH` |

Both the hot folder and the stash must be **outside** the game's user-data folder: the game loads any mod DLL it
finds anywhere in there at startup, not only in `Mods`. Both tools refuse a folder inside it.

Logs, in the user-data folder's `Logs`:

- `HotReload.log`: every load, teardown and reload, with timings and binding counts, and full stack traces.
- `HotReload.Loud.log`: failures that also pop up in game.
- `Player.log` (one level up): the game's own log.

## Troubleshooting

| You see | Do this |
|---|---|
| No `HotReload.log`, or no `Watching …` line | Check the loader is in `Mods\HotReloadLoader` and that you started the game through Steam. |
| `Hot reload is off: the hot folder … is inside the game's user-data folder` | Point `CS2_HOTRELOAD_DIR` outside it, or unset it to use the default. |
| `Not loading X: the game already loaded X as an ordinary mod from …` | Remove that copy (usually from your mod folder) and restart the game. |
| `X is loaded twice: a local build from the Mods folder and the Paradox Mods copy` | Switch to a playset with the store copy disabled, or run `cs2dev mode store`. Restart. |
| `Game.UpdateSystem's private layout changed` | A game update changed what the loader relies on. Check for a newer version of this repo, or open an issue. |
| Nothing happens after a build | The loader waits for the file to stop changing (about a second). Check the DLL actually landed in the hot folder. |

## How it works

On each new DLL in the hot folder, the loader (an `IMod` with a `MonoBehaviour` driver, running outside the ECS
update loop):

1. pauses the simulation and completes all running jobs;
2. calls the old version's `IMod.OnDispose`, removes its systems from the game's update schedule, and destroys them
   (UI systems remove their own bindings);
3. gives the new assembly a unique name with Cecil and loads it with `Assembly.Load(byte[])`, as the game loads mods;
4. calls its `IMod.OnLoad` and replays `OnGameLoadingComplete` if a city is open, rolling back on failure;
5. reloads the UI page, so JS re-subscribes to the new bindings;
6. resumes.

The game has no public way to unschedule a system, so step 2 edits `Game.UpdateSystem`'s private schedule by
reflection. The full investigation, with evidence from the game's code, is in
[docs/spike-findings.md](docs/spike-findings.md).

## Roadmap and contributing

Next up, roughly in order: a hotkey and in-game notice on reload, fixing a harmless UI timing error after reloads,
several hot DLLs referencing each other, settings and localization re-registration, removing Harmony patches on
reload, and growing `cs2dev` into a fuller dev toolkit (launch, logs, smoke tests, release packaging, a new-mod
template). Details and status: [docs/plan.md](docs/plan.md).

Issues and pull requests are welcome, especially reports of which game versions work. Please never commit the game's
DLLs or other files from the game: the projects reference them from your own install.

## License

- The loader (`src/HotReload.Loader`), `cs2dev` (`src/Cs2Dev`) and the docs: **GNU GPL v3 or later**
  ([LICENSE](LICENSE)), with an [additional permission](LICENSE-EXCEPTION.md) to combine them with Cities: Skylines II
  and its libraries. Changed versions you distribute must stay open under the same terms.
- `samples/`: **MIT** ([samples/LICENSE](samples/LICENSE)). Copy it into your own mods freely.
- Mods you build with these tools are yours to license however you like: they never reference the loader.

Not affiliated with Colossal Order or Paradox Interactive. Cities: Skylines II is their trademark.
