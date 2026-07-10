package main

import (
	"bytes"
	"net/http"
	"net/http/httptest"
	"strings"
	"sync"
	"testing"
	"time"
)

func TestHandleRenameRoomRequiresHost(t *testing.T) {
	s := newServer(nil, "")
	s.roomMetas["ABC123"] = &roomMeta{
		Code:       "ABC123",
		Name:       "Old title",
		HostName:   "Host",
		HostUserID: "host-id",
	}

	rec := renameRoomRequest(s, `{"code":"ABC123","userId":"guest-id","roomName":"New title"}`)
	if rec.Code != http.StatusForbidden {
		t.Fatalf("status = %d, want %d; body=%s", rec.Code, http.StatusForbidden, rec.Body.String())
	}
	if got := s.roomMetas["ABC123"].Name; got != "Old title" {
		t.Fatalf("room name changed to %q for a non-host", got)
	}
}

func TestHandleRenameRoomValidatesAndUpdatesTitle(t *testing.T) {
	s := newServer(nil, "")
	s.roomMetas["ABC123"] = &roomMeta{
		Code:       "ABC123",
		Name:       "Old title",
		HostName:   "Host",
		HostUserID: "host-id",
	}

	empty := renameRoomRequest(s, `{"code":"ABC123","userId":"host-id","roomName":"  "}`)
	if empty.Code != http.StatusBadRequest {
		t.Fatalf("empty title status = %d, want %d", empty.Code, http.StatusBadRequest)
	}

	tooLong := renameRoomRequest(s, `{"code":"ABC123","userId":"host-id","roomName":"123456789012345678901"}`)
	if tooLong.Code != http.StatusBadRequest {
		t.Fatalf("long title status = %d, want %d", tooLong.Code, http.StatusBadRequest)
	}

	ok := renameRoomRequest(s, `{"code":"abc123","userId":"host-id","roomName":"  New title  "}`)
	if ok.Code != http.StatusOK {
		t.Fatalf("status = %d, want %d; body=%s", ok.Code, http.StatusOK, ok.Body.String())
	}
	if got := s.roomMetas["ABC123"].Name; got != "New title" {
		t.Fatalf("room name = %q, want %q", got, "New title")
	}
	if !strings.Contains(ok.Body.String(), `"roomName":"New title"`) {
		t.Fatalf("response does not contain updated title: %s", ok.Body.String())
	}
}

func renameRoomRequest(s *server, body string) *httptest.ResponseRecorder {
	req := httptest.NewRequest(http.MethodPost, "/match/rename", bytes.NewBufferString(body))
	rec := httptest.NewRecorder()
	s.ServeHTTP(rec, req)
	return rec
}

func TestHandleUpdateVoiceLinkRequiresHost(t *testing.T) {
	s := newServer(nil, "")
	s.roomMetas["ABC123"] = &roomMeta{
		Code:       "ABC123",
		HostUserID: "host-id",
		VoiceLink:  "https://voice.example/old",
	}

	rec := voiceLinkRequest(s, `{"code":"ABC123","userId":"guest-id","voiceLink":"https://voice.example/new"}`)
	if rec.Code != http.StatusForbidden {
		t.Fatalf("status = %d, want %d; body=%s", rec.Code, http.StatusForbidden, rec.Body.String())
	}
	if got := s.roomMetas["ABC123"].VoiceLink; got != "https://voice.example/old" {
		t.Fatalf("voice link changed to %q for a non-host", got)
	}
}

func TestHandleUpdateVoiceLinkValidatesUpdatesAndClears(t *testing.T) {
	s := newServer(nil, "")
	s.roomMetas["ABC123"] = &roomMeta{Code: "ABC123", HostUserID: "host-id"}

	for _, invalid := range []string{
		`{"code":"ABC123","userId":"host-id","voiceLink":"discord.gg/room"}`,
		`{"code":"ABC123","userId":"host-id","voiceLink":"javascript:alert(1)"}`,
	} {
		rec := voiceLinkRequest(s, invalid)
		if rec.Code != http.StatusBadRequest {
			t.Fatalf("invalid link status = %d, want %d; body=%s", rec.Code, http.StatusBadRequest, rec.Body.String())
		}
	}

	updated := voiceLinkRequest(s, `{"code":"abc123","userId":"host-id","voiceLink":"  https://voice.example/room?a=1  "}`)
	if updated.Code != http.StatusOK {
		t.Fatalf("update status = %d, want %d; body=%s", updated.Code, http.StatusOK, updated.Body.String())
	}
	if got := s.roomMetas["ABC123"].VoiceLink; got != "https://voice.example/room?a=1" {
		t.Fatalf("voice link = %q", got)
	}

	cleared := voiceLinkRequest(s, `{"code":"ABC123","userId":"host-id","voiceLink":"  "}`)
	if cleared.Code != http.StatusOK || s.roomMetas["ABC123"].VoiceLink != "" {
		t.Fatalf("clear failed: status=%d body=%s", cleared.Code, cleared.Body.String())
	}
}

