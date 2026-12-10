# cs2-hot-reload (spike)

A development-only hot reloader for Cities: Skylines II code mods. Rebuild a DLL; the game swaps its systems,
UI bindings and UI page without a restart. Status: proof of concept, not yet run in the game.
Findings and evidence: [docs/spike-findings.md](docs/spike-findings.md). Next steps: [docs/plan.md](docs/plan.md).

## How it works

A mod is split in two:

- **Core** (loaded normally by the game, never reloaded): component types, serialized systems
  (`IDefaultSerializable` / `IJobSerializable` / `ISerializable`), settings, the release `IMod`.
- **Hot module** (one DLL, reloaded on every build): an `IMod` plus systems and UI systems. It may reference
  the core; the core must not reference it. The loader refuses a hot module that declares component or
  serialized types.

The loader (`HotReload.Loader`, an ordinary mod) polls a hot folder. When a DLL there settles, it:

1. pauses the simulation and completes all jobs;
2. calls the old module's `IMod.OnDispose`, unschedules its systems from `UpdateSystem`, and destroys them
   (UI systems remove their own bindings);
3. renames the new assembly (`Name.hotN`) and loads it with `Assembly.Load(byte[])`, as the game loads mods;
4. calls its `IMod.OnLoad(updateSystem)` and replays `OnGameLoadingComplete` if a game is running;
5. reloads the UI page (`cohtml View.Reload()`), so JS re-subscribes;
6. resumes.

Hot jobs run as managed code (no Burst). Old assemblies stay in memory until the game quits.

Hot folder: `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\ModsData\HotReload\modules`,
or set `CS2_HOTRELOAD_DIR`. Log: `...\Cities Skylines II\Logs\HotReload.log`.

## Build

```powershell
dotnet build src/HotReload.Loader/HotReload.Loader.csproj
dotnet build samples/HotReload.ToyModule/HotReload.ToyModule.csproj -p:ToyVersion=v2 -p:HotDir="<hot folder>"
```

Builds never touch the game's Mods folder. Installing the loader there is a manual step.

## cs2dev: switch between your dev build and the store copy

`src/Cs2Dev` is a command-line tool that runs outside the game.

```powershell
dotnet run --project src/Cs2Dev -- mode               # which copy of each local mod the game will load
dotnet run --project src/Cs2Dev -- mode store         # park local builds (and the loader) in a stash; play the store versions
dotnet run --project src/Cs2Dev -- mode dev           # put them back into Mods
dotnet run --project src/Cs2Dev -- launch             # start the game through Steam
```

The game loads everything in `Mods` whatever the playset, so the store copy is turned off with a playset: make
one called "Dev" with your published mods disabled, and switch to it in the launcher or the game's Playsets menu
before testing a dev build. `cs2dev` reads playsets (from a copy of `launcher-v2.sqlite`) but never changes them,
never deletes a build (an older stashed copy is kept as `Name.yyyyMMdd-HHmmss`), and refuses to move anything
while the game runs. The stash is `<user data>\cs2dev\stash`. If a local build and its store copy load together
anyway, the loader shows an error in game on startup.

## License

- The loader (`src/HotReload.Loader`), `cs2dev` (`src/Cs2Dev`) and the docs: **GNU GPL v3 or later** ([LICENSE](LICENSE)),
  with an [additional permission](LICENSE-EXCEPTION.md) to combine them with Cities: Skylines II and its libraries.
  Forks and changed versions you distribute must stay open under the same terms.
- `samples/`: **MIT** ([samples/LICENSE](samples/LICENSE)). Copy it into your own mods freely.
- Mods you develop with these tools are yours to license however you like: they never reference the loader.
