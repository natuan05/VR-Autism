# LearnToAsk completion button implementation plan

> **For agentic workers:** Use superpowers:subagent-driven-development for this single coherent task. The user authorized immediate delegated implementation; do not request another plan approval.

**Goal:** Add one controller-ray-click completion alternative to each of four LearnToAsk voice quests.

**Architecture:** One new runtime component, `ButtonQuestSourceV2 : QuestSourceV2`, adapts Unity UI pointer/click events to guarded `button` completion. Existing Quest arbitration and telemetry remain authoritative. Author the button views and four source bindings in the current scene/graph.

**Tech Stack:** Unity C#, Unity UI Button, TextMeshPro, existing Quiz XR pointer/EventSystem path.

**Spec:** `_bmad-output/specs/spec-learntoask-alternative-completion-button/SPEC.md` and all companions.

## Global constraints

- Work in the current Unity checkout so the user can immediately review it; preserve local edits. No commit/push or Unity launch.
- One new runtime C# file; focused test/audit files and their Unity metadata may also be added.
- Modify only project Scripts/Scenes for product changes; preserve existing graph introductions, edges and timeouts.
- Use two-line text `Con Đã Nói` / `Tiếp tục`; one click, no hold duration. Show only the currently active eligible source's view.
- Do not modify QuestSourceV2, QuestNodeExecutor, schemas, vendor SDKs or microphone code.
- Run upstream GitNexus impact before editing existing symbols; report blast radius, warn for high/critical risk.
- Limit verification to T-01/T-02/T-03 in acceptance.md; user owns Unity execution and UI/controller/spatial review.

## Review focus

Captured pointer gestures cannot cross activation/pause boundaries; duplicate click listeners cannot progress twice; hidden views must not disable their source hosts; raycaster/EventSystem must match the actual Quiz setup; scene YAML/graph edits must preserve user changes. Cover new guards in focused tests and wiring in the static audit, leaving headset behavior to the user.

## Task 1: Implement and wire the complete alternative

**Files:**
- Create `Assets/Project/Scripts/Gameplay/LessonGraphV2/Questing/Sources/ButtonQuestSourceV2.cs` and `.meta`.
- Create focused `ButtonQuestSourceV2Tests.cs` and optional scoped static audit under `Assets/Project/Scripts/Gameplay/LessonGraphV2/Tests/Editor/`, with `.meta`.
- Modify `Assets/Project/Scenes/LearnToAsk-V2.unity` and `LearnToAsk-LessonGraph.asset`.

**Interfaces:** consume the existing source lifecycle, `TryComplete(string activationId, string completionChannel)`, Unity UI pointer events and authored scene references. Produce source results with channel `button` and four `<voice-binding>.button` alternatives; preserve voice.

- [x] Read the spec, current sources and nested test AGENTS. Resolve the working Quiz UI raycaster/rig path; inspect the existing runner pause readiness before choosing the smallest integration.
- [x] Add focused tests first for winner/channel/loser cancellation, activation-scoped click and cleanup/reactivation. Run only non-Unity checks available; document Unity tests as not executed rather than launching Unity to obtain red/green evidence.
- [x] Implement one runtime file. Capture pointer identity and activation at press; accept click only for the same active running scope. Cleanup listeners and invalidate gestures. Keep source hosts active while graphics/raycasts are hidden.
- [x] Wire four distinct sources and UI views using the same authored structure/anchor, with existing input infrastructure. Add the four button bindings without rewriting unrelated YAML.
- [x] Run the scoped static audit against saved baseline scene/graph; inspect diff; run git diff --check and GitNexus detect_changes. Report exact focused test filters plus unverified Unity/headset work.
- [x] One independent review for this coherent change set; fix only material findings and recheck affected portions.

## Preflight and authorization

Single task owns all interfaces; no cross-task file conflicts. The user's immediate implementation request supersedes additional approval ceremony. Existing dirty files are preserved by snapshots under `.superpowers/learntoask-button/baseline/`. No new exhaustive regression suite, separate whole-branch review or process artifact sequence is required for this small change.
