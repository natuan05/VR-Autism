# VR Session Recording — Full Audio Capture & Agent Echo Guard (Phase 2 Design)

> **Repo:** `VR-Autism` (Unity VR Client + `LiveKitAgent`)
> **Cross-Repo Companion Spec:** `VRA-web/doc/architecture/VR_SESSION_RECORDING_SPEC.md`
> **Phase Order:** Implemented alongside `VRA-web` Phase 1A (`FEAT-04`) on branch `feature/vr-session-recording`.
> **Status:** Implemented & Verified on Meta Quest (`2026-12-10`)

---

## 1. Context & Problem Statement

In Phase 1 (`VRA-web`), the Expert browser records the live VR session directly from the LiveKit Cloud room using `Browser MediaRecorder` (`video/mp4` or `video/webm`) at `$0` Egress cost and `0%` extra GPU load on Meta Quest.

However, inspecting `VR-Autism` reveals two audio gaps when recording only the existing LiveKit tracks:
1. **Local TTS Cache Hits & Game SFX are headset-local:** When `FixedAudioPlaybackCoordinatorV1` plays a cached WAV locally via `LocalTtsPlaybackHandleV1` (cache HIT) — or when Unity plays scene SFX/UI feedback — that audio plays only on the headset's local `AudioSource` / `AudioListener` and **never enters the LiveKit room**.
2. **Child Microphone is Quest-gated:** `LiveKitMicrophonePublisher.cs` mutes/unpublishes the child's microphone outside active Voice Quests so `LiveKitAgent` VAD/STT does not falsely trigger on ambient chatter.

Meanwhile, `VRA-web`'s `useSessionRecorder` is designed in Phase 1 to automatically mix **every remote audio track** present in the LiveKit room. Therefore, once `VR-Autism` publishes a dedicated headset game-audio mix track (only when `record_session == true`) and guards `LiveKitAgent` against subscribing to that track, recorded videos automatically gain **full NPC voice (both cache-hit & live stream) + game SFX + child voice** with **zero changes required on `VRA-web`**.

---

## 2. Design Goals & Non-Goals

### Goals
1. Propagate the optional `record_session` boolean from RTDB `pairing_codes/{pin}` into `SessionContext.RecordSession` (default `false`, always cleared on `SessionContext.Clear()`).
2. When `record_session == true`, capture the mixed headset game audio (`AudioListener.OnAudioFilterRead`) via a lock-free ring buffer and publish a dedicated LiveKit audio track named **`"vr_game_audio"`** with **`TrackSource.SourceUnknown`** (never `SourceMicrophone`).
3. When `record_session == false`, perform **zero audio capture allocation and zero extra network publishing**.
4. Hard-guard `LiveKitAgent/src/agent_v2.py` so the AI voice pipeline (`AgentSession` / STT / VAD) **strictly consumes `TrackSource.SOURCE_MICROPHONE`** and ignores `"vr_game_audio"`, preventing any AI self-echo loop.
5. Guarantee `FirebaseManager.SaveSession()` (`SetOptions.MergeAll`) never overwrites or corrupts the structured `recording` object written by `VRA-web` (`finalizeSession`).

### Non-Goals
- Do **not** encode MP4/WebM files locally on Meta Quest (avoids thermal throttling, FPS drops, and post-session upload delays).
- Do **not** break backward compatibility with `VRA-web` sessions that omit `record_session` (defaults to `false`).
- Do **not** replace `LiveKitNpcAudioRouter` / `SessionContext.MaxVolume` with `PlatformAudioSource` (which takes over remote speaker playout directly).

