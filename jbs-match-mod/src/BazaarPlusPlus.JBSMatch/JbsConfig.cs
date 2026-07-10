#nullable enable
using System;
using System.IO;
using BepInEx.Configuration;

namespace BazaarPlusPlus.JBSMatch;

internal static class JbsConfig
{
#if JBS_SERVER_ENVIRONMENT_SWITCH
    private const string TestEnvironment = "Test";
    private const string ProductionEnvironment = "Production";
    private const string DefaultTestServerUrl = "http://localhost:8787";
#endif
    private const string DefaultProductionServerUrl = "http://47.96.181.190:8787";

    private static ConfigEntry<bool>? _enabled;
#if JBS_SERVER_ENVIRONMENT_SWITCH
    private static ConfigEntry<string>? _serverEnvironment;
    private static ConfigEntry<string>? _serverTestUrl;
#endif
    private static ConfigEntry<string>? _serverProductionUrl;
    private static ConfigEntry<bool>? _blockShopClicksTestMode;

#if JBS_SERVER_ENVIRONMENT_SWITCH
    internal static string ServerWsUrl => IsProductionServer
        ? NormalizeServerUrl(_serverProductionUrl?.Value, DefaultProductionServerUrl)
        : NormalizeServerUrl(_serverTestUrl?.Value, DefaultTestServerUrl);

    internal static bool IsProductionServer =>
        string.Equals(
            (_serverEnvironment?.Value ?? TestEnvironment).Trim(),
            ProductionEnvironment,
            StringComparison.OrdinalIgnoreCase
        );
#else
    internal static string ServerWsUrl =>
        NormalizeServerUrl(_serverProductionUrl?.Value, DefaultProductionServerUrl);
#endif

    internal static bool Enabled => _enabled?.Value ?? true;

    internal static bool BlockShopClicksTestMode => _blockShopClicksTestMode?.Value ?? false;

    internal static event Action<bool>? EnabledChanged;
#if JBS_SERVER_ENVIRONMENT_SWITCH
    internal static event Action<bool>? ServerEnvironmentChanged;
#endif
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
            false,
            "是否启用锦标赛房间匹配功能 / Enable tournament room matching feature"
        );

#if JBS_SERVER_ENVIRONMENT_SWITCH
        _serverEnvironment = config.Bind(
            "Server",
            "Environment",
            TestEnvironment,
            "连接地址环境：Test 或 Production / Server environment: Test or Production"
        );

        _serverTestUrl = config.Bind(
            "Server",
            "LocalUrl",
            DefaultTestServerUrl,
            "JBS 测试服务器地址 / JBS test server URL"
        );
#endif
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
#if JBS_SERVER_ENVIRONMENT_SWITCH
        _serverEnvironment.SettingChanged += (_, _) =>
            ServerEnvironmentChanged?.Invoke(IsProductionServer);
#endif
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

#if JBS_SERVER_ENVIRONMENT_SWITCH
    internal static void ToggleServerEnvironment()
    {
        if (_serverEnvironment == null)
            return;

        _serverEnvironment.Value = IsProductionServer
            ? TestEnvironment
            : ProductionEnvironment;
    }
#endif

    private static string NormalizeServerUrl(string? value, string fallback)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        return normalized.TrimEnd('/');
    }
}
