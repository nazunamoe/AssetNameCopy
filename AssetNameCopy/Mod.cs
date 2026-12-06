using System;
using Colossal.Logging;
using Game;
using Game.Modding;
using HarmonyLib;

namespace AssetNameCopy
{
    public class Mod : IMod
    {
        public static ILog log = LogManager.GetLogger(nameof(AssetNameCopy)).SetShowsErrorsInUI(false);

        private const string HarmonyId = "AssetNameCopy";
        private Harmony m_Harmony;

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info($"{nameof(AssetNameCopy)} {typeof(Mod).Assembly.GetName().Version} loading");
            m_Harmony = new Harmony(HarmonyId);
            // One patch at a time, so one that no longer fits the game does not take the others down with it.
            foreach (var type in typeof(Mod).Assembly.GetTypes())
            {
                try
                {
                    m_Harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception e)
                {
                    log.Error(e, $"patch {type.Name} failed");
                }
            }
        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            m_Harmony?.UnpatchAll(HarmonyId);
            m_Harmony = null;
        }
    }
}
