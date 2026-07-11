#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BazaarPlusPlus.JBSMatch.Infrastructure;

/// <summary>
/// WebSocket client for tournament room chat.
/// Protocol (Go server):
///   Join flow: POST /match/join {code, name} → {chatUrl}  → WS chatUrl
///   Client → Server  {"type":"chat","text":"..."}
///   Server → Client  {"type":"welcome","roomCode":"...","count":N,"max":N}
///   Server → Client  {"type":"join","name":"...","count":N}
///   Server → Client  {"type":"leave","name":"...","count":N}
///   Server → Client  {"type":"chat","name":"...","text":"...","timestamp":N}
///   Server → Client  {"type":"error","code":"...","message":"..."}
/// </summary>
internal sealed class TournamentChatClient : IDisposable
{
    private const string LogCategory = "TournamentChatClient";
    private const int MaxPendingMessages = 256;
    private const int MaxIncomingMessageBytes = 64 * 1024;
    private const int MaxPlayerNameLength = 10;
    private static readonly TimeSpan DefaultHttpTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    private readonly ConcurrentQueue<ChatMessage> _incoming = new();
    private readonly HttpClient _httpClient = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private ClientWebSocket? _ws;
    private CancellationTokenSource? _cts;
    private Task? _receiveTask;
    private string _roomCode = "";
    private string _playerName = "";
    private int _incomingCount;
    private int _disposed;

    internal bool IsConnected => _ws?.State == WebSocketState.Open;
    internal string CurrentUserId { get; private set; } = "";
    internal bool IsCurrentPlayerHost { get; private set; }

