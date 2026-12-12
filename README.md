<p align="center">
  <img src="docs/images/banner.svg" alt="Cimworks: dev tools for Cities: Skylines II mods" width="100%">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/status-experimental-FF8A3D" alt="Status: experimental">
  <img src="https://img.shields.io/badge/tested_on_game-1.7.0-34507C" alt="Tested on game version 1.7.0">
  <img src="https://img.shields.io/badge/platform-Windows_(Steam)-34507C" alt="Platform: Windows, Steam">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-GPLv3%2B_with_exception-1F5B45" alt="License: GPLv3 or later, with an exception"></a>
</p>

<p align="center">
  <a href="#quick-start">Quick start</a> ·
  <a href="docs/hot-reloadable-mods.md">Set up your mod</a> ·
  <a href="docs/command-line.md">Command line</a> ·
  <a href="docs/troubleshooting.md">Troubleshooting</a> ·
  <a href="docs/how-it-works.md">How it works</a> ·
  <a href="CONTRIBUTING.md">Contributing</a>
</p>

**Change your mod's C# code while Cities: Skylines II is running.** Rebuild, and the new version is swapped in with your city still open. No restart, no reloading the save.

```
Reloaded HotReload.ToyModule.dll as HotReload.ToyModule.hot2 in 39 ms: destroyed 2 system(s), created 2
```

Normally the game loads each mod's DLL once, at startup, so every C# change means quitting, rebuilding and waiting for the game and your city to load again.

## What's inside

- 🔥 **Hot reloader.** Swaps your mod's systems, UI bindings and UI page in place: 39 ms for the sample module, and under 200 ms for the 10 systems of a [real mod](https://github.com/ngitman/CS2-Election-Atlas).
- ↩️ **Rollback.** If a new build throws while loading, the last good one comes back and an error tells you why.
- 🔀 **The `cimworks` command.** Switches between your local build and the Paradox Mods copy of your mod, and launches the game through Steam.
- 🧪 **Sample module.** A tiny hot-reloadable mod, under the MIT license, to try things out and copy from.

> [!WARNING]
> **Experimental, and for development only.** The loader reaches into private game internals, so a game update can break it (it checks for that and switches itself off). Never ship it to players or make your mod depend on it.

## Quick start

**You need:** Cities: Skylines II on Steam (Windows), and the [.NET SDK](https://dotnet.microsoft.com/download) 8 or
later. The projects compile against the game's own DLLs: from
`C:\Program Files (x86)\Steam\steamapps\common\Cities Skylines II\Cities2_Data\Managed` by default, or from
`CSII_MANAGEDPATH` if set (the official modding toolchain sets it).

1. **Get the code and build the loader**

   ```powershell
   git clone https://github.com/ngitman/cimworks.git
   cd cimworks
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

Next, [set up your own mod](docs/hot-reloadable-mods.md): split it into a core that stays loaded and a hot module that reloads on every build.

## Good to know

- **Your players never need this.** In release you ship both DLLs, and the game loads them normally.
- **Some things still need a restart:** component types, systems saved with the city, settings and localization. [See the full list](docs/hot-reloadable-mods.md#what-reloads-and-what-doesnt).
- **Reloaded jobs run without Burst,** so measure performance in a normal build.

## Documentation

| Page | What's in it |
| --- | --- |
| [Make your mod hot-reloadable](docs/hot-reloadable-mods.md) | Splitting your mod, what reloads and what doesn't, tips from a real mod |
| [The cimworks command](docs/command-line.md) | Switching between your dev build and the store copy |
| [Troubleshooting](docs/troubleshooting.md) | Common messages, plus folders, settings and logs |
| [How it works](docs/how-it-works.md) | What happens during a reload, and how rollback works |
| [Contributing](CONTRIBUTING.md) | Reporting problems, sending changes, and the roadmap |
| [Spike findings](docs/spike-findings.md) | The original investigation into the game's code |

## License

- The loader (`src/HotReload.Loader`), `cimworks` (`src/Cimworks`) and the docs: **GNU GPL v3 or later**
  ([LICENSE](LICENSE)), with an [additional permission](LICENSE-EXCEPTION.md) to combine them with Cities: Skylines II
  and its libraries. Changed versions you distribute must stay open under the same terms.
- `samples/`: **MIT** ([samples/LICENSE](samples/LICENSE)). Copy it into your own mods freely.
- Mods you build with these tools are yours to license however you like: they never reference the loader.

Not affiliated with Colossal Order or Paradox Interactive. Cities: Skylines II is their trademark.
