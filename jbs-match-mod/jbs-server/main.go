package main

import (
	"bufio"
	"crypto/rand"
	"encoding/hex"
	"encoding/json"
	"flag"
	"fmt"
	"io"
	"log"
	"net"
	"net/http"
	"net/url"
	"os"
	"regexp"
	"runtime"
	"runtime/debug"
	"strings"
	"sync"
	"sync/atomic"
	"time"
	"unicode"
	"unicode/utf8"

	"github.com/gorilla/websocket"
)

const (
	maxPlayersPerRoom  = 30
	maxNameLength      = 20
	maxVoiceLinkLength = 500
	maxTextLength      = 500
	maxChatHistory     = 50
	maxErrorLogBytes   = 64 * 1024
	maxHTTPBodyBytes   = 16 * 1024
	maxWSMessageBytes  = 8 * 1024
	wsWriteTimeout     = 5 * time.Second
	wsPongWait         = 90 * time.Second
	wsPingInterval     = 30 * time.Second
	roomListGrace      = 5 * time.Second
)

var roomCodeRe = regexp.MustCompile(`^[A-Z0-9]{6}$`)
var userIDRe = regexp.MustCompile(`^[A-Za-z0-9_-]{1,128}$`)
var allowedChatPunctuation = map[rune]struct{}{
	'，': {}, '。': {}, '！': {}, '？': {}, '、': {},
	'：': {}, '；': {}, '—': {},
	',': {}, '.': {}, '!': {}, '?': {}, ':': {}, ';': {},
	'_': {}, '-': {}, '"': {},
}
var globalErrLog *log.Logger

func validateChatText(text string) (string, bool) {
	if text == "" || len([]rune(text)) > maxTextLength {
		return text, false
	}

	for _, r := range text {
		if unicode.IsLetter(r) || unicode.IsNumber(r) || r == ' ' {
			continue
		}
		if _, ok := allowedChatPunctuation[r]; ok {
			continue
		}
		return text, false
	}
	text = strings.TrimSpace(text)
	if text == "" {
		return text, false
	}
	return text, true
}

func validatePlainText(text string, maxLength int) (string, bool) {
	text = strings.TrimSpace(text)
	if text == "" || !utf8.ValidString(text) || len([]rune(text)) > maxLength {
		return text, false
	}
	for _, r := range text {
		if unicode.IsControl(r) ||
			unicode.In(r, unicode.Cf, unicode.Zl, unicode.Zp, unicode.Cs) {
			return text, false
		}
	}
	return text, true
}

func errorfGlobal(format string, args ...interface{}) {
	if globalErrLog != nil {
		globalErrLog.Printf(format, args...)
		return
	}
	log.Printf(format, args...)
}

// ── Data types ────────────────────────────────────────────────

type Player struct {
	UserID string `json:"userId"`
	Name   string `json:"name"`
}

type roomMeta struct {
	Code            string
	Name            string
	HostName        string
	HostUserID      string
	VoiceLink       string
	LimitPlayers    bool
	MaxPlayers      int
	AutoStartOnFull bool
	System          bool
	ReportedCount   int
	CreatedAt       time.Time
}

func validateVoiceLink(value string) (string, bool) {
	value = strings.TrimSpace(value)
	if value == "" {
		return "", true
	}
	if !utf8.ValidString(value) || len([]rune(value)) > maxVoiceLinkLength {
		return value, false
	}
	parsed, err := url.ParseRequestURI(value)
	if err != nil || parsed.Host == "" || (parsed.Scheme != "http" && parsed.Scheme != "https") {
		return value, false
	}
	return value, true
}

func (m *roomMeta) effectiveMaxPlayers() int {
	if m != nil && m.LimitPlayers && m.MaxPlayers > 0 && m.MaxPlayers <= maxPlayersPerRoom {
		return m.MaxPlayers
	}
	return maxPlayersPerRoom
}

// ── Match room (HTTP, tracks player list per room) ────────────

type matchRoom struct {
	mu      sync.RWMutex
	players map[string]Player
}

func (r *matchRoom) join(name string, maxPlayers int) (Player, error) {
	r.mu.Lock()
	defer r.mu.Unlock()
	if maxPlayers <= 0 || maxPlayers > maxPlayersPerRoom {
		maxPlayers = maxPlayersPerRoom
	}
	if len(r.players) >= maxPlayers {
		return Player{}, fmt.Errorf("ROOM_FULL")
	}
	b := make([]byte, 4)
	if _, err := rand.Read(b); err != nil {
		return Player{}, fmt.Errorf("USER_ID_RANDOM_FAILED: %w", err)
	}
	p := Player{UserID: hex.EncodeToString(b), Name: name}
	r.players[p.UserID] = p
	return p, nil
}

func (r *matchRoom) leave(userID string) bool {
	r.mu.Lock()
	defer r.mu.Unlock()
	if _, ok := r.players[userID]; !ok {
		return false
	}
	delete(r.players, userID)
	return true
}

func (r *matchRoom) count() int {
	r.mu.RLock()
	defer r.mu.RUnlock()
	return len(r.players)
}

func (r *matchRoom) snapshot() (int, []Player) {
	r.mu.RLock()
	defer r.mu.RUnlock()
	ps := make([]Player, 0, len(r.players))
	for _, p := range r.players {
		ps = append(ps, p)
	}
	return len(ps), ps
}

// ── Chat room (WebSocket) ─────────────────────────────────────

type chatSession struct {
	writeMu sync.Mutex
	conn    *websocket.Conn
	player  Player
}

func (s *chatSession) writeJSON(v interface{}) error {
	s.writeMu.Lock()
	defer s.writeMu.Unlock()
	if err := s.conn.SetWriteDeadline(time.Now().Add(wsWriteTimeout)); err != nil {
		return err
	}
	defer s.conn.SetWriteDeadline(time.Time{})
	return s.conn.WriteJSON(v)
}

func (s *chatSession) writeMessage(messageType int, data []byte) error {
	s.writeMu.Lock()
	defer s.writeMu.Unlock()
	if err := s.conn.SetWriteDeadline(time.Now().Add(wsWriteTimeout)); err != nil {
		return err
	}
	defer s.conn.SetWriteDeadline(time.Time{})
	return s.conn.WriteMessage(messageType, data)
}

func (s *chatSession) close() error {
	s.writeMu.Lock()
	defer s.writeMu.Unlock()
	return s.conn.Close()
}

func (s *chatSession) writePing() error {
	s.writeMu.Lock()
	defer s.writeMu.Unlock()
	return s.conn.WriteControl(
		websocket.PingMessage,
		nil,
		time.Now().Add(wsWriteTimeout),
	)
}

