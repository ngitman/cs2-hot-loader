// Copyright (C) 2026 Nicholas Gitman
// SPDX-License-Identifier: GPL-3.0-or-later
// With the additional permission in LICENSE-EXCEPTION.md (combining with Cities: Skylines II and its libraries).

using System.Diagnostics;

namespace Cs2Dev;

/// <summary>Where the game keeps user data, and the folders cs2dev manages inside it.</summary>
sealed class GamePaths
{
    public const int SteamAppId = 949230;

    GamePaths(string userData) => UserData = userData;

    public string UserData { get; }
    /// <summary>Local mods. The game loads every folder here, whatever the active playset.</summary>
    public string Mods => Path.Combine(UserData, "Mods");
    /// <summary>Where `mode store` parks local builds. Outside every folder the game scans for mods.</summary>
    public string Stash => Path.Combine(UserData, "cs2dev", "stash");
    public string LauncherDb => Path.Combine(UserData, "launcher-v2.sqlite");

    public static GamePaths Resolve(string? overridePath)
    {
        string? dir = overridePath;
        if (string.IsNullOrEmpty(dir))
            dir = Environment.GetEnvironmentVariable("CSII_USERDATAPATH");
        if (string.IsNullOrEmpty(dir))
            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData", "LocalLow", "Colossal Order", "Cities Skylines II");
        return new GamePaths(Path.GetFullPath(dir));
    }

    /// <summary>True when the game would see changes in this folder while it's running.</summary>
    public bool GameIsRunning()
    {
        // Test seam: lets the sandbox tests move folders while the real game is running. Honoured only for a
        // --user-data folder that isn't the game's own, so it can never touch a live Mods folder.
        if (Environment.GetEnvironmentVariable("CS2DEV_TEST_SANDBOX") == "1"
            && !string.Equals(UserData, Resolve(null).UserData, StringComparison.OrdinalIgnoreCase))
            return false;
        return Process.GetProcessesByName("Cities2").Length > 0;
    }

    /// <summary>
    /// Always through Steam: starting Cities2.exe directly fails ("A platform service integration failed to
    /// initialize") and opens the Paradox Launcher instead.
    /// </summary>
    public static void LaunchThroughSteam(string? flags)
    {
        string url = string.IsNullOrWhiteSpace(flags)
            ? $"steam://rungameid/{SteamAppId}"
            : $"steam://run/{SteamAppId}//{flags}/";
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
