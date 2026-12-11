// Copyright (C) 2026 Nicholas Gitman
// SPDX-License-Identifier: GPL-3.0-or-later
// With the additional permission in LICENSE-EXCEPTION.md (combining with Cities: Skylines II and its libraries).

using Colossal.Logging;
using Game;
using Game.Modding;
using UnityEngine;

namespace HotReload
{
    /// <summary>
    /// The loader is an ordinary mod. It is never reloaded itself. It hosts a MonoBehaviour driver,
    /// because a reload must run outside UpdateSystem.Update: that loop walks a cached index range
    /// of its schedule, and changing the schedule mid-loop would break it.
    /// </summary>
    public sealed class Mod : IMod
    {
        internal static readonly ILog Log = LogManager.GetLogger("HotReload").SetShowsErrorsInUI(false);

        /// <summary>
        /// For problems the developer must see right away (a failed reload, a mod loaded twice): errors logged here
        /// also pop up in the game's UI. Written to HotReload.Loud.log.
        /// </summary>
        internal static readonly ILog Loud = LogManager.GetLogger("HotReload.Loud").SetShowsErrorsInUI(true);

        GameObject m_Host;

        public void OnLoad(UpdateSystem updateSystem)
        {
            m_Host = new GameObject("HotReload.Driver");
            Object.DontDestroyOnLoad(m_Host);
            m_Host.AddComponent<ReloadDriver>().Init(updateSystem);
        }

        public void OnDispose()
        {
            if (m_Host == null)
                return;
            // Synchronously, while the world still exists: Object.Destroy only runs OnDestroy next frame.
            m_Host.GetComponent<ReloadDriver>()?.Shutdown();
            Object.Destroy(m_Host);
        }
    }
}