type chatMessage struct {
	Type      string `json:"type"`
	UserID    string `json:"userId"`
	Name      string `json:"name"`
	Text      string `json:"text"`
	Timestamp int64  `json:"timestamp"`
}

type chatRoom struct {
	mu       sync.Mutex
	sessions map[string]*chatSession
	history  []chatMessage
}

func (r *chatRoom) add(s *chatSession) int {
	r.mu.Lock()
	defer r.mu.Unlock()
	r.sessions[s.player.UserID] = s
	return len(r.sessions)
}

func (r *chatRoom) remove(userID string) (Player, int, bool) {
	r.mu.Lock()
	defer r.mu.Unlock()
	s, ok := r.sessions[userID]
	if !ok {
		return Player{}, 0, false
	}
	delete(r.sessions, userID)
	return s.player, len(r.sessions), true
}

func (r *chatRoom) count() int {
	r.mu.Lock()
	defer r.mu.Unlock()
	return len(r.sessions)
}

func (r *chatRoom) playerSnapshot() []Player {
	r.mu.Lock()
	defer r.mu.Unlock()
	players := make([]Player, 0, len(r.sessions))
	for _, s := range r.sessions {
		players = append(players, s.player)
	}
	return players
}

func (r *chatRoom) appendHistory(msg chatMessage) {
	r.mu.Lock()
	defer r.mu.Unlock()
	r.history = append(r.history, msg)
	if len(r.history) > maxChatHistory {
		copy(r.history, r.history[len(r.history)-maxChatHistory:])
		r.history = r.history[:maxChatHistory]
	}
}

func (r *chatRoom) historySnapshot() []chatMessage {
	r.mu.Lock()
	defer r.mu.Unlock()
	history := make([]chatMessage, len(r.history))
	copy(history, r.history)
	return history
}

func (r *chatRoom) broadcast(v interface{}, excludeID string) {
	data, err := json.Marshal(v)
	if err != nil {
		errorfGlobal("broadcast marshal failed: %v", err)
		return
	}
	r.mu.Lock()
	sessions := make([]*chatSession, 0, len(r.sessions))
	for uid, s := range r.sessions {
		if uid == excludeID {
			continue
		}
		sessions = append(sessions, s)
	}
	r.mu.Unlock()

	for _, s := range sessions {
		if err := s.writeMessage(websocket.TextMessage, data); err != nil {
			errorfGlobal("broadcast write failed user=%s: %v", s.player.UserID, err)
		}
	}
}

func (r *chatRoom) disband(code string) int {
	r.mu.Lock()
	sessions := make([]*chatSession, 0, len(r.sessions))
	for _, s := range r.sessions {
		sessions = append(sessions, s)
	}
	r.sessions = make(map[string]*chatSession)
	r.mu.Unlock()

	msg := map[string]interface{}{
		"type":     "disband",
		"roomCode": code,
		"message":  "房间已由房主解散",
	}
	for _, s := range sessions {
		if err := s.writeJSON(msg); err != nil {
			errorfGlobal("disband notification failed user=%s: %v", s.player.UserID, err)
		}
		if err := s.close(); err != nil {
			errorfGlobal("disband close failed user=%s: %v", s.player.UserID, err)
		}
	}
	return len(sessions)
}

// ── Server ────────────────────────────────────────────────────

type server struct {
	mu               sync.Mutex
	matchRooms       map[string]*matchRoom
	chatRooms        map[string]*chatRoom
	roomMetas        map[string]*roomMeta
	upgrader         websocket.Upgrader
	errLog           *log.Logger
	errorLogPath     string
	startedAt        time.Time
	totalRequests    atomic.Uint64
	inFlightRequests atomic.Int64
}

func newServer(errLog *log.Logger, errorLogPath string) *server {
	return &server{
		matchRooms:   make(map[string]*matchRoom),
		chatRooms:    make(map[string]*chatRoom),
		roomMetas:    make(map[string]*roomMeta),
		upgrader:     websocket.Upgrader{CheckOrigin: func(*http.Request) bool { return true }},
		errLog:       errLog,
		errorLogPath: strings.TrimSpace(errorLogPath),
		startedAt:    time.Now(),
	}
}

func (s *server) errorf(format string, args ...interface{}) {
	if s.errLog != nil {
		s.errLog.Printf(format, args...)
		return
	}
	log.Printf(format, args...)
}

func (s *server) getOrCreateMatchRoom(code string) *matchRoom {
	s.mu.Lock()
	defer s.mu.Unlock()
	if r, ok := s.matchRooms[code]; ok {
		return r
	}
	r := &matchRoom{players: make(map[string]Player)}
	s.matchRooms[code] = r
	return r
}

func (s *server) getOrCreateChatRoom(code string) *chatRoom {
	s.mu.Lock()
	defer s.mu.Unlock()
	if r, ok := s.chatRooms[code]; ok {
		return r
	}
	r := &chatRoom{sessions: make(map[string]*chatSession)}
	s.chatRooms[code] = r
	return r
}

func (s *server) cleanupRoomIfEmpty(code string) {
	if s.deleteRoomIfNoChatParticipants(code) {
		log.Printf("[%s] room reclaimed: no chat participants", code)
	}
}

func (s *server) deleteRoomIfNoChatParticipants(code string) bool {
	s.mu.Lock()
	cr := s.chatRooms[code]
	if cr == nil {
		delete(s.matchRooms, code)
		delete(s.roomMetas, code)
		s.mu.Unlock()
		return true
	}
	s.mu.Unlock()

	cr.mu.Lock()
	defer cr.mu.Unlock()
	if len(cr.sessions) > 0 {
		return false
	}

	s.mu.Lock()
	defer s.mu.Unlock()
	if s.chatRooms[code] != cr {
		return false
	}
	delete(s.matchRooms, code)
	delete(s.chatRooms, code)
	delete(s.roomMetas, code)
	return true
}

