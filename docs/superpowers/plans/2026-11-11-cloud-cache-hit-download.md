# Cloud cache hit download repair

**Authorization:** User approved prioritizing a confirmed cloud cache hit: download/validate/play/persist it with a longer bounded wait and retry before streaming. This supersedes the old shared 1500 ms lookup/download deadline for confirmed hits only.

**Scope:** `TtsAudioResolverV1.ResolveAsync` keeps local-hit behavior, launch reconciliation/lookup budget, and explicit cloud misses unchanged. A confirmed cloud hit receives a new 10-second download/validation/readiness deadline, two download attempts maximum (first capped at 4 seconds, second uses remaining time), and a 150 ms retry delay inside that deadline. Download cancellation derives from the caller/lifetime token, never the expired lookup token. Existing node timeout still cancels everything; no new agent-readiness wait or schemas.

**Files:** existing resolver, existing backend client's oversized-download error classification, focused cases in the existing Unity cache integration tests, and cache design documentation. No new runtime script. A standalone scratch harness compiles the exact download helper extracted from the resolver under `.superpowers/tts-cloud-hit/`; full Unity compilation remains user-owned.

- [x] Save focused red tests/harness before implementation: delayed hit survives short lookup budget; first download timeout retries; caller cancellation prevents retry; exhausted budget ends within the shared download bound; non-transient/validation failures are not retried.
- [x] Implement bounded download policy, wire only the confirmed-hit resolver branch and retain PCM/checksum validation, local persistence and playback deadline checks.
- [x] Update cache design's shared-deadline rule for confirmed hits and document unchanged miss/stream behavior.
- [x] Run standalone C# tests, scoped diff/whitespace checks and GitNexus detect_changes. One independent review; user runs Unity compilation and focused EditMode tests.

**Impact:** GitNexus reports LOW for ResolveAsync (one direct caller, two affected flows: fixed dialogue/Voice Quest playback). Backend DownloadAsync also LOW; its one scoped change keeps oversized responses classified as validation failures before retry decisions.

**Constraints:** No Unity launch, full suite, commits, deployment, cloud configuration writes, source reselection after streaming, skipped-audio success, scene/button changes or unrelated refactors.
