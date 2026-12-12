# Contributing

Issues and pull requests are welcome, especially reports of which game versions work.

## Reporting a problem

Look through [Troubleshooting](docs/troubleshooting.md) first, then [open an issue](https://github.com/ngitman/cimworks/issues) with your game version, what you did, and `HotReload.log`. Issues are public, so check the log for anything private before you attach it.

## Making a change

1. Build the three projects. They need the game installed, except `cimworks`:

   ```powershell
   dotnet build src/HotReload.Loader/HotReload.Loader.csproj
   dotnet build samples/HotReload.ToyModule/HotReload.ToyModule.csproj
   dotnet build src/Cimworks
   ```

2. If you changed the loader, try it in the game with the sample module, as in the [quick start](README.md#quick-start).
3. Open a pull request that says what changed, why, and which game version you tested.

Please never commit the game's DLLs or other files from the game: the projects reference them from your own install.

## Roadmap

Next up, roughly in order:

- a hotkey and an in-game notice on reload
- a fix for a harmless UI timing error after reloads
- line numbers in errors from hot modules
- several hot DLLs that reference each other
- settings and localization re-registration
- removing Harmony patches on reload
- growing the `cimworks` command: logs, smoke tests and a new-mod template, then release checks, packaging and upload

Details and status: [docs/plan.md](docs/plan.md).
