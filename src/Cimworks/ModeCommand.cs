// Copyright (C) 2026 Nicholas Gitman
// SPDX-License-Identifier: GPL-3.0-or-later
// With the additional permission in LICENSE-EXCEPTION.md (combining with Cities: Skylines II and its libraries).

namespace Cimworks;

/// <summary>
/// `cimworks mode [dev|store] [mod...]`: choose whether the game loads your local builds or the Paradox Mods
/// copies. Local builds move between Mods and a stash (never deleted). The store copy is switched off by
/// using a separate "Dev" playset, which cimworks reads but never changes.
/// </summary>
static class ModeCommand
{
    public static int Run(string[] args, GamePaths paths)
    {
        string? action = args.Length > 0 ? args[0].ToLowerInvariant() : null;
        string[] names = args.Skip(1).ToArray();
        switch (action)
        {
            case null:
            case "status":
                return Status(paths);
            case "dev":
                return Switch(paths, toDev: true, names);
            case "store":
                return Switch(paths, toDev: false, names);
            default:
                Console.Error.WriteLine($"Unknown mode '{args[0]}'. Use: cimworks mode [dev|store] [mod...]");
                return 2;
        }
    }

    static int Switch(GamePaths paths, bool toDev, string[] names)
    {
        if (paths.GameIsRunning())
        {
            Console.Error.WriteLine("The game is running. Quit it first: moving mod folders under a running game breaks them.");
            return 1;
        }
        if (paths.StashIsInsideUserData)
        {
            Console.Error.WriteLine($"The stash {paths.Stash} is inside the game's user-data folder, which the game scans for mods, "
                + "so stashed builds would still load. Use a folder outside it (--stash or CS2DEV_STASH).");
            return 1;
        }

        LauncherState? launcher = LauncherState.TryRead(paths.LauncherDb, out _);
        List<LocalMod> mods = ModInventory.Scan(paths, launcher);
        LocalPlace from = toDev ? LocalPlace.Stash : LocalPlace.Mods;
        List<LocalMod> candidates = mods.Where(m => m.Place == from).ToList();

        List<LocalMod> targets;
        int exitCode = 0;
        if (names.Length == 0)
        {
            targets = candidates;
        }
        else
        {
            targets = new List<LocalMod>();
            foreach (string name in names)
            {
                LocalMod? match = candidates.FirstOrDefault(m => m.Folder.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                    targets.Add(match);
                else if (mods.Any(m => m.Folder.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    Console.WriteLine($"{name}: already {(toDev ? "in Mods" : "stashed")}.");
                else
                {
                    Console.Error.WriteLine($"{name}: no such folder in {(toDev ? paths.Stash : paths.Mods)}.");
                    exitCode = 2;
                }
            }
        }

        Directory.CreateDirectory(toDev ? paths.Mods : paths.Stash);
        foreach (LocalMod mod in targets)
        {
            string destination = Path.Combine(toDev ? paths.Mods : paths.Stash, mod.Folder);
            if (Directory.Exists(destination))
            {
                if (toDev)
                {
                    Console.Error.WriteLine($"{mod.Folder}: Mods already has a folder by that name; left the stashed copy alone.");
                    exitCode = 1;
                    continue;
                }
                // Keep the older stashed build rather than overwrite it.
                string kept = $"{destination}.{DateTime.Now:yyyyMMdd-HHmmss}";
                GamePaths.MoveDirectory(destination, kept);
                Console.WriteLine($"{mod.Folder}: older stashed copy kept as {Path.GetFileName(kept)}");
            }
            GamePaths.MoveDirectory(mod.Path, destination);
            Console.WriteLine($"{mod.Folder}: {(toDev ? "stash -> Mods" : "Mods -> stash")}");
        }
        if (targets.Count == 0)
            Console.WriteLine(toDev ? "Nothing stashed to restore." : "No local mods in Mods to stash.");

        Console.WriteLine();
        Status(paths);
        return exitCode;
    }

    static int Status(GamePaths paths)
    {
        LauncherState? launcher = LauncherState.TryRead(paths.LauncherDb, out string? error);
        List<LocalMod> mods = ModInventory.Scan(paths, launcher);
        Playset? active = launcher?.Active;

        Console.WriteLine($"User data: {paths.UserData}");
        Console.WriteLine($"Stash:     {paths.Stash}");
        if (launcher == null)
            Console.WriteLine($"Playsets: unknown ({error})");
        else
        {
            string others = string.Join(", ", launcher.Playsets.Where(p => !p.IsActive).Select(p => p.Name));
            Console.WriteLine($"Active playset: {active?.Name ?? "(none)"}{(others.Length > 0 ? $"   other playsets: {others}" : "")}");
        }
        if (paths.GameIsRunning())
            Console.WriteLine("The game is running: this is what it loaded at startup only if nothing changed since.");
        Console.WriteLine();

        if (mods.Count == 0)
        {
            Console.WriteLine("No local mods in Mods or the stash.");
            return 0;
        }

        var rows = new List<string[]> { new[] { "Mod", "Local build", "Store copy (active playset)", "Game loads" } };
        var conflicts = new List<LocalMod>();
        var storeOff = new List<LocalMod>();
        var liveFolders = new HashSet<string>(
            mods.Where(m => m.Place == LocalPlace.Mods).Select(m => m.Folder), StringComparer.OrdinalIgnoreCase);
        foreach (LocalMod mod in mods)
        {
            bool live = mod.Place == LocalPlace.Mods;
            if (!live && liveFolders.Contains(mod.Folder))
            {
                // A second build of a mod that's live in Mods: a spare, it changes nothing the game loads.
                rows.Add(new[] { mod.Folder, "stashed (spare)", "", "-" });
                continue;
            }
            bool? storeEnabled = mod.Store == null || active == null ? null : launcher!.IsEnabled(active, mod.Store);
            string store = mod.Store == null
                ? "-"
                : $"{mod.Store.Name} v{mod.Store.Version}, {(storeEnabled switch { true => "enabled", false => "disabled", null => "?" })}";
            string loads = (live, storeEnabled) switch
            {
                (true, true) => "BOTH: conflict",
                (true, _) => "local build",
                (false, true) => "store copy",
                (false, _) => "nothing",
            };
            if (live && storeEnabled == true)
                conflicts.Add(mod);
            if (!live && storeEnabled == false)
                storeOff.Add(mod);
            rows.Add(new[] { mod.Folder, live ? "in Mods" : "stashed", store, loads });
        }
        PrintTable(rows);

        if (conflicts.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine($"Conflict: {string.Join(", ", conflicts.Select(m => m.Folder))} would load twice (local build and store copy).");
            Console.WriteLine("  Switch to your Dev playset (store copy disabled) in the launcher or the in-game Playsets menu,");
            Console.WriteLine("  or run `cimworks mode store` to play with the store copy.");
            if (launcher != null && launcher.Playsets.Count < 2)
                Console.WriteLine("  You have only one playset. Create one named \"Dev\" with these store mods disabled.");
        }
        if (storeOff.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine($"{string.Join(", ", storeOff.Select(m => m.Folder))}: neither copy loads. Switch back to your normal playset to play the store version.");
        }
        return conflicts.Count > 0 ? 3 : 0;
    }

    static void PrintTable(List<string[]> rows)
    {
        int[] widths = Enumerable.Range(0, rows[0].Length).Select(c => rows.Max(r => r[c].Length)).ToArray();
        foreach (string[] row in rows)
            Console.WriteLine(string.Join("   ", row.Select((cell, c) => cell.PadRight(widths[c]))).TrimEnd());
    }
}
