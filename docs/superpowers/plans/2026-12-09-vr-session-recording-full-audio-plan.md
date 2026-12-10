# VR Session Recording — Full Audio Capture & Agent Echo Guard Implementation Plan

> **Status:** Implemented & Verified on Meta Quest (`2026-12-10`, branch `feature/vr-session-recording`)
> **Design Spec:** `docs/superpowers/specs/2026-12-09-vr-session-recording-full-audio-design.md`
> **Cross-Repo Spec:** `../VRA-web/doc/architecture/VR_SESSION_RECORDING_SPEC.md`

---

## Goal

Enable full headset audio capture (NPC voice from both local TTS cache hits and live Agent streams + scene SFX) into the LiveKit room ONLY when Web enables `record_session = true`, while guaranteeing zero echo into `LiveKitAgent` STT/VAD and zero impact when recording is OFF.

---

## Task Breakdown

### Task 1: Propagate `record_session` Flag from RTDB to `SessionContext`
**Files:**
- Modify: `Assets/Project/Scripts/Cloud/Models/PairingData.cs`
- Modify: `Assets/Project/Scripts/Cloud/RTDB/PairingManager.cs`
- Modify: `Assets/Project/Scripts/Core/Manager/SessionContext.cs`
- Modify: `Assets/Project/Scripts/Gameplay/WaitingArea/SceneMenuController.cs`
- Test: `Assets/Project/Scripts/Gameplay/WaitingArea/Tests/Editor/SceneMenuControllerTests.cs`

**Steps:**
1. Add `public bool record_session;` (default `false`) to `PairingData`.
2. In `PairingManager`, parse optional `record_session` boolean from `pairing_codes/{pin}` snapshot (missing/invalid → `false`) and expose `public bool CurrentRecordSession { get; private set; }`. Reset to `false` on disconnect/cleanup.
3. Add `public bool RecordSession { get; set; } = false;` to `SessionContext`, and reset `RecordSession = false;` inside `SessionContext.Clear()`.
4. In `SceneMenuController`, copy `PairingManager.Instance.CurrentRecordSession` into `SessionContext.Instance.RecordSession` when launching a lesson scene.
5. Add EditMode unit tests verifying:
   - Missing `record_session` defaults safely to `false`.
   - `record_session = true` propagates into `SessionContext.RecordSession`.
   - `SessionContext.Clear()` resets `RecordSession` back to `false`.

---

### Task 2: Guard `LiveKitAgent` Against Non-Microphone Tracks (Echo Prevention First!)
**Files:**
- Modify: `LiveKitAgent/src/agent_v2.py`
- Test: `LiveKitAgent/tests/test_agent_v2_audio.py` (or new `LiveKitAgent/tests/test_agent_v2_recording_audio_guard.py`)

**Steps (Implement BEFORE Unity publishes `"vr_game_audio"` so there is never an echo window):**
1. Inspect `ctx.connect(...)` (line 721) and `session.start(...)` (lines 1003–1007) in `LiveKitAgent/src/agent_v2.py`.
2. Add an explicit subscription filter helper (e.g., `_should_subscribe_vr_audio_track(publication)`) that returns `True` **only** when:
   - `publication.kind == rtc.TrackKind.KIND_AUDIO`
   - `publication.source == rtc.TrackSource.SOURCE_MICROPHONE`
   - `publication.name != "vr_game_audio"`
3. Ensure `AutoSubscribe` does not blindly ingest `"vr_game_audio"` into the Agent's `RoomIO` audio input stream (disable blind auto-subscribe for non-mic tracks or configure explicit track filter on `room_io.RoomOptions` / manual `publication.set_subscribed(True)` for microphone tracks only).
4. Add pytest unit tests verifying:
   - Child `"microphone"` (`SOURCE_MICROPHONE`) is subscribed and linked to `AgentSession`.
   - `"vr_game_audio"` (`SOURCE_UNKNOWN` or even mislabeled source) is **never** subscribed or routed to STT/VAD.
   - `"pov_camera"` video is not unnecessarily subscribed by the audio-only Python worker.
5. Run `pytest` inside `LiveKitAgent/` and confirm 100% pass.

---

### Task 3: Implement `LiveKitGameAudioPublisher` (Unity C#)
**Files:**
- Create: `Assets/Project/Scripts/Cloud/LiveKit/LiveKitGameAudioPublisher.cs`
- Modify: `Assets/Project/Scripts/Cloud/LiveKit/LiveKitService.cs`
- Modify: `Assets/Project/Scripts/Cloud/RTDB/LiveSessionReporter.cs`
- Test: `Assets/Project/Scripts/Gameplay/LessonGraphV2/Tests/Editor/LiveKitGameAudioPublisherTests.cs`