func voiceLinkRequest(s *server, body string) *httptest.ResponseRecorder {
	req := httptest.NewRequest(http.MethodPost, "/match/voice-link", bytes.NewBufferString(body))
	rec := httptest.NewRecorder()
	s.ServeHTTP(rec, req)
	return rec
}

func TestHandleDashboardRoomReturnsPlayersAndChatHistory(t *testing.T) {
	s := newServer(nil, "")
	s.roomMetas["ABC123"] = &roomMeta{
		Code:         "ABC123",
		Name:         "Test room",
		HostName:     "Host",
		HostUserID:   "host-id",
		VoiceLink:    "https://voice.example/room",
		MaxPlayers:   8,
		LimitPlayers: true,
	}
	s.chatRooms["ABC123"] = &chatRoom{
		sessions: map[string]*chatSession{
			"guest-id": {player: Player{UserID: "guest-id", Name: "Guest"}},
		},
		history: []chatMessage{{
			Type: "chat", UserID: "guest-id", Name: "Guest", Text: "Hello", Timestamp: 1234,
		}},
	}

	req := httptest.NewRequest(http.MethodGet, "/dashboard/rooms/abc123", nil)
	rec := httptest.NewRecorder()
	s.ServeHTTP(rec, req)
	if rec.Code != http.StatusOK {
		t.Fatalf("status = %d, want %d; body=%s", rec.Code, http.StatusOK, rec.Body.String())
	}
	for _, expected := range []string{
		`"name":"Test room"`, `"voiceLink":"https://voice.example/room"`,
		`"name":"Guest"`, `"text":"Hello"`, `"timestamp":1234`,
	} {
		if !strings.Contains(rec.Body.String(), expected) {
			t.Errorf("response does not contain %s: %s", expected, rec.Body.String())
		}
	}
}

func TestHandleDashboardRoomRejectsUnknownRoom(t *testing.T) {
	s := newServer(nil, "")
	req := httptest.NewRequest(http.MethodGet, "/dashboard/rooms/ABC123", nil)
	rec := httptest.NewRecorder()
	s.ServeHTTP(rec, req)
	if rec.Code != http.StatusNotFound {
		t.Fatalf("status = %d, want %d; body=%s", rec.Code, http.StatusNotFound, rec.Body.String())
	}
}

func TestValidateChatText(t *testing.T) {
	allowed := []string{
		"Hello 123",
		"你好 世界！",
		"Is this allowed? Yes, it is.",
		`标题：room_name-01；"ready"—go`,
	}
	for _, input := range allowed {
		if got, ok := validateChatText(input); !ok || got != strings.TrimSpace(input) {
			t.Errorf("validateChatText(%q) = %q, %v; want allowed", input, got, ok)
		}
	}

	blocked := []string{
		`<script>alert(1)</script>`,
		"hello\nworld",
		"hello\tworld",
		"zero\u200bwidth",
		"bidi\u202etext",
		"emoji😀",
		"name@host",
		"command=drop",
	}
	for _, input := range blocked {
		if _, ok := validateChatText(input); ok {
			t.Errorf("validateChatText(%q) unexpectedly allowed", input)
		}
	}
}

func TestHTTPBodySizeIsLimited(t *testing.T) {
	s := newServer(nil, "")
	body := `{"code":"ABC123","name":"` + strings.Repeat("A", maxHTTPBodyBytes) + `"}`
	req := httptest.NewRequest(http.MethodPost, "/match/join", bytes.NewBufferString(body))
	rec := httptest.NewRecorder()
	s.ServeHTTP(rec, req)
	if rec.Code < http.StatusBadRequest {
		t.Fatalf("oversized request status = %d, want an error", rec.Code)
	}
}

func TestRoomMetadataConcurrentRenameAndReads(t *testing.T) {
	s := newServer(nil, "")
	s.roomMetas["ABC123"] = &roomMeta{
		Code:          "ABC123",
		Name:          "Initial title",
		HostName:      "Host",
		HostUserID:    "host-id",
		ReportedCount: 1,
		CreatedAt:     time.Now(),
	}

	const iterations = 100
	errCh := make(chan string, iterations*3)
	var wg sync.WaitGroup

	wg.Add(1)
	go func() {
		defer wg.Done()
		for i := 0; i < iterations; i++ {
			title := "Title A"
			if i%2 != 0 {
				title = "Title B"
			}
			rec := renameRoomRequest(s, `{"code":"ABC123","userId":"host-id","roomName":"`+title+`"}`)
			if rec.Code != http.StatusOK {
				errCh <- "rename: " + rec.Body.String()
			}
		}
	}()

	for _, path := range []string{"/rooms", "/stats"} {
		path := path
		wg.Add(1)
		go func() {
			defer wg.Done()
			for i := 0; i < iterations; i++ {
				req := httptest.NewRequest(http.MethodGet, path, nil)
				rec := httptest.NewRecorder()
				s.ServeHTTP(rec, req)
				if rec.Code != http.StatusOK {
					errCh <- path + ": " + rec.Body.String()
				}
			}
		}()
	}

	wg.Wait()
	close(errCh)
	for err := range errCh {
		t.Error(err)
	}
}
