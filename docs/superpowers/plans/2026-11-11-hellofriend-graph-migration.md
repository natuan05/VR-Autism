# Hello Friend Graph Migration Implementation Plan

> **For agentic workers:** Use superpowers:subagent-driven-development with the user's explicit parallel implementation request. One parent integration review only; no agent reviews or commits.

**Goal:** Fully configure HelloFriend-V2 as a launchable LessonGraph V2 lesson preserving the existing alternating conversation with Nam.

**Architecture:** Reuse the LearnToAsk V2 runtime composition and existing XR rig. Use five scene-owned copies of Nam timelines, four voice quests, introduction/conclusion dialogue, a parallel farewell/conclusion join, and a completion checkpoint. Keep legacy HelloFriend and existing dirty work intact.

**Tech Stack:** Unity serialized YAML, C#, existing LessonGraphV2, LiveKit, Firebase lesson metadata.

**Spec:** Approved graph/hierarchy proposal in this chat on 2026-11-11; user authorized full parallel setup and minimum reviews.

## Global Constraints
- Work in the current feature checkout to preserve available uncommitted V2 reference setup; do not change branches, commit, or edit unrelated dirty files.
- Editable production roots: Assets/Project/Scripts and Assets/Project/Scenes; web source only if required. Build-settings and lesson launch metadata updates are specifically necessary for the authorized full setup.
- Do not launch Unity. Run focused static checks, git diff --check, GitNexus detect_changes. User performs Unity acceptance.
- Run GitNexus upstream impact and report risk before modifying existing code symbols. Prefer asset configuration and additive scoped tests over shared runtime changes.
- Maintain existing LiveKit contracts, exclusive microphone owner, and persistence ownership.
- Models: every delegated task uses gpt-6.1-sol, low. Workers do not delegate.

## Shared Interfaces
- Graph: Assets/Project/Scenes/HelloFriend-LessonGraph.asset, GUID 8e4f7b0ac1d24ed8957ea62c073a104f.
- Timeline copies in Assets/Project/Scenes/HelloFriendV2: NamHelloV2, NamSayNameV2, NamSayAgeV2, NamSayByeV2, NamGoToV2 (.playable). GUIDs c2c806df38024a2693679fa2ed760001 through c2c806df38024a2693679fa2ed760005 in that order. Each emits existing next_quest signal (366064912c7e7cb4589e30f1f1758cb1).
- Bindings: hellofriend.say-hello, hellofriend.say-name, hellofriend.say-age, hellofriend.say-goodbye. Prompt route teacher-npc.
- Nodes: teacher_intro -> nam_enters -> say_hello -> nam_says_name -> say_name -> nam_says_age -> say_age -> nam_says_goodbye -> say_goodbye -> closing_parallel -> closing_gate -> hellofriend_complete. closing_parallel owns nam_leaves and teacher_conclusion. Gate requires both successful branches; child timeouts must not masquerade as successful spoken completion. Failed results terminate safely. Ordinary sequential success/skipped/timeout advance.
- All quests and timelines bounded at 300 seconds; blocking dialogue 20 seconds. Checkpoint hellofriend.complete. Intro: "Hôm nay con sẽ làm quen với một người bạn mới. Con hãy lắng nghe và trò chuyện cùng bạn nhé." Conclusion: "Con vừa làm quen với bạn Nam. Bài học hôm nay kết thúc rồi, cô khen con."
- Preserve existing local Nam audio and lip sync. Voice goal/phrases configured through V2 lesson metadata snapshot, not hardcoded scene fallback.

## Review Focus
- Every timeline output bound to the correct Nam/door/AudioSource/uLipSync component; no lingering director autoreplay.
- Removed scripts and obsolete NPC UnityEvents absent from new scene while legacy remains unchanged.
- Nam lifecycle, pose/door state and pause/skip cleanup remain deterministic.
- Scene launch requires enabled build entry and canonical V2 metadata with all four voice bindings.
- Final parallel/join and terminal telemetry execute once; old TimeManager/ActionManager do not also own persistence.

