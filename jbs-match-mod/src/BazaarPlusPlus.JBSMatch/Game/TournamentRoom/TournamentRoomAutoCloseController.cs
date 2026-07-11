#nullable enable
using System;
using TheBazaar;
using TheBazaar.AppFramework;
using UnityEngine;

namespace BazaarPlusPlus.JBSMatch.Game.TournamentRoom;

internal sealed class TournamentRoomAutoCloseController : MonoBehaviour
{
    private const string LogCategory = "TournamentAutoClose";
    private bool _wasInGameRun;

    internal static void Ensure(GameObject host)
    {
        if (host.GetComponent<TournamentRoomAutoCloseController>() == null)
            host.AddComponent<TournamentRoomAutoCloseController>();
    }

    private void OnEnable()
    {
        Events.StateChanged.AddListener(OnStateChanged, this);
        RefreshGameRunState();
    }

    private void OnDisable()
    {
        Events.StateChanged.RemoveListener(OnStateChanged);
    }

    private void OnStateChanged(StateChangedEvent data)
    {
        if (data == null)
            return;

        RefreshGameRunState();
    }

    private void RefreshGameRunState()
    {
        try
        {
            var isInGameRun = ComputeIsInGameRun();
            if (isInGameRun && !_wasInGameRun)
                TournamentRoomPanel.HideForGameStarted();

            _wasInGameRun = isInGameRun;
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, "Failed to evaluate game-start state", ex);
        }
    }

    private static bool ComputeIsInGameRun()
    {
        if (Data.IsInCombat)
            return true;

        var currentAppState = AppState.CurrentState;
        if (currentAppState is RunAppState)
            return !currentAppState.IsEndOfRunState();

        if (currentAppState is ReplayState)
            return true;

        return currentAppState is StartRunAppState;
    }
}
