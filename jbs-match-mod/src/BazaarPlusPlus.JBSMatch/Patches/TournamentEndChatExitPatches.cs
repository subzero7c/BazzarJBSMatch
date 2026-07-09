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
        var currentRunHttpClient = AccessTools.TypeByName("Networking.CurrentRunHttpClient");
        foreach (var method in Methods(currentRunHttpClient, "ConcedeActiveRun"))
            yield return method;

        var tournamentHttpClient = AccessTools.TypeByName("Networking.TournamentHttpClient");
        foreach (var method in Methods(tournamentHttpClient, "LeaveLobby", "LeaveAssignedLobby"))
            yield return method;

        var lobbyState = AccessTools.TypeByName("TheBazaar.UI.Tournaments.TournamentLobbyState");
        foreach (var method in Methods(lobbyState, "OnLeaveClicked", "LeaveLobbyAsync"))
            yield return method;

        var assignedLobbyState = AccessTools.TypeByName("TheBazaar.UI.Tournaments.TournamentAssignedLobbyState");
        foreach (var method in Methods(assignedLobbyState, "OnLeaveClicked", "LeaveLobbyAsync"))
            yield return method;

        var fightMenuDialog = AccessTools.TypeByName("FightMenuDialog");
        foreach (var method in Methods(fightMenuDialog, "OnGiveupClick"))
            yield return method;

        var gameServiceManager = AccessTools.TypeByName("GameServiceManager");
        foreach (var method in Methods(gameServiceManager, "OnGiveupClicked"))
            yield return method;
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
        JbsLog.Info(LogCategory, $"Native tournament end/leave event observed: {reason}");
        TournamentRoomPanel.LeaveForNativeTournamentEnded(reason ?? "Native tournament end/leave event");
    }
}
