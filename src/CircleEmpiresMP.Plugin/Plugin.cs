using System;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.circleempires.mp";
        public const string PluginName = "Circle Empires Multiplayer Mod";
        public const string PluginVersion = "0.1.6";

        private Harmony _harmony;

        private void Awake()
        {
            CliConfig cfg = CliConfig.Parse(Environment.GetCommandLineArgs());
            MpLog.Init(Logger, cfg.LogPath);
            ModSettings.Init(Config);
            MpLog.Info("=== " + PluginName + " v" + PluginVersion + " loading ===");

            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll();
                MpLog.Info("Harmony patches applied.");
            }
            catch (Exception ex)
            {
                MpLog.Error("Harmony PatchAll failed: " + ex);
            }

            GameObject go = new GameObject("CircleEmpiresMP_Manager");
            DontDestroyOnLoad(go);
            MultiplayerManager mgr = go.AddComponent<MultiplayerManager>();
            mgr.Init(cfg);
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
        }
    }
}