### Additional Quality Upgrades Shipped (`2026-12-10`)
- **`LiveKitPovVideoPublisher.cs` (POV Anti-Aliasing & Bitrate):** Enabled hardware **2x MSAA** on `_captureCamera` / `_renderTexture` (`allowMSAA = true`, `antiAliasing = 2` — low overhead on Meta Quest tile GPU) and raised `MaxBitrate` to **`3_000_000` bps (3.0 Mbps)** when `SessionContext.RecordSession == true` (`2_000_000` bps otherwise) to eliminate jagged edges and compression blur.
- **`LiveKitMicrophonePublisher.cs` (Click-Free Buffered Microphone Capture):** Replaced LiveKit SDK's 1-second `AudioSource`-based `MicrophoneSource` (whose playback clock drifted against `Microphone` write cursor every ~1s causing audible clicks) with **`BufferedMicrophoneRtcSource` + `BufferedMicrophonePump`** (10-second looping `AudioClip`, reading exact 20ms WebRTC/Opus frames directly via `Microphone.GetPosition()` + `AudioClip.GetData()`, zero per-frame GC allocation), and set `Dtx = false`, `Red = true` on both `"microphone"` and `"vr_game_audio"` tracks to prevent syllable cutoffs and recover Wi-Fi packet loss.

---

## 3. Architecture & Component Changes

### 3.1 RTDB & Session Context Propagation (Unity)
- **`Assets/Project/Scripts/Cloud/Models/PairingData.cs`:**
  - Add `public bool record_session;` (default `false`).
- **`Assets/Project/Scripts/Cloud/RTDB/PairingManager.cs`:**
  - Read optional `record_session` child from `pairing_codes/{pin}` snapshot (`bool.TryParse` / `Convert.ToBoolean`, default `false`).
  - Pass `recordSession` alongside existing session launch fields (or expose `CurrentRecordSession` property read by `SceneMenuController` when populating `SessionContext`).
- **`Assets/Project/Scripts/Core/Manager/SessionContext.cs`:**
  - Add `public bool RecordSession { get; set; } = false;`
  - Reset `RecordSession = false;` inside `Clear()` (lines 77–90) to prevent stale state leaking across lessons.

### 3.2 Headset Game Audio Mix Publisher (Unity — Only when `RecordSession == true`)
- **New class:** `Assets/Project/Scripts/Cloud/LiveKit/LiveKitGameAudioPublisher.cs`
  - Follows the exact lifecycle/factory/disposal pattern established by `LiveKitMicrophonePublisher.cs` and `LiveKitPovVideoPublisher.cs` (generation check, pending cancellation, idempotent `Stop()` / `Dispose()`).
  - **Capture mechanism (`GameAudioRtcSource : RtcAudioSource` + `GameAudioTapBehaviour`):**
    - Attaches a lightweight `GameAudioTapBehaviour` component to the active `AudioListener` object ONLY while recording is enabled.
    - Inside `OnAudioFilterRead(float[] data, int channels)`, invokes `AudioRead` into `GameAudioRtcSource` (inheriting `RtcAudioSource(RtcAudioSourceType.AudioSourceCustom)` so LiveKit's native FFI handles device sample rate/channel matching and async PCM16 frame capture).
    - **Echo prevention (critical!):** Do NOT feed the captured audio back into Unity playback (`OnAudioFilterRead` is a read-only tap — never modifies `data[]`!). Also note: the child's own microphone is NOT played back through `AudioListener`, so `AudioListener` contains **only** Unity NPC audio (both `LocalTtsPlaybackHandleV1` cache-hit and `LiveKitNpcAudioRouter` live stream) + scene SFX!
    - **Avoiding double-NPC audio on Web:** When a live TTS cache MISS is streamed from `LiveKitAgent`, both the Agent's LiveKit audio track AND Unity's `AudioListener` (which plays that stream via `AudioSource`) would contain that utterance.
      - **Clean resolution:** `VRA-web`'s `useSessionRecorder` prefers `"vr_game_audio"` (`0.85×`) + child `"microphone"` (`85 Hz` HPF + live adjustable gain default `2.5×` + `-2 dB` ceiling limiter) whenever `"vr_game_audio"` is present in the room (and mutes the Agent's separate remote audio track in the recording mixer to avoid echo/doubling!), while falling back to mixing Agent + Mic when `"vr_game_audio"` is absent.
  - **Track publish options:**
    - Track name: **`"vr_game_audio"`** (exact contract constant shared with `VRA-web` and `LiveKitAgent`).
    - `Source = TrackSource.SourceUnknown` (**MUST NOT** be `TrackSource.SourceMicrophone`).
    - `AudioEncoding = new AudioEncoding { MaxBitrate = 96000 }`, `Dtx = false`, `Red = true`.