func (s *server) cleanupStaleLobbyRooms(now time.Time) {
	s.mu.Lock()
	type candidate struct {
		code string
		meta roomMeta
		cr   *chatRoom
	}
	candidates := make([]candidate, 0, len(s.roomMetas))
	for code, meta := range s.roomMetas {
		if meta == nil || meta.System {
			continue
		}
		candidates = append(candidates, candidate{code: code, meta: *meta, cr: s.chatRooms[code]})
	}
	s.mu.Unlock()

	staleCodes := make([]string, 0)
	for _, c := range candidates {
		if c.cr != nil {
			continue
		}
		withinJoinGrace := c.meta.ReportedCount > 0 &&
			!c.meta.CreatedAt.IsZero() &&
			now.Sub(c.meta.CreatedAt) < roomListGrace
		if !withinJoinGrace {
			staleCodes = append(staleCodes, c.code)
		}
	}

	reclaimedCodes := make([]string, 0, len(staleCodes))
	for _, code := range staleCodes {
		s.mu.Lock()
		meta := s.roomMetas[code]
		isSystem := meta != nil && meta.System
		withinJoinGrace := meta != nil &&
			meta.ReportedCount > 0 &&
			!meta.CreatedAt.IsZero() &&
			now.Sub(meta.CreatedAt) < roomListGrace
		s.mu.Unlock()
		if meta == nil || isSystem || withinJoinGrace {
			continue
		}
		if s.deleteRoomIfNoChatParticipants(code) {
			reclaimedCodes = append(reclaimedCodes, code)
		}
	}

	for _, code := range reclaimedCodes {
		log.Printf("[%s] room reclaimed: stale lobby without chat participants", code)
	}
}

// ── HTTP handlers ─────────────────────────────────────────────

func writeJSON(w http.ResponseWriter, status int, v interface{}) {
	w.Header().Set("Content-Type", "application/json")
	w.WriteHeader(status)
	enc := json.NewEncoder(w)
	enc.SetEscapeHTML(false)
	enc.Encode(v)
}

type statusRecorder struct {
	http.ResponseWriter
	status int
}

func (r *statusRecorder) WriteHeader(status int) {
	r.status = status
	r.ResponseWriter.WriteHeader(status)
}

func (r *statusRecorder) Write(data []byte) (int, error) {
	if r.status == 0 {
		r.status = http.StatusOK
	}
	return r.ResponseWriter.Write(data)
}

func (r *statusRecorder) Hijack() (net.Conn, *bufio.ReadWriter, error) {
	hijacker, ok := r.ResponseWriter.(http.Hijacker)
	if !ok {
		return nil, nil, fmt.Errorf("wrapped response writer does not support hijacking")
	}
	return hijacker.Hijack()
}

func (r *statusRecorder) Flush() {
	if flusher, ok := r.ResponseWriter.(http.Flusher); ok {
		flusher.Flush()
	}
}

func (s *server) handleJoin(w http.ResponseWriter, r *http.Request) {
	var body struct {
		Code            string `json:"code"`
		Name            string `json:"name"`
		RoomName        string `json:"roomName"`
		LimitPlayers    bool   `json:"limitPlayers"`
		MaxPlayers      int    `json:"maxPlayers"`
		AutoStartOnFull bool   `json:"autoStartOnFull"`
	}
	if err := json.NewDecoder(r.Body).Decode(&body); err != nil {
		s.errorf("join invalid_json remote=%s error=%v", r.RemoteAddr, err)
		writeJSON(w, 400, map[string]string{"error": "Invalid JSON"})
		return
	}
	body.Code = strings.ToUpper(strings.TrimSpace(body.Code))
	body.Name = strings.TrimSpace(body.Name)
	body.RoomName = strings.TrimSpace(body.RoomName)

	if !roomCodeRe.MatchString(body.Code) {
		s.errorf("join invalid_room_code remote=%s code=%q name=%q", r.RemoteAddr, body.Code, body.Name)
		writeJSON(w, 400, map[string]string{"error": "房间码格式错误，需为 6 位大写字母或数字"})
		return
	}
	if body.Name == "" {
		s.errorf("join empty_name remote=%s code=%q", r.RemoteAddr, body.Code)
		writeJSON(w, 400, map[string]string{"error": "昵称不能为空"})
		return
	}
	if normalizedName, ok := validatePlainText(body.Name, maxNameLength); !ok {
		s.errorf("join name_too_long remote=%s code=%q name_len=%d", r.RemoteAddr, body.Code, len([]rune(body.Name)))
		writeJSON(w, 400, map[string]string{"error": fmt.Sprintf("昵称必须是单行文本且最长 %d 个字符", maxNameLength)})
		return
	} else {
		body.Name = normalizedName
	}
	if body.RoomName != "" {
		if normalizedRoomName, ok := validatePlainText(body.RoomName, maxNameLength); !ok {
			writeJSON(w, 400, map[string]string{"error": fmt.Sprintf("房间标题必须是单行文本且最长 %d 个字符", maxNameLength)})
			return
		} else {
			body.RoomName = normalizedRoomName
		}
	}

	requestedMaxPlayers := body.MaxPlayers
	if requestedMaxPlayers <= 0 {
		requestedMaxPlayers = maxPlayersPerRoom
	}
	if requestedMaxPlayers > maxPlayersPerRoom {
		requestedMaxPlayers = maxPlayersPerRoom
	}

	s.mu.Lock()
	existingMeta := s.roomMetas[body.Code]
	effectiveMaxPlayers := maxPlayersPerRoom
	if existingMeta != nil {
		effectiveMaxPlayers = existingMeta.effectiveMaxPlayers()
	} else if body.LimitPlayers {
		effectiveMaxPlayers = requestedMaxPlayers
	}
	s.mu.Unlock()

	mr := s.getOrCreateMatchRoom(body.Code)
	player, err := mr.join(body.Name, effectiveMaxPlayers)
	if err != nil {
		s.errorf("join failed remote=%s code=%s name=%q error=%v", r.RemoteAddr, body.Code, body.Name, err)
		writeJSON(w, 403, map[string]interface{}{"error": "房间已满", "code": "ROOM_FULL"})
		return
	}

	count, _ := mr.snapshot()
	now := time.Now()
	isHost := false
	s.mu.Lock()
	if _, exists := s.roomMetas[body.Code]; !exists {
		name := strings.TrimSpace(body.RoomName)
		if name == "" {
			name = body.Code
		}
		s.roomMetas[body.Code] = &roomMeta{
			Code:            body.Code,
			Name:            name,
			HostName:        body.Name,
			HostUserID:      player.UserID,
			LimitPlayers:    body.LimitPlayers,
			MaxPlayers:      requestedMaxPlayers,
			AutoStartOnFull: body.AutoStartOnFull,
			ReportedCount:   count,
			CreatedAt:       now,
		}
		isHost = true
	} else if meta := s.roomMetas[body.Code]; meta != nil {
		if meta.CreatedAt.IsZero() {
			meta.CreatedAt = now
		}
		meta.ReportedCount = count
		if meta.HostUserID == player.UserID {
			isHost = true
		}
	}
	s.mu.Unlock()

	writeJSON(w, 200, map[string]interface{}{
		"userId":      player.UserID,
		"name":        player.Name,
		"roomCode":    body.Code,
		"playerCount": count,
		"isHost":      isHost,
		"maxPlayers":  effectiveMaxPlayers,
		"chatUrl":     buildChatURL(r, body.Code, player.UserID, player.Name),
	})
}