    internal async Task<bool> ConnectAsync(
        string wsBaseUrl,
        string roomCode,
        string playerName,
        string roomName = "",
        bool limitPlayers = false,
        int maxPlayers = 30,
        bool autoStartOnFull = false)
    {
        ThrowIfDisposed();
        if (!string.IsNullOrWhiteSpace(_roomCode) && !string.IsNullOrWhiteSpace(CurrentUserId))
            await LeaveRoomAsync(wsBaseUrl).ConfigureAwait(false);
        else
            await DisconnectAsync().ConfigureAwait(false);

        var connectionCts = new CancellationTokenSource();
        _cts = connectionCts;
        _roomCode = roomCode;
        _playerName = playerName;
        CurrentUserId = "";
        IsCurrentPlayerHost = false;

        // Step 1: HTTP POST /match/join to obtain the WS chatUrl
        var httpBase = wsBaseUrl.TrimEnd('/')
            .Replace("wss://", "https://")
            .Replace("ws://",  "http://");

        var joinJson =
            $"{{\"code\":{JbsJson.Quote(roomCode)},\"name\":{JbsJson.Quote(playerName)},\"roomName\":{JbsJson.Quote(roomName)},\"limitPlayers\":{JsonBool(limitPlayers)},\"maxPlayers\":{maxPlayers},\"autoStartOnFull\":{JsonBool(autoStartOnFull)}}}";

        string chatUrl;
        try
        {
            using var resp = await PostJsonAsync(
                $"{httpBase}/match/join",
                joinJson,
                DefaultHttpTimeout,
                connectionCts.Token
            ).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                var errMsg = ParseErrorMessage(body) ?? $"HTTP {(int)resp.StatusCode}";
                JbsLog.Warn(LogCategory, $"Join rejected for room {roomCode}: {errMsg}");
                EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.join_failed", errMsg)));
                ReleaseFailedConnection(connectionCts, null);
                return false;
            }

            chatUrl = ParseJoinChatUrl(body);
            CurrentUserId = ParseJoinUserId(body);
            IsCurrentPlayerHost = ParseJoinIsHost(body);
            if (string.IsNullOrEmpty(chatUrl))
            {
                JbsLog.Error(LogCategory, $"Join response for room {roomCode} omitted chatUrl");
                EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.no_chat_url")));
                ReleaseFailedConnection(connectionCts, null);
                return false;
            }
        }
        catch (OperationCanceledException) when (connectionCts.IsCancellationRequested)
        {
            JbsLog.Debug(LogCategory, $"Join canceled for room {roomCode}");
            ReleaseFailedConnection(connectionCts, null);
            return false;
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"Join request failed for room {roomCode}", ex);
            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.connect_failed", ex.Message)));
            ReleaseFailedConnection(connectionCts, null);
            return false;
        }

        // Step 2: Connect WebSocket (userId and name are embedded in chatUrl query string)
        var socket = new ClientWebSocket();
        _ws = socket;
        try
        {
            await socket.ConnectAsync(new Uri(chatUrl), connectionCts.Token).ConfigureAwait(false);
            _receiveTask = ReceiveLoop(socket, connectionCts.Token, roomCode);
            JbsLog.Info(LogCategory, $"Connected to room {roomCode}");
            return true;
        }
        catch (OperationCanceledException) when (connectionCts.IsCancellationRequested)
        {
            JbsLog.Debug(LogCategory, $"WebSocket connect canceled for room {roomCode}");
            ReleaseFailedConnection(connectionCts, socket);
            return false;
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"WebSocket connect failed for room {roomCode}", ex);
            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.connect_failed", ex.Message)));
            ReleaseFailedConnection(connectionCts, socket);
            return false;
        }
    }

    private static string JsonBool(bool value) => value ? "true" : "false";

    internal async Task<bool> DisbandRoomAsync(string wsBaseUrl)
    {
        if (string.IsNullOrWhiteSpace(_roomCode) || string.IsNullOrWhiteSpace(CurrentUserId))
            return false;

        var roomCode = _roomCode;
        var userId = CurrentUserId;
        var playerName = _playerName;
        var httpBase = wsBaseUrl.TrimEnd('/')
            .Replace("wss://", "https://")
            .Replace("ws://",  "http://");
        var json =
            $"{{\"code\":{JbsJson.Quote(roomCode)},\"userId\":{JbsJson.Quote(userId)},\"name\":{JbsJson.Quote(playerName)}}}";

        try
        {
            using var resp = await PostJsonAsync(
                $"{httpBase}/match/disband",
                json,
                DefaultHttpTimeout
            ).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
                return true;

            var errMsg = ParseErrorMessage(body) ?? $"HTTP {(int)resp.StatusCode}";
            JbsLog.Warn(LogCategory, $"Disband rejected for room {roomCode}: {errMsg}");
            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.disband_failed", errMsg)));
            return false;
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"Disband request failed for room {roomCode}", ex);
            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.disband_failed", ex.Message)));
            return false;
        }
    }

    internal async Task<bool> RenameRoomAsync(string wsBaseUrl, string roomName)
    {
        if (string.IsNullOrWhiteSpace(_roomCode) || string.IsNullOrWhiteSpace(CurrentUserId))
            return false;

        var roomCode = _roomCode;
        var userId = CurrentUserId;
        var httpBase = wsBaseUrl.TrimEnd('/')
            .Replace("wss://", "https://")
            .Replace("ws://", "http://");
        var json =
            $"{{\"code\":{JbsJson.Quote(roomCode)},\"userId\":{JbsJson.Quote(userId)},\"roomName\":{JbsJson.Quote(roomName)}}}";

        try
        {
            using var resp = await PostJsonAsync(
                $"{httpBase}/match/rename",
                json,
                DefaultHttpTimeout
            ).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
                return true;

            var errMsg = ParseErrorMessage(body) ?? $"HTTP {(int)resp.StatusCode}";
            JbsLog.Warn(LogCategory, $"Rename rejected for room {roomCode}: {errMsg}");
            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.rename_failed", errMsg)));
            return false;
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"Rename request failed for room {roomCode}", ex);
            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.rename_failed", ex.Message)));
            return false;
        }
    }

    internal async Task<bool> UpdateVoiceLinkAsync(string wsBaseUrl, string voiceLink)
    {
        if (string.IsNullOrWhiteSpace(_roomCode) || string.IsNullOrWhiteSpace(CurrentUserId))
            return false;

        var roomCode = _roomCode;
        var userId = CurrentUserId;
        var httpBase = wsBaseUrl.TrimEnd('/')
            .Replace("wss://", "https://")
            .Replace("ws://", "http://");
        var json =
            $"{{\"code\":{JbsJson.Quote(roomCode)},\"userId\":{JbsJson.Quote(userId)},\"voiceLink\":{JbsJson.Quote(voiceLink)}}}";

        try
        {
            using var resp = await PostJsonAsync(
                $"{httpBase}/match/voice-link",
                json,
                DefaultHttpTimeout
            ).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
                return true;

            var errMsg = ParseErrorMessage(body) ?? $"HTTP {(int)resp.StatusCode}";
            JbsLog.Warn(LogCategory, $"Voice link update rejected for room {roomCode}: {errMsg}");
            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.voice_link_update_failed", errMsg)));
            return false;
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"Voice link update failed for room {roomCode}", ex);
            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.voice_link_update_failed", ex.Message)));
            return false;
        }
    }

    internal async Task<bool> LeaveRoomAsync(string wsBaseUrl)
    {
        if (string.IsNullOrWhiteSpace(_roomCode) || string.IsNullOrWhiteSpace(CurrentUserId))
        {
            await DisconnectAsync().ConfigureAwait(false);
            return false;
        }

        var roomCode = _roomCode;
        var userId = CurrentUserId;
        var httpBase = wsBaseUrl.TrimEnd('/')
            .Replace("wss://", "https://")
            .Replace("ws://",  "http://");
        var json =
            $"{{\"code\":{JbsJson.Quote(roomCode)},\"userId\":{JbsJson.Quote(userId)}}}";

        var ok = false;
        try
        {
            using var resp = await PostJsonAsync(
                $"{httpBase}/match/leave",
                json,
                DefaultHttpTimeout
            ).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                ok = true;
            }
            else
            {
                var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                var errMsg = ParseErrorMessage(body) ?? $"HTTP {(int)resp.StatusCode}";
                JbsLog.Warn(LogCategory, $"Leave rejected for room {roomCode}: {errMsg}");
                EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.leave_failed", errMsg)));
            }
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"Leave request failed for room {roomCode}", ex);
            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.leave_failed", ex.Message)));
        }

        await DisconnectAsync().ConfigureAwait(false);
        return ok;
    }

    internal void SendChatMessage(string text)
    {
        if (_ws?.State != WebSocketState.Open)
            return;
        var json = $"{{\"type\":\"chat\",\"text\":{JbsJson.Quote(text)}}}";
        _ = SendChatMessageAsync(json);
    }

    private async Task SendChatMessageAsync(string json)
    {
        try
        {
            await SendRawAsync(json).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            JbsLog.Debug(LogCategory, "Chat send canceled because the connection is closing");
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"Chat send failed for room {_roomCode}", ex);
            EnqueueIncoming(ChatMessage.System(
                JbsLocalization.Get("tournament.error.send_failed", ex.Message)));
        }
    }

    internal bool TryDequeue(out ChatMessage message)
    {
        if (!_incoming.TryDequeue(out message))
            return false;
        Interlocked.Decrement(ref _incomingCount);
        return true;
    }

    // ---- Private ----

    private async Task ReceiveLoop(ClientWebSocket socket, CancellationToken ct, string roomCode)
    {
        var buffer = new byte[8192];
        try
        {
            while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                using var message = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        if (!ct.IsCancellationRequested)
                            EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.chat.disconnected")));
                        return;
                    }

                    if (result.Count > 0)
                    {
                        if (message.Length + result.Count > MaxIncomingMessageBytes)
                            throw new InvalidDataException($"Incoming WebSocket message exceeded {MaxIncomingMessageBytes} bytes.");
                        message.Write(buffer, 0, result.Count);
                    }
                }
                while (!result.EndOfMessage && !ct.IsCancellationRequested);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    if (!ct.IsCancellationRequested)
                        EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.chat.disconnected")));
                    break;
                }

                var json = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                EnqueueParsedMessages(json);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            JbsLog.Debug(LogCategory, $"Receive loop canceled for room {roomCode}");
        }
        catch (Exception ex)
        {
            JbsLog.Error(LogCategory, $"WebSocket receive failed for room {roomCode}", ex);
            if (!ct.IsCancellationRequested)
                EnqueueIncoming(ChatMessage.System(JbsLocalization.Get("tournament.error.connection_error", ex.Message)));
        }
    }

    private async Task SendRawAsync(string json)
    {
        var socket = _ws;
        var cts = _cts;
        if (socket?.State != WebSocketState.Open || cts == null)
            throw new InvalidOperationException("Chat connection is not open.");

        await _sendGate.WaitAsync(cts.Token).ConfigureAwait(false);
        try
        {
            if (!ReferenceEquals(socket, _ws) || socket.State != WebSocketState.Open)
                throw new InvalidOperationException("Chat connection changed before send.");
            var bytes = Encoding.UTF8.GetBytes(json);
            await socket.SendAsync(
                new ArraySegment<byte>(bytes),
                WebSocketMessageType.Text,
                true,
                cts.Token
            ).ConfigureAwait(false);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private async Task<HttpResponseMessage> PostJsonAsync(
        string url,
        string json,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await _httpClient.PostAsync(url, content, timeoutCts.Token).ConfigureAwait(false);
    }

    private void EnqueueIncoming(ChatMessage message)
    {
        if (Volatile.Read(ref _disposed) != 0)
            return;

        _incoming.Enqueue(message);
        var count = Interlocked.Increment(ref _incomingCount);
        while (count > MaxPendingMessages && _incoming.TryDequeue(out _))
            count = Interlocked.Decrement(ref _incomingCount);
    }

    private void ReleaseFailedConnection(CancellationTokenSource cts, ClientWebSocket? socket)
    {
        if (ReferenceEquals(_cts, cts))
        {
            _cts = null;
            _ws = null;
            _receiveTask = null;
            CurrentUserId = "";
            IsCurrentPlayerHost = false;
        }

        try
        {
            cts.Cancel();
            socket?.Abort();
            socket?.Dispose();
        }
        catch (Exception ex)
        {
            JbsLog.Warn(LogCategory, $"Failed to release a failed connection: {ex.Message}");
        }
        finally
        {
            cts.Dispose();
        }
    }

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0)
            throw new ObjectDisposedException(nameof(TournamentChatClient));
    }

    private static string ParseJoinChatUrl(string json)
    {
        return JbsJson.TryParseObject(json, out var obj)
            ? JbsJson.String(obj, "chatUrl") ?? string.Empty
            : string.Empty;
    }

    private static string ParseJoinUserId(string json)
    {
        return JbsJson.TryParseObject(json, out var obj)
            ? JbsJson.String(obj, "userId") ?? string.Empty
            : string.Empty;
    }

    private static bool ParseJoinIsHost(string json)
    {
        return JbsJson.TryParseObject(json, out var obj)
            && obj.TryGetValue("isHost", out var value)
            && value is bool isHost
            && isHost;
    }

    private static string? ParseErrorMessage(string json)
    {
        if (!JbsJson.TryParseObject(json, out var obj))
            return null;

        return JbsJson.String(obj, "error")
            ?? JbsJson.String(obj, "message")
            ?? JbsJson.String(obj, "code");
    }

    private void EnqueueParsedMessages(string json)
    {
        if (!JbsJson.TryParseObject(json, out var obj))
        {
            EnqueueIncoming(ChatMessage.System(json));
            return;
        }

        var type = JbsJson.String(obj, "type") ?? string.Empty;
        if (type == "history")
        {
            if (obj.TryGetValue("messages", out var messagesValue)
                && messagesValue is System.Collections.Generic.List<object?> messages)
            {
                foreach (var item in messages)
                    if (item is System.Collections.Generic.Dictionary<string, object?> messageObj)
                        EnqueueIncoming(ParseMessageObject(messageObj));
            }
            return;
        }

        EnqueueIncoming(ParseMessageObject(obj));
    }

    private ChatMessage ParseMessageObject(System.Collections.Generic.Dictionary<string, object?> obj)
    {
        var type = JbsJson.String(obj, "type") ?? string.Empty;
        var userId = JbsJson.String(obj, "userId");
        var name = JbsJson.String(obj, "name");
        var count = JbsJson.Int(obj, "count", -1);
        var max = JbsJson.Int(obj, "max", -1);

        switch (type)
        {
            case "welcome":
            {
                var roomCode = JbsJson.String(obj, "roomCode") ?? _roomCode;
                var roomName = JbsJson.String(obj, "roomName");
                var voiceLink = JbsJson.String(obj, "voiceLink") ?? string.Empty;
                if (obj.TryGetValue("isHost", out var isHostValue) && isHostValue is bool isHost)
                    IsCurrentPlayerHost = isHost;
                return ChatMessage.Welcome(
                    userId,
                    _playerName,
                    count,
                    max,
                    ParsePlayers(obj),
                    JbsLocalization.Get("tournament.chat.connected", roomCode, Math.Max(count, 0), Math.Max(max, 0)),
                    roomName,
                    roomCode,
                    voiceLink);
            }
            case "join":
            {
                name = ResolveDisplayName(userId, name);
                return ChatMessage.Join(userId, name, count, JbsLocalization.Get("tournament.chat.system_joined", name));
            }
            case "leave":
            {
                name = ResolveDisplayName(userId, name);
                return ChatMessage.Leave(userId, name, count, JbsLocalization.Get("tournament.chat.system_left", name));
            }
            case "chat":
            {
                name = ResolveDisplayName(userId, name);
                var text = JbsJson.String(obj, "text") ?? "";
                return ChatMessage.Chat(userId, name, text);
            }
            case "error":
            {
                var message = JbsJson.String(obj, "message") ?? JbsLocalization.Get("tournament.error.unknown");
                return ChatMessage.System(JbsLocalization.Get("tournament.error.server_error", message));
            }
            case "disband":
            {
                var message = JbsJson.String(obj, "message")
                    ?? JbsLocalization.Get("tournament.chat.room_disbanded");
                return ChatMessage.RoomDisbanded(message);
            }
            case "rename":
            {
                var roomName = JbsJson.String(obj, "roomName") ?? string.Empty;
                var oldRoomName = JbsJson.String(obj, "oldRoomName") ?? string.Empty;
                var roomCode = JbsJson.String(obj, "roomCode") ?? _roomCode;
                return ChatMessage.RoomRenamed(
                    roomCode,
                    roomName,
                    JbsLocalization.Get("tournament.chat.room_renamed", oldRoomName, roomName));
            }
            case "voice_link":
            {
                var voiceLink = JbsJson.String(obj, "voiceLink") ?? string.Empty;
                var roomCode = JbsJson.String(obj, "roomCode") ?? _roomCode;
                var displayText = string.IsNullOrEmpty(voiceLink)
                    ? JbsLocalization.Get("tournament.chat.voice_link_cleared")
                    : JbsLocalization.Get("tournament.chat.voice_link_updated");
                return ChatMessage.VoiceLinkUpdated(roomCode, voiceLink, displayText);
            }
            default:
                return ChatMessage.System(type);
        }
    }

    private static IReadOnlyList<ChatPlayer> ParsePlayers(Dictionary<string, object?> obj)
    {
        if (!obj.TryGetValue("players", out var value) || value is not List<object?> rawPlayers)
            return Array.Empty<ChatPlayer>();

        var players = new List<ChatPlayer>(rawPlayers.Count);
        foreach (var item in rawPlayers)
        {
            if (item is not Dictionary<string, object?> playerObj)
                continue;

            var userId = JbsJson.String(playerObj, "userId") ?? string.Empty;
            var name = JbsJson.String(playerObj, "name") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(userId) && string.IsNullOrWhiteSpace(name))
                continue;

            players.Add(new ChatPlayer(userId, ResolveDisplayName(userId, name)));
        }

        return players;
    }

    private static string ResolveDisplayName(string? userId, string? name)
    {
        var trimmed = StripHeroSuffix(name?.Trim() ?? string.Empty);
        var fallback = JbsLocalization.Get("player.fallback");
        if (string.IsNullOrWhiteSpace(trimmed)
            || string.Equals(trimmed, fallback, StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Player", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "玩家", StringComparison.OrdinalIgnoreCase)
            || LooksLikeOpaqueAccountId(trimmed))
            return JbsLocalization.Get("player.unknown");

        // A readable name that is merely too long should be shown truncated,
        // never collapsed to "unknown".
        return Truncate(trimmed, MaxPlayerNameLength);
    }

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
            return value;

        var end = maxLength;
        if (char.IsHighSurrogate(value[end - 1]))
            end--;
        return value.Substring(0, end);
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

        if (compactLength >= 28 && alphaNumericCount >= 24)
            return true;

        return compactLength >= 18 && hexOrSeparatorCount == compactLength;
    }

    internal async Task DisconnectAsync()
    {
        var socket = _ws;
        var cts = _cts;
        var receiveTask = _receiveTask;
        var roomCode = _roomCode;

        _ws = null;
        _cts = null;
        _receiveTask = null;
        _roomCode = "";
        _playerName = "";
        CurrentUserId = "";
        IsCurrentPlayerHost = false;

        if (socket == null && cts == null)
            return;

        cts?.Cancel();
        if (socket != null)
        {
            using var closeCts = new CancellationTokenSource(CloseTimeout);
            var sendGateTaken = false;
            try
            {
                await _sendGate.WaitAsync(closeCts.Token).ConfigureAwait(false);
                sendGateTaken = true;
                if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                {
                    await socket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "leaving",
                        closeCts.Token
                    ).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                JbsLog.Warn(LogCategory, $"Timed out closing WebSocket for room {roomCode}");
                socket.Abort();
            }
            catch (Exception ex)
            {
                JbsLog.Warn(LogCategory, $"WebSocket close failed for room {roomCode}: {ex.Message}");
                socket.Abort();
            }
            finally
            {
                if (sendGateTaken)
                    _sendGate.Release();
            }
        }

        if (receiveTask != null)
        {
            try
            {
                var completed = await Task.WhenAny(
                    receiveTask,
                    Task.Delay(CloseTimeout)
                ).ConfigureAwait(false);
                if (!ReferenceEquals(completed, receiveTask))
                {
                    JbsLog.Warn(LogCategory, $"Receive loop did not stop in time for room {roomCode}");
                    socket?.Abort();
                }
                else
                {
                    await receiveTask.ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                JbsLog.Warn(LogCategory, $"Receive loop shutdown failed for room {roomCode}: {ex.Message}");
            }
        }

        socket?.Dispose();
        cts?.Dispose();
        JbsLog.Info(LogCategory, $"Disconnected from room {roomCode}");
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        var socket = _ws;
        var cts = _cts;
        _ws = null;
        _cts = null;
        _receiveTask = null;
        try
        {
            cts?.Cancel();
        }
        catch (Exception ex)
        {
            JbsLog.Warn(LogCategory, $"Cancellation during dispose failed: {ex.Message}");
        }
        try
        {
            socket?.Abort();
            socket?.Dispose();
        }
        catch (Exception ex)
        {
            JbsLog.Warn(LogCategory, $"WebSocket dispose failed: {ex.Message}");
        }
        try
        {
            cts?.Dispose();
        }
        catch (Exception ex)
        {
            JbsLog.Warn(LogCategory, $"Cancellation source dispose failed: {ex.Message}");
        }
        try
        {
            _httpClient.Dispose();
        }
        catch (Exception ex)
        {
            JbsLog.Warn(LogCategory, $"HTTP client dispose failed: {ex.Message}");
        }
        try
        {
            _sendGate.Dispose();
        }
        catch (Exception ex)
        {
            JbsLog.Warn(LogCategory, $"SemaphoreSlim dispose failed: {ex.Message}");
        }

        while (_incoming.TryDequeue(out _)) { }
        Interlocked.Exchange(ref _incomingCount, 0);
    }
}

