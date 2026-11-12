# HelloFriend-V2 scene handoff

## Files
- `Assets/Project/Scenes/HelloFriend-V2.unity`
- `Assets/Project/Scripts/Gameplay/LessonGraphV2/Integration/HelloFriendTimelineStateV2.cs` and `.meta`
- `Assets/Project/Scripts/Gameplay/LessonGraphV2/Tests/Editor/HelloFriendTimelineStateV2Tests.cs` and `.meta`

## Composition
- Preserved classroom, door, Nam model/local audio/uLipSync, and existing active XR Manager prefab with classroom spawn `(7.404, 0, -3.377)`, facing 180 degrees. Removed disabled Convai prefab instances.
- Added `Actors` (Nam + existing LearnToAsk V2 Teacher copied with remapped local IDs) and `LessonGraphRuntime/VoiceQuests/SharedTimeline` hierarchy. No extra buttons.
- Configured definition, explicit runtime owner, runner, four voice sources/bindings, LiveKit transports/remote, teacher-npc audio route, lifecycle, presentation, telemetry and sensor bridge. Hands reference the active XR controller prefab transforms rather than model bones.
- Single director has no initial playable asset/autoplay and binds all 12 non-signal outputs from all five copied timelines to correct Nam Animator, door Animator, AudioSource, uLipSync and Nam GameObject. Runtime `TimelinePlaybackController` supplies signal bindings dynamically.
- Removed ActionManager, QuestController, missing speech scripts and obsolete NPC callbacks from the new scene. Retained the existing TimeManager startup component, as in LearnToAsk-V2, for the session handshake, LiveKit connection and telemetry startup; its existing V2 guard suppresses legacy session persistence. Legacy scene is untouched.
- Nam begins inactive. Scene-only helper captures Nam/door transforms through the runtime receiver's completion reaction, holds pose after graph teardown and throughout audio-only timelines, releases pose for entrance/departure, and hides Nam after departure stops. It leaves the Animator enabled and does not capture audio/blendshape state. On skip/cancellation it captures current pose via `director.stopped`; the existing runner cancels the current activation on pause and reactivates that node on resume, rather than resuming the timeline at its old playback time.

## Verification
- Parent `HelloFriendSceneAudit.cjs`: PASS, 2,177 linked documents, all local references resolved, runtime ownership/routes/bindings valid, legacy owners absent.
- Focused static checks: one director, one AudioListener in active XR prefab, tagged MainCamera, valid active XR left/right controller source transforms, Nam initially hidden: PASS.
- Scoped `git diff --check`: PASS. Helper/test whitespace and brace balance: PASS (not C# compilation).
- GitNexus upstream impact attempted for new `HelloFriendTimelineStateV2` and scoped `OnPlayed`: targets not found, risk UNKNOWN until reindex. Only authored production consumer is this scene; no baseline shared C# symbol changed. Parent owns final integrated detect_changes/reindex.
- Added three focused EditMode tests: dynamic-receiver completion snapshot; pose persistence across audio-only playback; departure hide/listener cleanup. Unity was not launched, so these tests and C# compilation remain unverified.

## Small Unity acceptance set
1. Run EditMode filter `HelloFriendTimelineStateV2Tests`.
2. Launch Greet_1 through GameMenu: confirm tracked rig/camera/audio listener and teacher introduction; Nam stays hidden until entrance, opens door/enters with correct local audio/lip sync, holds standing pose through all four voice quests, and leaves/hides during parallel conclusion.
3. Pause/resume and skip an entrance/audio/departure node; confirm no pose snap, replay, stuck audio, or duplicate completion/persistence. Exact `PlayableDirector.stopped` timing on cancellation and headset behavior require this focused runtime check.

## Parent integration result
- One integration review completed. The material audio-only pose-hold finding was corrected and scoped source rechecked; no broad review rounds.
- Fresh graph audit, scene audit and scoped diff check passed. Metadata migration applied and verified separately in the launch handoff; legacy scene unchanged.
- Final GitNexus detect_changes ran successfully (medium aggregate dirty-workspace risk from existing TTS-cache changes). New files remain outside its old index because refresh failed inside the analyzer with `Failed calling LOWER: Invalid UTF-8`. This limits code-index scope verification, not the successful serialized scene/graph checks.

## Startup correction after user acceptance
- User log: startup waited for LiveKit until its deadline. Editor.log confirmed the launch token and all four bindings were ready, but the lesson handshake/Connect path never ran.
- Root cause: the migration removed TimeManager even though its Start still owns SendLiveSessionHandshake, which connects LiveKit and starts POV/telemetry. Restored its three serialized records from the working LearnToAsk-V2 scene without changing shared C# or the deadline.
- Updated the scene audit to require one active startup bootstrap. RED reproduced the missing component; GREEN now checks 2,180 linked documents. Graph audit, bootstrap equality against LearnToAsk-V2 and scoped diff check also pass. GitNexus detect_changes was invoked after the correction.
- Focused user rerun: stop Play, launch a fresh Greet_1 session from GameMenu/Web, and confirm handshake success followed by LiveKit Connect and LESSON START. Unity runtime rerun remains user-owned.

## FirebaseManager ownership clarification
- FirebaseManager.cs is the application's legacy session accumulator/writer plus a dependency-check callback and a persistent singleton. It is not the Firebase SDK default app factory, nor is its private ready flag used by V2.
- On the accepted V2 path, GameMenu's RTDBConnection accesses FirebaseDatabase.GetInstance first, SceneMenuController loads Firestore metadata before entering the lesson, and FirebaseLessonTelemetrySinkV2 owns V2 writes using FirebaseFirestore.DefaultInstance. TimeManager guards BeginSession/AccumulateQuestLog/SaveSession behind !IsV2PersistenceOwned. No V2 consumer waits on FirebaseManager's callback.
- Removed the unused standalone FirebaseManager GameObject/component/Transform and its SceneRoots entry from LearnToAsk-V2. HelloFriend-V2 already had none. Kept FirebaseManager.cs and all other scenes unchanged because legacy lessons still call it; kept both V2 TimeManager startup components.
- Focused static audit now asserts both scenes have no legacy FirebaseManager, retain their startup bootstrap, and contain no dangling local/SceneRoots references. RED then GREEN passed; graph audit passed. Hash checks confirm the only LearnToAsk change in this turn is the three removed records plus one root entry; HelloFriend and shared C# are byte-identical to the pre-change baseline.
- Final detect_changes ran (medium aggregate dirty-workspace risk from pre-existing TTS work). Full LearnToAsk diff --check still reports pre-existing trailing whitespace in its uncommitted completion-button records, which were preserved byte-for-byte; the new audit has no whitespace failures. No Unity runtime run performed.
- Reference: https://firebase.google.com/docs/reference/unity/class/firebase/firebase-app (SDK default app creation is automatic and independent of the application's FirebaseManager class).
