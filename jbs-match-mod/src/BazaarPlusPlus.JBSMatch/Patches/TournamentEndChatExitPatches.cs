#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using BazaarPlusPlus.JBSMatch.Game.TournamentRoom;
using HarmonyLib;

namespace BazaarPlusPlus.JBSMatch.Patches;

[HarmonyPatch]
internal static class TournamentEndChatExitPatches
{
    private const string LogCategory = "TournamentEndChatExit";

    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var method in ResolveMethods())
            yield return method;
    }

    private static IEnumerable<MethodBase> ResolveMethods()
    {
        yield break;
    }

    private static IEnumerable<MethodBase> Methods(Type? type, params string[] names)
    {
        if (type == null)
            yield break;

        foreach (var name in names)
        {
            var method = AccessTools.Method(type, name);
            if (method != null)
                yield return method;
        }
    }

    private static void Prefix(MethodBase __originalMethod)
    {
        var reason = __originalMethod.DeclaringType?.FullName + "." + __originalMethod.Name;
        JbsLog.Info(LogCategory, $"Native tournament event observed without leaving JBS room: {reason}");
    }
}
