// Copyright (C) 2026 Nicholas Gitman
// SPDX-License-Identifier: GPL-3.0-or-later
// With the additional permission in LICENSE-EXCEPTION.md (combining with Cities: Skylines II and its libraries).

using Microsoft.Data.Sqlite;

namespace Cimworks;

sealed record Playset(string Id, string Name, bool IsActive);

sealed record StoreMod(string Id, string? PdxId, string Name, string? Version, string? DirPath);

/// <summary>
/// Playsets and subscribed Paradox Mods, read from a copy of the launcher's database
/// (launcher-v2.sqlite). cimworks never writes to the real file: switching playsets stays a click in the
/// launcher or the game's Playsets menu.
/// </summary>
sealed class LauncherState
{
    readonly Dictionary<(string Playset, string Mod), bool> m_Enabled = new();

    public List<Playset> Playsets { get; } = new();
    public List<StoreMod> Mods { get; } = new();
    public Playset? Active => Playsets.FirstOrDefault(p => p.IsActive);

    public bool IsEnabled(Playset playset, StoreMod mod) =>
        m_Enabled.TryGetValue((playset.Id, mod.Id), out bool enabled) && enabled;

    public static LauncherState? TryRead(string dbPath, out string? error)
    {
        error = null;
        if (!File.Exists(dbPath))
        {
            error = $"{dbPath} not found";
            return null;
        }

        string copy = Path.Combine(Path.GetTempPath(), $"cimworks-launcher-{Guid.NewGuid():N}.sqlite");
        try
        {
            // Copy the database with its write-ahead log, if any, so a launcher that has it open can't
            // block us or be disturbed by us.
            File.Copy(dbPath, copy);
            foreach (string suffix in new[] { "-wal", "-shm" })
                if (File.Exists(dbPath + suffix))
                    File.Copy(dbPath + suffix, copy + suffix);

            var state = new LauncherState();
            using (var connection = new SqliteConnection($"Data Source={copy};Pooling=False"))
            {
                connection.Open();
                Query(connection, "select id, name, isActive from playsets where coalesce(isRemoved, 0) = 0",
                    r => state.Playsets.Add(new Playset(r.GetString(0), Str(r, 1) ?? "(unnamed)", !r.IsDBNull(2) && r.GetInt64(2) != 0)));
                Query(connection, "select id, pdxId, coalesce(displayName, name), version, dirPath from mods",
                    r => state.Mods.Add(new StoreMod(r.GetString(0), Str(r, 1), Str(r, 2) ?? "(unnamed)", Str(r, 3), Str(r, 4))));
                Query(connection, "select playsetId, modId, enabled from playsets_mods",
                    r => state.m_Enabled[(r.GetString(0), r.GetString(1))] = !r.IsDBNull(2) && r.GetInt64(2) != 0);
            }
            return state;
        }
        catch (Exception e)
        {
            error = e.Message;
            return null;
        }
        finally
        {
            foreach (string path in new[] { copy, copy + "-wal", copy + "-shm" })
                try { File.Delete(path); } catch { /* temp file; harmless if it stays */ }
        }
    }

    static string? Str(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i));

    static void Query(SqliteConnection connection, string sql, Action<SqliteDataReader> row)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
            row(reader);
    }
}
