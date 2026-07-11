#pragma warning disable CS0436
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BazaarPlusPlus.JBSMatch.Infrastructure;
using TMPro;
using UnityEngine;
using UnityEngine.UIElements;

namespace BazaarPlusPlus.JBSMatch.Game.TournamentRoom;

internal sealed class TournamentRoomPanel : MonoBehaviour
{
    private const int DefaultRoomMaxPlayers = 30;
    private const int MaxChatMessages = 20;
    private const int MaxChatMessageLength = 500;
    private const int MaxRoomNameLength = 20;
    private const int MaxPlayerNameLength = 10;
    private const int MaxProfileNameScanLength = 64;
    private const int MaxVoiceLinkLength = 500;
    private const string AllowedChatPunctuation = "，。！？、：；—,.!?:;_-\"";
    private const int PanelSortingOrder = 32760;
    private const float ButtonHeight = 52f;
    private const float TextFieldHeight = 48f;
    private const float PanelViewportScale = 0.94f;
    private const float MinPanelWidth = 720f;
    private const float MinPanelHeight = 520f;
    private const float PanelEdgePadding = 18f;
    private const float PanelDragVisibleWidth = 180f;
    private const float PanelDragVisibleHeaderHeight = 64f;
    private const float ResizeHandleSize = 32f;
    private const float EdgeDockButtonWidth = 96f;
    private const float EdgeDockButtonHeight = 64f;
    private const float CompactLayoutWidth = 900f;
    private const float StackedLayoutWidth = 700f;
    private const float CreateDialogMaxWidth = 620f;
    private const float RoomListAutoRefreshInterval = 10f;
    private const string LogCategory = "TournamentPanel";

    private static readonly Color PanelBackground = Rgba(0.09f, 0.09f, 0.11f, 0.98f);
    private static readonly Color SectionBackground = Rgba(0.12f, 0.11f, 0.10f, 0.98f);
    private static readonly Color FrameBackground = Rgba(0.065f, 0.06f, 0.065f, 0.98f);
    private static readonly Color HeaderBackground = Rgba(0.17f, 0.13f, 0.075f, 0.98f);
    private static readonly Color InputBackground = Rgba(0.075f, 0.07f, 0.075f, 0.99f);
    private static readonly Color StatusBackground = Rgba(0.16f, 0.13f, 0.09f, 0.92f);
    private static readonly Color RowBackground = Rgba(0.19f, 0.19f, 0.22f, 0.96f);
    private static readonly Color RowHoverBackground = Rgba(0.25f, 0.22f, 0.17f, 0.98f);
    private static readonly Color RowSelectedBackground = Rgba(0.23f, 0.35f, 0.22f, 0.96f);
    private static readonly Color Border = Rgba(0.76f, 0.45f, 0.14f, 0.52f);
    private static readonly Color StrongBorder = Rgba(0.76f, 0.45f, 0.14f, 0.78f);
    private static readonly Color TitleText = Rgba(0.97f, 0.83f, 0.49f, 1f);
    private static readonly Color BodyText = Rgba(0.93f, 0.93f, 0.95f, 1f);
    private static readonly Color MutedText = Rgba(0.75f, 0.78f, 0.82f, 0.98f);
    private static readonly Color Accent = Rgba(0.90f, 0.68f, 0.30f, 0.98f);
    private static readonly Color WarmAccent = Rgba(0.97f, 0.83f, 0.49f, 1f);
    private static readonly Color SuccessAccent = Rgba(0.78f, 0.86f, 0.46f, 0.98f);
    private static readonly Color ButtonBackground = Rgba(0.19f, 0.19f, 0.22f, 0.98f);
    private static readonly Color PrimaryButtonBackground = Rgba(0.34f, 0.25f, 0.12f, 0.98f);
    private static readonly Color GoodButtonBackground = Rgba(0.23f, 0.35f, 0.22f, 0.96f);
    private static readonly Color DangerButtonBackground = Rgba(0.40f, 0.20f, 0.19f, 0.98f);
    private static Font? _resolvedUiFont;
    private static Texture2D? _horizontalResizeCursor;
    private static Texture2D? _verticalResizeCursor;
    private static Texture2D? _diagonalResizeCursor;

    private static TournamentRoomPanel? _instance;
    private static bool _shuttingDown;

    public static bool IsVisible =>
        _instance != null && _instance._visible && _instance._panelObject != null;

    internal static bool IsVisibleFrom(Transform? preferredSource)
    {
        if (!IsVisible)
            return false;

        var preferredCanvas = ResolvePreferredCanvas(preferredSource);
        return preferredCanvas == null
            || _instance?._panelObject?.GetComponentInParent<Canvas>() == preferredCanvas;
    }

    private List<RoomEntry>? _pendingRooms;
    private bool _pendingRoomRefresh;
    private string _myName = "";

    private GameObject? _panelObject;
    private UIDocument? _document;
    private PanelSettings? _panelSettings;
    private VisualElement? _root;
    private VisualElement? _shell;
    private VisualElement? _header;
    private Button? _edgeDockButton;
    private Label? _headerTitle;
    private Label? _headerSubtitle;
    private Button? _refreshButton;
    private Label? _statusText;
    private VisualElement? _roomListView;
    private VisualElement? _roomListColumn;
    private ScrollView? _roomListScroll;
    private VisualElement? _roomListContainer;
    private Label? _emptyLabel;
    private TextField? _searchInput;
    private TextField? _manualRoomCodeInput;
    private VisualElement? _joinTools;
    private Button? _manualJoinButton;
    private Button? _createRoomButton;
    private VisualElement? _roomListFooter;
    private VisualElement? _createRoomOverlay;
    private VisualElement? _createRoomDialog;
    private VisualElement? _createRoomOptions;
    private VisualElement? _createRoomButtons;
    private TextField? _roomCodeInput;
    private TextField? _roomNameInput;
    private TextField? _maxPlayersInput;
    private Label? _createDialogStatus;
    private Button? _limitPlayersButton;
    private Button? _autoStartButton;
    private Button? _chatToggleButton;
    private Button? _joinSelectedButton;
    private RoomRowView? _selectedRow;
    private string _searchQuery = string.Empty;
    private readonly List<RoomRowView> _roomRows = new();
    private readonly List<RoomEntry> _rooms = new();

    private VisualElement? _chatView;
    private VisualElement? _chatHeader;
    private VisualElement? _chatBody;
    private VisualElement? _playerFrame;
    private VisualElement? _chatInputRow;
    private Label? _chatRoomLabel;
    private Button? _copyRoomIdButton;
    private Button? _renameRoomButton;
    private Button? _resetPanelPositionButton;
    private Button? _leaveHeaderButton;
    private VisualElement? _renameRoomRow;
    private TextField? _renameRoomInput;
    private Button? _saveRoomNameButton;
    private Button? _cancelRoomNameButton;
    private VisualElement? _voiceLinkRow;
    private Button? _voiceLinkButton;
    private Button? _editVoiceLinkButton;
    private VisualElement? _voiceLinkEditorRow;
    private TextField? _voiceLinkInput;
    private Button? _saveVoiceLinkButton;
    private Button? _cancelVoiceLinkButton;
    private VisualElement? _playerListContainer;
    private Label? _playerCountLabel;
    private ScrollView? _chatScrollView;
    private VisualElement? _chatMsgContainer;
    private TextField? _chatInput;
    private Button? _sendButton;
    private Button? _leaveChatButton;
    private readonly List<Label> _chatLabels = new();
    private readonly List<Label> _playerLabels = new();
    private IVisualElementScheduledItem? _searchDebounce;
    private static readonly System.Net.Http.HttpClient _sharedHttp = new() { Timeout = TimeSpan.FromSeconds(5) };
    private readonly System.Threading.CancellationTokenSource _cts = new();
    private Coroutine? _nativeJoinCoroutine;
    private Coroutine? _nativeCreateCoroutine;
    private static readonly WaitForSecondsRealtime WaitFor150ms = new(0.15f);
    private readonly List<PlayerEntry> _players = new();
    private TournamentChatClient? _chatClient;
    private Button? _disbandRoomButton;
    private RoomEntry? _currentRoom;
    private int _currentPlayerCount;
    private int _currentMaxPlayers;
    private bool _currentPlayerIsHost;
    private int _joinAttemptId;
    private PendingRoomOpen? _pendingRoomOpen;
    private string? _pendingJoinFailure;
    private string? _pendingNativeCreatedRoomName;
    private bool _joinInFlight;
    private bool _visible;
    private bool _createLimitPlayers = true;
    private bool _createAutoStartOnFull;
    private bool _nativeCreateInFlight;
    private bool _roomListFetchInFlight;
    private float _nextRoomListAutoRefreshTime;
    private float _nextUpdateErrorLogTime;
    private bool _panelBoundsInitialized;
    private bool _panelBoundsUserAdjusted;
    private bool? _compactLayoutApplied;
    private bool? _stackedLayoutApplied;
    private bool _isEdgeDocked;
    private bool _isDraggingPanel;
    private bool _isResizingPanel;
    private int _activePointerId = -1;
    private Vector2 _pointerStart;
    private Vector2 _panelStartPosition;
    private Vector2 _panelStartSize;
    private float _panelLeft;
    private float _panelTop;
    private float _panelWidth;
    private float _panelHeight;
    private float _rootWidth;
    private float _rootHeight;

    internal static void OpenFromDockButton(Transform? preferredSource = null)
    {
        var preferredCanvas = ResolvePreferredCanvas(preferredSource);
        var createdPanel = false;
        if (_instance != null
            && preferredCanvas != null
            && _instance._panelObject != null
            && _instance._panelObject.GetComponentInParent<Canvas>() != preferredCanvas
            && !_instance.HasActiveChatRoom())
        {
            JbsLog.Info(LogCategory, $"Recreating panel on active canvas '{preferredCanvas.name}'");
            Destroy(_instance._panelObject);
            Destroy(_instance.gameObject);
            _instance = null;
        }

        if (_instance == null)
        {
            CreateInstance(preferredCanvas);
            createdPanel = true;
        }

        if (_instance == null)
        {
            JbsLog.Warn(LogCategory, "Panel instance unavailable after create attempt");
            return;
        }

        if (createdPanel)
        {
            _instance._panelBoundsInitialized = false;
            _instance._panelBoundsUserAdjusted = false;
        }
        _instance.SetVisible(true);
        _instance.BringToFront();
    }

    internal static void Close() => _instance?.SetVisible(false);

#if JBS_SERVER_ENVIRONMENT_SWITCH
    internal static void PrepareForServerEnvironmentSwitch()
    {
        if (_instance?._currentRoom != null)
            _instance.LeaveRoomAndReturnToList("Server environment switched");
    }

    internal static void RefreshAfterServerEnvironmentSwitch()
    {
        if (_instance == null || !_instance._visible)
            return;

        _instance.ShowRoomListView();
        _instance.RefreshRoomList();
    }
#endif