func (s *server) handleLeave(w http.ResponseWriter, r *http.Request) {
	var body struct {
		Code   string `json:"code"`
		UserID string `json:"userId"`
	}
	if err := json.NewDecoder(r.Body).Decode(&body); err != nil {
		s.errorf("leave invalid_json remote=%s error=%v", r.RemoteAddr, err)
		writeJSON(w, 400, map[string]string{"error": "Invalid JSON"})
		return
	}
	body.Code = strings.ToUpper(strings.TrimSpace(body.Code))

	s.mu.Lock()
	mr, ok := s.matchRooms[body.Code]
	s.mu.Unlock()

	if !ok || !mr.leave(body.UserID) {
		s.errorf("leave user_not_found remote=%s code=%s userId=%s", r.RemoteAddr, body.Code, body.UserID)
		writeJSON(w, 404, map[string]string{"error": "用户不存在"})
		return
	}
	count, _ := mr.snapshot()
	s.mu.Lock()
	if meta := s.roomMetas[body.Code]; meta != nil {
		meta.ReportedCount = count
	}
	s.mu.Unlock()
	s.cleanupRoomIfEmpty(body.Code)
	writeJSON(w, 200, map[string]bool{"success": true})
}

func (s *server) handleDisband(w http.ResponseWriter, r *http.Request) {
	var body struct {
		Code   string `json:"code"`
		UserID string `json:"userId"`
		Name   string `json:"name"`
	}
	if err := json.NewDecoder(r.Body).Decode(&body); err != nil {
		s.errorf("disband invalid_json remote=%s error=%v", r.RemoteAddr, err)
		writeJSON(w, 400, map[string]string{"error": "Invalid JSON"})
		return
	}
	body.Code = strings.ToUpper(strings.TrimSpace(body.Code))
	body.UserID = strings.TrimSpace(body.UserID)
	body.Name = strings.TrimSpace(body.Name)

	if !roomCodeRe.MatchString(body.Code) {
		s.errorf("disband invalid_room_code remote=%s code=%q userId=%s", r.RemoteAddr, body.Code, body.UserID)
		writeJSON(w, 400, map[string]string{"error": "房间码格式错误"})
		return
	}
	if body.UserID == "" {
		s.errorf("disband empty_user_id remote=%s code=%s", r.RemoteAddr, body.Code)
		writeJSON(w, 400, map[string]string{"error": "用户 ID 不能为空"})
		return
	}

	s.mu.Lock()
	meta, ok := s.roomMetas[body.Code]
	if !ok {
		s.mu.Unlock()
		s.errorf("disband room_not_found remote=%s code=%s userId=%s", r.RemoteAddr, body.Code, body.UserID)
		writeJSON(w, 404, map[string]string{"error": "房间不存在"})
		return
	}
	if meta.HostUserID == "" || meta.HostUserID != body.UserID {
		s.mu.Unlock()
		s.errorf("disband not_host remote=%s code=%s userId=%s hostUserId=%s", r.RemoteAddr, body.Code, body.UserID, meta.HostUserID)
		writeJSON(w, 403, map[string]string{"error": "只有房主可以解散房间", "code": "NOT_ROOM_HOST"})
		return
	}

	cr := s.chatRooms[body.Code]
	hostName := meta.HostName
	delete(s.roomMetas, body.Code)
	delete(s.matchRooms, body.Code)
	delete(s.chatRooms, body.Code)
	s.mu.Unlock()

	closed := 0
	if cr != nil {
		closed = cr.disband(body.Code)
	}
	log.Printf("[%s] room disbanded by %s (%s), closed %d session(s)", body.Code, hostName, body.UserID, closed)
	writeJSON(w, 200, map[string]interface{}{"success": true, "roomCode": body.Code})
}

func (s *server) handleRenameRoom(w http.ResponseWriter, r *http.Request) {
	var body struct {
		Code     string `json:"code"`
		UserID   string `json:"userId"`
		RoomName string `json:"roomName"`
	}
	if err := json.NewDecoder(r.Body).Decode(&body); err != nil {
		s.errorf("rename_room invalid_json remote=%s error=%v", r.RemoteAddr, err)
		writeJSON(w, http.StatusBadRequest, map[string]string{"error": "Invalid JSON"})
		return
	}

	body.Code = strings.ToUpper(strings.TrimSpace(body.Code))
	body.UserID = strings.TrimSpace(body.UserID)
	body.RoomName = strings.TrimSpace(body.RoomName)
	if !roomCodeRe.MatchString(body.Code) {
		writeJSON(w, http.StatusBadRequest, map[string]string{"error": "房间码格式错误"})
		return
	}
	if body.UserID == "" {
		writeJSON(w, http.StatusBadRequest, map[string]string{"error": "用户 ID 不能为空"})
		return
	}
	if normalizedRoomName, ok := validatePlainText(body.RoomName, maxNameLength); !ok {
		writeJSON(w, http.StatusBadRequest, map[string]string{
			"error": fmt.Sprintf("房间标题必须是单行文本且最长 %d 个字符", maxNameLength),
		})
		return
	} else {
		body.RoomName = normalizedRoomName
	}

	s.mu.Lock()
	meta, ok := s.roomMetas[body.Code]
	if !ok || meta == nil {
		s.mu.Unlock()
		writeJSON(w, http.StatusNotFound, map[string]string{"error": "房间不存在"})
		return
	}
	if meta.HostUserID == "" || meta.HostUserID != body.UserID {
		s.mu.Unlock()
		s.errorf("rename_room not_host remote=%s code=%s userId=%s hostUserId=%s", r.RemoteAddr, body.Code, body.UserID, meta.HostUserID)
		writeJSON(w, http.StatusForbidden, map[string]string{
			"error": "只有房主可以修改房间标题",
			"code":  "NOT_ROOM_HOST",
		})
		return
	}

	oldRoomName := meta.Name
	meta.Name = body.RoomName
	cr := s.chatRooms[body.Code]
	hostName := meta.HostName
	s.mu.Unlock()

	if cr != nil {
		cr.broadcast(map[string]interface{}{
			"type":        "rename",
			"roomCode":    body.Code,
			"roomName":    body.RoomName,
			"oldRoomName": oldRoomName,
			"name":        hostName,
		}, "")
	}

	log.Printf("[%s] room renamed by %s: %q -> %q", body.Code, hostName, oldRoomName, body.RoomName)
	writeJSON(w, http.StatusOK, map[string]interface{}{
		"success":  true,
		"roomCode": body.Code,
		"roomName": body.RoomName,
	})
}

