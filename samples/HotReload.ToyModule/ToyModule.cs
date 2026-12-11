// Copyright (c) 2026 Nicholas Gitman
// SPDX-License-Identifier: MIT (see samples/LICENSE). Copy freely into your own mods.

using System.Reflection;
using Colossal.Logging;
using Colossal.Serialization.Entities;
using Colossal.UI.Binding;
using Game;
using Game.Modding;
using Game.UI;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace HotReload.Toy
{
    /// <summary>The hot module's entry point. The loader calls it exactly like ModManager would.</summary>
    public sealed class ToyModule : IMod
    {
        internal static readonly ILog Log = LogManager.GetLogger("HotReload").SetShowsErrorsInUI(false);

        internal static string Version =>
            typeof(ToyModule).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";

        public void OnLoad(UpdateSystem updateSystem)
        {
            Log.InfoFormat("Toy {0}: OnLoad from assembly {1}", Version, typeof(ToyModule).Assembly.GetName().Name);
            updateSystem.UpdateAt<ToySystem>(SystemUpdatePhase.UIUpdate);
#if TOY_FAIL_ONLOAD
            throw new System.InvalidOperationException("deliberate failure in OnLoad (built with -p:ToyFail=OnLoad)");
#else
            updateSystem.UpdateAt<ToyUISystem>(SystemUpdatePhase.UIUpdate);
#endif
        }

        public void OnDispose() => Log.InfoFormat("Toy {0}: OnDispose", Version);
    }

    public sealed class ToySystem : GameSystemBase
    {
        int m_Frames;

        protected override void OnCreate()
        {
            base.OnCreate();
            ToyModule.Log.InfoFormat("Toy {0}: ToySystem created; Burst probe job ran as {1}", ToyModule.Version, BurstProbe.Run());
        }

        protected override void OnUpdate()
        {
            if (++m_Frames % 600 == 0)
                ToyModule.Log.InfoFormat("Toy {0}: ToySystem tick {1}", ToyModule.Version, m_Frames);
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            ToyModule.Log.InfoFormat("Toy {0}: OnGameLoadingComplete({1}, {2})", ToyModule.Version, purpose, mode);
#if TOY_FAIL_GAMELOADED
            throw new System.InvalidOperationException("deliberate failure in OnGameLoadingComplete (built with -p:ToyFail=GameLoaded)");
#endif
        }

        protected override void OnDestroy()
        {
            ToyModule.Log.InfoFormat("Toy {0}: ToySystem destroyed", ToyModule.Version);
            base.OnDestroy();
        }
    }

    /// <summary>Two bindings under one group. After a reload the registry should hold exactly these two again.</summary>
    public sealed class ToyUISystem : UISystemBase
    {
        const string kGroup = "hotReloadToy";

        protected override void OnCreate()
        {
            base.OnCreate();
            AddBinding(new ValueBinding<string>(kGroup, "version", ToyModule.Version));
#if TOY_FAIL_CREATE
            throw new System.InvalidOperationException("deliberate failure in ToyUISystem.OnCreate (built with -p:ToyFail=Create)");
#else
            AddBinding(new TriggerBinding(kGroup, "ping", () => ToyModule.Log.InfoFormat("Toy {0}: ping answered", ToyModule.Version)));
#endif
        }
    }

    /// <summary>
    /// Tells whether a [BurstCompile] job ran as Burst code or fell back to managed code.
    /// [BurstDiscard] code is removed from Burst builds, so it only runs on the managed path.
    /// </summary>
    static class BurstProbe
    {
        [BurstCompile]
        struct ProbeJob : IJob
        {
            public NativeArray<int> Result;

            public void Execute()
            {
                int ranAs = 1;
                MarkManaged(ref ranAs);
                Result[0] = ranAs;
            }

            [BurstDiscard]
            static void MarkManaged(ref int ranAs) => ranAs = 2;
        }

        public static string Run()
        {
            var result = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                new ProbeJob { Result = result }.Schedule().Complete();
                return result[0] == 1 ? "Burst" : result[0] == 2 ? "managed fallback" : "did not run";
            }
            finally
            {
                result.Dispose();
            }
        }
    }
}
