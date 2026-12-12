[← Back to the README](../README.md)

# How it works

On each new DLL in the hot folder, the loader (an `IMod` with a `MonoBehaviour` driver, running outside the ECS
update loop):

1. pauses the simulation and completes all running jobs;
2. calls the old version's `IMod.OnDispose`, takes its sections out of the selected-object panel, removes its systems
   from the game's update schedule, and destroys them (UI systems remove their own bindings);
3. gives the new assembly a unique name with Cecil and loads it with `Assembly.Load(byte[])`, as the game loads mods;
4. calls its `IMod.OnLoad` and replays `OnGameLoadingComplete` if a city is open, rolling back on failure;
5. reloads the UI page, so JS re-subscribes to the new bindings;
6. resumes.

The game has no public way to unschedule a system or to remove a panel section, so step 2 edits the private lists in
`Game.UpdateSystem` and `SelectedInfoUISystem` by reflection. The full investigation, with evidence from the game's code, is in
[spike-findings.md](spike-findings.md).

## When a build fails: rollback

If the new build throws while loading (in `OnLoad`, in a system's `OnCreate`, or in the replayed
`OnGameLoadingComplete`), the loader tears down whatever it had created and loads the previous good build again. An
error pops up in game with the reason and the outcome:

```
Hot reload of MyMod.Hot.dll failed: InvalidOperationException: … Rolled back to the previous build
(MyMod.Hot.hot2, now loaded as MyMod.Hot.hot4).
```

A DLL that can't be read, or that breaks the rules above, is refused before anything is touched, so the running
version keeps working. Bindings and panel sections registered by a system whose `OnCreate` threw are cleaned up too. Other side
effects of a failed `OnCreate` (event subscriptions, entities) can't be seen by the loader and stay until you quit;
see [spike-findings.md](spike-findings.md#rollback-added-2026-12-11).

Exceptions thrown later, in a system's `OnUpdate`, are not rolled back: the game catches and logs them as usual.
