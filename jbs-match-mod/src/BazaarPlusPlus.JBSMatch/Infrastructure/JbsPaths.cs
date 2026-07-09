#nullable enable
using System;
using System.IO;

namespace BazaarPlusPlus.JBSMatch;

internal static class JbsPaths
{
    internal const string ModDirectoryName = "BazzarJBSMatch";

    internal static string ResolveModRoot(string? assemblyPath)
    {
        var pluginDir = string.IsNullOrWhiteSpace(assemblyPath)
            ? "."
            : Path.GetDirectoryName(assemblyPath!) ?? ".";

        if (string.Equals(Path.GetFileName(pluginDir), ModDirectoryName, StringComparison.OrdinalIgnoreCase))
            return pluginDir;

        return Path.Combine(pluginDir, ModDirectoryName);
    }
}
