// Copyright (C) 2026 Nicholas Gitman
// SPDX-License-Identifier: GPL-3.0-or-later
// With the additional permission in LICENSE-EXCEPTION.md (combining with Cities: Skylines II and its libraries).

namespace Cimworks;

enum LocalPlace { Mods, Stash }

/// <summary>A local mod folder, either live in Mods or parked in the stash, and its store copy if it has one.</summary>
sealed record LocalMod(string Folder, string Path, LocalPlace Place, IReadOnlySet<string> Assemblies)
{
    public StoreMod? Store { get; set; }
}

static class ModInventory
{
    public static List<LocalMod> Scan(GamePaths paths, LauncherState? launcher)
    {
        var result = new List<LocalMod>();
        result.AddRange(Folders(paths.Mods, LocalPlace.Mods));
        result.AddRange(Folders(paths.Stash, LocalPlace.Stash)
            .Where(s => !IsTimestampedBackup(s.Folder)));

        if (launcher != null)
        {
            // A local build and a store mod are the same mod when they ship a managed DLL of the same name.
            foreach (LocalMod local in result)
                local.Store = launcher.Mods.FirstOrDefault(store =>
                    store.DirPath != null && ManagedDlls(store.DirPath).Overlaps(local.Assemblies));
        }
        return result;
    }

    static IEnumerable<LocalMod> Folders(string root, LocalPlace place)
    {
        if (!Directory.Exists(root))
            yield break;
        foreach (string dir in Directory.EnumerateDirectories(root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            yield return new LocalMod(System.IO.Path.GetFileName(dir), dir, place, ManagedDlls(dir));
    }

    public static HashSet<string> ManagedDlls(string dir)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(dir))
            return names;
        foreach (string file in Directory.EnumerateFiles(dir, "*.dll"))
        {
            string name = System.IO.Path.GetFileName(file);
            // <Mod>_win_x86_64.dll is the Burst native library, not a managed assembly.
            if (!name.EndsWith("_win_x86_64.dll", StringComparison.OrdinalIgnoreCase))
                names.Add(name);
        }
        return names;
    }

    /// <summary>Older stashed copies are kept as Folder.yyyyMMdd-HHmmss; they're history, not mods.</summary>
    static bool IsTimestampedBackup(string folder) =>
        System.Text.RegularExpressions.Regex.IsMatch(folder, @"\.\d{8}-\d{6}$");
}
