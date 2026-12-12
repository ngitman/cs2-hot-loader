[← Back to the README](../README.md)

# Make your mod hot-reloadable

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
| Managed systems (`GameSystemBase`, `SystemBase`), including ones ordered with `UpdateBefore`/`UpdateAfter` | Component types: a reloaded component is a new type, and existing entities keep the old one |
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

## Tips from a real mod

[Election Atlas](https://github.com/ngitman/CS2-Election-Atlas) is the first real mod split this way. What it ran into:

- **Make shared core members `public`.** The loader renames the hot assembly on every reload, so `InternalsVisibleTo` in the core can't match it.
- **Keep the open city's state in the core.** Anything stored in a hot system is gone after a reload. Put it in an object the core owns, and have the new version pick it up from there.
- **Treat the replayed `OnGameLoadingComplete` as "carry on".** The city was already open, so don't reset it as if it had just loaded.
- **Undo in `OnDestroy` what you did in `OnCreate`.** Unsubscribe from events, dispose native memory, and take out anything you added to the game's own lists. A reload destroys your systems every time, so a leak that only happened on quit now adds up. The loader already handles UI bindings, the update schedule, and sections added to the selected-object panel (`AddTopSection`, `AddMiddleSection`, `AddBottomSection`); everything else is up to your mod.
- **There is no Cimworks base class or DLL to reference, on purpose.** A hot module is an ordinary mod assembly, so nothing from Cimworks ships to your players.
- **Don't count on load order in release.** The game doesn't promise to call the core's `OnLoad` before the hot module's. If the hot module needs the core ready, let the core call it back.