func (s *server) handleUpdateVoiceLink(w http.ResponseWriter, r *http.Request) {
	var body struct {
		Code      string `json:"code"`
		UserID    string `json:"userId"`
		VoiceLink string `json:"voiceLink"`
	}
	if err := json.NewDecoder(r.Body).Decode(&body); err != nil {
		writeJSON(w, http.StatusBadRequest, map[string]string{"error": "Invalid JSON"})
		return
	}

	body.Code = strings.ToUpper(strings.TrimSpace(body.Code))
	body.UserID = strings.TrimSpace(body.UserID)
	if !roomCodeRe.MatchString(body.Code) {
		writeJSON(w, http.StatusBadRequest, map[string]string{"error": "房间码格式错误"})
		return
	}
	if body.UserID == "" {
		writeJSON(w, http.StatusBadRequest, map[string]string{"error": "用户 ID 不能为空"})
		return
	}
	var valid bool
	body.VoiceLink, valid = validateVoiceLink(body.VoiceLink)
	if !valid {
		writeJSON(w, http.StatusBadRequest, map[string]string{
			"error": fmt.Sprintf("语音链接必须是有效的 HTTP/HTTPS 地址且最长 %d 个字符", maxVoiceLinkLength),
		})
		return
	}

	s.mu.Lock()
	meta := s.roomMetas[body.Code]
	if meta == nil {
		s.mu.Unlock()
		writeJSON(w, http.StatusNotFound, map[string]string{"error": "房间不存在"})
		return
	}
	if meta.HostUserID == "" || meta.HostUserID != body.UserID {
		s.mu.Unlock()
		writeJSON(w, http.StatusForbidden, map[string]string{
			"error": "只有房主可以修改语音链接",
			"code":  "NOT_ROOM_HOST",
		})
		return
	}
	meta.VoiceLink = body.VoiceLink
	cr := s.chatRooms[body.Code]
	s.mu.Unlock()

	if cr != nil {
		cr.broadcast(map[string]interface{}{
			"type":      "voice_link",
			"roomCode":  body.Code,
			"voiceLink": body.VoiceLink,
		}, "")
	}

	writeJSON(w, http.StatusOK, map[string]interface{}{
		"success":   true,
		"roomCode":  body.Code,
		"voiceLink": body.VoiceLink,
	})
}

func (s *server) handleRoomInfo(w http.ResponseWriter, r *http.Request) {
	code := strings.ToUpper(strings.TrimPrefix(r.URL.Path, "/match/room/"))
	if !roomCodeRe.MatchString(code) {
		s.errorf("room_info invalid_room_code remote=%s code=%q", r.RemoteAddr, code)
		writeJSON(w, 400, map[string]string{"error": "房间码格式错误"})
		return
	}

	s.mu.Lock()
	mr, ok := s.matchRooms[code]
	cr := s.chatRooms[code]
	meta := roomMeta{Code: code, Name: code, MaxPlayers: maxPlayersPerRoom}
	metaFound := false
	if current := s.roomMetas[code]; current != nil {
		meta = *current
		metaFound = true
	}
	s.mu.Unlock()

	var count int
	var players []Player
	if cr != nil {
		count = cr.count()
		players = cr.playerSnapshot()
	} else if metaFound && meta.ReportedCount >= 0 {
		count = meta.ReportedCount
	}
	if count == 0 && ok {
		count, players = mr.snapshot()
	}
	if players == nil {
		players = []Player{}
	}
	writeJSON(w, 200, map[string]interface{}{
		"roomCode":        code,
		"roomName":        meta.Name,
		"voiceLink":       meta.VoiceLink,
		"playerCount":     count,
		"maxPlayers":      meta.effectiveMaxPlayers(),
		"limitPlayers":    metaFound && meta.LimitPlayers,
		"autoStartOnFull": metaFound && meta.AutoStartOnFull,
		"players":         players,
	})
}

func (s *server) handleReportRoomCount(w http.ResponseWriter, r *http.Request) {
	var body struct {
		Code   string `json:"code"`
		UserID string `json:"userId"`
		Count  int    `json:"count"`
	}
	if err := json.NewDecoder(r.Body).Decode(&body); err != nil {
		s.errorf("report_count invalid_json remote=%s error=%v", r.RemoteAddr, err)
		writeJSON(w, 400, map[string]string{"error": "请求格式错误"})
		return
	}

	body.Code = strings.ToUpper(strings.TrimSpace(body.Code))
	if !roomCodeRe.MatchString(body.Code) {
		s.errorf("report_count invalid_room_code remote=%s code=%q", r.RemoteAddr, body.Code)
		writeJSON(w, 400, map[string]string{"error": "房间码格式错误"})
		return
	}
	if body.Count < 0 {
		body.Count = 0
	}
	if body.Count > maxPlayersPerRoom {
		body.Count = maxPlayersPerRoom
	}

	s.mu.Lock()
	meta := s.roomMetas[body.Code]
	if meta == nil {
		meta = &roomMeta{Code: body.Code, Name: body.Code, MaxPlayers: maxPlayersPerRoom, CreatedAt: time.Now()}
		s.roomMetas[body.Code] = meta
	} else if meta.CreatedAt.IsZero() {
		meta.CreatedAt = time.Now()
	}
	meta.ReportedCount = body.Count
	s.mu.Unlock()

	if body.Count == 0 {
		s.cleanupRoomIfEmpty(body.Code)
	}

	log.Printf("[%s] reported room count=%d userId=%s", body.Code, body.Count, body.UserID)
	writeJSON(w, 200, map[string]interface{}{"success": true, "roomCode": body.Code, "playerCount": body.Count})
}

func (s *server) handleListRooms(w http.ResponseWriter, r *http.Request) {
	s.cleanupStaleLobbyRooms(time.Now())

	// Snapshot metadata under lock, then query chatRooms without holding lock
	s.mu.Lock()
	type entry struct {
		code string
		meta roomMeta
		cr   *chatRoom
	}
	entries := make([]entry, 0, len(s.roomMetas))
	for code, meta := range s.roomMetas {
		if meta == nil {
			continue
		}
		cr := s.chatRooms[code] // nil if no WS connections yet
		entries = append(entries, entry{code, *meta, cr})
	}
	s.mu.Unlock()

	type roomResponse struct {
		Code            string `json:"code"`
		Name            string `json:"name"`
		HostName        string `json:"hostName"`
		HostUserID      string `json:"hostUserId"`
		VoiceLink       string `json:"voiceLink"`
		PlayerCount     int    `json:"playerCount"`
		MaxPlayers      int    `json:"maxPlayers"`
		LimitPlayers    bool   `json:"limitPlayers"`
		AutoStartOnFull bool   `json:"autoStartOnFull"`
	}
	rooms := make([]roomResponse, 0, len(entries))
	for _, e := range entries {
		var count int
		if e.cr == nil {
			if e.meta.System && e.meta.ReportedCount > 0 {
				count = e.meta.ReportedCount
			} else {
				count = e.meta.ReportedCount
			}
		} else {
			count = e.cr.count()
		}
		if count <= 0 {
			continue
		}
		rooms = append(rooms, roomResponse{
			Code:            e.meta.Code,
			Name:            e.meta.Name,
			HostName:        e.meta.HostName,
			HostUserID:      e.meta.HostUserID,
			VoiceLink:       e.meta.VoiceLink,
			PlayerCount:     count,
			MaxPlayers:      e.meta.effectiveMaxPlayers(),
			LimitPlayers:    e.meta.LimitPlayers,
			AutoStartOnFull: e.meta.AutoStartOnFull,
		})
	}
	writeJSON(w, 200, rooms)
}