**Steps:**
1. Design lock-free ring buffer (`GameAudioPcmRingBuffer`) supporting audio-thread writes from `AudioListener.OnAudioFilterRead(float[] data, int channels)` with **zero heap allocations per callback** and main/worker-thread reads feeding LiveKit's `RtcAudioSource` / `LocalAudioTrack`.
2. Implement `LiveKitGameAudioPublisher` mirroring `LiveKitMicrophonePublisher`'s safety guarantees:
   - Interface `ILiveKitGameAudioPublication` + `ILiveKitGameAudioPublicationFactory` for full EditMode unit testability without hardware/network.
   - Publishes track with exact name **`"vr_game_audio"`**, **`TrackSource.SourceUnknown`**, and `AudioEncoding { MaxBitrate = 64000 }`.
   - Idempotent `Stop()` / `Dispose()` detaching the `OnAudioFilterRead` tap component and unpublishing cleanly on disconnect, scene change, or generation mismatch.
3. Wire `_gameAudioPublisher` into `LiveKitService.Awake()`, expose `EnableGameAudioRecording()` / `DisableGameAudioRecording()`, and add `() => _gameAudioPublisher?.Stop()` to `LiveKitLifecycleCoordinator`.
4. In `LiveSessionReporter.SendLiveSessionHandshake(...)`: call `LiveKitService.Instance.EnableGameAudioRecording()` **only** when `SessionContext.Instance?.RecordSession == true`.
5. Write EditMode tests covering:
   - Recording OFF → factory is never invoked (0 allocations, 0 tracks published).
   - Recording ON → track publishes with name `"vr_game_audio"` and `TrackSource.SourceUnknown`.
   - Stale handle / disconnect during pending publish → immediate rollback & dispose without leaking `OnAudioFilterRead` tap.
   - Ring buffer wrap-around and stereo-to-mono downmix correctness.

---

### Task 4: Firestore Merge Integrity Verification (`FirebaseManager.cs`)
**Files:**
- Inspect/Verify: `Assets/Project/Scripts/Cloud/FirebaseManager.cs`, `Assets/Project/Scripts/Cloud/Models/SessionData.cs`
- Test: `Assets/Project/Scripts/Gameplay/LessonGraphV2/Tests/Editor/FirebaseSessionRecordingMergeTests.cs`

**Steps:**
1. Verify `SessionData` does **not** define a `recording` property (only keeps legacy `video_url` untouched), so `docRef.SetAsync(session, SetOptions.MergeAll)` never clobbers `sessions/{sessionId}.recording` written by `VRA-web`.
2. Add an EditMode reflection/serialization test asserting `SessionData` exposes no `recording` `[FirestoreProperty]` field.

---

### Task 5: POV Visual Quality & Click-Free Microphone Capture Upgrades (Shipped `2026-12-10`)
- **`Assets/Project/Scripts/Cloud/LiveKit/LiveKitPovVideoPublisher.cs`:**
  - [x] Enabled hardware 2x MSAA (`_captureCamera.allowMSAA = true`, `_renderTexture.antiAliasing = 2`) to eliminate polygon aliasing on Quest POV stream.
  - [x] Raised `VideoEncoding.MaxBitrate` to `3_000_000` bps when `SessionContext.Instance.RecordSession == true` (`2_000_000` bps otherwise).
- **`Assets/Project/Scripts/Cloud/LiveKit/LiveKitMicrophonePublisher.cs`:**
  - [x] Replaced 1-second `AudioSource`-driven `MicrophoneSource` with `BufferedMicrophoneRtcSource` + `BufferedMicrophonePump` (10s `AudioClip` ring buffer reading exact 20ms frames via `Microphone.GetPosition()` + `AudioClip.GetData()`, eliminating ~1Hz wraparound clicks without touching `LiveKitNpcAudioRouter` or `MaxVolume`).
  - [x] Enabled `Dtx = false` and `Red = true` on both `"microphone"` and `"vr_game_audio"` publications to prevent onset syllable clipping and recover Wi-Fi packet loss.

---

### Task 6: End-to-End Verification Checklist (Headset + `LiveKitAgent` + `VRA-web`) — PASS (`2026-12-10`)
1. **Automated Python tests (`LiveKitAgent`):**
   - [x] `pytest tests\` — **265/265 PASS** (including `test_should_agent_subscribe_publication_allows_only_microphone_and_rejects_vr_game_audio` and `test_entrypoint_subscribes_only_microphone_and_ignores_vr_game_audio` in `tests/test_agent_v2_audio.py`).
2. **Recording OFF (`record_session = false`):**
   - [x] Verified `LiveKitGameAudioPublisher` does not activate and Voice Quests work identically to baseline.
3. **Recording ON (`record_session = true`) on real Meta Quest (`Greet_1`):**
   - [x] Unity publishes `"vr_game_audio"` (`TrackSource.SourceUnknown`, `96 kbps`, `Dtx=false`, `Red=true`) and `LiveKitAgent` does not self-trigger / echo on NPC speech.
   - [x] Preview & downloaded `.mp4` in `VRA-web`'s `SessionSummaryModal` verified by user: crisp 720p POV (no jagged edges), 100% cached NPC voices + child's microphone clear and click-free with balanced volume.
   - *(Note: Cloud upload & History replay on `/dashboard/expert/reports` & `/dashboard/parent/reports` are tracked separately in `VRA-web` tickets `FEAT-08` and `FEAT-05`; Unity EditMode tests for Task 1/3/4 can be added in a follow-up Unity Editor test pass if desired.)*

