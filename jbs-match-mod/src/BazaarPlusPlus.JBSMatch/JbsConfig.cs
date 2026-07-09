#nullable enable
using System;
using System.IO;
using BepInEx.Configuration;

namespace BazaarPlusPlus.JBSMatch;

internal static class JbsConfig
{
    private const string LocalEnvironment = "Local";
    private const string ProductionEnvironment = "Production";
    private const string DefaultLocalServerUrl = "http://localhost:8787";
    private const string DefaultProductionServerUrl = "http://47.96.181.190:8787";

    private static ConfigEntry<bool>? _enabled;
    private static ConfigEntry<string>? _serverEnvironment;
    private static ConfigEntry<string>? _serverLocalUrl;
    private static ConfigEntry<string>? _serverProductionUrl;
    private static ConfigEntry<bool>? _blockShopClicksTestMode;

    internal static string ServerWsUrl => SelectedServerUrl;

    internal static bool IsProductionServer =>
        string.Equals((_serverEnvironment?.Value ?? LocalEnvironment).Trim(), ProductionEnvironment, StringComparison.OrdinalIgnoreCase);

    internal static bool Enabled => _enabled?.Value ?? true;

    internal static bool BlockShopClicksTestMode => _blockShopClicksTestMode?.Value ?? false;

    private static string SelectedServerUrl
    {
        get
        {
            var environment = (_serverEnvironment?.Value ?? LocalEnvironment).Trim();
            var rawUrl = string.Equals(environment, ProductionEnvironment, StringComparison.OrdinalIgnoreCase)
                ? _serverProductionUrl?.Value
                : _serverLocalUrl?.Value;

            return NormalizeServerUrl(rawUrl, DefaultLocalServerUrl);
        }
    }

    internal static event Action<bool>? EnabledChanged;
    internal static event Action<bool>? ServerEnvironmentChanged;
    internal static event Action<bool>? BlockShopClicksTestModeChanged;

    internal static ConfigFile Open(string modRoot)
    {
        var configDir = Path.Combine(modRoot, "config");
        Directory.CreateDirectory(configDir);
        var configPath = Path.Combine(configDir, "jbsmatch.cfg");
        return new ConfigFile(configPath, true);
    }

    internal static void Initialize(ConfigFile config)
    {
        _enabled = config.Bind(
            "TournamentRoom",
            "Enabled",
            true,
            "是否启用锦标赛房间匹配功能 / Enable tournament room matching feature"
        );

        _serverEnvironment = config.Bind(
            "Server",
            "Environment",
            LocalEnvironment,
            "连接地址环境：Local 或 Production / Server environment: Local or Production"
        );

        _serverLocalUrl = config.Bind(
            "Server",
            "LocalUrl",
            DefaultLocalServerUrl,
            "JBS 本地服务器地址 / JBS local server URL"
        );

        _serverProductionUrl = config.Bind(
            "Server",
            "ProductionUrl",
            DefaultProductionServerUrl,
            "JBS 正式服务器地址 / JBS production server URL"
        );

        _blockShopClicksTestMode = config.Bind(
            "Testing",
            "BlockShopClicksInGame",
            false,
            "测试功能：游戏中屏蔽进入商店的点击 / Test: block in-game clicks that enter merchant shops"
        );

        _enabled.SettingChanged += (_, _) => EnabledChanged?.Invoke(_enabled.Value);
        _serverEnvironment.SettingChanged += (_, _) => ServerEnvironmentChanged?.Invoke(IsProductionServer);
        _blockShopClicksTestMode.SettingChanged += (_, _) =>
            BlockShopClicksTestModeChanged?.Invoke(_blockShopClicksTestMode.Value);
    }

    internal static void SetEnabled(bool value)
    {
        if (_enabled == null)
            return;

        _enabled.Value = value;
    }

    internal static void SetBlockShopClicksTestMode(bool value)
    {
        if (_blockShopClicksTestMode == null)
            return;

        _blockShopClicksTestMode.Value = value;
    }

    internal static void ToggleServerEnvironment()
    {
        if (_serverEnvironment == null)
            return;

        _serverEnvironment.Value = IsProductionServer
            ? LocalEnvironment
            : ProductionEnvironment;
    }

    private static string NormalizeServerUrl(string? value, string fallback)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        return normalized.TrimEnd('/');
    }
}