func (s *server) handleStats(w http.ResponseWriter, r *http.Request) {
	s.cleanupStaleLobbyRooms(time.Now())

	s.mu.Lock()
	type entry struct {
		meta roomMeta
		mr   *matchRoom
		cr   *chatRoom
	}
	entries := make([]entry, 0, len(s.roomMetas))
	for code, meta := range s.roomMetas {
		if meta == nil {
			continue
		}
		entries = append(entries, entry{
			meta: *meta,
			mr:   s.matchRooms[code],
			cr:   s.chatRooms[code],
		})
	}
	s.mu.Unlock()

	type roomStats struct {
		Code              string `json:"code"`
		Name              string `json:"name"`
		HostName          string `json:"hostName"`
		OnlinePlayers     int    `json:"onlinePlayers"`
		RegisteredPlayers int    `json:"registeredPlayers"`
		MaxPlayers        int    `json:"maxPlayers"`
		LimitPlayers      bool   `json:"limitPlayers"`
		AutoStartOnFull   bool   `json:"autoStartOnFull"`
		System            bool   `json:"system"`
	}

	rooms := make([]roomStats, 0, len(entries))
	onlinePlayers := 0
	registeredPlayers := 0
	for _, e := range entries {
		online := 0
		if e.cr != nil {
			online = e.cr.count()
		}
		registered := 0
		if e.mr != nil {
			registered = e.mr.count()
		}
		onlinePlayers += online
		registeredPlayers += registered
		rooms = append(rooms, roomStats{
			Code:              e.meta.Code,
			Name:              e.meta.Name,
			HostName:          e.meta.HostName,
			OnlinePlayers:     online,
			RegisteredPlayers: registered,
			MaxPlayers:        e.meta.effectiveMaxPlayers(),
			LimitPlayers:      e.meta.LimitPlayers,
			AutoStartOnFull:   e.meta.AutoStartOnFull,
			System:            e.meta.System,
		})
	}

	var mem runtime.MemStats
	runtime.ReadMemStats(&mem)
	now := time.Now()
	writeJSON(w, 200, map[string]interface{}{
		"timestamp":            now.Format(time.RFC3339),
		"uptimeSeconds":        int64(now.Sub(s.startedAt).Seconds()),
		"roomCount":            len(rooms),
		"onlinePlayers":        onlinePlayers,
		"registeredPlayers":    registeredPlayers,
		"inFlightRequests":     s.inFlightRequests.Load(),
		"totalRequests":        s.totalRequests.Load(),
		"goroutines":           runtime.NumGoroutine(),
		"memoryAllocBytes":     mem.Alloc,
		"memorySysBytes":       mem.Sys,
		"memoryHeapInuseBytes": mem.HeapInuse,
		"rooms":                rooms,
	})
}

func (s *server) handleDashboardRoom(w http.ResponseWriter, r *http.Request) {
	code := strings.ToUpper(strings.TrimPrefix(r.URL.Path, "/dashboard/rooms/"))
	if !roomCodeRe.MatchString(code) {
		writeJSON(w, http.StatusBadRequest, map[string]string{"error": "房间码格式错误"})
		return
	}

	s.mu.Lock()
	metaPtr := s.roomMetas[code]
	mr := s.matchRooms[code]
	cr := s.chatRooms[code]
	if metaPtr == nil {
		s.mu.Unlock()
		writeJSON(w, http.StatusNotFound, map[string]string{"error": "房间不存在"})
		return
	}
	meta := *metaPtr
	s.mu.Unlock()

	players := []Player{}
	messages := []chatMessage{}
	onlinePlayerCount := 0
	registeredPlayerCount := 0
	if cr != nil {
		players = cr.playerSnapshot()
		messages = cr.historySnapshot()
		onlinePlayerCount = len(players)
	}
	if mr != nil {
		var registeredPlayers []Player
		registeredPlayerCount, registeredPlayers = mr.snapshot()
		if cr == nil {
			players = registeredPlayers
		}
	}

	writeJSON(w, http.StatusOK, map[string]interface{}{
		"code":                  meta.Code,
		"name":                  meta.Name,
		"hostName":              meta.HostName,
		"hostUserId":            meta.HostUserID,
		"voiceLink":             meta.VoiceLink,
		"maxPlayers":            meta.effectiveMaxPlayers(),
		"limitPlayers":          meta.LimitPlayers,
		"autoStartOnFull":       meta.AutoStartOnFull,
		"system":                meta.System,
		"onlinePlayerCount":     onlinePlayerCount,
		"registeredPlayerCount": registeredPlayerCount,
		"players":               players,
		"messages":              messages,
	})
}

func (s *server) handleDashboard(w http.ResponseWriter, r *http.Request) {
	path := "../web/dashboard.html"
	if _, err := os.Stat(path); err != nil {
		http.Error(w, "dashboard.html not found", http.StatusNotFound)
		return
	}
	http.ServeFile(w, r, path)
}