internal readonly struct ChatPlayer
{
    internal ChatPlayer(string userId, string name)
    {
        UserId = string.IsNullOrWhiteSpace(userId) ? null : userId;
        Name = name;
    }

    internal string? UserId { get; }
    internal string Name { get; }
}

internal readonly struct ChatMessage
{
    private ChatMessage(string? fromUserId, string from, string text, bool isSystem, string? eventPlayerId, string? eventPlayerName, bool isJoin, int playerCount, int maxPlayers, bool isRoomDisbanded, IReadOnlyList<ChatPlayer>? players = null, string? roomName = null, bool isRoomRenamed = false, string? roomCode = null, string? voiceLink = null, bool isVoiceLinkUpdated = false)
    {
        FromUserId = fromUserId;
        From = from;
        Text = text;
        IsSystem = isSystem;
        EventPlayerId = eventPlayerId;
        EventPlayerName = eventPlayerName;
        IsJoinEvent = isJoin;
        PlayerCount = playerCount;
        MaxPlayers = maxPlayers;
        IsRoomDisbanded = isRoomDisbanded;
        Players = players ?? Array.Empty<ChatPlayer>();
        RoomName = roomName;
        IsRoomRenamed = isRoomRenamed;
        RoomCode = roomCode;
        VoiceLink = voiceLink;
        IsVoiceLinkUpdated = isVoiceLinkUpdated;
    }

    internal static ChatMessage System(string text) =>
        new(null, "", text, true, null, null, false, -1, -1, false);

    internal static ChatMessage Welcome(string? userId, string playerName, int count, int max, IReadOnlyList<ChatPlayer> players, string displayText, string? roomName, string roomCode, string voiceLink) =>
        new(null, "", displayText, true, userId, playerName, true, count, max, false, players, roomName, false, roomCode, voiceLink);

    internal static ChatMessage Join(string? userId, string playerName, int count, string displayText) =>
        new(null, "", displayText, true, userId, playerName, true, count, -1, false);

    internal static ChatMessage Leave(string? userId, string playerName, int count, string displayText) =>
        new(null, "", displayText, true, userId, playerName, false, count, -1, false);

    internal static ChatMessage Chat(string? fromUserId, string from, string text) =>
        new(fromUserId, from, text, false, null, null, false, -1, -1, false);

    internal static ChatMessage RoomDisbanded(string displayText) =>
        new(null, "", displayText, true, null, null, false, -1, -1, true);

    internal static ChatMessage RoomRenamed(string roomCode, string roomName, string displayText) =>
        new(null, "", displayText, true, null, null, false, -1, -1, false, null, roomName, true, roomCode);

    internal static ChatMessage VoiceLinkUpdated(string roomCode, string voiceLink, string displayText) =>
        new(null, "", displayText, true, null, null, false, -1, -1, false, null, null, false, roomCode, voiceLink, true);

    internal string? FromUserId { get; }
    internal string From { get; }
    internal string Text { get; }
    internal bool IsSystem { get; }

    /// <summary>Non-null for join/leave events; use IsJoinEvent to distinguish.</summary>
    internal string? EventPlayerId { get; }
    internal string? EventPlayerName { get; }

    /// <summary>true = player joined, false = player left. Only meaningful when EventPlayerName != null.</summary>
    internal bool IsJoinEvent { get; }
    internal int PlayerCount { get; }
    internal int MaxPlayers { get; }
    internal bool IsRoomDisbanded { get; }
    internal bool IsRoomRenamed { get; }
    internal string? RoomName { get; }
    internal string? RoomCode { get; }
    internal string? VoiceLink { get; }
    internal bool IsVoiceLinkUpdated { get; }
    internal IReadOnlyList<ChatPlayer> Players { get; }
}