    internal static void Shutdown()
    {
        var instance = _instance;
        _instance = null;
        _shuttingDown = true;
        _resolvedUiFont = null;
        DestroyResizeCursors();
        if (instance == null)
            return;

        try
        {
            Destroy(instance.gameObject);
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, "Failed to destroy tournament room panel", ex);
        }
    }

    internal static void LeaveForNativeLobbyCancelled()
    {
        if (_instance == null || _instance._currentRoom == null)
            return;

        _instance.LeaveRoomAndReturnToList("Native lobby cancel clicked");
    }

    internal static void LeaveForNativeTournamentEnded(string reason)
    {
        if (_instance == null || _instance._currentRoom == null)
            return;

        _instance.LeaveRoomAndReturnToList(reason);
    }

    internal static void HideForGameStarted()
    {
        if (_instance?._panelObject == null || !_instance._panelObject.activeSelf)
            return;

        _instance.SetVisible(false);
        JbsLog.Info(LogCategory, "Room selection panel hidden because game started.");
    }

    internal static void OpenNativeTournamentRoom(string roomCode, string roomName)
    {
        if (string.IsNullOrWhiteSpace(roomCode))
            return;

        OpenFromDockButton();
        var pendingRoomName = _instance?._pendingNativeCreatedRoomName;
        if (_instance != null)
            _instance._pendingNativeCreatedRoomName = null;
        _instance?.BeginNativeTournamentRoom(
            roomCode.Trim(),
            string.IsNullOrWhiteSpace(pendingRoomName) ? roomName : pendingRoomName
        );
    }

    private static void CreateInstance(Canvas? preferredCanvas)
    {
        var canvas = preferredCanvas ?? FindBestCanvas();
        var host = new GameObject(
            "JBS_TournamentRoomPanelHost",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(UnityEngine.UI.CanvasScaler),
            typeof(UnityEngine.UI.GraphicRaycaster));
        DontDestroyOnLoad(host);

        var hostRect = host.GetComponent<RectTransform>();
        hostRect.anchorMin = Vector2.zero;
        hostRect.anchorMax = Vector2.one;
        hostRect.offsetMin = Vector2.zero;
        hostRect.offsetMax = Vector2.zero;
        hostRect.localScale = Vector3.one;

        var hostCanvas = host.GetComponent<Canvas>();
        hostCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hostCanvas.overrideSorting = true;
        hostCanvas.sortingOrder = Math.Max((canvas?.sortingOrder ?? 0) + 5000, PanelSortingOrder);

        var scaler = host.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        _instance = host.AddComponent<TournamentRoomPanel>();
        _instance.Initialize(hostRect);
    }

    private static Canvas? ResolvePreferredCanvas(Transform? preferredSource)
    {
        if (preferredSource == null)
            return null;

        var canvas = preferredSource.GetComponentInParent<Canvas>(includeInactive: true);
        return canvas != null && canvas.gameObject.activeInHierarchy ? canvas : null;
    }

    private static Canvas? FindBestCanvas()
    {
        var tournamentCanvas = FindTournamentCanvas();
        if (tournamentCanvas != null)
            return tournamentCanvas;

        Canvas? best = null;
        var bestScore = int.MinValue;
        foreach (var canvas in FindObjectsOfType<Canvas>(includeInactive: true))
        {
            if (canvas == null || !canvas.gameObject.activeInHierarchy)
                continue;

            var score = canvas.sortingOrder + (canvas.isRootCanvas ? 100 : 0);
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                score += 20;
            if (canvas.name.IndexOf("Main", StringComparison.OrdinalIgnoreCase) >= 0)
                score += 10;

            if (score > bestScore)
            {
                bestScore = score;
                best = canvas;
            }
        }

        return best ?? FindObjectOfType<Canvas>();
    }

    private static Canvas? FindTournamentCanvas()
    {
        TextMeshProUGUI? bestText = null;
        var bestScore = float.MinValue;
        foreach (var text in Resources.FindObjectsOfTypeAll<TextMeshProUGUI>())
        {
            if (text == null || !text.gameObject.activeInHierarchy)
                continue;

            var value = (text.text ?? string.Empty).Trim();
            if (!value.Contains("锦标赛", StringComparison.Ordinal))
                continue;

            var canvas = text.GetComponentInParent<Canvas>();
            if (canvas == null || !canvas.gameObject.activeInHierarchy)
                continue;

            var score = text.fontSize + canvas.sortingOrder;
            if (string.Equals(value, "锦标赛", StringComparison.Ordinal))
                score += 1000f;

            if (score > bestScore)
            {
                bestScore = score;
                bestText = text;
            }
        }

        return bestText != null ? bestText.GetComponentInParent<Canvas>() : null;
    }

    private void Initialize(RectTransform hostRect)
    {
        try
        {
            BuildUi(hostRect);
            SetVisible(false);
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, "Failed to build panel UI", ex);
        }
    }

    private void OnEnable() => _instance ??= this;

    private void OnDestroy()
    {
        _cts.Cancel();
        _cts.Dispose();
        if (_nativeJoinCoroutine != null) { StopCoroutine(_nativeJoinCoroutine); _nativeJoinCoroutine = null; }
        if (_nativeCreateCoroutine != null) { StopCoroutine(_nativeCreateCoroutine); _nativeCreateCoroutine = null; }
        if (_instance == this)
            _instance = null;
        if (_panelSettings != null)
            Destroy(_panelSettings);

        var client = _chatClient;
        _chatClient = null;
        if (client == null)
            return;

        if (_shuttingDown)
        {
            // Explicit teardown (plugin unload / app quit): notify the server
            // and release the connection.
            BppTournamentRoomBridgeClient.LeaveRoom();
            _ = ShutdownChatClientAsync(client);
        }
        else
        {
            // Unexpected destroy (scene churn, host rebuild). Never tell the
            // server we left — that would disband the room while we are in a
            // match. Release the local client without leaving the room.
            client.Dispose();
        }
    }

    private static async System.Threading.Tasks.Task ShutdownChatClientAsync(
        TournamentChatClient client)
    {
        try
        {
            await client.LeaveRoomAsync(JbsConfig.ServerWsUrl).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, "Failed to shut down tournament chat client", ex);
        }
        finally
        {
            client.Dispose();
        }
    }

    private void Update()
    {
        try
        {
            UpdateCore();
        }
        catch (Exception ex)
        {
            if (Time.unscaledTime < _nextUpdateErrorLogTime)
                return;
            _nextUpdateErrorLogTime = Time.unscaledTime + 5f;
            JbsLog.Error(LogCategory, "Tournament panel update failed", ex);
        }
    }

    private void UpdateCore()
    {
        if (_pendingRoomOpen != null)
        {
            var pending = _pendingRoomOpen;
            _pendingRoomOpen = null;
            if (pending.AttemptId == _joinAttemptId)
            {
                _joinInFlight = false;
                ShowConnectedChatView(pending.Room, pending.IsHost);
            }
        }

        if (!string.IsNullOrEmpty(_pendingJoinFailure))
        {
            _joinInFlight = false;
            SetStatus(_pendingJoinFailure);
            _pendingJoinFailure = null;
            ShowRoomListView();
            RefreshRoomList();
        }

        if (_chatClient != null)
            while (_chatClient.TryDequeue(out var msg))
                HandleIncomingMessage(msg);

        if (_pendingRoomRefresh && _pendingRooms != null)
        {
            _pendingRoomRefresh = false;
            var rooms = _pendingRooms;
            _pendingRooms = null;
            _rooms.Clear();
            _rooms.AddRange(rooms);
            var filtered = GetFilteredRooms();
            SetStatus(string.IsNullOrEmpty(_searchQuery)
                ? JbsLocalization.Get("tournament.status.room_count", _rooms.Count)
                : JbsLocalization.Get("tournament.status.search_result", filtered.Count, _rooms.Count));
            RebuildRoomRows(filtered);
        }

        if (_visible
            && _roomListView?.resolvedStyle.display != DisplayStyle.None
            && !_roomListFetchInFlight
            && Time.unscaledTime >= _nextRoomListAutoRefreshTime)
        {
            RefreshRoomList();
        }
    }

    private void SetVisible(bool visible)
    {
        if (_panelObject == null)
            return;

        _visible = visible;
        _root?.SetDisplay(visible);
        TournamentChatButtonController.NotifyPanelVisibilityChanged();
        if (visible)
        {
            JbsLog.Info(LogCategory, "Showing UI Toolkit tournament room panel.");
            BringToFront();
            ExitEdgeDockState();
            if (!_panelBoundsUserAdjusted)
                _panelBoundsInitialized = false;
            EnsurePanelBounds();
            HideCreateRoomOverlay();
            if (HasActiveChatRoom())
            {
                ShowCurrentChatView();
            }
            else
            {
                ShowRoomListView();
                RefreshRoomList();
            }
        }
        else
        {
            _joinAttemptId++;
            _pendingRoomOpen = null;
            _pendingJoinFailure = null;
            _joinInFlight = false;
            ExitEdgeDockState();
        }
    }

    private void BringToFront()
    {
        if (_panelObject == null)
            return;

        _panelObject.transform.SetAsLastSibling();
        if (gameObject.TryGetComponent<Canvas>(out var canvas))
            canvas.sortingOrder = Math.Max(canvas.sortingOrder, PanelSortingOrder);
        transform.SetAsLastSibling();
    }

    private void ShowRoomListView()
    {
        _roomListView?.SetDisplay(true);
        _chatView?.SetDisplay(false);
        if (_headerTitle != null)
            _headerTitle.text = JbsLocalization.Get("tournament.title");
        ResumeRoomListAutoRefresh();
        if (!_panelBoundsUserAdjusted)
        {
            _panelBoundsInitialized = false;
            EnsurePanelBounds();
        }
        RefreshChatToggleButtonLabel();
    }

    private void ShowConnectedChatView(RoomEntry room, bool isHost)
    {
        _currentRoom = room;
        _currentPlayerCount = room.CurrentPlayers;
        _currentMaxPlayers = room.MaxPlayers;
        _currentPlayerIsHost = isHost;
        _roomListView?.SetDisplay(false);
        _chatView?.SetDisplay(true);
        PauseRoomListAutoRefresh();
        if (_headerTitle != null)
            _headerTitle.text = JbsLocalization.Get("tournament.title");
        RefreshHostControls();
        RefreshChatToggleButtonLabel();
        RefreshChatRoomHeader();
        ClearChatMessages();

        _players.Clear();
        if (!string.IsNullOrWhiteSpace(room.HostName))
            _players.Add(PlayerEntry.Synthetic($"host:{room.HostName}", room.HostName));
        if (!string.Equals(room.HostName, _myName, StringComparison.Ordinal))
            _players.Add(PlayerEntry.Synthetic($"local:{_myName}", _myName));
        RebuildPlayerList();

        BppTournamentRoomBridgeClient.EnterRoom(room.Id, room.Name);
        JbsLog.Info(LogCategory, $"Chat connected: room={room.Id}");

        if (!isHost)
            _nativeJoinCoroutine = StartCoroutine(RunNativeJoinRoomFlow(room));
    }

    private void ShowCurrentChatView()
    {
        _roomListView?.SetDisplay(false);
        _chatView?.SetDisplay(true);
        PauseRoomListAutoRefresh();
        if (_headerTitle != null)
            _headerTitle.text = JbsLocalization.Get("tournament.title");
        RefreshHostControls();
        RefreshChatToggleButtonLabel();
        RefreshChatRoomHeader();
        RebuildPlayerList();
    }

    private void ResumeRoomListAutoRefresh() => _nextRoomListAutoRefreshTime = 0f;

    private void PauseRoomListAutoRefresh() => _nextRoomListAutoRefreshTime = float.PositiveInfinity;

    private bool HasActiveChatRoom() =>
        _currentRoom != null && _chatClient?.IsConnected == true;

    private void BeginJoinRoom(RoomEntry room)
    {
        if (_joinInFlight)
        {
            SetStatus(JbsLocalization.Get("tournament.status.connecting", room.Id));
            return;
        }

        _myName = GetPlayerName();
        var attemptId = ++_joinAttemptId;
        _pendingRoomOpen = null;
        _pendingJoinFailure = null;
        _joinInFlight = true;
        SetStatus(JbsLocalization.Get("tournament.status.connecting", room.Id));
        _ = JoinChatAsync(room, attemptId);
    }

    private void BeginNativeTournamentRoom(string roomCode, string roomName)
    {
        var normalizedCode = NormalizeRoomCode(roomCode);
        if (!IsValidRoomCode(normalizedCode))
        {
            JbsLog.Warn(LogCategory, $"Native tournament room code invalid: {roomCode}");
            return;
        }

        if (_currentRoom != null
            && string.Equals(_currentRoom.Id, normalizedCode, StringComparison.OrdinalIgnoreCase)
            && _chatClient?.IsConnected == true)
        {
            JbsLog.Info(LogCategory, $"Native tournament room already connected: {normalizedCode}");
            return;
        }

        var normalizedName = string.IsNullOrWhiteSpace(roomName) ? normalizedCode : roomName.Trim();
        var room = new RoomEntry(
            normalizedCode,
            normalizedName,
            GetPlayerName(),
            "",
            1,
            DefaultRoomMaxPlayers
        );

        JbsLog.Info(LogCategory, $"Opening native tournament chat room: {room.Name} ({room.Id})");
        BeginJoinRoom(room);
    }

    private async System.Threading.Tasks.Task JoinChatAsync(RoomEntry room, int attemptId)
    {
        _chatClient ??= new TournamentChatClient();
        try
        {
            if (await _chatClient.ConnectAsync(
                    JbsConfig.ServerWsUrl,
                    room.Id,
                    _myName,
                    room.Name,
                    room.LimitPlayers,
                    room.MaxPlayers,
                    room.AutoStartOnFull))
            {
                if (_instance != this) return;
                _pendingRoomOpen = new PendingRoomOpen(room, _chatClient.IsCurrentPlayerHost, attemptId);
                return;
            }

            if (_instance != this) return;
            _pendingJoinFailure = DrainChatClientSystemMessages()
                ?? JbsLocalization.Get("tournament.error.join_failed", JbsLocalization.Get("tournament.error.unknown"));
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, "Chat connect failed", ex);
            if (_instance != this) return;
            _pendingJoinFailure = JbsLocalization.Get("tournament.error.connect_failed", ex.Message);
        }
    }

    private void BuildUi(RectTransform? hostRect)
    {
        if (hostRect == null)
            return;

        _panelObject = new GameObject("JBS_TournamentRoomPanelUiToolkitRoot", typeof(RectTransform));
        _panelObject.transform.SetParent(hostRect, worldPositionStays: false);
        var panelRect = _panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        _panelSettings.sortingOrder = PanelSortingOrder;
        _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
        _panelSettings.match = 1f;
        _panelSettings.clearColor = false;
        _panelSettings.targetDisplay = 0;

        _document = _panelObject.AddComponent<UIDocument>();
        _document.panelSettings = _panelSettings;
        _root = _document.rootVisualElement;
        _root.style.flexGrow = 1f;
        _root.style.position = Position.Absolute;
        _root.style.left = 0f;
        _root.style.right = 0f;
        _root.style.top = 0f;
        _root.style.bottom = 0f;
        _root.style.backgroundColor = Rgba(0f, 0f, 0f, 0f);
        _root.style.display = DisplayStyle.None;
        _root.style.color = BodyText;
        var uiFont = ResolveUiFont();
        if (uiFont != null)
            _root.style.unityFont = uiFont;
        _root.pickingMode = PickingMode.Ignore;

        BuildTree(_root);
        JbsLog.Info(LogCategory, "Built UI Toolkit tournament room panel.");
    }

    private void BuildTree(VisualElement root)
    {
        var shell = new VisualElement();
        _shell = shell;
        shell.pickingMode = PickingMode.Position;
        shell.style.position = Position.Absolute;
        shell.style.width = Length.Percent(PanelViewportScale * 100f);
        shell.style.height = Length.Percent(PanelViewportScale * 100f);
        shell.style.left = Length.Percent((1f - PanelViewportScale) * 50f);
        shell.style.top = Length.Percent((1f - PanelViewportScale) * 50f);
        shell.style.paddingLeft = 28f;
        shell.style.paddingRight = 28f;
        shell.style.paddingTop = 24f;
        shell.style.paddingBottom = 24f;
        shell.style.flexDirection = FlexDirection.Column;
        shell.style.backgroundColor = PanelBackground;
        ApplyBorder(shell, StrongBorder, 2f);
        ApplyRadius(shell, 6f);
        root.Add(shell);

        var header = new VisualElement();
        _header = header;
        header.style.height = 64f;
        header.style.flexDirection = FlexDirection.Row;
        header.style.alignItems = Align.Center;
        header.style.marginBottom = 16f;
        header.style.paddingLeft = 16f;
        header.style.paddingRight = 12f;
        header.style.backgroundColor = HeaderBackground;
        ApplyBorder(header, Rgba(0.78f, 0.58f, 0.28f, 0.42f));
        ApplyRadius(header, 4f);
        header.pickingMode = PickingMode.Position;
        shell.Add(header);
        RegisterPanelDrag(header);

        var titleBlock = new VisualElement();
        titleBlock.style.flexGrow = 1f;
        titleBlock.style.minWidth = 0f;
        header.Add(titleBlock);

        _headerTitle = LabelText(JbsLocalization.Get("tournament.title"), 28, TitleText, FontStyle.Bold);
        titleBlock.Add(_headerTitle);
        _headerSubtitle = LabelText(JbsLocalization.Get("tournament.status.loading"), 13, MutedText);
        _headerSubtitle.text = JbsLocalization.Get("tournament.manual.code_placeholder");
        titleBlock.Add(_headerSubtitle);

        var qqGroupLabel = LabelText(
            JbsLocalization.Get("tournament.chat.qq_group", "1056158746"),
            14,
            Accent,
            FontStyle.Bold
        );
        qqGroupLabel.style.flexShrink = 0f;
        qqGroupLabel.style.marginRight = 16f;
        header.Add(qqGroupLabel);

        var refreshButton = CreateButton(JbsLocalization.Get("tournament.button.refresh"), RefreshRoomList, PrimaryButtonBackground);
        _refreshButton = refreshButton;
        refreshButton.style.width = 168f;
        header.Add(refreshButton);

        var minimizeButton = CreateButton("—", MinimizeToEdge, ButtonBackground);
        minimizeButton.style.width = 68f;
        minimizeButton.style.marginLeft = 8f;
        header.Add(minimizeButton);

        var closeButton = CreateButton("X", Close, DangerButtonBackground);
        closeButton.style.width = 68f;
        closeButton.style.marginLeft = 8f;
        header.Add(closeButton);

        var body = new VisualElement();
        body.style.flexGrow = 1f;
        body.style.minHeight = 0f;
        body.style.flexDirection = FlexDirection.Column;
        body.style.paddingLeft = 14f;
        body.style.paddingRight = 14f;
        body.style.paddingTop = 14f;
        body.style.paddingBottom = 14f;
        body.style.backgroundColor = SectionBackground;
        ApplyBorder(body, Rgba(0.30f, 0.24f, 0.16f, 0.74f));
        ApplyRadius(body, 4f);
        shell.Add(body);

        _roomListView = new VisualElement();
        _roomListView.style.flexGrow = 1f;
        _roomListView.style.minWidth = 0f;
        _roomListView.style.minHeight = 0f;
        _roomListView.style.flexDirection = FlexDirection.Column;
        body.Add(_roomListView);

        BuildRoomListView(_roomListView);

        _chatView = new VisualElement();
        _chatView.style.flexGrow = 1f;
        _chatView.style.minWidth = 0f;
        _chatView.style.minHeight = 0f;
        _chatView.style.flexDirection = FlexDirection.Column;
        _chatView.SetDisplay(false);
        body.Add(_chatView);
        BuildChatView(_chatView);

        BuildEdgeDockButton(root);

        var topDragHandle = new VisualElement();
        topDragHandle.style.position = Position.Absolute;
        topDragHandle.style.left = 0f;
        topDragHandle.style.right = 12f;
        topDragHandle.style.top = 0f;
        topDragHandle.style.height = 22f;
        topDragHandle.style.backgroundColor = Rgba(0.90f, 0.76f, 0.42f, 0.10f);
        topDragHandle.pickingMode = PickingMode.Position;
        shell.Add(topDragHandle);
        RegisterPanelDrag(topDragHandle);

        var rightResizeHandle = new VisualElement();
        rightResizeHandle.style.position = Position.Absolute;
        rightResizeHandle.style.width = 12f;
        rightResizeHandle.style.right = 0f;
        rightResizeHandle.style.top = 0f;
        rightResizeHandle.style.bottom = ResizeHandleSize;
        rightResizeHandle.style.backgroundColor = Rgba(0.90f, 0.76f, 0.42f, 0.08f);
        rightResizeHandle.pickingMode = PickingMode.Position;
        ApplyResizeCursor(rightResizeHandle, ref _horizontalResizeCursor, Vector2.right, "JBS_HorizontalResizeCursor");
        shell.Add(rightResizeHandle);
        RegisterPanelResize(rightResizeHandle, resizeWidth: true, resizeHeight: false);

        var bottomResizeHandle = new VisualElement();
        bottomResizeHandle.style.position = Position.Absolute;
        bottomResizeHandle.style.height = 12f;
        bottomResizeHandle.style.left = 0f;
        bottomResizeHandle.style.right = ResizeHandleSize;
        bottomResizeHandle.style.bottom = 0f;
        bottomResizeHandle.style.backgroundColor = Rgba(0.90f, 0.76f, 0.42f, 0.08f);
        bottomResizeHandle.pickingMode = PickingMode.Position;
        ApplyResizeCursor(bottomResizeHandle, ref _verticalResizeCursor, Vector2.up, "JBS_VerticalResizeCursor");
        shell.Add(bottomResizeHandle);
        RegisterPanelResize(bottomResizeHandle, resizeWidth: false, resizeHeight: true);

        var cornerResizeHandle = new VisualElement();
        cornerResizeHandle.style.position = Position.Absolute;
        cornerResizeHandle.style.width = ResizeHandleSize;
        cornerResizeHandle.style.height = ResizeHandleSize;
        cornerResizeHandle.style.right = 0f;
        cornerResizeHandle.style.bottom = 0f;
        cornerResizeHandle.style.backgroundColor = Rgba(0.90f, 0.76f, 0.42f, 0.28f);
        cornerResizeHandle.pickingMode = PickingMode.Position;
        ApplyResizeCursor(
            cornerResizeHandle,
            ref _diagonalResizeCursor,
            new Vector2(1f, -1f).normalized,
            "JBS_DiagonalResizeCursor"
        );
        shell.Add(cornerResizeHandle);
        AddResizeGripLines(cornerResizeHandle);
        RegisterPanelResize(cornerResizeHandle, resizeWidth: true, resizeHeight: true);

        BuildCreateRoomOverlay(shell);

        root.RegisterCallback<GeometryChangedEvent>(evt =>
        {
            CacheRootSize(evt.newRect.width, evt.newRect.height);
            EnsurePanelBounds();
        });
    }

    private static void AddResizeGripLines(VisualElement handle)
    {
        for (var i = 0; i < 3; i++)
        {
            var line = new VisualElement();
            line.style.position = Position.Absolute;
            line.style.width = 16f + i * 5f;
            line.style.height = 2f;
            line.style.right = 5f;
            line.style.bottom = 7f + i * 7f;
            line.style.backgroundColor = Rgba(0.98f, 0.88f, 0.58f, 0.82f);
            line.style.rotate = new Rotate(new Angle(135f));
            line.pickingMode = PickingMode.Ignore;
            handle.Add(line);
        }
    }

    private static void ApplyResizeCursor(
        VisualElement handle,
        ref Texture2D? cursorTexture,
        Vector2 direction,
        string textureName
    )
    {
        cursorTexture ??= CreateResizeCursorTexture(direction, textureName);
        handle.style.cursor = new StyleCursor(new UnityEngine.UIElements.Cursor
        {
            texture = cursorTexture,
            hotspot = new Vector2(16f, 16f)
        });
    }

    private static Texture2D CreateResizeCursorTexture(Vector2 direction, string textureName)
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
        {
            name = textureName,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        var perpendicular = new Vector2(-direction.y, direction.x);
        var start = center - direction * 10f;
        var end = center + direction * 10f;
        var arrowInset = direction * 5f;
        var arrowSide = perpendicular * 4f;

        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var point = new Vector2(x, y);
            var distance = Mathf.Min(
                DistanceToSegment(point, start, end),
                DistanceToSegment(point, end, center + arrowInset + arrowSide),
                DistanceToSegment(point, end, center + arrowInset - arrowSide),
                DistanceToSegment(point, start, center - arrowInset + arrowSide),
                DistanceToSegment(point, start, center - arrowInset - arrowSide)
            );
            pixels[y * size + x] = distance <= 1.1f
                ? new Color32(245, 245, 245, 255)
                : distance <= 2.2f
                    ? new Color32(25, 25, 25, 255)
                    : new Color32(0, 0, 0, 0);
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        var segment = end - start;
        var lengthSquared = segment.sqrMagnitude;
        if (lengthSquared <= Mathf.Epsilon)
            return Vector2.Distance(point, start);
        var t = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
        return Vector2.Distance(point, start + segment * t);
    }

    private static void DestroyResizeCursors()
    {
        if (_horizontalResizeCursor != null)
            Destroy(_horizontalResizeCursor);
        if (_verticalResizeCursor != null)
            Destroy(_verticalResizeCursor);
        if (_diagonalResizeCursor != null)
            Destroy(_diagonalResizeCursor);
        _horizontalResizeCursor = null;
        _verticalResizeCursor = null;
        _diagonalResizeCursor = null;
    }

    private void BuildEdgeDockButton(VisualElement root)
    {
        _edgeDockButton = CreateButton("聊天", RestoreFromEdgeDock, PrimaryButtonBackground);
        _edgeDockButton.style.position = Position.Absolute;
        _edgeDockButton.style.width = EdgeDockButtonWidth;
        _edgeDockButton.style.height = EdgeDockButtonHeight;
        _edgeDockButton.style.right = 0f;
        _edgeDockButton.style.top = 240f;
        _edgeDockButton.style.borderTopRightRadius = 0f;
        _edgeDockButton.style.borderBottomRightRadius = 0f;
        _edgeDockButton.SetDisplay(false);
        root.Add(_edgeDockButton);
    }

    private void BuildRoomListView(VisualElement parent)
    {
        var tools = new VisualElement();
        tools.style.flexDirection = FlexDirection.Column;
        tools.style.marginBottom = 12f;
        parent.Add(tools);

        _searchInput = CreateTextField(JbsLocalization.Get("tournament.search.placeholder"));
        _searchInput.RegisterValueChangedCallback(evt => OnSearchChanged(evt.newValue));
        tools.Add(_searchInput);

        var joinTools = new VisualElement();
        _joinTools = joinTools;
        joinTools.style.flexDirection = FlexDirection.Row;
        joinTools.style.flexWrap = Wrap.Wrap;
        joinTools.style.alignItems = Align.Center;
        joinTools.style.marginTop = 10f;
        tools.Add(joinTools);

        _manualRoomCodeInput = CreateTextField(JbsLocalization.Get("tournament.manual.code_placeholder"));
        _manualRoomCodeInput.style.flexGrow = 1f;
        _manualRoomCodeInput.style.flexShrink = 1f;
        _manualRoomCodeInput.style.minWidth = 220f;
        _manualRoomCodeInput.maxLength = 6;
        _manualRoomCodeInput.RegisterValueChangedCallback(evt =>
        {
            if (_manualRoomCodeInput == null)
                return;
            var normalized = NormalizeRoomCode(evt.newValue);
            if (!string.Equals(evt.newValue, normalized, StringComparison.Ordinal))
                _manualRoomCodeInput.SetValueWithoutNotify(normalized);
        });
        joinTools.Add(_manualRoomCodeInput);

        var manualJoin = CreateButton(JbsLocalization.Get("tournament.button.join_by_code"), OnManualJoinRoom, PrimaryButtonBackground);
        _manualJoinButton = manualJoin;
        manualJoin.style.width = 180f;
        manualJoin.style.marginLeft = 10f;
        joinTools.Add(manualJoin);

        var create = CreateButton(JbsLocalization.Get("tournament.button.create_room"), OnCreateRoomClicked, GoodButtonBackground);
        _createRoomButton = create;
        create.style.width = 190f;
        create.style.marginLeft = 10f;
        joinTools.Add(create);

        var statusFrame = new VisualElement();
        statusFrame.style.minHeight = 44f;
        statusFrame.style.marginBottom = 12f;
        statusFrame.style.paddingLeft = 12f;
        statusFrame.style.paddingRight = 12f;
        statusFrame.style.justifyContent = Justify.Center;
        statusFrame.style.backgroundColor = StatusBackground;
        ApplyBorder(statusFrame, Rgba(0.70f, 0.52f, 0.25f, 0.46f));
        ApplyRadius(statusFrame, 4f);
        parent.Add(statusFrame);
        _statusText = LabelText(JbsLocalization.Get("tournament.status.loading"), 14, BodyText);
        statusFrame.Add(_statusText);

        _roomListColumn = new VisualElement();
        _roomListColumn.style.flexGrow = 1f;
        _roomListColumn.style.minHeight = 0f;
        _roomListColumn.style.backgroundColor = FrameBackground;
        ApplyBorder(_roomListColumn, Border, 2f);
        ApplyRadius(_roomListColumn, 4f);
        parent.Add(_roomListColumn);

        _roomListScroll = new ScrollView(ScrollViewMode.Vertical);
        _roomListScroll.style.flexGrow = 1f;
        _roomListScroll.style.minHeight = 0f;
        _roomListScroll.mouseWheelScrollSize = 120f;
        _roomListScroll.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
        _roomListScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        _roomListScroll.horizontalScroller.RemoveFromHierarchy();
        _roomListScroll.verticalScroller.style.width = 18f;
        _roomListScroll.verticalScroller.style.backgroundColor = InputBackground;
        _roomListScroll.contentContainer.style.minWidth = 0f;
        _roomListColumn.Add(_roomListScroll);

        _roomListContainer = new VisualElement();
        _roomListContainer.style.flexGrow = 1f;
        _roomListContainer.style.flexShrink = 1f;
        _roomListContainer.style.minWidth = 0f;
        _roomListContainer.style.paddingLeft = 8f;
        _roomListContainer.style.paddingRight = 8f;
        _roomListContainer.style.paddingTop = 8f;
        _roomListContainer.style.paddingBottom = 8f;
        _roomListScroll.Add(_roomListContainer);

        _emptyLabel = LabelText(JbsLocalization.Get("tournament.room.empty"), 16, MutedText);
        _emptyLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        _emptyLabel.style.paddingTop = 120f;
        _emptyLabel.SetDisplay(false);
        _roomListContainer.Add(_emptyLabel);

        var footer = new VisualElement();
        _roomListFooter = footer;
        footer.style.minHeight = ButtonHeight;
        footer.style.flexDirection = FlexDirection.Row;
        footer.style.alignItems = Align.Center;
        footer.style.justifyContent = Justify.FlexEnd;
        footer.style.marginTop = 10f;
        parent.Add(footer);

        _joinSelectedButton = CreateButton(JbsLocalization.Get("tournament.button.join_inline"), OnJoinRoomClicked, PrimaryButtonBackground);
        _joinSelectedButton.style.width = 180f;
        footer.Add(_joinSelectedButton);

        _chatToggleButton = CreateButton(JbsLocalization.Get("tournament.button.open_chat"), OnToggleChatClicked, ButtonBackground);
        _chatToggleButton.style.width = 180f;
        _chatToggleButton.style.marginLeft = 10f;
        footer.Add(_chatToggleButton);
    }

    private void BuildChatView(VisualElement parent)
    {
        parent.style.backgroundColor = SectionBackground;
        parent.style.paddingLeft = 14f;
        parent.style.paddingRight = 14f;
        parent.style.paddingTop = 14f;
        parent.style.paddingBottom = 14f;
        ApplyBorder(parent, Border, 2f);
        ApplyRadius(parent, 4f);

        var chatHeader = new VisualElement();
        _chatHeader = chatHeader;
        chatHeader.style.flexDirection = FlexDirection.Row;
        chatHeader.style.alignItems = Align.Center;
        chatHeader.style.marginBottom = 12f;
        chatHeader.pickingMode = PickingMode.Position;
        parent.Add(chatHeader);
        RegisterPanelDrag(chatHeader);

        _chatRoomLabel = LabelText("", 17, BodyText, FontStyle.Bold);
        _chatRoomLabel.style.flexGrow = 1f;
        _chatRoomLabel.style.minWidth = 0f;
        _chatRoomLabel.style.whiteSpace = WhiteSpace.Normal;
        chatHeader.Add(_chatRoomLabel);

        _copyRoomIdButton = CreateButton(JbsLocalization.Get("tournament.button.copy_id"), OnCopyRoomId, ButtonBackground);
        _copyRoomIdButton.style.width = 150f;
        chatHeader.Add(_copyRoomIdButton);

        _renameRoomButton = CreateButton(JbsLocalization.Get("tournament.button.rename_room"), OnRenameRoom, ButtonBackground);
        _renameRoomButton.style.width = 150f;
        _renameRoomButton.style.marginLeft = 8f;
        chatHeader.Add(_renameRoomButton);

        _resetPanelPositionButton = CreateButton(
            JbsLocalization.Get("tournament.button.reset_position"),
            ResetPanelPosition,
            ButtonBackground
        );
        _resetPanelPositionButton.style.width = 150f;
        _resetPanelPositionButton.style.marginLeft = 8f;
        chatHeader.Add(_resetPanelPositionButton);

        var leaveHeaderButton = CreateButton(JbsLocalization.Get("tournament.button.leave_room"), OnLeaveRoom, DangerButtonBackground);
        _leaveHeaderButton = leaveHeaderButton;
        leaveHeaderButton.style.width = 170f;
        leaveHeaderButton.style.marginLeft = 8f;
        chatHeader.Add(leaveHeaderButton);

        _disbandRoomButton = CreateButton(JbsLocalization.Get("tournament.button.disband_room"), OnDisbandRoom, DangerButtonBackground);
        _disbandRoomButton.style.width = 150f;
        _disbandRoomButton.style.marginLeft = 8f;
        chatHeader.Add(_disbandRoomButton);

        _voiceLinkRow = new VisualElement();
        _voiceLinkRow.style.flexDirection = FlexDirection.Row;
        _voiceLinkRow.style.alignItems = Align.Center;
        _voiceLinkRow.style.marginBottom = 12f;
        parent.Add(_voiceLinkRow);

        var voiceLinkLabel = LabelText(JbsLocalization.Get("tournament.chat.voice_link"), 14, MutedText, FontStyle.Bold);
        voiceLinkLabel.style.flexShrink = 0f;
        _voiceLinkRow.Add(voiceLinkLabel);

        _voiceLinkButton = CreateButton("", OnOpenVoiceLink, Color.clear);
        _voiceLinkButton.style.flexGrow = 1f;
        _voiceLinkButton.style.flexShrink = 1f;
        _voiceLinkButton.style.minWidth = 0f;
        _voiceLinkButton.style.height = 36f;
        _voiceLinkButton.style.unityTextAlign = TextAnchor.MiddleCenter;
        _voiceLinkButton.style.color = Accent;
        _voiceLinkButton.style.borderLeftWidth = 0f;
        _voiceLinkButton.style.borderRightWidth = 0f;
        _voiceLinkButton.style.borderTopWidth = 0f;
        _voiceLinkButton.style.borderBottomWidth = 0f;
        _voiceLinkButton.enableRichText = true;
        _voiceLinkButton.RegisterCallback<AttachToPanelEvent>(_ =>
        {
            StyleVoiceLinkButton(_voiceLinkButton);
            _voiceLinkButton.schedule.Execute(() => StyleVoiceLinkButton(_voiceLinkButton)).StartingIn(0);
        });
        _voiceLinkRow.Add(_voiceLinkButton);

        _editVoiceLinkButton = CreateButton(JbsLocalization.Get("tournament.button.edit_voice_link"), OnEditVoiceLink, ButtonBackground);
        _editVoiceLinkButton.style.width = 150f;
        _editVoiceLinkButton.style.marginLeft = 8f;
        _voiceLinkRow.Add(_editVoiceLinkButton);

        _voiceLinkEditorRow = new VisualElement();
        _voiceLinkEditorRow.style.flexDirection = FlexDirection.Row;
        _voiceLinkEditorRow.style.alignItems = Align.Center;
        _voiceLinkEditorRow.style.marginBottom = 12f;
        _voiceLinkEditorRow.SetDisplay(false);
        parent.Add(_voiceLinkEditorRow);

        _voiceLinkInput = CreateTextField(JbsLocalization.Get("tournament.dialog.voice_link_placeholder"));
        _voiceLinkInput.style.flexGrow = 1f;
        _voiceLinkInput.style.flexShrink = 1f;
        _voiceLinkInput.style.minWidth = 0f;
        _voiceLinkInput.maxLength = MaxVoiceLinkLength;
        EnableFocusClearedHint(
            _voiceLinkInput,
            JbsLocalization.Get("tournament.dialog.voice_link_placeholder")
        );
        _voiceLinkInput.RegisterCallback<KeyDownEvent>(evt =>
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                OnSaveVoiceLink();
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.Escape)
            {
                HideVoiceLinkEditor();
                evt.StopPropagation();
            }
        });
        _voiceLinkEditorRow.Add(_voiceLinkInput);

        _saveVoiceLinkButton = CreateButton(JbsLocalization.Get("tournament.button.save_voice_link"), OnSaveVoiceLink, GoodButtonBackground);
        _saveVoiceLinkButton.style.width = 132f;
        _saveVoiceLinkButton.style.marginLeft = 8f;
        _voiceLinkEditorRow.Add(_saveVoiceLinkButton);

        _cancelVoiceLinkButton = CreateButton(JbsLocalization.Get("tournament.button.cancel"), HideVoiceLinkEditor, DangerButtonBackground);
        _cancelVoiceLinkButton.style.width = 110f;
        _cancelVoiceLinkButton.style.marginLeft = 8f;
        _voiceLinkEditorRow.Add(_cancelVoiceLinkButton);

        _renameRoomRow = new VisualElement();
        _renameRoomRow.style.flexDirection = FlexDirection.Row;
        _renameRoomRow.style.alignItems = Align.Center;
        _renameRoomRow.style.marginBottom = 12f;
        _renameRoomRow.SetDisplay(false);
        parent.Add(_renameRoomRow);

        _renameRoomInput = CreateTextField(JbsLocalization.Get("tournament.dialog.rename_room_placeholder"));
        _renameRoomInput.style.flexGrow = 1f;
        _renameRoomInput.style.flexShrink = 1f;
        _renameRoomInput.style.minWidth = 0f;
        _renameRoomInput.maxLength = MaxRoomNameLength;
        EnableFocusClearedHint(
            _renameRoomInput,
            JbsLocalization.Get("tournament.dialog.rename_room_placeholder")
        );
        _renameRoomInput.RegisterCallback<KeyDownEvent>(evt =>
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                OnSaveRoomName();
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.Escape)
            {
                HideRenameRoomEditor();
                evt.StopPropagation();
            }
        });
        _renameRoomRow.Add(_renameRoomInput);

        _saveRoomNameButton = CreateButton(JbsLocalization.Get("tournament.button.save_room_name"), OnSaveRoomName, GoodButtonBackground);
        _saveRoomNameButton.style.width = 132f;
        _saveRoomNameButton.style.marginLeft = 8f;
        _renameRoomRow.Add(_saveRoomNameButton);

        _cancelRoomNameButton = CreateButton(JbsLocalization.Get("tournament.button.cancel"), HideRenameRoomEditor, DangerButtonBackground);
        _cancelRoomNameButton.style.width = 110f;
        _cancelRoomNameButton.style.marginLeft = 8f;
        _renameRoomRow.Add(_cancelRoomNameButton);

        var chatBody = new VisualElement();
        _chatBody = chatBody;
        chatBody.style.flexGrow = 1f;
        chatBody.style.minHeight = 0f;
        chatBody.style.flexDirection = FlexDirection.Row;
        parent.Add(chatBody);

        var messagesFrame = new VisualElement();
        messagesFrame.style.flexGrow = 1f;
        messagesFrame.style.minWidth = 0f;
        messagesFrame.style.minHeight = 0f;
        messagesFrame.style.backgroundColor = FrameBackground;
        ApplyBorder(messagesFrame, Border, 2f);
        ApplyRadius(messagesFrame, 4f);
        chatBody.Add(messagesFrame);

        _chatScrollView = new ScrollView(ScrollViewMode.Vertical);
        _chatScrollView.style.flexGrow = 1f;
        _chatScrollView.style.minHeight = 0f;
        _chatScrollView.mouseWheelScrollSize = 80f;
        _chatScrollView.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
        _chatScrollView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        _chatScrollView.verticalScroller.style.width = 18f;
        _chatScrollView.verticalScroller.style.backgroundColor = InputBackground;
        _chatScrollView.contentContainer.style.minWidth = 0f;
        messagesFrame.Add(_chatScrollView);

        _chatMsgContainer = new VisualElement();
        _chatMsgContainer.style.flexGrow = 1f;
        _chatMsgContainer.style.flexShrink = 1f;
        _chatMsgContainer.style.minWidth = 0f;
        _chatMsgContainer.style.paddingLeft = 10f;
        _chatMsgContainer.style.paddingRight = 10f;
        _chatMsgContainer.style.paddingTop = 10f;
        _chatMsgContainer.style.paddingBottom = 10f;
        _chatScrollView.Add(_chatMsgContainer);

        var playerFrame = new VisualElement();
        _playerFrame = playerFrame;
        playerFrame.style.width = 200f;
        playerFrame.style.flexShrink = 0f;
        playerFrame.style.minHeight = 0f;
        playerFrame.style.marginLeft = 12f;
        playerFrame.style.backgroundColor = FrameBackground;
        ApplyBorder(playerFrame, Border, 2f);
        ApplyRadius(playerFrame, 4f);
        chatBody.Add(playerFrame);

        _playerCountLabel = LabelText(JbsLocalization.Get("tournament.chat.player_count", 0), 13, WarmAccent, FontStyle.Bold);
        _playerCountLabel.style.paddingLeft = 10f;
        _playerCountLabel.style.paddingTop = 10f;
        _playerCountLabel.style.paddingBottom = 8f;
        playerFrame.Add(_playerCountLabel);

        _playerListContainer = new VisualElement();
        _playerListContainer.style.paddingLeft = 10f;
        _playerListContainer.style.paddingRight = 10f;
        _playerListContainer.style.paddingBottom = 10f;
        playerFrame.Add(_playerListContainer);

        var inputRow = new VisualElement();
        _chatInputRow = inputRow;
        inputRow.style.minHeight = ButtonHeight;
        inputRow.style.flexDirection = FlexDirection.Row;
        inputRow.style.alignItems = Align.Center;
        inputRow.style.marginTop = 12f;
        parent.Add(inputRow);

        _chatInput = CreateTextField(JbsLocalization.Get("tournament.chat.input_placeholder"));
        _chatInput.style.flexGrow = 1f;
        _chatInput.maxLength = MaxChatMessageLength;
        _chatInput.RegisterCallback<KeyUpEvent>(evt =>
        {
            if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter)
                return;
            OnChatSend();
            evt.StopPropagation();
        });
        inputRow.Add(_chatInput);

        var send = CreateButton(JbsLocalization.Get("tournament.button.send"), OnChatSend, PrimaryButtonBackground);
        _sendButton = send;
        send.style.width = 142f;
        send.style.marginLeft = 10f;
        inputRow.Add(send);

        var leave = CreateButton(JbsLocalization.Get("tournament.button.leave_room"), OnLeaveRoom, DangerButtonBackground);
        _leaveChatButton = leave;
        leave.style.width = 142f;
        leave.style.marginLeft = 10f;
        inputRow.Add(leave);
    }

    private void BuildCreateRoomOverlay(VisualElement root)
    {
        _createRoomOverlay = new VisualElement();
        _createRoomOverlay.style.position = Position.Absolute;
        _createRoomOverlay.style.left = 0f;
        _createRoomOverlay.style.right = 0f;
        _createRoomOverlay.style.top = 0f;
        _createRoomOverlay.style.bottom = 0f;
        _createRoomOverlay.style.alignItems = Align.Center;
        _createRoomOverlay.style.justifyContent = Justify.Center;
        _createRoomOverlay.style.backgroundColor = Rgba(0f, 0f, 0f, 0.58f);
        _createRoomOverlay.pickingMode = PickingMode.Position;
        _createRoomOverlay.SetDisplay(false);
        root.Add(_createRoomOverlay);

        var dialog = new VisualElement();
        _createRoomDialog = dialog;
        dialog.pickingMode = PickingMode.Position;
        dialog.style.width = CreateDialogMaxWidth;
        dialog.style.paddingLeft = 24f;
        dialog.style.paddingRight = 24f;
        dialog.style.paddingTop = 22f;
        dialog.style.paddingBottom = 22f;
        dialog.style.backgroundColor = SectionBackground;
        ApplyBorder(dialog, Border);
        _createRoomOverlay.Add(dialog);

        dialog.Add(LabelText(JbsLocalization.Get("tournament.button.create_room"), 24, TitleText, FontStyle.Bold));

        _roomNameInput = CreateTextField(JbsLocalization.Get("tournament.dialog.room_name_placeholder"));
        _roomNameInput.style.marginTop = 18f;
        _roomNameInput.maxLength = MaxRoomNameLength;
        EnableFocusClearedHint(
            _roomNameInput,
            JbsLocalization.Get("tournament.dialog.room_name_placeholder")
        );
        dialog.Add(_roomNameInput);

        _roomCodeInput = CreateTextField(JbsLocalization.Get("tournament.dialog.room_code_placeholder"));
        _roomCodeInput.style.marginTop = 10f;
        _roomCodeInput.maxLength = 6;
        _roomCodeInput.SetDisplay(false);
        _roomCodeInput.RegisterValueChangedCallback(evt =>
        {
            if (_roomCodeInput == null)
                return;
            var normalized = NormalizeRoomCode(evt.newValue);
            if (!string.Equals(evt.newValue, normalized, StringComparison.Ordinal))
                _roomCodeInput.SetValueWithoutNotify(normalized);
        });
        dialog.Add(_roomCodeInput);

        _createDialogStatus = LabelText("", 13, WarmAccent, FontStyle.Bold);
        _createDialogStatus.style.marginTop = 8f;
        _createDialogStatus.style.whiteSpace = WhiteSpace.Normal;
        _createDialogStatus.SetDisplay(false);
        dialog.Add(_createDialogStatus);

        var options = new VisualElement();
        _createRoomOptions = options;
        options.style.flexDirection = FlexDirection.Row;
        options.style.marginTop = 10f;
        dialog.Add(options);

        _limitPlayersButton = CreateButton("", ToggleCreateLimitPlayers, ButtonBackground);
        _limitPlayersButton.style.flexGrow = 1f;
        options.Add(_limitPlayersButton);

        _autoStartButton = CreateButton("", ToggleCreateAutoStartOnFull, ButtonBackground);
        _autoStartButton.style.flexGrow = 1f;
        _autoStartButton.style.marginLeft = 10f;
        options.Add(_autoStartButton);

        _maxPlayersInput = CreateTextField(JbsLocalization.Get("tournament.dialog.max_players_placeholder"));
        _maxPlayersInput.style.marginTop = 10f;
        _maxPlayersInput.maxLength = 2;
        dialog.Add(_maxPlayersInput);

        var buttons = new VisualElement();
        _createRoomButtons = buttons;
        buttons.style.minHeight = ButtonHeight;
        buttons.style.flexDirection = FlexDirection.Row;
        buttons.style.marginTop = 18f;
        dialog.Add(buttons);

        var confirm = CreateButton(JbsLocalization.Get("tournament.button.confirm_create"), OnConfirmCreateRoom, GoodButtonBackground);
        confirm.style.flexGrow = 1f;
        buttons.Add(confirm);

        var cancel = CreateButton(JbsLocalization.Get("tournament.button.cancel"), OnCancelCreateRoom, DangerButtonBackground);
        cancel.style.flexGrow = 1f;
        cancel.style.marginLeft = 10f;
        buttons.Add(cancel);
    }

    private void RebuildPlayerList()
    {
        if (_playerListContainer == null)
            return;

        // Add labels until we have enough for all players.
        while (_playerLabels.Count < _players.Count)
        {
            var label = LabelText(string.Empty, 13, BodyText);
            label.style.marginBottom = 7f;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            _playerListContainer.Add(label);
            _playerLabels.Add(label);
        }

        // Remove excess labels from the end.
        while (_playerLabels.Count > _players.Count)
        {
            var last = _playerLabels[_playerLabels.Count - 1];
            _playerListContainer.Remove(last);
            _playerLabels.RemoveAt(_playerLabels.Count - 1);
        }

        // Update text and style in-place — no allocation, no DOM rebuild.
        for (var i = 0; i < _players.Count; i++)
        {
            var player = _players[i];
            var isSelf = player.Name == _myName;
            var label = _playerLabels[i];
            label.text = isSelf ? JbsLocalization.Get("tournament.chat.player_self", player.Name) : player.Name;
            label.style.color = isSelf ? TitleText : BodyText;
            label.style.unityFontStyleAndWeight = i == 0 ? FontStyle.Bold : FontStyle.Normal;
        }

        if (_playerCountLabel != null)
            _playerCountLabel.text = JbsLocalization.Get("tournament.chat.player_count", GetDisplayedPlayerCount());
    }

    private void AddOrUpdatePlayer(string? userId, string name)
    {
        var key = PlayerEntry.MakeKey(userId, name);
        for (var i = 0; i < _players.Count; i++)
        {
            if (_players[i].Key == key)
            {
                _players[i] = new PlayerEntry(key, userId, name);
                RebuildPlayerList();
                return;
            }
        }

        if (!string.IsNullOrEmpty(userId))
            _players.RemoveAll(p => p.UserId == null && p.Name == name);

        _players.Add(new PlayerEntry(key, userId, name));
        _currentPlayerCount = _players.Count;
        RebuildPlayerList();
    }

    private void ReplacePlayers(IReadOnlyList<ChatPlayer> players)
    {
        if (players.Count == 0)
            return;

        _players.Clear();
        foreach (var player in players)
        {
            if (string.IsNullOrWhiteSpace(player.Name))
                continue;

            var key = PlayerEntry.MakeKey(player.UserId, player.Name);
            if (_players.Exists(p => p.Key == key))
                continue;

            _players.Add(new PlayerEntry(key, player.UserId, player.Name));
        }
        _currentPlayerCount = _players.Count;
        RebuildPlayerList();
    }

    private void RemovePlayer(string? userId, string name)
    {
        var key = PlayerEntry.MakeKey(userId, name);
        var removed = _players.RemoveAll(p => p.Key == key) > 0;
        if (!removed)
            removed = _players.RemoveAll(p => p.Name == name) > 0;

        if (removed)
        {
            _currentPlayerCount = _players.Count;
            RebuildPlayerList();
        }
    }

    private int GetDisplayedPlayerCount() =>
        _players.Count > 0 ? _players.Count : Math.Max(_currentPlayerCount, 0);

    private void UpdatePlayerCountFromMessage(ChatMessage msg)
    {
        if (msg.PlayerCount >= 0)
            _currentPlayerCount = msg.PlayerCount;
        if (msg.MaxPlayers > 0)
            _currentMaxPlayers = msg.MaxPlayers;

        RefreshChatRoomHeader();
        if (_playerCountLabel != null)
            _playerCountLabel.text = JbsLocalization.Get("tournament.chat.player_count", GetDisplayedPlayerCount());

    }

    private void RefreshChatRoomHeader()
    {
        if (_chatRoomLabel == null || _currentRoom == null)
            return;

        var count = GetDisplayedPlayerCount();
        var max = _currentMaxPlayers > 0 ? _currentMaxPlayers : _currentRoom.MaxPlayers;
        _chatRoomLabel.text = JbsLocalization.Get("tournament.chat.room_info", _currentRoom.Name, count, max)
            + "\n"
            + JbsLocalization.Get("tournament.chat.room_code", _currentRoom.Id);
        RefreshVoiceLink();
    }

    private void RefreshVoiceLink()
    {
        if (_voiceLinkButton == null)
            return;

        var voiceLink = _currentRoom?.VoiceLink ?? string.Empty;
        var hasLink = IsSafeVoiceLink(voiceLink);
        _voiceLinkButton.text = hasLink
            ? $"<u>{voiceLink.Replace("<", "&lt;").Replace(">", "&gt;")}</u>"
            : JbsLocalization.Get("tournament.chat.voice_link_empty");
        _voiceLinkButton.SetEnabled(hasLink);
    }

    private void RefreshHostControls()
    {
        _disbandRoomButton?.SetDisplay(_currentPlayerIsHost);
        _renameRoomButton?.SetDisplay(_currentPlayerIsHost);
        _editVoiceLinkButton?.SetDisplay(_currentPlayerIsHost);
        if (!_currentPlayerIsHost)
        {
            HideRenameRoomEditor();
            HideVoiceLinkEditor();
        }
    }

    private void HandleIncomingMessage(ChatMessage msg)
    {
        if (msg.IsRoomDisbanded)
        {
            AppendChatMessage(msg);
            OnRoomDisbandedByHost();
            return;
        }

        if (!string.IsNullOrWhiteSpace(msg.RoomName))
            ApplyRoomName(msg.RoomName!, msg.RoomCode);
        if (msg.VoiceLink != null)
            ApplyVoiceLink(msg.VoiceLink, msg.RoomCode);
        if (msg.IsRoomRenamed)
        {
            AppendChatMessage(msg);
            return;
        }
        if (msg.IsVoiceLinkUpdated)
        {
            AppendChatMessage(msg);
            return;
        }

        if (msg.IsSystem && msg.EventPlayerName != null)
        {
            if (msg.Players.Count > 0)
                ReplacePlayers(msg.Players);
            else if (msg.IsJoinEvent)
                AddOrUpdatePlayer(msg.EventPlayerId, msg.EventPlayerName);
            else
                RemovePlayer(msg.EventPlayerId, msg.EventPlayerName);
        }
        UpdatePlayerCountFromMessage(msg);
        AppendChatMessage(msg);
    }

    private void AppendChatMessage(ChatMessage msg)
    {
        if (_chatMsgContainer == null)
            return;

        if (_chatLabels.Count >= MaxChatMessages)
        {
            var oldest = _chatLabels[0];
            _chatLabels.RemoveAt(0);
            oldest.RemoveFromHierarchy();
        }

        Color color;
        string text;
        FontStyle style;
        if (msg.IsSystem)
        {
            color = MutedText;
            text = JbsLocalization.Get("tournament.chat.system_prefix", msg.Text);
            style = FontStyle.Italic;
        }
        else if (msg.From == _myName)
        {
            color = TitleText;
            text = $"{_myName}: {msg.Text}";
            style = FontStyle.Normal;
        }
        else
        {
            color = BodyText;
            text = $"{msg.From}: {msg.Text}";
            style = FontStyle.Normal;
        }

        var label = LabelText(text, 14, color, style);
        label.style.flexShrink = 1f;
        label.style.minWidth = 0f;
        label.style.marginBottom = 8f;
        label.style.whiteSpace = WhiteSpace.Normal;
        _chatMsgContainer.Add(label);
        _chatLabels.Add(label);
        _chatScrollView?.ScrollTo(label);
    }

    private void ClearChatMessages()
    {
        foreach (var label in _chatLabels)
            label.RemoveFromHierarchy();
        _chatLabels.Clear();
        _chatMsgContainer?.Clear();
    }

    private void RefreshRoomList()
    {
        if (_roomListFetchInFlight)
            return;

        _roomListFetchInFlight = true;
        _nextRoomListAutoRefreshTime = Time.unscaledTime + RoomListAutoRefreshInterval;
        _selectedRow = null;
        SetStatus(JbsLocalization.Get("tournament.status.loading"));
        _ = FetchRoomsAsync();
    }

    private async System.Threading.Tasks.Task FetchRoomsAsync()
    {
        var httpBase = JbsConfig.ServerWsUrl.TrimEnd('/')
            .Replace("wss://", "https://")
            .Replace("ws://", "http://");
        try
        {
            using var response = await _sharedHttp.GetAsync($"{httpBase}/rooms", _cts.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (_instance != this) return;
            var rooms = ParseRoomsJson(json);
            JbsLog.Info(LogCategory, $"Fetched {rooms.Count} rooms from server");
            _pendingRooms = rooms;
            _pendingRoomRefresh = true;
        }
        catch (Exception ex)
        {
            JbsLog.Warn(LogCategory, $"Failed to fetch rooms: {ex.Message}");
            if (_instance != this) return;
            _pendingRooms = new List<RoomEntry>();
            _pendingRoomRefresh = true;
        }
        finally
        {
            _roomListFetchInFlight = false;
        }
    }

    private static List<RoomEntry> ParseRoomsJson(string json)
    {
        var rooms = new List<RoomEntry>();
        if (!TryGetRoomArray(json, out var roomArray))
            return rooms;

        foreach (var item in roomArray)
        {
            if (item is not Dictionary<string, object?> obj)
                continue;

            var code = JbsJson.String(obj, "code") ?? "";
            var name = JbsJson.String(obj, "name") ?? code;
            var host = JbsJson.String(obj, "hostName") ?? JbsJson.String(obj, "host") ?? "";
            var hostUserId = JbsJson.String(obj, "hostUserId")
                ?? JbsJson.String(obj, "hostUserID")
                ?? JbsJson.String(obj, "hostId")
                ?? "";
            var voiceLink = JbsJson.String(obj, "voiceLink") ?? "";
            var count = JbsJson.Int(obj, "playerCount", JbsJson.Int(obj, "count"));
            var max = JbsJson.Int(obj, "maxPlayers", JbsJson.Int(obj, "max"));
            var limitPlayers = JbsJson.Bool(obj, "limitPlayers");
            var autoStartOnFull = JbsJson.Bool(obj, "autoStartOnFull");
            if (max <= 0)
                max = DefaultRoomMaxPlayers;
            if (!string.IsNullOrEmpty(code))
                rooms.Add(new RoomEntry(code, name, host, hostUserId, count, max, limitPlayers, autoStartOnFull, voiceLink));
        }

        return rooms;
    }

    private static bool TryGetRoomArray(string json, out List<object?> rooms)
    {
        if (JbsJson.TryParseArray(json, out rooms))
            return true;

        if (JbsJson.TryParseObject(json, out var obj)
            && obj.TryGetValue("rooms", out var roomsValue)
            && roomsValue is List<object?> parsedRooms)
        {
            rooms = parsedRooms;
            return true;
        }

        rooms = new List<object?>();
        return false;
    }

    private List<RoomEntry> GetFilteredRooms()
    {
        if (string.IsNullOrEmpty(_searchQuery))
            return _rooms;

        var result = new List<RoomEntry>();
        foreach (var room in _rooms)
            if (room.Name.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0
                || room.Id.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0)
                result.Add(room);
        return result;
    }

    private void RebuildRoomRows(List<RoomEntry> rooms)
    {
        if (_roomListContainer == null)
            return;

        _roomRows.Clear();
        _roomListContainer.Clear();
        _emptyLabel = LabelText(JbsLocalization.Get("tournament.room.empty"), 16, MutedText);
        _emptyLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        _emptyLabel.style.paddingTop = 120f;
        _emptyLabel.SetDisplay(rooms.Count == 0);
        _roomListContainer.Add(_emptyLabel);

        for (var i = 0; i < rooms.Count; i++)
        {
            var room = rooms[i];
            var row = BuildRoomRow(i, room);
            _roomListContainer.Add(row.Root);
            _roomRows.Add(row);
        }
    }

    private RoomRowView BuildRoomRow(int index, RoomEntry room)
    {
        var row = new VisualElement();
        row.name = $"RoomRow_{index}";
        row.style.minHeight = 118f;
        row.style.marginBottom = 10f;
        row.style.paddingLeft = 16f;
        row.style.paddingRight = 16f;
        row.style.paddingTop = 12f;
        row.style.paddingBottom = 12f;
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.Center;
        row.style.backgroundColor = RowBackground;
        ApplyBorder(row, Rgba(0.42f, 0.34f, 0.22f, 0.44f));
        ApplyRadius(row, 4f);
        RegisterHoverFeedback(row, RowBackground, RowHoverBackground);

        var accent = new VisualElement();
        accent.style.width = 5f;
        accent.style.alignSelf = Align.Stretch;
        accent.style.marginRight = 12f;
        accent.style.backgroundColor = room.CurrentPlayers >= room.MaxPlayers ? DangerButtonBackground : Accent;
        row.Add(accent);

        var main = new VisualElement();
        main.style.flexGrow = 1f;
        main.style.minWidth = 0f;
        row.Add(main);

        var top = new VisualElement();
        top.style.flexDirection = FlexDirection.Row;
        top.style.alignItems = Align.Center;
        main.Add(top);

        var name = LabelText(room.Name, 18, BodyText, FontStyle.Bold);
        name.style.flexGrow = 1f;
        name.style.minWidth = 0f;
        name.style.whiteSpace = WhiteSpace.NoWrap;
        top.Add(name);

        var code = Pill(JbsLocalization.Get("tournament.room.code_inline", room.Id), Accent);
        top.Add(code);

        var bottom = new VisualElement();
        bottom.style.flexDirection = FlexDirection.Row;
        bottom.style.flexWrap = Wrap.Wrap;
        bottom.style.alignItems = Align.Center;
        bottom.style.marginTop = 8f;
        main.Add(bottom);

        var host = LabelText(JbsLocalization.Get("tournament.room.host", room.HostName), 13, MutedText);
        host.style.flexGrow = 1f;
        host.style.minWidth = 0f;
        host.style.whiteSpace = WhiteSpace.NoWrap;
        bottom.Add(host);

        bottom.Add(Pill(FormatHostUserId(room.HostUserId), MutedText));
        bottom.Add(Pill(FormatRoomOptions(room), WarmAccent));
        bottom.Add(Pill(JbsLocalization.Get("tournament.room.player_count", room.CurrentPlayers, room.MaxPlayers),
            room.CurrentPlayers >= room.MaxPlayers ? DangerButtonBackground : SuccessAccent));

        var join = CreateButton(JbsLocalization.Get("tournament.button.join_inline"), () => JoinRoom(room), PrimaryButtonBackground);
        join.name = "RoomJoinButton";
        join.style.width = 140f;
        join.style.marginLeft = 12f;
        row.Add(join);

        var view = new RoomRowView(row, room);
        ApplyRoomRowLayout(row, _stackedLayoutApplied == true);
        row.RegisterCallback<ClickEvent>(_ => OnRoomRowClicked(view));
        return view;
    }

    private static string FormatRoomOptions(RoomEntry room)
    {
        var limitText = room.LimitPlayers
            ? JbsLocalization.Get("tournament.room.limit_players", room.MaxPlayers)
            : JbsLocalization.Get("tournament.room.no_player_limit");
        var autoText = room.AutoStartOnFull
            ? JbsLocalization.Get("tournament.room.auto_start_on")
            : JbsLocalization.Get("tournament.room.auto_start_off");
        return $"{limitText} - {autoText}";
    }

    private void OnSearchChanged(string query)
    {
        _searchQuery = query?.Trim() ?? string.Empty;
        _searchDebounce?.Pause();
        _searchDebounce = _searchInput!.schedule.Execute(ApplySearch).StartingIn(150);
    }

    private void ApplySearch()
    {
        var filtered = GetFilteredRooms();
        SetStatus(string.IsNullOrEmpty(_searchQuery)
            ? JbsLocalization.Get("tournament.status.room_count", _rooms.Count)
            : JbsLocalization.Get("tournament.status.search_result", filtered.Count, _rooms.Count));
        RebuildRoomRows(filtered);
    }

    private void OnCreateRoomClicked()
    {
        if (_createRoomOverlay == null)
            return;

        SetTextFieldValueOrHint(_roomNameInput, string.Empty);
        _roomCodeInput?.SetValueWithoutNotify(string.Empty);
        _maxPlayersInput?.SetValueWithoutNotify(DefaultRoomMaxPlayers.ToString(System.Globalization.CultureInfo.InvariantCulture));
        SetCreateDialogStatus(null);
        _createLimitPlayers = true;
        _createAutoStartOnFull = false;
        RefreshCreateRoomOptionLabels();
        _createRoomOverlay.SetDisplay(true);
    }

    private void OnConfirmCreateRoom()
    {
        if (_nativeCreateInFlight)
        {
            SetCreateDialogStatus(JbsLocalization.Get("tournament.status.creating_native_room"));
            return;
        }

        var roomName = ReadTextFieldValue(_roomNameInput);
        if (string.IsNullOrEmpty(roomName))
        {
            SetCreateDialogStatus(JbsLocalization.Get("tournament.error.room_name_empty"));
            return;
        }

        var maxPlayers = ResolveCreateMaxPlayers();
        if (_createLimitPlayers && maxPlayers <= 0)
        {
            SetCreateDialogStatus(JbsLocalization.Get("tournament.error.max_players_invalid", DefaultRoomMaxPlayers));
            return;
        }

        var request = new NativeCreateRoomRequest(
            roomName!,
            _createLimitPlayers,
            _createLimitPlayers ? maxPlayers : DefaultRoomMaxPlayers,
            _createAutoStartOnFull
        );
        HideCreateRoomOverlay();
        JbsLog.Info(LogCategory, $"Creating native tournament lobby: {roomName}");
        _nativeCreateCoroutine = StartCoroutine(RunNativeCreateRoomFlow(request));
    }

    private void SetCreateDialogStatus(string? text)
    {
        if (_createDialogStatus == null)
            return;

        _createDialogStatus.text = text ?? string.Empty;
        _createDialogStatus.SetDisplay(!string.IsNullOrWhiteSpace(text));
    }

    private IEnumerator RunNativeCreateRoomFlow(NativeCreateRoomRequest request)
    {
        _nativeCreateInFlight = true;
        _pendingNativeCreatedRoomName = request.RoomName;
        SetStatus(JbsLocalization.Get("tournament.status.creating_native_room"));
        MinimizeToEdge();

        try
        {
            var hostRoot = FindNativeHostSettingsRoot();
            if (hostRoot == null)
            {
                var openHostButton = FindNativeOpenHostButton();
                if (openHostButton == null)
                {
                    RestoreFromEdgeDock();
                    _pendingNativeCreatedRoomName = null;
                    SetStatus(JbsLocalization.Get("tournament.error.native_create_entry_missing"));
                    yield break;
                }

                openHostButton.onClick.Invoke();
            }

            var deadline = Time.unscaledTime + 5f;
            while (Time.unscaledTime <= deadline)
            {
                hostRoot = FindNativeHostSettingsRoot();
                if (hostRoot != null)
                    break;
                yield return WaitFor150ms;
            }

            if (hostRoot == null)
            {
                RestoreFromEdgeDock();
                _pendingNativeCreatedRoomName = null;
                SetStatus(JbsLocalization.Get("tournament.error.native_host_settings_missing"));
                yield break;
            }

            FillNativeHostSettings(hostRoot, request);
            yield return null;

            var createButton = FindNativeCreateConfirmButton(hostRoot);
            if (createButton == null)
            {
                RestoreFromEdgeDock();
                _pendingNativeCreatedRoomName = null;
                SetStatus(JbsLocalization.Get("tournament.error.native_create_confirm_missing"));
                yield break;
            }

            JbsNativeTournamentRoomWatcher.ArmPendingCreateWindow();
            createButton.onClick.Invoke();
            SetStatus(JbsLocalization.Get("tournament.status.waiting_native_room_code"));
        }
        finally
        {
            _nativeCreateInFlight = false;
        }
    }

    private IEnumerator RunNativeJoinRoomFlow(RoomEntry room)
    {
        SetStatus(JbsLocalization.Get("tournament.status.joining_native_room", room.Id));
        MinimizeToEdge();

        var deadline = Time.unscaledTime + 5f;
        RectTransform? hostOrJoinRoot = null;
        while (Time.unscaledTime <= deadline)
        {
            hostOrJoinRoot = FindNativeHostOrJoinRoot();
            if (hostOrJoinRoot != null)
                break;
            yield return new WaitForSecondsRealtime(0.15f);
        }

        if (hostOrJoinRoot == null)
        {
            RestoreFromEdgeDock();
            SetStatus(JbsLocalization.Get("tournament.error.native_join_entry_missing"));
            JbsLog.Warn(LogCategory, $"Native join root missing for room {room.Id}");
            yield break;
        }

        var codeInput = FindNativeJoinCodeInput(hostOrJoinRoot);
        if (codeInput == null)
        {
            RestoreFromEdgeDock();
            SetStatus(JbsLocalization.Get("tournament.error.native_join_input_missing"));
            JbsLog.Warn(LogCategory, $"Native join code input missing for room {room.Id}");
            yield break;
        }

        SetTmpInputValue(codeInput, room.Id);
        yield return null;

        var joinButton = FindNativeJoinConfirmButton(hostOrJoinRoot);
        if (joinButton == null)
        {
            RestoreFromEdgeDock();
            SetStatus(JbsLocalization.Get("tournament.error.native_join_confirm_missing"));
            JbsLog.Warn(LogCategory, $"Native join button missing for room {room.Id}");
            yield break;
        }

        joinButton.onClick.Invoke();
        SetStatus(JbsLocalization.Get("tournament.status.native_room_code_submitted", room.Id));
        JbsLog.Info(LogCategory, $"Submitted native tournament join code: {room.Id}");
    }

    private static UnityEngine.UI.Button? FindNativeOpenHostButton()
    {
        UnityEngine.UI.Button? best = null;
        var bestScore = float.MinValue;
        foreach (var custom in Resources.FindObjectsOfTypeAll<ButtonCustom>())
        {
            if (custom == null)
                continue;

            var button = custom.GetButton();
            if (!IsUsableNativeButton(button))
                continue;

            var path = BuildTransformPath(custom.transform);
            if (path.IndexOf("Section_HostOrJoin", StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            var text = BuildTextContext(custom.gameObject);
            var score = 0f;
            if (custom.name.Equals("Btn_Create", StringComparison.Ordinal))
                score += 1000f;
            if (ContainsAny(path, "Block_Host", "Btn_Create"))
                score += 300f;
            if (ContainsAny(text, "创建大厅", "主办锦标赛", "Create Lobby", "Host Tournament", "Host"))
                score += 300f;

            if (score > bestScore)
            {
                bestScore = score;
                best = button;
            }
        }

        return bestScore > 0f ? best : null;
    }

    private static RectTransform? FindNativeHostOrJoinRoot()
    {
        RectTransform? best = null;
        var bestScore = float.MinValue;
        foreach (var rect in Resources.FindObjectsOfTypeAll<RectTransform>())
        {
            if (rect == null || !rect.gameObject.activeInHierarchy)
                continue;
            if (!string.Equals(rect.gameObject.name, "Section_HostOrJoin", StringComparison.Ordinal))
                continue;

            var score = 1000f;
            var path = BuildTransformPath(rect);
            if (rect.GetComponentInParent<Canvas>() != null)
                score += 100f;
            if (rect.Find("Block_Join/Input_Code") != null)
                score += 350f;
            if (path.IndexOf("Tournament_Module", StringComparison.OrdinalIgnoreCase) >= 0)
                score += 200f;

            if (score > bestScore)
            {
                bestScore = score;
                best = rect;
            }
        }

        return best;
    }

    private static TMP_InputField? FindNativeJoinCodeInput(RectTransform root)
    {
        var direct = root.Find("Block_Join/Input_Code");
        if (direct != null)
        {
            var directInput = direct.GetComponentInChildren<TMP_InputField>(true);
            if (directInput != null && directInput.gameObject.activeInHierarchy)
                return directInput;
        }

        TMP_InputField? best = null;
        var bestScore = float.MinValue;
        foreach (var input in root.GetComponentsInChildren<TMP_InputField>(true))
        {
            if (input == null || !input.gameObject.activeInHierarchy)
                continue;

            var path = BuildTransformPath(input.transform);
            var context = path + " " + BuildTextContext(input.gameObject);
            var score = 0f;
            if (ContainsAny(path, "Block_Join", "Input_Code", "Code"))
                score += 400f;
            if (ContainsAny(context, "房间码", "房间代码", "大厅码", "大厅代码", "Room Code", "Lobby Code", "Code"))
                score += 180f;

            if (score > bestScore)
            {
                bestScore = score;
                best = input;
            }
        }

        return bestScore > 0f ? best : null;
    }

    private static UnityEngine.UI.Button? FindNativeJoinConfirmButton(RectTransform root)
    {
        UnityEngine.UI.Button? best = null;
        var bestScore = float.MinValue;
        foreach (var custom in root.GetComponentsInChildren<ButtonCustom>(true))
        {
            if (custom == null)
                continue;

            var button = custom.GetButton();
            if (!IsUsableNativeButton(button))
                continue;

            var path = BuildTransformPath(custom.transform);
            var text = BuildTextContext(custom.gameObject);
            var score = 0f;
            if (ContainsAny(path, "Block_Join", "Btn_Join", "Join"))
                score += 450f;
            if (custom.name.Equals("Btn_Join", StringComparison.OrdinalIgnoreCase))
                score += 500f;
            if (ContainsAny(text, "加入", "加入大厅", "JOIN", "Join"))
                score += 250f;
            if (ContainsAny(path, "Block_Host", "Btn_Create", "Create"))
                score -= 500f;

            if (score > bestScore)
            {
                bestScore = score;
                best = button;
            }
        }

        return bestScore > 0f ? best : null;
    }

    private static RectTransform? FindNativeHostSettingsRoot()
    {
        RectTransform? best = null;
        var bestScore = float.MinValue;
        foreach (var rect in Resources.FindObjectsOfTypeAll<RectTransform>())
        {
            if (rect == null || !rect.gameObject.activeInHierarchy)
                continue;

            var path = BuildTransformPath(rect);
            if (path.IndexOf("Section_HostSettings", StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            var score = 1000f;
            if (rect.name.Equals("Section_HostSettings", StringComparison.Ordinal))
                score += 500f;
            if (path.IndexOf("Tournament_Module", StringComparison.OrdinalIgnoreCase) >= 0)
                score += 200f;

            if (score > bestScore)
            {
                bestScore = score;
                best = rect;
            }
        }

        return best;
    }

    private static UnityEngine.UI.Button? FindNativeCreateConfirmButton(RectTransform root)
    {
        UnityEngine.UI.Button? best = null;
        var bestScore = float.MinValue;
        foreach (var custom in root.GetComponentsInChildren<ButtonCustom>(true))
        {
            if (custom == null)
                continue;

            var button = custom.GetButton();
            if (!IsUsableNativeButton(button))
                continue;

            var path = BuildTransformPath(custom.transform);
            var text = BuildTextContext(custom.gameObject);
            var score = 0f;
            if (custom.name.Equals("Btn_Blue_Large_P", StringComparison.Ordinal))
                score += 1000f;
            if (ContainsAny(path, "Btn_Blue", "Create"))
                score += 250f;
            if (ContainsAny(text, "CREATE", "创建", "创建大厅"))
                score += 250f;

            if (score > bestScore)
            {
                bestScore = score;
                best = button;
            }
        }

        return bestScore > 0f ? best : null;
    }

    private static void FillNativeHostSettings(RectTransform root, NativeCreateRoomRequest request)
    {
        if (request.LimitPlayers)
            TryActivateNativeToggle(root, "Toggle_LobbySIze", "限制大厅人数", "Limit");

        if (request.AutoStartOnFull)
            TryActivateNativeToggle(root, "Toggle_AutoStart", "大厅满员时开始", "AutoStart");

        var maxInput = FindNativeMaxPlayersInput(root);
        if (maxInput != null && request.LimitPlayers)
            SetTmpInputValue(maxInput, request.MaxPlayers.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private static TMP_InputField? FindNativeMaxPlayersInput(RectTransform root)
    {
        TMP_InputField? best = null;
        var bestScore = float.MinValue;
        foreach (var input in root.GetComponentsInChildren<TMP_InputField>(true))
        {
            if (input == null || !input.gameObject.activeInHierarchy)
                continue;

            var path = BuildTransformPath(input.transform);
            var context = BuildTextContext(input.gameObject);
            var score = 0f;
            if (ContainsAny(path, "TextEntry_PlayerMax", "PlayerMax", "LimitGroup"))
                score += 500f;
            if (ContainsAny(context, "玩家上限", "Max", "Player"))
                score += 150f;

            if (score > bestScore)
            {
                bestScore = score;
                best = input;
            }
        }

        return bestScore > 0f ? best : null;
    }

    private static void SetTmpInputValue(TMP_InputField input, string value)
    {
        input.interactable = true;
        input.Select();
        input.ActivateInputField();
        input.SetTextWithoutNotify(value);
        input.text = value;
        input.onValueChanged.Invoke(value);
        input.onEndEdit.Invoke(value);
        input.MoveTextEnd(false);
    }

    private static bool TryActivateNativeToggle(RectTransform root, params string[] hints)
    {
        Component? best = null;
        var bestScore = float.MinValue;
        foreach (var component in root.GetComponentsInChildren<Component>(true))
        {
            if (component == null || component is Transform)
                continue;

            var typeName = component.GetType().Name;
            if (typeName.IndexOf("Toggle", StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            var path = BuildTransformPath(component.transform);
            var context = path + " " + BuildTextContext(component.gameObject);
            var score = 0f;
            foreach (var hint in hints)
                if (context.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 200f;

            if (score > bestScore)
            {
                bestScore = score;
                best = component;
            }
        }

        if (best == null || bestScore <= 0f)
            return false;

        if (TrySetToggleValue(best, true))
            return true;

        var button = best.GetComponentInChildren<UnityEngine.UI.Button>(true);
        if (IsUsableNativeButton(button))
        {
            button!.onClick.Invoke();
            return true;
        }

        best.gameObject.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
        best.gameObject.SendMessage("Toggle", SendMessageOptions.DontRequireReceiver);
        return true;
    }

    private static bool TrySetToggleValue(Component toggle, bool value)
    {
        var type = toggle.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var propertyName in new[] { "IsOn", "isOn", "Value", "value" })
        {
            var property = type.GetProperty(propertyName, flags);
            if (property != null && property.PropertyType == typeof(bool) && property.CanWrite)
            {
                property.SetValue(toggle, value);
                return true;
            }
        }

        foreach (var methodName in new[] { "SetIsOn", "SetValue", "Set", "SetToggleState" })
        {
            var method = type.GetMethod(methodName, flags, null, new[] { typeof(bool) }, null);
            if (method != null)
            {
                method.Invoke(toggle, new object[] { value });
                return true;
            }
        }

        if (toggle is UnityEngine.UI.Toggle unityToggle)
        {
            unityToggle.isOn = value;
            return true;
        }

        return false;
    }

    private static bool IsUsableNativeButton(UnityEngine.UI.Button? button) =>
        button != null && button.gameObject.activeInHierarchy && button.interactable;

    private static string BuildTransformPath(Transform transform)
    {
        var parts = new Stack<string>();
        var current = transform;
        while (current != null)
        {
            parts.Push(current.name);
            current = current.parent;
        }

        return string.Join("/", parts);
    }

    private static string BuildTextContext(GameObject root)
    {
        var parts = new List<string>();
        foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            if (text != null && text.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(text.text))
                parts.Add(text.text.Trim());
        foreach (var text in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            if (text != null && text.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(text.text))
                parts.Add(text.text.Trim());
        return string.Join(" ", parts);
    }

    private static bool ContainsAny(string value, params string[] needles)
    {
        foreach (var needle in needles)
            if (value.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }

    private void ToggleCreateLimitPlayers()
    {
        _createLimitPlayers = !_createLimitPlayers;
        RefreshCreateRoomOptionLabels();
    }

    private void ToggleCreateAutoStartOnFull()
    {
        _createAutoStartOnFull = !_createAutoStartOnFull;
        RefreshCreateRoomOptionLabels();
    }

    private void RefreshCreateRoomOptionLabels()
    {
        if (_limitPlayersButton != null)
            _limitPlayersButton.text = _createLimitPlayers
                ? JbsLocalization.Get("tournament.dialog.limit_players_on")
                : JbsLocalization.Get("tournament.dialog.limit_players_off");

        if (_autoStartButton != null)
            _autoStartButton.text = _createAutoStartOnFull
                ? JbsLocalization.Get("tournament.dialog.auto_start_on")
                : JbsLocalization.Get("tournament.dialog.auto_start_off");

        if (_maxPlayersInput != null)
            _maxPlayersInput.SetEnabled(_createLimitPlayers);
    }

    private int ResolveCreateMaxPlayers()
    {
        var value = _maxPlayersInput?.value?.Trim();
        if (string.IsNullOrEmpty(value))
            return DefaultRoomMaxPlayers;
        if (!int.TryParse(value, out var parsed))
            return 0;
        if (parsed < 1 || parsed > DefaultRoomMaxPlayers)
            return 0;
        return parsed;
    }

    private void OnCancelCreateRoom() => HideCreateRoomOverlay();

    private void HideCreateRoomOverlay() => _createRoomOverlay?.SetDisplay(false);

    private void OnJoinRoomClicked()
    {
        if (_selectedRow == null)
        {
            SetStatus(JbsLocalization.Get("tournament.error.no_room_selected"));
            return;
        }
        JoinRoom(_selectedRow.Entry);
    }

    private void JoinRoom(RoomEntry room)
    {
        JbsLog.Info(LogCategory, $"Join room: {room.Name} ({room.Id})");
        BeginJoinRoom(room);
    }

    private void OnManualJoinRoom()
    {
        var roomCode = NormalizeRoomCode(_manualRoomCodeInput?.value);
        if (!IsValidRoomCode(roomCode))
        {
            SetStatus(JbsLocalization.Get("tournament.error.room_code_invalid"));
            return;
        }

        var knownRoom = _rooms.Find(room => string.Equals(room.Id, roomCode, StringComparison.OrdinalIgnoreCase));
        var room = knownRoom ?? new RoomEntry(roomCode, roomCode, "", "", 0, DefaultRoomMaxPlayers);
        JbsLog.Info(LogCategory, $"Join room by code: {room.Id}");
        BeginJoinRoom(room);
    }

    private void OnToggleChatClicked()
    {
        if (_currentRoom == null)
        {
            SetStatus(JbsLocalization.Get("tournament.error.no_active_room"));
            return;
        }

        _roomListView?.SetDisplay(false);
        _chatView?.SetDisplay(true);
        RefreshChatToggleButtonLabel();
    }

    private void RefreshChatToggleButtonLabel()
    {
        if (_chatToggleButton == null)
            return;

        var hasActiveRoom = _currentRoom != null;
        _chatToggleButton.SetDisplay(hasActiveRoom);
        _chatToggleButton.text = JbsLocalization.Get("tournament.button.return_chat");
    }

    private void OnCopyRoomId()
    {
        if (_currentRoom == null)
            return;
        GUIUtility.systemCopyBuffer = _currentRoom.Id;
        JbsLog.Info(LogCategory, $"Room ID copied: {_currentRoom.Id}");
    }

    private void OnRenameRoom()
    {
        if (!_currentPlayerIsHost || _currentRoom == null || _renameRoomRow == null)
            return;

        SetTextFieldValueOrHint(_renameRoomInput, _currentRoom.Name);
        _renameRoomRow.SetDisplay(true);
        _renameRoomInput?.schedule.Execute(() => _renameRoomInput?.Focus()).StartingIn(0);
    }

    private void OnOpenVoiceLink()
    {
        var voiceLink = _currentRoom?.VoiceLink;
        if (IsSafeVoiceLink(voiceLink))
            Application.OpenURL(voiceLink!);
    }

    private void OnEditVoiceLink()
    {
        if (!_currentPlayerIsHost || _currentRoom == null || _voiceLinkEditorRow == null)
            return;

        SetTextFieldValueOrHint(_voiceLinkInput, _currentRoom.VoiceLink);
        _voiceLinkEditorRow.SetDisplay(true);
    }

    private void HideVoiceLinkEditor()
    {
        _voiceLinkEditorRow?.SetDisplay(false);
        _saveVoiceLinkButton?.SetEnabled(true);
    }

    private void OnSaveVoiceLink()
    {
        if (!_currentPlayerIsHost || _currentRoom == null || _chatClient == null)
            return;

        var voiceLink = ReadTextFieldValue(_voiceLinkInput) ?? string.Empty;
        if (voiceLink.Length > 0 && !IsSafeVoiceLink(voiceLink))
        {
            AppendChatMessage(ChatMessage.System(JbsLocalization.Get("tournament.error.voice_link_invalid")));
            return;
        }
        if (string.Equals(voiceLink, _currentRoom.VoiceLink, StringComparison.Ordinal))
        {
            HideVoiceLinkEditor();
            return;
        }

        _saveVoiceLinkButton?.SetEnabled(false);
        _ = UpdateVoiceLinkAsync(_currentRoom.Id, voiceLink);
    }

    private async System.Threading.Tasks.Task UpdateVoiceLinkAsync(string roomId, string voiceLink)
    {
        if (_chatClient == null)
            return;

        try
        {
            var updated = await _chatClient.UpdateVoiceLinkAsync(JbsConfig.ServerWsUrl, voiceLink);
            if (_instance != this) return;
            if (updated && ApplyVoiceLink(voiceLink, roomId))
                HideVoiceLinkEditor();
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"Unexpected voice link update failure for {roomId}", ex);
        }
        finally
        {
            if (_instance == this)
                _saveVoiceLinkButton?.SetEnabled(true);
        }
    }

    private bool ApplyVoiceLink(string voiceLink, string? expectedRoomId = null)
    {
        var normalized = voiceLink.Trim();
        if (_currentRoom == null
            || (normalized.Length > 0 && !IsSafeVoiceLink(normalized))
            || (!string.IsNullOrWhiteSpace(expectedRoomId)
                && !string.Equals(_currentRoom.Id, expectedRoomId, StringComparison.OrdinalIgnoreCase)))
            return false;

        _currentRoom.SetVoiceLink(normalized);
        foreach (var room in _rooms)
            if (string.Equals(room.Id, _currentRoom.Id, StringComparison.OrdinalIgnoreCase))
                room.SetVoiceLink(normalized);

        RefreshVoiceLink();
        return true;
    }

    private static bool IsSafeVoiceLink(string? voiceLink) =>
        Uri.TryCreate(voiceLink, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrWhiteSpace(uri.Host)
        && voiceLink!.Length <= MaxVoiceLinkLength;

    private void HideRenameRoomEditor()
    {
        _renameRoomRow?.SetDisplay(false);
        _saveRoomNameButton?.SetEnabled(true);
    }

    private void OnSaveRoomName()
    {
        if (!_currentPlayerIsHost || _currentRoom == null || _chatClient == null)
            return;

        var roomName = ReadTextFieldValue(_renameRoomInput);
        if (string.IsNullOrEmpty(roomName))
        {
            AppendChatMessage(ChatMessage.System(JbsLocalization.Get("tournament.error.room_name_empty")));
            return;
        }
        if (roomName.Length > MaxRoomNameLength)
            return;
        if (string.Equals(roomName, _currentRoom.Name, StringComparison.Ordinal))
        {
            HideRenameRoomEditor();
            return;
        }

        _saveRoomNameButton?.SetEnabled(false);
        _ = RenameRoomAsync(_currentRoom.Id, roomName);
    }

    private async System.Threading.Tasks.Task RenameRoomAsync(string roomId, string roomName)
    {
        if (_chatClient == null)
            return;

        try
        {
            var renamed = await _chatClient.RenameRoomAsync(JbsConfig.ServerWsUrl, roomName);
            if (_instance != this) return;
            if (renamed && ApplyRoomName(roomName, roomId))
                HideRenameRoomEditor();
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"Unexpected room rename failure for {roomId}", ex);
        }
        finally
        {
            if (_instance == this)
                _saveRoomNameButton?.SetEnabled(true);
        }
    }

    private bool ApplyRoomName(string roomName, string? expectedRoomId = null)
    {
        var normalized = roomName.Trim();
        if (_currentRoom == null
            || normalized.Length == 0
            || (!string.IsNullOrWhiteSpace(expectedRoomId)
                && !string.Equals(_currentRoom.Id, expectedRoomId, StringComparison.OrdinalIgnoreCase)))
            return false;

        _currentRoom.Rename(normalized);
        foreach (var room in _rooms)
            if (string.Equals(room.Id, _currentRoom.Id, StringComparison.OrdinalIgnoreCase))
                room.Rename(normalized);

        RefreshChatRoomHeader();
        BppTournamentRoomBridgeClient.EnterRoom(_currentRoom.Id, normalized);
        return true;
    }

    private void OnDisbandRoom()
    {
        if (!_currentPlayerIsHost || _currentRoom == null || _chatClient == null)
            return;
        _ = DisbandRoomAsync();
    }

    private async System.Threading.Tasks.Task DisbandRoomAsync()
    {
        if (_chatClient == null || _currentRoom == null)
            return;

        var roomId = _currentRoom.Id;
        try
        {
            if (await _chatClient.DisbandRoomAsync(JbsConfig.ServerWsUrl))
            {
                if (_instance != this) return;
                JbsLog.Info(LogCategory, $"Room disbanded: {roomId}");
                LeaveCurrentRoomState();
                SetStatus(JbsLocalization.Get("tournament.status.room_disbanded"));
                ShowRoomListView();
                RefreshRoomList();
            }
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"Unexpected room disband failure for {roomId}", ex);
        }
    }

    private void OnLeaveRoom()
    {
        LeaveRoomAndReturnToList("Room leave button clicked");
    }

    private void OnRoomDisbandedByHost()
    {
        _ = _chatClient?.DisconnectAsync();
        LeaveCurrentRoomState();
        SetStatus(JbsLocalization.Get("tournament.status.room_disbanded"));
        ShowRoomListView();
        RefreshRoomList();
    }

    private void LeaveRoomAndReturnToList(string reason)
    {
        if (_currentRoom != null)
            JbsLog.Info(LogCategory, $"{reason}; leaving chat room {_currentRoom.Id}.");
        _ = LeaveAndDisconnectAsync(notifyServer: true);
        LeaveCurrentRoomState();
        if (_visible)
        {
            ShowRoomListView();
            RefreshRoomList();
        }
    }

    private void OnChatSend()
    {
        var rawText = _chatInput?.value ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rawText))
            return;
        if (!IsAllowedChatText(rawText))
        {
            AppendChatMessage(ChatMessage.System(JbsLocalization.Get("tournament.error.invalid_chat_characters")));
            return;
        }

        var text = rawText.Trim();
        _chatInput?.SetValueWithoutNotify(string.Empty);
        _chatClient?.SendChatMessage(text);
        _chatInput?.Focus();
    }

    private static bool IsAllowedChatText(string text)
    {
        if (text.Length == 0 || text.Length > MaxChatMessageLength)
            return false;

        for (var i = 0; i < text.Length; i++)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(text, i);
            if (char.IsHighSurrogate(text[i])
                && i + 1 < text.Length
                && char.IsLowSurrogate(text[i + 1]))
                i++;

            if (category is UnicodeCategory.UppercaseLetter
                or UnicodeCategory.LowercaseLetter
                or UnicodeCategory.TitlecaseLetter
                or UnicodeCategory.ModifierLetter
                or UnicodeCategory.OtherLetter
                or UnicodeCategory.DecimalDigitNumber
                or UnicodeCategory.LetterNumber
                or UnicodeCategory.OtherNumber)
                continue;

            var character = text[i];
            if (character == ' ' || AllowedChatPunctuation.IndexOf(character) >= 0)
                continue;
            return false;
        }

        return true;
    }

    private void OnRoomRowClicked(RoomRowView rowView)
    {
        if (_selectedRow != null && _selectedRow != rowView)
            SetRowSelected(_selectedRow, false);

        if (_selectedRow == rowView)
        {
            SetRowSelected(rowView, false);
            _selectedRow = null;
            SetStatus(JbsLocalization.Get("tournament.status.room_count", _rooms.Count));
        }
        else
        {
            SetRowSelected(rowView, true);
            _selectedRow = rowView;
            var r = rowView.Entry;
            SetStatus(JbsLocalization.Get("tournament.status.selected", r.Name, r.CurrentPlayers, r.MaxPlayers));
        }
    }

    private static void SetRowSelected(RoomRowView rowView, bool selected)
    {
        rowView.Root.userData = selected;
        rowView.Root.style.backgroundColor = selected ? RowSelectedBackground : RowBackground;
        ApplyBorder(rowView.Root, selected ? Accent : Border);
    }

    private void SetStatus(string text)
    {
        if (_statusText != null)
            _statusText.text = text;
    }

    private void LeaveCurrentRoomState()
    {
        _joinAttemptId++;
        _pendingRoomOpen = null;
        _pendingJoinFailure = null;
        _joinInFlight = false;
        BppTournamentRoomBridgeClient.LeaveRoom();
        _currentRoom = null;
        _currentPlayerIsHost = false;
        RefreshHostControls();
    }

    private async System.Threading.Tasks.Task LeaveAndDisconnectAsync(bool notifyServer)
    {
        var client = _chatClient;
        if (client == null)
        {
            BppTournamentRoomBridgeClient.LeaveRoom();
            return;
        }

        try
        {
            if (notifyServer)
                await client.LeaveRoomAsync(JbsConfig.ServerWsUrl).ConfigureAwait(false);
            else
                await client.DisconnectAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, "Failed to leave tournament chat", ex);
        }
        finally
        {
            BppTournamentRoomBridgeClient.LeaveRoom();
        }
    }

    private string? DrainChatClientSystemMessages()
    {
        if (_chatClient == null)
            return null;

        string? last = null;
        while (_chatClient.TryDequeue(out var msg))
            if (msg.IsSystem && !string.IsNullOrWhiteSpace(msg.Text))
                last = msg.Text;

        return last;
    }

    private static string GetPlayerName()
    {
        var playerName = TryGetReadableProfileName();
        playerName = NormalizePlayerName(playerName);
        return ClampPlayerName(playerName, MaxPlayerNameLength);
    }

    private static string? TryGetReadableProfileName()
    {
        // The Bazaar's real account username (e.g. "subzero7c") is exposed by
        // BazaarPlusPlus as Profile.Value.Username. Prefer it: the *display*
        // username is a masked/decorated form (and is further rewritten by
        // BazaarPlusPlus' NameOverride patch), which is why it came through as
        // an opaque "7e…" string instead of the real name.
        try
        {
            var bridge = Type.GetType("BazaarPlusPlus.GameInterop.BppClientCacheBridge, BazaarPlusPlus");
            if (bridge != null)
            {
                var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
                var username = bridge.GetMethod("TryGetProfileUsername", flags)?.Invoke(null, null) as string;
                if (IsUsablePlayerName(username))
                    return username!.Trim();

                var display = bridge.GetMethod("TryGetProfileDisplayUsername", flags)?.Invoke(null, null) as string;
                if (IsUsablePlayerName(display))
                    return display!.Trim();
            }
        }
        catch (Exception ex)
        {
            JbsLog.Debug(LogCategory, $"Failed to resolve player name from BPP bridge: {ex.Message}");
        }

        var direct = TryGetProfileNameFromClientCache();
        if (IsUsablePlayerName(direct))
            return direct!.Trim();

        return null;
    }

    private static string? TryGetProfileNameFromClientCache()
    {
        try
        {
            var clientCacheType = Type.GetType("TheBazaar.ClientCache, TheBazaarRuntime")
                ?? Type.GetType("TheBazaar.ClientCache, Assembly-CSharp")
                ?? Type.GetType("TheBazaar.ClientCache")
                ?? FindTypeByName("TheBazaar.ClientCache");

            // ClientCache exposes the profile as the observable "Profile"
            // (same member BazaarPlusPlus reads); its .Value carries Username.
            var profileName = TryReadObservableProfileName(clientCacheType, "Profile");
            if (IsUsablePlayerName(profileName))
                return profileName;

            foreach (var candidateTypeName in new[]
            {
                "TheBazaar.PlayerProfile, TheBazaarRuntime",
                "TheBazaar.PlayerProfile, Assembly-CSharp",
                "TheBazaar.PlayerProfile"
            })
            {
                var candidateType = Type.GetType(candidateTypeName);
                var candidate = TryReadProfileObjectName(ReadMember(candidateType, null, "Current", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static));
                if (IsUsablePlayerName(candidate))
                    return candidate;
            }

            return null;
        }
        catch (Exception ex)
        {
            JbsLog.Debug(LogCategory, $"Failed to resolve player name from ClientCache: {ex.Message}");
            return null;
        }
    }

    private static string? TryReadObservableProfileName(Type? clientCacheType, string memberName)
    {
        var observable = ReadMember(clientCacheType, null, memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (observable == null)
            return null;

        var hasData = ReadMember(observable.GetType(), observable, "HasData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (hasData is bool ready && !ready)
            JbsLog.Debug(LogCategory, $"ClientCache.{memberName} is not marked ready; trying Value anyway.");

        var value = ReadMember(observable.GetType(), observable, "Value", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        return TryReadProfileObjectName(value);
    }

    private static string? TryReadProfileObjectName(object? profile)
    {
        if (profile == null)
            return null;

        var type = profile.GetType();

        // Prefer the raw account username (e.g. "subzero7c"). Avoid
        // MaskedUsername / GetDisplayUsername, which yield the opaque "7e…"
        // display form.
        foreach (var memberName in new[] { "Username", "DisplayName", "PlayerName", "Name", "GamerTag" })
        {
            var value = ReadMember(type, profile, memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)?.ToString();
            if (IsUsablePlayerName(value))
                return value!.Trim();
        }

        foreach (var methodName in new[] { "GetUsername", "GetDisplayUsername" })
        {
            try
            {
                var value = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)?.Invoke(profile, null)?.ToString();
                if (IsUsablePlayerName(value))
                    return value!.Trim();
            }
            catch (Exception ex)
            {
                JbsLog.Debug(LogCategory, $"Profile name method {type.FullName}.{methodName} failed: {ex.Message}");
            }
        }

        return null;
    }

    private static Type? FindTypeByName(string fullName)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                var type = assembly.GetType(fullName, throwOnError: false);
                if (type != null)
                    return type;
            }
            catch
            {
                // Ignore dynamic assemblies that cannot be inspected.
            }
        }

        return null;
    }

    private static object? ReadMember(Type? type, object? instance, string memberName, BindingFlags flags)
    {
        if (type == null)
            return null;

        var property = type.GetProperty(memberName, flags);
        if (property != null)
            return property.GetValue(instance, null);

        return type.GetField(memberName, flags)?.GetValue(instance);
    }

    private static string AppendSelectedHero(string playerName)
    {
        var hero = GetSelectedHeroName();
        if (string.IsNullOrWhiteSpace(hero))
            return playerName;

        var trimmedName = playerName.Trim();
        if (trimmedName.EndsWith($@"({hero})", StringComparison.Ordinal))
            return trimmedName;

        return $"{trimmedName}({hero})";
    }

    private static string NormalizePlayerName(string? playerName)
    {
        var trimmed = StripHeroSuffix(playerName?.Trim() ?? string.Empty);
        if (IsUsablePlayerName(trimmed))
            return ClampPlayerName(trimmed, MaxPlayerNameLength);

        return $"JBS-{StableLocalPlayerId()}";
    }

    private static bool IsUsablePlayerName(string? value)
    {
        var trimmed = StripHeroSuffix(value?.Trim() ?? string.Empty);
        if (string.IsNullOrWhiteSpace(trimmed))
            return false;
        // A readable name that is merely long stays usable — it is truncated
        // later by ClampPlayerName. Only reject values long enough to clearly
        // be stray data rather than a display name.
        if (trimmed.Length > MaxProfileNameScanLength)
            return false;

        var fallback = JbsLocalization.Get("player.fallback");
        if (string.Equals(trimmed, fallback, StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Player", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "玩家", StringComparison.OrdinalIgnoreCase))
            return false;

        return !LooksLikeOpaqueAccountId(trimmed);
    }

    private static string StripHeroSuffix(string value)
    {
        var open = value.IndexOf('(');
        if (open <= 0 || !value.EndsWith(")", StringComparison.Ordinal))
            return value.Trim();

        return value.Substring(0, open).Trim();
    }

    private static bool LooksLikeOpaqueAccountId(string value)
    {
        var compactLength = 0;
        var hexOrSeparatorCount = 0;
        var alphaNumericCount = 0;
        foreach (var c in value)
        {
            if (char.IsWhiteSpace(c))
                continue;

            compactLength++;
            if (char.IsLetterOrDigit(c))
                alphaNumericCount++;
            if ((c >= '0' && c <= '9')
                || (c >= 'a' && c <= 'f')
                || (c >= 'A' && c <= 'F')
                || c == '-'
                || c == '_'
                || c == '|')
                hexOrSeparatorCount++;
        }

        return compactLength >= 28 && alphaNumericCount >= 24 && hexOrSeparatorCount == compactLength;
    }

    private static string StableLocalPlayerId()
    {
        var seed = SystemInfo.deviceUniqueIdentifier;
        if (string.IsNullOrWhiteSpace(seed) || seed == SystemInfo.unsupportedIdentifier)
            seed = Environment.UserName + "@" + Environment.MachineName;

        unchecked
        {
            uint hash = 2166136261u;
            foreach (var c in seed)
            {
                hash ^= c;
                hash *= 16777619u;
            }

            return (hash & 0xFFFFFFu).ToString("X6", CultureInfo.InvariantCulture);
        }
    }

    private static string ClampPlayerName(string value, int maxLength)
    {
        var normalized = new List<char>(maxLength);
        foreach (var c in value.Trim())
        {
            if (char.IsControl(c))
                continue;
            normalized.Add(c);
            if (normalized.Count == maxLength)
                break;
        }

        return normalized.Count == 0
            ? $"JBS-{StableLocalPlayerId()}"
            : new string(normalized.ToArray());
    }

    private static string GetSelectedHeroName()
    {
        try
        {
            var dataType = Type.GetType("TheBazaar.Data, Assembly-CSharp");
            var selectedHero = dataType?.GetField("SelectedHero", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                ?? dataType?.GetProperty("SelectedHero", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            var heroName = selectedHero?.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(heroName) || string.Equals(heroName, "Common", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            return heroName;
        }
        catch (Exception ex)
        {
            JbsLog.Debug(LogCategory, $"Failed to resolve selected hero: {ex.Message}");
            return string.Empty;
        }
    }

    private static string NormalizeRoomCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var chars = new List<char>(6);
        foreach (var c in value.Trim().ToUpperInvariant())
        {
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                chars.Add(c);
            if (chars.Count == 6)
                break;
        }

        return new string(chars.ToArray());
    }

    private static string GenerateRoomCode()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var bytes = Guid.NewGuid().ToByteArray();
        var chars = new char[6];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = alphabet[bytes[i] % alphabet.Length];
        return new string(chars);
    }

    private static bool IsValidRoomCode(string value) => value.Length == 6;

    private void RegisterPanelDrag(VisualElement dragSurface)
    {
        dragSurface.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (_shell == null || IsInteractiveDragTarget(evt.target as VisualElement, dragSurface))
                    return;

                _panelBoundsUserAdjusted = true;
                _isDraggingPanel = true;
                _isResizingPanel = false;
                _activePointerId = evt.pointerId;
                _pointerStart = new Vector2(evt.position.x, evt.position.y);
                _panelStartPosition = new Vector2(_panelLeft, _panelTop);
                dragSurface.CapturePointer(evt.pointerId);
                BringToFront();
                evt.StopPropagation();
            },
            TrickleDown.TrickleDown
        );
        dragSurface.RegisterCallback<PointerMoveEvent>(evt =>
        {
            if (!_isDraggingPanel || evt.pointerId != _activePointerId)
                return;

            var current = new Vector2(evt.position.x, evt.position.y);
            var delta = current - _pointerStart;
            SetPanelBounds(_panelStartPosition.x + delta.x, _panelStartPosition.y + delta.y, _panelWidth, _panelHeight);
            evt.StopPropagation();
        });
        dragSurface.RegisterCallback<PointerUpEvent>(evt => EndPanelPointerAction(dragSurface, evt.pointerId));
        dragSurface.RegisterCallback<PointerCancelEvent>(evt => EndPanelPointerAction(dragSurface, evt.pointerId));
    }

    private void RegisterPanelResize(VisualElement resizeHandle, bool resizeWidth, bool resizeHeight)
    {
        resizeHandle.RegisterCallback<PointerDownEvent>(evt =>
        {
            _panelBoundsUserAdjusted = true;
            _isResizingPanel = true;
            _isDraggingPanel = false;
            _activePointerId = evt.pointerId;
            _pointerStart = new Vector2(evt.position.x, evt.position.y);
            _panelStartSize = new Vector2(_panelWidth, _panelHeight);
            resizeHandle.CapturePointer(evt.pointerId);
            BringToFront();
            evt.StopPropagation();
        });
        resizeHandle.RegisterCallback<PointerMoveEvent>(evt =>
        {
            if (!_isResizingPanel || evt.pointerId != _activePointerId)
                return;

            var current = new Vector2(evt.position.x, evt.position.y);
            var delta = current - _pointerStart;
            var width = resizeWidth ? _panelStartSize.x + delta.x : _panelStartSize.x;
            var height = resizeHeight ? _panelStartSize.y + delta.y : _panelStartSize.y;
            SetPanelBounds(_panelLeft, _panelTop, width, height);
            evt.StopPropagation();
        });
        resizeHandle.RegisterCallback<PointerUpEvent>(evt => EndPanelPointerAction(resizeHandle, evt.pointerId));
        resizeHandle.RegisterCallback<PointerCancelEvent>(evt => EndPanelPointerAction(resizeHandle, evt.pointerId));
    }

    private void MinimizeToEdge()
    {
        if (_root == null || _shell == null)
            return;

        SetVisible(false);
    }

    private void RestoreFromEdgeDock()
    {
        if (!_isEdgeDocked || _shell == null)
            return;

        ExitEdgeDockState();
    }

    private void ExitEdgeDockState()
    {
        _isEdgeDocked = false;
        _edgeDockButton?.SetDisplay(false);
        _shell?.SetDisplay(true);
    }

    private void PositionEdgeDockButton()
    {
        if (_root == null || _edgeDockButton == null)
            return;

        if (!TryGetRootSize(out _, out var rootHeight))
            return;

        var top = Mathf.Clamp(
            _panelTop + 80f,
            PanelEdgePadding,
            Mathf.Max(PanelEdgePadding, rootHeight - EdgeDockButtonHeight - PanelEdgePadding)
        );
        _edgeDockButton.style.top = top;
    }

    private void EndPanelPointerAction(VisualElement owner, int pointerId)
    {
        if (pointerId != _activePointerId)
            return;

        _isDraggingPanel = false;
        _isResizingPanel = false;
        _activePointerId = -1;
        if (owner.HasPointerCapture(pointerId))
            owner.ReleasePointer(pointerId);
        EnsurePanelBounds();
    }

    private static bool IsInteractiveDragTarget(VisualElement? target, VisualElement dragSurface)
    {
        for (var current = target; current != null && current != dragSurface; current = current.parent)
            if (current is Button || current is TextField)
                return true;
        return false;
    }

    private void EnsurePanelBounds()
    {
        if (_root == null || _shell == null)
            return;

        if (!TryGetRootSize(out var rootWidth, out var rootHeight))
            return;

        if (!_panelBoundsUserAdjusted)
        {
            var width = Mathf.Min(
                rootWidth * PanelViewportScale,
                Mathf.Max(120f, rootWidth - PanelEdgePadding * 2f)
            );
            var height = Mathf.Min(
                rootHeight * PanelViewportScale,
                Mathf.Max(120f, rootHeight - PanelEdgePadding * 2f)
            );
            var left = CalculateCenteredPanelOffset(rootWidth, width);
            var top = CalculateCenteredPanelOffset(rootHeight, height);
            var boundsChanged = !_panelBoundsInitialized
                || Mathf.Abs(_panelWidth - width) > 1f
                || Mathf.Abs(_panelHeight - height) > 1f
                || Mathf.Abs(_panelLeft - left) > 1f
                || Mathf.Abs(_panelTop - top) > 1f;
            _panelBoundsInitialized = true;
            SetPanelBounds(left, top, width, height);
            if (boundsChanged)
            {
                JbsLog.Info(
                    LogCategory,
                    $"Applied responsive panel bounds: root={rootWidth:F0}x{rootHeight:F0}, panel={_panelWidth:F0}x{_panelHeight:F0}, position={_panelLeft:F0},{_panelTop:F0}"
                );
            }
            return;
        }

        if (_isEdgeDocked)
            PositionEdgeDockButton();

        SetPanelBounds(_panelLeft, _panelTop, _panelWidth, _panelHeight);
    }

    private static float CalculateCenteredPanelOffset(float availableSize, float panelSize) =>
        Mathf.Max(0f, (availableSize - panelSize) * 0.5f);

    private void ResetPanelPosition()
    {
        if (_root == null)
            return;

        if (!TryGetRootSize(out var rootWidth, out var rootHeight))
            return;

        _panelBoundsUserAdjusted = true;
        SetPanelBounds(
            CalculateCenteredPanelOffset(rootWidth, _panelWidth),
            CalculateCenteredPanelOffset(rootHeight, _panelHeight),
            _panelWidth,
            _panelHeight
        );
    }

    private void SetPanelBounds(float left, float top, float width, float height)
    {
        if (_root == null || _shell == null)
            return;

        if (!TryGetRootSize(out var rootWidth, out var rootHeight))
            return;

        var minWidth = Mathf.Min(MinPanelWidth, Mathf.Max(120f, rootWidth - PanelEdgePadding * 2f));
        var minHeight = Mathf.Min(MinPanelHeight, Mathf.Max(120f, rootHeight - PanelEdgePadding * 2f));
        var maxWidth = Mathf.Max(minWidth, rootWidth - PanelEdgePadding * 2f);
        var maxHeight = Mathf.Max(minHeight, rootHeight - PanelEdgePadding * 2f);

        width = Mathf.Clamp(width, minWidth, maxWidth);
        height = Mathf.Clamp(height, minHeight, maxHeight);

        var visibleWidth = Mathf.Min(PanelDragVisibleWidth, width);
        var visibleHeaderHeight = Mathf.Min(PanelDragVisibleHeaderHeight, height);
        var minLeft = visibleWidth - width;
        var minTop = 0f;
        var maxLeft = Mathf.Max(minLeft, rootWidth - visibleWidth);
        var maxTop = Mathf.Max(minTop, rootHeight - visibleHeaderHeight);

        _panelLeft = Mathf.Clamp(left, minLeft, maxLeft);
        _panelTop = Mathf.Clamp(top, minTop, maxTop);
        _panelWidth = width;
        _panelHeight = height;

        ApplyPanelVisualBounds(_panelLeft, _panelTop, _panelWidth, _panelHeight);
    }

    private bool TryGetRootSize(out float width, out float height)
    {
        width = 0f;
        height = 0f;
        if (_root == null)
            return false;

        var contentRect = _root.contentRect;
        CacheRootSize(contentRect.width, contentRect.height);
        if (!IsUsablePanelDimension(_rootWidth) || !IsUsablePanelDimension(_rootHeight))
        {
            var layout = _root.layout;
            CacheRootSize(layout.width, layout.height);
        }
        if (!IsUsablePanelDimension(_rootWidth) || !IsUsablePanelDimension(_rootHeight))
            CacheRootSize(_root.resolvedStyle.width, _root.resolvedStyle.height);

        width = _rootWidth;
        height = _rootHeight;
        return IsUsablePanelDimension(width) && IsUsablePanelDimension(height);
    }

    private void CacheRootSize(float width, float height)
    {
        if (IsUsablePanelDimension(width))
            _rootWidth = width;
        if (IsUsablePanelDimension(height))
            _rootHeight = height;
    }

    private static bool IsUsablePanelDimension(float value) =>
        !float.IsNaN(value) && !float.IsInfinity(value) && value > 1f;

    private void ApplyPanelVisualBounds(float left, float top, float width, float height)
    {
        if (_shell == null)
            return;

        _panelLeft = left;
        _panelTop = top;
        _panelWidth = width;
        _panelHeight = height;

        _shell.style.left = _panelLeft;
        _shell.style.top = _panelTop;
        _shell.style.width = _panelWidth;
        _shell.style.height = _panelHeight;
        ApplyResponsiveLayout(width);
    }

    private void ApplyResponsiveLayout(float width)
    {
        var compact = width < CompactLayoutWidth;
        var stacked = width < StackedLayoutWidth;

        // The dialog follows every resize, even while the layout remains in the same mode.
        if (_createRoomDialog != null)
            _createRoomDialog.style.width = Mathf.Clamp(width - (compact ? 72f : 112f), 240f, CreateDialogMaxWidth);

        if (_compactLayoutApplied == compact && _stackedLayoutApplied == stacked)
            return;

        _compactLayoutApplied = compact;
        _stackedLayoutApplied = stacked;

        if (_shell != null)
        {
            var horizontalPadding = compact ? 16f : 28f;
            var verticalPadding = compact ? 16f : 24f;
            _shell.style.paddingLeft = horizontalPadding;
            _shell.style.paddingRight = horizontalPadding;
            _shell.style.paddingTop = verticalPadding;
            _shell.style.paddingBottom = verticalPadding;
        }

        if (_header != null)
        {
            _header.style.paddingLeft = compact ? 10f : 16f;
            _header.style.paddingRight = compact ? 8f : 12f;
        }
        if (_headerTitle != null)
            _headerTitle.style.fontSize = compact ? 23 : 28;
        _headerSubtitle?.SetDisplay(!stacked);
        if (_refreshButton != null)
            _refreshButton.style.width = compact ? 132f : 168f;

        if (_joinTools != null)
            _joinTools.style.alignItems = stacked ? Align.Stretch : Align.Center;
        if (_manualRoomCodeInput != null)
        {
            _manualRoomCodeInput.style.minWidth = stacked ? 0f : compact ? 160f : 220f;
            _manualRoomCodeInput.style.flexBasis = stacked
                ? Length.Percent(100f)
                : StyleKeyword.Auto;
        }
        ApplyToolButtonLayout(_manualJoinButton, compact, 180f);
        ApplyToolButtonLayout(_createRoomButton, compact, 190f);

        if (_roomListFooter != null)
            _roomListFooter.style.justifyContent = compact ? Justify.FlexStart : Justify.FlexEnd;
        ApplyFooterButtonLayout(_joinSelectedButton, compact, 180f, false);
        ApplyFooterButtonLayout(_chatToggleButton, compact, 180f, true);

        if (_chatHeader != null)
            _chatHeader.style.flexWrap = compact ? Wrap.Wrap : Wrap.NoWrap;
        if (_chatRoomLabel != null)
            _chatRoomLabel.style.flexBasis = stacked
                ? Length.Percent(100f)
                : StyleKeyword.Auto;
        ApplyChatHeaderButtonLayout(_copyRoomIdButton, compact, stacked, 150f, false);
        ApplyChatHeaderButtonLayout(_renameRoomButton, compact, stacked, 150f, true);
        ApplyChatHeaderButtonLayout(_resetPanelPositionButton, compact, stacked, 150f, true);
        ApplyChatHeaderButtonLayout(_leaveHeaderButton, compact, stacked, 170f, true);
        ApplyChatHeaderButtonLayout(_disbandRoomButton, compact, stacked, 150f, true);

        if (_voiceLinkRow != null)
            _voiceLinkRow.style.flexWrap = stacked ? Wrap.Wrap : Wrap.NoWrap;
        if (_voiceLinkButton != null)
            _voiceLinkButton.style.flexBasis = stacked ? Length.Percent(100f) : StyleKeyword.Auto;
        ApplyChatHeaderButtonLayout(_editVoiceLinkButton, compact, stacked, 150f, true);

        if (_chatBody != null)
            _chatBody.style.flexDirection = stacked ? FlexDirection.Column : FlexDirection.Row;
        if (_playerFrame != null)
        {
            _playerFrame.style.width = stacked ? Length.Percent(100f) : 200f;
            _playerFrame.style.height = stacked ? 132f : StyleKeyword.Auto;
            _playerFrame.style.marginLeft = stacked ? 0f : 12f;
            _playerFrame.style.marginTop = stacked ? 10f : 0f;
        }

        if (_chatInputRow != null)
        {
            _chatInputRow.style.flexWrap = stacked ? Wrap.Wrap : Wrap.NoWrap;
            _chatInputRow.style.alignItems = Align.Stretch;
        }
        if (_chatInput != null)
            _chatInput.style.flexBasis = stacked ? Length.Percent(100f) : StyleKeyword.Auto;
        ApplyChatInputButtonLayout(_sendButton, stacked, 142f, false);
        ApplyChatInputButtonLayout(_leaveChatButton, stacked, 142f, true);

        if (_renameRoomRow != null)
            _renameRoomRow.style.flexWrap = stacked ? Wrap.Wrap : Wrap.NoWrap;
        if (_renameRoomInput != null)
            _renameRoomInput.style.flexBasis = stacked ? Length.Percent(100f) : StyleKeyword.Auto;
        ApplyChatInputButtonLayout(_saveRoomNameButton, stacked, 132f, true);
        if (stacked && _saveRoomNameButton != null)
            _saveRoomNameButton.style.marginLeft = 0f;
        ApplyChatInputButtonLayout(_cancelRoomNameButton, stacked, 110f, true);

        if (_voiceLinkEditorRow != null)
            _voiceLinkEditorRow.style.flexWrap = stacked ? Wrap.Wrap : Wrap.NoWrap;
        if (_voiceLinkInput != null)
            _voiceLinkInput.style.flexBasis = stacked ? Length.Percent(100f) : StyleKeyword.Auto;
        ApplyChatInputButtonLayout(_saveVoiceLinkButton, stacked, 132f, true);
        if (stacked && _saveVoiceLinkButton != null)
            _saveVoiceLinkButton.style.marginLeft = 0f;
        ApplyChatInputButtonLayout(_cancelVoiceLinkButton, stacked, 110f, true);

        ApplyDialogRowLayout(_createRoomOptions, stacked);
        ApplyDialogRowLayout(_createRoomButtons, stacked);

        foreach (var roomRow in _roomRows)
            ApplyRoomRowLayout(roomRow.Root, stacked);
    }

    private static void ApplyToolButtonLayout(Button? button, bool compact, float normalWidth)
    {
        if (button == null)
            return;
        button.style.width = compact ? StyleKeyword.Auto : normalWidth;
        button.style.minWidth = compact ? 132f : 0f;
        button.style.flexGrow = compact ? 1f : 0f;
    }

    private static void ApplyFooterButtonLayout(Button? button, bool compact, float normalWidth, bool hasGap)
    {
        if (button == null)
            return;
        button.style.width = compact ? StyleKeyword.Auto : normalWidth;
        button.style.flexGrow = compact ? 1f : 0f;
        button.style.marginLeft = hasGap ? 10f : 0f;
    }

    private static void ApplyChatHeaderButtonLayout(
        Button? button,
        bool compact,
        bool stacked,
        float normalWidth,
        bool hasGap
    )
    {
        if (button == null)
            return;
        button.style.width = stacked ? StyleKeyword.Auto : compact ? normalWidth - 24f : normalWidth;
        button.style.flexGrow = stacked ? 1f : 0f;
        button.style.marginLeft = hasGap ? 8f : 0f;
        button.style.marginTop = stacked ? 8f : 0f;
    }

    private static void ApplyChatInputButtonLayout(Button? button, bool stacked, float normalWidth, bool hasGap)
    {
        if (button == null)
            return;
        button.style.width = stacked ? StyleKeyword.Auto : normalWidth;
        button.style.flexGrow = stacked ? 1f : 0f;
        button.style.marginLeft = hasGap ? 10f : 0f;
        button.style.marginTop = stacked ? 8f : 0f;
    }

    private static void ApplyDialogRowLayout(VisualElement? row, bool stacked)
    {
        if (row == null)
            return;
        row.style.flexDirection = stacked ? FlexDirection.Column : FlexDirection.Row;
        for (var i = 0; i < row.childCount; i++)
        {
            var child = row[i];
            child.style.marginLeft = 0f;
            child.style.marginTop = stacked && i > 0 ? 8f : 0f;
            if (!stacked && i > 0)
                child.style.marginLeft = 10f;
        }
    }

    private static void ApplyRoomRowLayout(VisualElement row, bool stacked)
    {
        row.style.flexWrap = stacked ? Wrap.Wrap : Wrap.NoWrap;
        var join = row.Q<Button>("RoomJoinButton");
        if (join == null)
            return;
        join.style.width = stacked ? Length.Percent(100f) : 140f;
        join.style.marginLeft = stacked ? 17f : 12f;
        join.style.marginTop = stacked ? 8f : 0f;
    }

    private static Button CreateButton(string text, Action onClick, Color background)
    {
        var button = new Button(onClick) { text = text };
        button.style.minHeight = ButtonHeight;
        button.style.paddingLeft = 14f;
        button.style.paddingRight = 14f;
        button.style.paddingTop = 6f;
        button.style.paddingBottom = 6f;
        button.style.backgroundColor = background;
        button.style.color = BodyText;
        button.style.fontSize = 16;
        button.style.unityFontStyleAndWeight = FontStyle.Bold;
        button.style.unityTextAlign = TextAnchor.MiddleCenter;
        button.style.whiteSpace = WhiteSpace.Normal;
        button.style.marginLeft = 0f;
        button.style.marginRight = 0f;
        button.style.marginTop = 0f;
        button.style.marginBottom = 0f;
        ApplyBorder(button, Rgba(0.62f, 0.50f, 0.32f, 0.46f));
        ApplyRadius(button, 4f);
        var font = ResolveUiFont();
        if (font != null)
            button.style.unityFont = font;
        button.RegisterCallback<AttachToPanelEvent>(_ => StyleButtonInternals(button));
        RegisterButtonFeedback(button, background);
        return button;
    }

    private static TextField CreateTextField(string placeholder)
    {
        var field = new TextField();
        field.focusable = true;
        field.pickingMode = PickingMode.Position;
        field.style.height = TextFieldHeight;
        field.style.minHeight = TextFieldHeight;
        field.style.fontSize = 16;
        field.style.color = BodyText;
        field.style.backgroundColor = InputBackground;
        field.style.unityFontStyleAndWeight = FontStyle.Normal;
        field.style.unityTextAlign = TextAnchor.MiddleLeft;
        field.style.marginLeft = 0f;
        field.style.marginRight = 0f;
        field.style.marginTop = 0f;
        field.style.marginBottom = 0f;
        field.style.paddingTop = 0f;
        field.style.paddingBottom = 0f;
        field.tooltip = placeholder;
        field.label = string.Empty;
        ApplyBorder(field, Rgba(0.50f, 0.42f, 0.30f, 0.42f));
        ApplyRadius(field, 4f);
        var font = ResolveUiFont();
        if (font != null)
            field.style.unityFont = font;
        field.RegisterCallback<AttachToPanelEvent>(_ =>
        {
            StyleTextFieldInternals(field);
            field.schedule.Execute(() => StyleTextFieldInternals(field)).StartingIn(0);
        });
        return field;
    }

    private static void EnableFocusClearedHint(TextField field, string text)
    {
        var hint = new FocusClearedInputHint(text);
        field.userData = hint;
        field.RegisterCallback<FocusInEvent>(_ =>
        {
            if (!hint.IsShowing)
                return;

            hint.IsShowing = false;
            field.SetValueWithoutNotify(string.Empty);
            ApplyTextFieldTextColor(field, BodyText);
        });
        field.RegisterCallback<FocusOutEvent>(_ =>
        {
            if (string.IsNullOrWhiteSpace(field.value))
                ShowTextFieldHint(field, hint);
        });
        ShowTextFieldHint(field, hint);
    }

    private static void SetTextFieldValueOrHint(TextField? field, string? value)
    {
        if (field == null)
            return;

        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length == 0 && field.userData is FocusClearedInputHint hint)
        {
            ShowTextFieldHint(field, hint);
            return;
        }

        if (field.userData is FocusClearedInputHint existingHint)
            existingHint.IsShowing = false;
        field.SetValueWithoutNotify(normalized);
        ApplyTextFieldTextColor(field, BodyText);
    }

    private static string? ReadTextFieldValue(TextField? field)
    {
        if (field == null || field.userData is FocusClearedInputHint { IsShowing: true })
            return null;
        return field.value?.Trim();
    }

    private static void ShowTextFieldHint(TextField field, FocusClearedInputHint hint)
    {
        hint.IsShowing = true;
        field.SetValueWithoutNotify(hint.Text);
        ApplyTextFieldTextColor(field, MutedText);
    }

    private static Label LabelText(string text, int size, Color color, FontStyle style = FontStyle.Normal)
    {
        var label = new Label(text);
        label.style.fontSize = size;
        label.style.color = color;
        label.style.unityFontStyleAndWeight = style;
        label.style.marginLeft = 0f;
        label.style.marginRight = 0f;
        label.style.marginTop = 0f;
        label.style.marginBottom = 0f;
        var font = ResolveUiFont();
        if (font != null)
            label.style.unityFont = font;
        return label;
    }

    private static Label Pill(string text, Color accent)
    {
        var pill = LabelText(text, 12, BodyText, FontStyle.Bold);
        pill.style.minHeight = 24f;
        pill.style.paddingLeft = 8f;
        pill.style.paddingRight = 8f;
        pill.style.paddingTop = 3f;
        pill.style.paddingBottom = 3f;
        pill.style.marginLeft = 8f;
        pill.style.marginTop = 3f;
        pill.style.unityTextAlign = TextAnchor.MiddleCenter;
        pill.style.whiteSpace = WhiteSpace.Normal;
        pill.style.backgroundColor = Rgba(
            Mathf.Lerp(0.14f, accent.r, 0.10f),
            Mathf.Lerp(0.16f, accent.g, 0.10f),
            Mathf.Lerp(0.20f, accent.b, 0.10f),
            0.98f
        );
        ApplyBorder(pill, Rgba(accent.r, accent.g, accent.b, 0.70f));
        return pill;
    }

    private static void ApplyBorder(VisualElement element, Color color, float width = 1f)
    {
        element.style.borderTopWidth = width;
        element.style.borderRightWidth = width;
        element.style.borderBottomWidth = width;
        element.style.borderLeftWidth = width;
        element.style.borderTopColor = color;
        element.style.borderRightColor = color;
        element.style.borderBottomColor = color;
        element.style.borderLeftColor = color;
    }

    private static void ApplyRadius(VisualElement element, float radius)
    {
        element.style.borderTopLeftRadius = radius;
        element.style.borderTopRightRadius = radius;
        element.style.borderBottomRightRadius = radius;
        element.style.borderBottomLeftRadius = radius;
    }

    private static void RegisterButtonFeedback(Button button, Color normal)
    {
        var hover = Lighten(normal, 0.18f);
        var pressed = Darken(normal, 0.16f);
        button.RegisterCallback<MouseEnterEvent>(_ => button.style.backgroundColor = hover);
        button.RegisterCallback<MouseLeaveEvent>(_ => button.style.backgroundColor = normal);
        button.RegisterCallback<MouseDownEvent>(_ => button.style.backgroundColor = pressed);
        button.RegisterCallback<MouseUpEvent>(_ => button.style.backgroundColor = hover);
        button.RegisterCallback<FocusInEvent>(_ => ApplyBorder(button, Accent));
        button.RegisterCallback<FocusOutEvent>(_ => ApplyBorder(button, Border));
    }

    private static void RegisterHoverFeedback(VisualElement element, Color normal, Color hover)
    {
        element.RegisterCallback<MouseEnterEvent>(_ =>
        {
            if (element.userData is true)
                return;
            element.style.backgroundColor = hover;
        });
        element.RegisterCallback<MouseLeaveEvent>(_ =>
        {
            if (element.userData is true)
                return;
            element.style.backgroundColor = normal;
        });
    }

    private static void StyleButtonInternals(Button button)
    {
        var font = ResolveUiFont();
        foreach (var textElement in button.Query<TextElement>().ToList())
        {
            textElement.style.color = BodyText;
            textElement.style.fontSize = 16;
            textElement.style.unityFontStyleAndWeight = FontStyle.Bold;
            textElement.style.unityTextAlign = TextAnchor.MiddleCenter;
            textElement.style.whiteSpace = WhiteSpace.Normal;
            if (font != null)
                textElement.style.unityFont = font;
        }
    }

    private static void StyleVoiceLinkButton(Button button)
    {
        button.style.unityTextAlign = TextAnchor.MiddleCenter;
        foreach (var textElement in button.Query<TextElement>().ToList())
        {
            textElement.enableRichText = true;
            textElement.style.color = Accent;
            textElement.style.unityTextAlign = TextAnchor.MiddleCenter;
        }
    }

    private static void StyleTextFieldInternals(TextField field)
    {
        var textColor = field.userData is FocusClearedInputHint { IsShowing: true }
            ? MutedText
            : BodyText;
        field.style.color = textColor;
        field.style.unityTextAlign = TextAnchor.MiddleLeft;
        var font = ResolveUiFont();
        foreach (var className in new[]
                 {
                     "unity-text-input",
                     "unity-base-text-field__input",
                     "unity-text-field__input",
                 })
        {
            foreach (var textInput in field.Query<VisualElement>(className: className).ToList())
            {
                textInput.style.color = textColor;
                textInput.style.backgroundColor = InputBackground;
                textInput.style.fontSize = 16;
                textInput.style.height = Length.Percent(100f);
                textInput.style.minHeight = TextFieldHeight - 4f;
                textInput.style.marginTop = 0f;
                textInput.style.marginBottom = 0f;
                textInput.style.paddingLeft = 12f;
                textInput.style.paddingRight = 12f;
                textInput.style.paddingTop = 0f;
                textInput.style.paddingBottom = 0f;
                textInput.style.flexDirection = FlexDirection.Column;
                textInput.style.justifyContent = Justify.Center;
                textInput.style.alignItems = Align.Stretch;
                textInput.style.unityTextAlign = TextAnchor.MiddleLeft;
                if (font != null)
                    textInput.style.unityFont = font;
            }
        }

        foreach (var textElement in field.Query<TextElement>().ToList())
        {
            textElement.style.color = textColor;
            textElement.style.height = Length.Percent(100f);
            textElement.style.minHeight = TextFieldHeight - 4f;
            textElement.style.flexGrow = 1f;
            textElement.style.unityTextAlign = TextAnchor.MiddleLeft;
            textElement.style.marginTop = 0f;
            textElement.style.marginBottom = 0f;
            textElement.style.paddingLeft = 0f;
            textElement.style.paddingRight = 0f;
            textElement.style.paddingTop = 0f;
            textElement.style.paddingBottom = 0f;
            if (font != null)
                textElement.style.unityFont = font;
        }
    }

    private static void ApplyTextFieldTextColor(TextField field, Color color)
    {
        field.style.color = color;
        foreach (var textElement in field.Query<TextElement>().ToList())
            textElement.style.color = color;
    }

    private static Font? ResolveUiFont()
    {
        if (_resolvedUiFont != null)
            return _resolvedUiFont;

        try
        {
            foreach (var text in Resources.FindObjectsOfTypeAll<TextMeshProUGUI>())
            {
                if (text == null || text.font == null)
                    continue;

                var sourceFont = text.font.sourceFontFile;
                if (sourceFont != null)
                {
                    _resolvedUiFont = sourceFont;
                    return _resolvedUiFont;
                }
            }
        }
        catch
        {
            // Fall back to Unity's built-in dynamic font below.
        }

        try
        {
            _resolvedUiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
        catch
        {
            _resolvedUiFont = null;
        }

        return _resolvedUiFont;
    }

    private static Color Lighten(Color color, float amount) =>
        Rgba(
            Mathf.Lerp(color.r, 1f, amount),
            Mathf.Lerp(color.g, 1f, amount),
            Mathf.Lerp(color.b, 1f, amount),
            color.a
        );

    private static Color Darken(Color color, float amount) =>
        Rgba(
            Mathf.Lerp(color.r, 0f, amount),
            Mathf.Lerp(color.g, 0f, amount),
            Mathf.Lerp(color.b, 0f, amount),
            color.a
        );

    private static string FormatHostUserId(string? hostUserId) =>
        string.IsNullOrWhiteSpace(hostUserId)
            ? JbsLocalization.Get("player.unknown")
            : JbsLocalization.Get("tournament.room.host_id", hostUserId.Trim());

    private static Color Rgba(float r, float g, float b, float a) => new(r, g, b, a);

    private sealed class FocusClearedInputHint
    {
        internal FocusClearedInputHint(string text)
        {
            Text = text;
        }

        internal string Text { get; }
        internal bool IsShowing { get; set; }
    }

    private sealed class PendingRoomOpen
    {
        internal PendingRoomOpen(RoomEntry room, bool isHost, int attemptId)
        {
            Room = room;
            IsHost = isHost;
            AttemptId = attemptId;
        }

        internal RoomEntry Room { get; }
        internal bool IsHost { get; }
        internal int AttemptId { get; }
    }

    private sealed class NativeCreateRoomRequest
    {
        internal NativeCreateRoomRequest(
            string roomName,
            bool limitPlayers,
            int maxPlayers,
            bool autoStartOnFull)
        {
            RoomName = roomName;
            LimitPlayers = limitPlayers;
            MaxPlayers = maxPlayers;
            AutoStartOnFull = autoStartOnFull;
        }

        internal string RoomName { get; }
        internal bool LimitPlayers { get; }
        internal int MaxPlayers { get; }
        internal bool AutoStartOnFull { get; }
    }

    internal sealed class RoomEntry
    {
        internal RoomEntry(
            string id,
            string name,
            string hostName,
            string hostUserId,
            int currentPlayers,
            int maxPlayers,
            bool limitPlayers = false,
            bool autoStartOnFull = false,
            string voiceLink = "")
        {
            Id = id;
            Name = name;
            HostName = hostName;
            HostUserId = hostUserId;
            CurrentPlayers = currentPlayers;
            MaxPlayers = maxPlayers;
            LimitPlayers = limitPlayers;
            AutoStartOnFull = autoStartOnFull;
            VoiceLink = voiceLink;
        }

        internal string Id { get; }
        internal string Name { get; private set; }
        internal string HostName { get; }
        internal string HostUserId { get; }
        internal int CurrentPlayers { get; }
        internal int MaxPlayers { get; }
        internal bool LimitPlayers { get; }
        internal bool AutoStartOnFull { get; }
        internal string VoiceLink { get; private set; }

        internal void Rename(string name)
        {
            if (!string.IsNullOrWhiteSpace(name))
                Name = name.Trim();
        }

        internal void SetVoiceLink(string voiceLink) => VoiceLink = voiceLink.Trim();
    }

    private readonly struct PlayerEntry
    {
        internal PlayerEntry(string key, string? userId, string name)
        {
            Key = key;
            UserId = string.IsNullOrEmpty(userId) ? null : userId;
            Name = name;
        }

        internal string Key { get; }
        internal string? UserId { get; }
        internal string Name { get; }

        internal static PlayerEntry Synthetic(string key, string name) => new(key, null, name);

        internal static string MakeKey(string? userId, string name) =>
            !string.IsNullOrEmpty(userId) ? $"id:{userId}" : $"name:{name}";
    }

    private sealed class RoomRowView
    {
        internal RoomRowView(VisualElement root, RoomEntry entry)
        {
            Root = root;
            Entry = entry;
        }

        internal VisualElement Root { get; }
        internal RoomEntry Entry { get; }
    }
}

internal static class TournamentRoomVisualElementExtensions
{
    internal static void SetDisplay(this VisualElement element, bool visible)
    {
        element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