func (s *server) handleErrorLog(w http.ResponseWriter, r *http.Request) {
	path := strings.TrimSpace(s.errorLogPath)
	if path == "" {
		writeJSON(w, 200, map[string]interface{}{
			"configured": false,
			"exists":     false,
			"path":       "",
			"sizeBytes":  0,
			"truncated":  false,
			"content":    "",
		})
		return
	}

	file, err := os.Open(path)
	if err != nil {
		if os.IsNotExist(err) {
			writeJSON(w, 200, map[string]interface{}{
				"configured": true,
				"exists":     false,
				"path":       path,
				"sizeBytes":  0,
				"truncated":  false,
				"content":    "",
			})
			return
		}
		s.errorf("read_error_log_failed path=%q error=%v", path, err)
		writeJSON(w, http.StatusInternalServerError, map[string]string{"error": "读取错误日志失败"})
		return
	}
	defer file.Close()

	info, err := file.Stat()
	if err != nil {
		s.errorf("stat_error_log_failed path=%q error=%v", path, err)
		writeJSON(w, http.StatusInternalServerError, map[string]string{"error": "读取错误日志状态失败"})
		return
	}

	size := info.Size()
	offset := int64(0)
	truncated := false
	if size > maxErrorLogBytes {
		offset = size - maxErrorLogBytes
		truncated = true
	}

	if _, err := file.Seek(offset, io.SeekStart); err != nil {
		s.errorf("seek_error_log_failed path=%q error=%v", path, err)
		writeJSON(w, http.StatusInternalServerError, map[string]string{"error": "读取错误日志失败"})
		return
	}

	content, err := io.ReadAll(file)
	if err != nil {
		s.errorf("read_error_log_failed path=%q error=%v", path, err)
		writeJSON(w, http.StatusInternalServerError, map[string]string{"error": "读取错误日志失败"})
		return
	}

	writeJSON(w, 200, map[string]interface{}{
		"configured": true,
		"exists":     true,
		"path":       path,
		"sizeBytes":  size,
		"truncated":  truncated,
		"content":    string(content),
	})
}

// ── WebSocket handler ─────────────────────────────────────────

func (s *server) handleChat(w http.ResponseWriter, r *http.Request) {
	code := strings.ToUpper(strings.TrimPrefix(r.URL.Path, "/chat/"))
	if !roomCodeRe.MatchString(code) {
		s.errorf("chat invalid_room_code remote=%s code=%q", r.RemoteAddr, code)
		http.Error(w, "Invalid room code", 400)
		return
	}

	userID := r.URL.Query().Get("userId")
	name := r.URL.Query().Get("name")
	if !userIDRe.MatchString(userID) {
		s.errorf("chat invalid_user_id remote=%s code=%s", r.RemoteAddr, code)
		http.Error(w, "Invalid userId", http.StatusBadRequest)
		return
	}
	var validName bool
	name, validName = validatePlainText(name, maxNameLength)
	if !validName {
		s.errorf("chat missing_identity remote=%s code=%s userId=%q name=%q", r.RemoteAddr, code, userID, name)
		http.Error(w, "Invalid name", http.StatusBadRequest)
		return
	}

	s.mu.Lock()
	meta := s.roomMetas[code]
	if meta == nil {
		meta = &roomMeta{Code: code, Name: code, MaxPlayers: maxPlayersPerRoom, CreatedAt: time.Now()}
		s.roomMetas[code] = meta
	} else if meta.CreatedAt.IsZero() {
		meta.CreatedAt = time.Now()
	}
	maxPlayers := meta.effectiveMaxPlayers()
	roomName := meta.Name
	voiceLink := meta.VoiceLink
	isHost := meta.HostUserID != "" && meta.HostUserID == userID
	s.mu.Unlock()

	cr := s.getOrCreateChatRoom(code)
	if cr.count() >= maxPlayers {
		s.errorf("chat room_full remote=%s code=%s userId=%s", r.RemoteAddr, code, userID)
		http.Error(w, `{"error":"房间已满","code":"ROOM_FULL"}`, 403)
		return
	}

	conn, err := s.upgrader.Upgrade(w, r, nil)
	if err != nil {
		s.errorf("chat ws_upgrade_failed remote=%s code=%s userId=%s error=%v", r.RemoteAddr, code, userID, err)
		return
	}
	conn.SetReadLimit(maxWSMessageBytes)
	if err := conn.SetReadDeadline(time.Now().Add(wsPongWait)); err != nil {
		s.errorf("chat read_deadline_failed code=%s userId=%s error=%v", code, userID, err)
		_ = conn.Close()
		return
	}
	conn.SetPongHandler(func(string) error {
		return conn.SetReadDeadline(time.Now().Add(wsPongWait))
	})

	sess := &chatSession{conn: conn, player: Player{UserID: userID, Name: name}}
	count := cr.add(sess)
	players := cr.playerSnapshot()
	s.mu.Lock()
	if meta := s.roomMetas[code]; meta != nil {
		meta.ReportedCount = count
	}
	s.mu.Unlock()

	if err := sess.writeJSON(map[string]interface{}{
		"type":      "welcome",
		"userId":    userID,
		"name":      name,
		"roomCode":  code,
		"roomName":  roomName,
		"voiceLink": voiceLink,
		"isHost":    isHost,
		"count":     count,
		"max":       maxPlayers,
		"players":   players,
	}); err != nil {
		s.errorf("chat welcome_write_failed code=%s userId=%s error=%v", code, userID, err)
	}
	if history := cr.historySnapshot(); len(history) > 0 {
		if err := sess.writeJSON(map[string]interface{}{
			"type":     "history",
			"messages": history,
		}); err != nil {
			s.errorf("chat history_write_failed code=%s userId=%s error=%v", code, userID, err)
		}
	}
	cr.broadcast(map[string]interface{}{
		"type":   "join",
		"userId": userID,
		"name":   name,
		"count":  count,
	}, userID)

	log.Printf("[%s] %s joined (%d/%d)", code, name, count, maxPlayersPerRoom)

	defer func() {
		player, remaining, ok := cr.remove(userID)
		if ok {
			s.mu.Lock()
			if meta := s.roomMetas[code]; meta != nil {
				meta.ReportedCount = remaining
			}
			s.mu.Unlock()
			log.Printf("[%s] %s left (%d/%d)", code, player.Name, remaining, maxPlayersPerRoom)
			cr.broadcast(map[string]interface{}{
				"type":   "leave",
				"userId": player.UserID,
				"name":   player.Name,
				"count":  remaining,
			}, "")
		}
		if err := sess.close(); err != nil {
			s.errorf("chat close_failed code=%s userId=%s error=%v", code, userID, err)
		}
		s.cleanupRoomIfEmpty(code)
	}()

	heartbeatDone := make(chan struct{})
	defer close(heartbeatDone)
	go func() {
		ticker := time.NewTicker(wsPingInterval)
		defer ticker.Stop()
		for {
			select {
			case <-heartbeatDone:
				return
			case <-ticker.C:
				if err := sess.writePing(); err != nil {
					s.errorf("chat heartbeat_failed code=%s userId=%s error=%v", code, userID, err)
					_ = sess.close()
					return
				}
			}
		}
	}()

	for {
		_, raw, err := conn.ReadMessage()
		if err != nil {
			break
		}
		var msg struct {
			Type string `json:"type"`
			Text string `json:"text"`
		}
		if err := json.Unmarshal(raw, &msg); err != nil {
			s.errorf("chat invalid_message_json code=%s userId=%s error=%v", code, userID, err)
			if err := sess.writeJSON(map[string]string{"type": "error", "code": "INVALID_MESSAGE", "message": "消息格式错误"}); err != nil {
				s.errorf("chat error_write_failed code=%s userId=%s error=%v", code, userID, err)
			}
			continue
		}
		if msg.Type != "chat" {
			continue
		}
		text, valid := validateChatText(msg.Text)
		if !valid {
			s.errorf("chat invalid_message_content code=%s userId=%s text_len=%d", code, userID, len([]rune(text)))
			if err := sess.writeJSON(map[string]string{"type": "error", "code": "INVALID_CHAT_CHARACTERS", "message": "消息包含不支持的特殊字符"}); err != nil {
				s.errorf("chat error_write_failed code=%s userId=%s error=%v", code, userID, err)
			}
			continue
		}
		chat := chatMessage{
			Type:      "chat",
			UserID:    userID,
			Name:      name,
			Text:      text,
			Timestamp: time.Now().UnixMilli(),
		}
		cr.appendHistory(chat)
		cr.broadcast(chat, "")
		log.Printf("[%s] %s: %s", code, name, text)
	}
}

