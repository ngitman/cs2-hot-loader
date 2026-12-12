# CS2 hot reload: spike findings (2026-11-30)

> **Correction (2026-12-10):** the hot folder was first put under the game's `ModsData`. That was wrong: the game's
> 'User' asset database covers the whole user-data folder, and at startup it loads any mod DLL anywhere in it, so the
> toy module loaded twice (once by the game, once by the loader). The hot folder and the `cimworks` stash now live in
> `%LOCALAPPDATA%\cs2dev\`, outside it, and both tools refuse a folder inside it.

Verdict: **feasible with limits.** Every unknown was answered from the game's own IL (read with Cecil,
since `ilspycmd` was not installed) or from the Entities 1.3.10 / Burst 1.8.23 package source in the
modding toolchain's Unity project. Two things still need one in-game run: the Burst managed fallback for
jobs (that dispatch is in native code), and the full reload cycle end to end.

Game build inspected: `Cities2_Data\Managed` as installed on this date (Entities 1.3.10, Unity 2022.3.62f2).

## 1. ECS systems from a late-loaded assembly: works

- The game already does it for every mod. `Game.Modding.ModManager.ModInfo.Load` loads the mod, then
  `ModInfo.AfterLoadAssembly` calls `Unity.Entities.TypeManager.InitializeAdditionalTypes(Assembly)` (a
  Colossal addition, not in stock Entities) and `SerializerSystem.SetDirty()`.
- Even without that, `World.GetOrCreateSystemManaged<T>()` / `(Type)` calls
  `TypeManager.AddSystemTypeToTablesAfterInit` when the type is unknown, so late managed systems register themselves.
- `Game.UpdateSystem.UpdateAt<T>(phase)` is `GetOrCreateSystemManaged<T>()` + private `Register(...)`, which
  appends a `SystemData` struct to private `m_Systems` and sets `m_IsDirty`; `Update(phase)` calls `Refresh()`
  when dirty. `UpdateBefore/After` also write `m_RefMap`.
- **Removal:** no public API. `World.DestroySystemManaged(ComponentSystemBase)` is public, but
  `UpdateSystem` would keep calling the dead system: `ComponentSystemBase.Update` then throws "System … is
  invalid … already been destroyed", which `UpdateSystem.Update` catches and logs as Critical every frame.
  So the loader removes the system's `SystemData` from `m_Systems`, `m_RefMap` (and `m_GPUSystems`) by
  reflection, sets `m_IsDirty`, then destroys it.
- **Timing:** `UpdateSystem.Update(phase)` walks `m_Updates` by a cached index range. A nested
  `Update(otherPhase)` that hits `Refresh()` would rebuild the list under the outer loop. So reloads run from a
  `MonoBehaviour.Update`, outside the ECS update, never from inside a system.
- `GameSystemBase.OnCreate` subscribes to `GameManager.onWorldReady/onGamePreload/onGameLoadingComplete`,
  `LoadGameSystem.onOnSaveGameLoaded` and `Application.focusChanged`; `OnDestroy` unsubscribes all of them. A
  system created mid-game misses the current game's load events. The loader replays `OnGameLoadingComplete`.
- **Component types must not be reloadable.** `TypeHash` (Unity 2022.3.11+) puts the assembly name into the
  stable type hash. A reloaded `IComponentData` is a new type with a new `TypeIndex`, and existing entities
  keep the old one. Same assembly name → `AddTypeInfoToTables` throws "conflict in the stable type hash". And
  `InitializeAdditionalTypes` calls `ShutdownSharedStatics()` first, so a throw midway leaves TypeManager's
  shared statics torn down. Hence: no `InitializeAdditionalTypes` for hot modules, and no component types in them.

## 2. UI bindings: removable, and removal is automatic

- `UISystemBase.AddBinding` adds to its own `m_Bindings` and to `GameManager.instance.userInterface.bindings`
  (a `Colossal.UI.Binding.CompositeBinding`, a plain `List<IBinding>`).
- `UISystemBase.OnDestroy` calls `IBindingRegistry.RemoveBinding` for each one; `CompositeBinding.RemoveBinding`
  calls `binding.Detach()` (cohtml `View.UnregisterFromEvent`) and removes it from the list. Destroying the UI
  system is the whole teardown.
- **Duplicate names:** `CompositeBinding.AddBinding` does no name check. Triggers and value-binding
  subscriptions use `View.RegisterForEvent` (several handlers per name, so a leftover old binding would fire
  too); calls use `View.BindCall` (one handler per name, native side, not inspectable). Proper teardown
  avoids both.
- A new value binding starts with zero observers (`EventBindingBase.Attach` → `ResetObserverCount`), so JS must
  re-subscribe. `UILiveReload.Update` reloads a page with `cohtml.Net.View.Reload()`; then
  `UserInterface.OnReadyForBindings` runs `CompositeBinding.Attach(view)` again. The loader calls the same `Reload()`.

## 3. Burst: managed fallback (in-game confirmation pending)

- Mod Burst code is a native library: `ExecutableAsset.LoadAssemblyImpl` looks for `<name>_win_x86_64.dll` and calls
  `BurstRuntime.LoadAdditionalLibrary`. Local mods load it straight from the Mods folder, so Windows locks
  it, and Burst has no unload. A rebuilt Burst library cannot be swapped in. Hot jobs must run managed.
- Burst 1.8.23 `BurstCompiler.cs`, player (`#else`) branches: `GetILPPMethodFunctionPointer2` and `Compile`
  fall back to the managed method when no Burst entry exists. Job dispatch itself is native, but the game
  treats Burst as optional (`isBursted` is just a flag), so mods without a library must still run their jobs.
