// Copyright (C) 2026 Nicholas Gitman
// SPDX-License-Identifier: GPL-3.0-or-later
// With the additional permission in LICENSE-EXCEPTION.md (combining with Cities: Skylines II and its libraries).

using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Game.UI.InGame;

namespace HotReload
{
    /// <summary>
    /// Takes a hot module's sections out of the game's selected-object panel. SelectedInfoUISystem has AddTopSection,
    /// AddMiddleSection and AddBottomSection but no way to remove one, and it updates and writes everything in its
    /// private lists, so a destroyed section would stay in the panel beside the new build's.
    /// </summary>
    static class InfoPanel
    {
        static readonly string[] s_ListNames = { "m_TopSections", "m_MiddleSections", "m_BottomSections" };
        static readonly FieldInfo[] s_Lists = s_ListNames
            .Select(name => typeof(SelectedInfoUISystem).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic))
            .ToArray();
        static bool s_Warned;

        /// <summary>
        /// Removes every section whose type comes from the assembly and returns how many there were. Matching by
        /// assembly also finds a section whose OnCreate threw after it had added itself, which is no longer in the world.
        /// Never throws: if a game update changes the lists, it says so once and reloading carries on.
        /// </summary>
        public static int RemoveSectionsOf(SelectedInfoUISystem panel, Assembly assembly)
        {
            if (panel == null)
                return 0;
            int removed = 0;
            for (int i = 0; i < s_Lists.Length; i++)
            {
                try
                {
                    if (!(s_Lists[i]?.GetValue(panel) is IList sections))
                    {
                        Warn(s_ListNames[i]);
                        continue;
                    }
                    for (int s = sections.Count - 1; s >= 0; s--)
                    {
                        if (sections[s]?.GetType().Assembly != assembly)
                            continue;
                        sections.RemoveAt(s);
                        removed++;
                    }
                }
                catch (Exception e)
                {
                    Mod.Log.ErrorFormat(e, "Removing info panel sections from {0} threw", s_ListNames[i]);
                }
            }
            return removed;
        }

        static void Warn(string list)
        {
            if (s_Warned)
                return;
            s_Warned = true;
            Mod.Log.WarnFormat("The info panel's {0} list wasn't found, probably after a game update. Sections added by hot "
                + "modules stay in the panel after a reload until the game restarts.", list);
        }
    }
}