// ── Router ────────────────────────────────────────────────────

func (s *server) ServeHTTP(w http.ResponseWriter, r *http.Request) {
	start := time.Now()
	s.totalRequests.Add(1)
	s.inFlightRequests.Add(1)
	rec := &statusRecorder{ResponseWriter: w, status: http.StatusOK}
	defer func() {
		s.inFlightRequests.Add(-1)
		if recovered := recover(); recovered != nil {
			s.errorf("panic method=%s path=%s remote=%s error=%v\n%s",
				r.Method, r.URL.Path, r.RemoteAddr, recovered, debug.Stack())
			if !strings.HasPrefix(r.URL.Path, "/chat/") {
				http.Error(rec, "Internal Server Error", http.StatusInternalServerError)
			}
			return
		}

		if rec.status >= http.StatusInternalServerError {
			s.errorf("http_error method=%s path=%s remote=%s status=%d duration=%s",
				r.Method, r.URL.Path, r.RemoteAddr, rec.status, time.Since(start))
		}
	}()

	w = rec
	w.Header().Set("Access-Control-Allow-Origin", "*")
	w.Header().Set("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
	w.Header().Set("Access-Control-Allow-Headers", "Content-Type")
	if r.Method == http.MethodOptions {
		w.WriteHeader(204)
		return
	}
	if r.Method == http.MethodPost {
		r.Body = http.MaxBytesReader(w, r.Body, maxHTTPBodyBytes)
	}

	p := r.URL.Path
	switch {
	case (p == "/" || p == "/dashboard" || p == "/dashboard.html") && r.Method == http.MethodGet:
		s.handleDashboard(w, r)
	case p == "/stats" && r.Method == http.MethodGet:
		s.handleStats(w, r)
	case strings.HasPrefix(p, "/dashboard/rooms/") && r.Method == http.MethodGet:
		s.handleDashboardRoom(w, r)
	case p == "/logs/error" && r.Method == http.MethodGet:
		s.handleErrorLog(w, r)
	case p == "/rooms" && r.Method == http.MethodGet:
		s.handleListRooms(w, r)
	case p == "/match/join" && r.Method == http.MethodPost:
		s.handleJoin(w, r)
	case p == "/match/leave" && r.Method == http.MethodPost:
		s.handleLeave(w, r)
	case p == "/match/disband" && r.Method == http.MethodPost:
		s.handleDisband(w, r)
	case p == "/match/rename" && r.Method == http.MethodPost:
		s.handleRenameRoom(w, r)
	case p == "/match/voice-link" && r.Method == http.MethodPost:
		s.handleUpdateVoiceLink(w, r)
	case p == "/match/report-count" && r.Method == http.MethodPost:
		s.handleReportRoomCount(w, r)
	case strings.HasPrefix(p, "/match/room/") && r.Method == http.MethodGet:
		s.handleRoomInfo(w, r)
	case strings.HasPrefix(p, "/chat/"):
		s.handleChat(w, r)
	case p == "/health":
		writeJSON(w, 200, map[string]string{"status": "ok"})
	default:
		http.NotFound(w, r)
	}
}

// ── Helpers ───────────────────────────────────────────────────

func buildChatURL(r *http.Request, code, userID, name string) string {
	scheme := "ws"
	if r.TLS != nil || r.Header.Get("X-Forwarded-Proto") == "https" {
		scheme = "wss"
	}
	return fmt.Sprintf("%s://%s/chat/%s?userId=%s&name=%s",
		scheme, r.Host, code,
		url.QueryEscape(userID),
		url.QueryEscape(name))
}

func initErrorLogger(path string) (*os.File, *log.Logger, error) {
	if strings.TrimSpace(path) == "" {
		logger := log.New(os.Stderr, "ERROR ", log.LstdFlags|log.Lmicroseconds|log.Lshortfile)
		return nil, logger, nil
	}

	if err := os.MkdirAll(filepathDir(path), 0755); err != nil {
		return nil, nil, err
	}

	file, err := os.OpenFile(path, os.O_CREATE|os.O_WRONLY|os.O_APPEND, 0644)
	if err != nil {
		return nil, nil, err
	}

	writer := io.MultiWriter(os.Stderr, file)
	logger := log.New(writer, "ERROR ", log.LstdFlags|log.Lmicroseconds|log.Lshortfile)
	log.SetFlags(log.LstdFlags | log.Lmicroseconds)
	return file, logger, nil
}

func filepathDir(path string) string {
	idx := strings.LastIndexAny(path, `/\`)
	if idx <= 0 {
		return "."
	}
	return path[:idx]
}

// ── Entry point ───────────────────────────────────────────────

func main() {
	addr := flag.String("addr", ":8787", "listen address")
	errorLogPath := flag.String("error-log", "logs/error.log", "error log file path")
	flag.Parse()

	errorLogFile, errLog, err := initErrorLogger(*errorLogPath)
	if err != nil {
		log.Fatalf("failed to initialize error log %q: %v", *errorLogPath, err)
	}
	if errorLogFile != nil {
		defer errorLogFile.Close()
	}
	globalErrLog = errLog

	s := newServer(errLog, *errorLogPath)

	httpServer := &http.Server{
		Addr:              *addr,
		Handler:           s,
		ReadHeaderTimeout: 10 * time.Second,
		IdleTimeout:       60 * time.Second,
		MaxHeaderBytes:    16 * 1024,
	}
	log.Printf("JBS server listening on %s", *addr)
	if err := httpServer.ListenAndServe(); err != nil && err != http.ErrServerClosed {
		log.Fatal(err)
	}
}
