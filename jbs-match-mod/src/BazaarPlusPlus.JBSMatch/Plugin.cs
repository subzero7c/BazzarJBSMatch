#pragma warning disable CS0436
#nullable enable
using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BazaarPlusPlus.JBSMatch.Diagnostics;
using BazaarPlusPlus.JBSMatch.Game.TournamentRoom;
using BazaarPlusPlus.JBSMatch.Infrastructure;
using HarmonyLib;

namespace BazaarPlusPlus.JBSMatch;

[BepInPlugin("bazaarplusplus.jbsmatch", "BazaarPlusPlus.JBSMatch", "1.0.0")]
public sealed class Plugin : BaseUnityPlugin
{
    private readonly Harmony _harmony = new("bazaarplusplus.jbsmatch");
    private ConfigFile? _jbsConfigFile;
    private bool _patchesApplied;

    private void Awake()
    {
        try
        {
            var modRoot = JbsPaths.ResolveModRoot(typeof(Plugin).Assembly.Location);
            JbsLog.Install(Logger);
            JbsLog.InitializeFileLogging(modRoot);
            _jbsConfigFile = JbsConfig.Open(modRoot);
            JbsConfig.Initialize(_jbsConfigFile);
            JbsConfig.SetEnabled(false);
            JbsLocalization.Initialize(modRoot);
            TournamentTitleToggleController.Ensure(gameObject);
#if JBS_SERVER_ENVIRONMENT_SWITCH
            ServerEnvironmentToggleController.Ensure(gameObject);
#endif
            TournamentChatButtonController.Ensure(gameObject);
            JbsConfig.SetBlockShopClicksTestMode(false);
            TournamentRoomAutoCloseController.Ensure(gameObject);
            JbsNativeTournamentRoomWatcher.Ensure(gameObject);
            TournamentUiControlDumper.Ensure(
                gameObject,
                modRoot
            );

            _harmony.PatchAll(typeof(Plugin).Assembly);
            _patchesApplied = true;

            JbsLog.Info("Plugin", "BazaarPlusPlus.JBSMatch loaded");
        }
        catch (Exception ex)
        {
            JbsLog.Error("Plugin", "Initialization failed", ex);
        }
    }

    private void OnDestroy()
    {
        try
        {
            TournamentRoomPanel.Shutdown();
            JbsTmpFont.Shutdown();
            if (_patchesApplied)
            {
                _harmony.UnpatchSelf();
                _patchesApplied = false;
            }
        }
        catch (Exception ex)
        {
            JbsLog.Error("Plugin", "Shutdown failed", ex);
        }
        finally
        {
            JbsLog.Reset();
        }
    }
}
