[← Back to the README](../README.md)

# cs2dev: dev build or store copy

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

To run it as plain `cs2dev` from any folder, install it as a .NET tool:

```powershell
dotnet pack src/Cs2Dev -o bin
dotnet tool install --global Cs2Dev --add-source bin
```