- Each reload gets a new assembly name, so every assembly-qualified name changes
  (`BurstRuntime.GetHashCode64` hashes `AssemblyQualifiedName`). Stale Burst code cannot match.
- The toy module's `BurstProbe` (`[BurstDiscard]` trick) logs which path the job really took.

## 4. The game's mod loading

- `ExecutableAsset.LoadAssemblyImpl`: `Assembly.Load(byte[])`, or `Load(byte[], byte[])` when a `.pdb` sits
  beside it. Streams are disposed. `PostCreate` reads metadata with Cecil (Deferred mode) from a stream
  that is also disposed. **The managed DLL is not locked**; the Burst native library is.
- `IMod` instances come from `FormatterServices.GetUninitializedObject` (no constructor), then `OnLoad(updateSystem)`.
- `IMod.OnDispose` runs on a normal quit: `GameManager.TerminateGame` → `ModManager.Dispose()` (each
  `ModInfo.Dispose` → `OnDispose`), before `DestroyWorld()`. Not on a crash or kill.
- No reload support. A playset change calls `ModManager.Initialize(updateSystem, reinitialize: true)`,
  which only loads *new* mods (`ModInfo.Load` returns early unless state is Unknown); a removed mod triggers
  `ModManager.RequireRestart()`.
- Mods are detected by Cecil scanning for `IMod` types (`ResolveModAssets`). Post-processing is not required.

## 5. Saves

- `SystemSerializerLibrary.Initialize(World)` walks `World.Systems`, picks systems implementing
  `IDefaultSerializable` / `IJobSerializable` / `ISerializable`, and keys them by `Type`.
- `SystemSerializer.SerializeType` writes `Type.AssemblyQualifiedName` into the save; `DeserializeType` does
  `Type.GetType(name)`, then the `[FormerlySerializedAs]` table. A renamed hot assembly would write names that
  don't exist after a restart; an unrenamed one resolves to the dead first-generation type → "Serializer not found",
  data skipped. **Serialized systems and component types stay in the non-reloadable core.** The loader refuses
  modules that declare them.

## Election Atlas, measured

Validator run on a built `ElectionAtlas.dll`: no component types; two serialized systems
(`ElectionStoreSystem`, dev `SpikeSaveProbeSystem`). Reloadable as-is: `ElectionSystem`, `CityHallSystem`,
`ElectionMapSystem`, `ElectionsUISystem`, `DevCommandsSystem`.

## Proof of concept in this repo

- `src/HotReload.Loader`: the loader mod (`Mod` → `ReloadDriver` MonoBehaviour → `Reloader`).
- `samples/HotReload.ToyModule`: an IMod + `ToySystem` + `ToyUISystem` (2 bindings) + Burst probe job.
- Both build with plain `dotnet build` against the game DLLs (no Mod.props/Mod.targets, no deploy).
- Checked offline: the Cecil rename + validation step on the toy module (passes) and on Game.dll (rejected,
  1,897 forbidden types; 12 MB rewritten fine). Immediate reading mode crashed on Game.dll for lack of a
  resolver, so the loader uses Deferred mode, as the game does.
- Not checked: anything that needs the running game.

## Rollback (added 2026-12-11)

Tested in game on 1.7.0: a failure on the first load leaves nothing loaded; a failure on top of a working build
rolls back to it as a fresh generation; a second failure in a row rolls back the rolled-back build. One leak found:
Unity Entities drops a system whose `OnCreate` throws without calling `OnDestroy`, so a UI system that had already
added bindings never removes them (1 binding per failed load in the toy test). The loader now snapshots the binding
registry before each load and, after a failed one, removes every binding the load added (by reference, through
`RemoveBinding`, which also unregisters the cohtml event).

**Limit:** a system whose `OnCreate` throws can leave other things behind that the loader can't see: event
subscriptions (for example to `GameManager` events made before the throw), entities, or native allocations. These
stay until the game quits. Rollback guarantees a working previous build, not a perfectly clean world; restart the game
if a failed build did unusual setup before throwing.