## Task 1: Graph and timeline assets
- [ ] Create graph plus five timeline copies with stable GUIDs above and complete signal tracks; don't edit original art/audio assets or scene.
- [ ] Add meaningful focused asset/graph tests under Scripts/Gameplay/LessonGraphV2/Tests/Editor after reading its AGENTS.md. A runnable Node static audit can cover serialized graph topology and timeline signals without launching Unity; verify it fails before implementation.
- [ ] Report asset paths, output binding IDs, checks, and any integration needs to parent.

## Task 2: Scene composition and hierarchy
- [ ] Own only HelloFriend-V2.unity and any narrowly needed scene-scoped additive helper under Scripts (impact first if modifying an existing symbol).
- [ ] Compose approved hierarchy, existing XR rig, single shared director with bindings for all five timeline assets, runtime owner/definition/runner/bindings/transports/remote/lifecycle/sensor/presentation based on current LearnToAsk V2.
- [ ] Remove missing custom speech references, obsolete ActionManager/NPC callbacks, competing persistence owners from new scene. Preserve Teacher/Nam visuals, existing audio and lip sync.
- [ ] Configure Nam initial state and timeline lifecycle; report any gaps rather than changing shared runtime casually.
- [ ] Verify local references resolve, report focused manual checks.

## Task 3: Launch configuration and voice metadata
- [ ] Inspect Unity/web launch policies and Firebase metadata. Own build enablement/launch seed or migration data; don't edit graph or scene.
- [ ] Enable HelloFriend-V2 build entry and deactivate legacy HelloFriend entry, as narrowly authorized for launch setup.
- [ ] Prepare canonical Greet_1 update (scene_name HelloFriend-V2, practical, voice_schema_version 2, voice revision and four quest goals/default_phrases); preserve unrelated lesson and child data. Reuse existing V2 metadata structure.
- [ ] Apply canonical metadata only after parent has verified scene configuration. If provider cannot write, create a precise runnable migration artifact in permitted Scripts/Editor and report blocker.
- [ ] Run focused launch checks without changing generic runtime contract or unrelated lessons.

## Final Integration
- [ ] Parent performs one independent review of the coherent change set, fixes material issues, runs focused non-Unity validation plus diff --check and detect_changes.
- [ ] Refresh index after major file creation if permissions permit. Report changed files, external changes, and smallest Unity acceptance checks; do not claim Unity compilation or headset validation.

## Execution Record
- Task 1 complete: 14-node graph, five scene-local timeline copies and post-clip completion signals; static audit RED then GREEN.
- Task 2 complete: existing HelloFriend-V2 scene updated directly, runtime hierarchy and four voice sources composed, all 12 non-signal outputs bound, legacy owners removed from new scene. A scene-scoped helper preserves Nam/door pose, including during audio-only clips. Three EditMode tests await user-run Unity execution.
- Task 3 complete: new build entry enabled and old entry disabled; canonical lessons/Greet_1 migrated to practical/schema 2/HelloFriend-V2/revision 1/four approved voice bindings. Readback matches, repeat dry-run is a no-op. No child documents changed.
- One parent integration review found audio-only playback released the pose hold; corrected and scoped source rechecked. Graph audit, scene audit (2,177 linked documents), migration assertions and scoped diff --check pass. Legacy scene unchanged.
- Ruling: final Parallel cannot have a checkpoint bypass under the existing graph validator. Only successful AllSuccess + And Gate reaches hellofriend.complete; final skip/timeout/failure terminates without that checkpoint. Ordinary sequential success/skipped/timeout continue as proposed.
- Final GitNexus detect_changes completed: medium aggregate risk, one existing TTS-cache flow; tracked HelloFriend changes are scene/build configuration and additive files are not represented by the old index. Refresh was attempted with registry access, but the analyzer failed with `Failed calling LOWER: Invalid UTF-8`; no shared runtime fix was attempted for this unrelated index problem.
- Remaining acceptance is user-run Unity compilation, `HelloFriendTimelineStateV2Tests`, and a paired Greet_1 flow including pose, pause/skip, audio/lip sync, final join and persistence. No Unity process was launched by the agents.