- **`LiveKitService.cs` & `LiveSessionReporter.cs`:**
  - Wire `_gameAudioPublisher` into `LiveKitService.Awake()` and `LiveKitLifecycleCoordinator` teardown callback (`() => { _microphonePublisher?.Stop(); _gameAudioPublisher?.Stop(); }`).
  - Expose `EnableGameAudioRecording(AudioListener audioListener = null)` and `DisableGameAudioRecording()` on `LiveKitService`.
  - In `LiveSessionReporter.SendLiveSessionHandshake(...)`, after `EnablePOVCamera(mainCamera)`: if `SessionContext.Instance?.RecordSession == true`, call `LiveKitService.Instance.EnableGameAudioRecording(audioListener)`. In `SendLiveSessionEnded(...)`, call `LiveKitService.Instance?.DisableGameAudioRecording()`.

### 3.3 LiveKitAgent Echo-Prevention Guard (Python — Implemented & Verified)
- **`LiveKitAgent/src/agent_v2.py`:**
  - Connects with `await ctx.connect(auto_subscribe=AutoSubscribe.SUBSCRIBE_NONE)`.
  - Uses `should_agent_subscribe_publication(publication)` which returns `True` **only** when `publication.kind == rtc.TrackKind.KIND_AUDIO`, `publication.source == rtc.TrackSource.SOURCE_MICROPHONE`, and `publication.name.lower() != "vr_game_audio"`.
  - Subscribes selectively via `track_published` listener + initial scan of `remote_participants`, detaching `track_published` in exception teardown.
  - Verified by unit tests in `LiveKitAgent/tests/test_agent_v2_audio.py` (**265/265 pytest PASS**).

### 3.4 Firestore Merge Safety Check (`FirebaseManager.cs`)
- `SessionData.cs` (line 29) has `[FirestoreProperty] public string video_url { get; set; }`, NOT `recording`.
- `FirebaseManager.cs` (line 120) uses `docRef.SetAsync(session, SetOptions.MergeAll)`.
- Verify with an EditMode test that serializing `SessionData` does not emit a `recording` key, guaranteeing Web's `sessions/{sessionId}.recording` written by `finalizeSession` is never overwritten even if Unity's offline queue flushes `SaveSession` late.

---

## 4. Audio Contract Between `VRA-web` and `VR-Autism`

| LiveKit Track Name | Publisher | `TrackSource` | `LiveKitAgent` subscribes? | `VRA-web` `useSessionRecorder` mixes? |
|---|---|---|---|---|
| `"pov_camera"` | `vr_<pin>` (Unity) | `SourceCamera` | No | Yes (Video track) |
| `"microphone"` | `vr_<pin>` (Unity) | `SourceMicrophone` | **Yes (STT/VAD)** | **Yes (Child voice)** |
| `"vr_game_audio"` | `vr_<pin>` (Unity, only if `record_session=true`) | **`SourceUnknown`** | **NO (explicitly ignored!)** | **Yes (Full NPC + SFX)** |
| Agent TTS track | LiveKit Agent | `SourceMicrophone` / agent | N/A (self) | **Only when `"vr_game_audio"` is absent** (prevents doubling!) |

---

## 5. Risks & Mitigations

| Risk | Mitigation |
|---|---|
| `OnAudioFilterRead` GC allocation causes audio stutter in Quest | Use pre-allocated fixed-size circular `float[]` buffer with atomic indices; zero `new` allocations inside `OnAudioFilterRead`. |
| `LiveKitAgent` accidentally hears NPC voice via `"vr_game_audio"` and triggers infinite conversation loop | Publish with `TrackSource.SourceUnknown` + track name `"vr_game_audio"`, AND explicitly reject non-microphone tracks in `agent_v2.py` before `session.start()` with automated pytest coverage. |
| Double NPC audio on cache-miss utterances (once from Agent track, once from `"vr_game_audio"`) | `VRA-web` mixer mutes Agent audio input whenever `"vr_game_audio"` track is active, and unmutes automatically if `"vr_game_audio"` unpublishes. |
| Audio thread / Unity lifecycle race on scene unload | `LiveKitLifecycleCoordinator` stops `_gameAudioPublisher` before room disconnect, matching `LiveKitPovVideoPublisher` and `LiveKitMicrophonePublisher`. |

