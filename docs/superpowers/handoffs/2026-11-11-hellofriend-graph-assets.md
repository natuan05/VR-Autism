# HelloFriend graph and timeline assets

Created `Assets/Project/Scenes/HelloFriend-LessonGraph.asset` (GUID `8e4f7b0ac1d24ed8957ea62c073a104f`) and five copies under `Assets/Project/Scenes/HelloFriendV2`, each with its assigned GUID ending `0001` through `0005`. No original art/audio timeline or shared runtime edits.

Graph: 14 nodes; alternating teacher intro, Nam enter, four voice quests and three local replies; final parallel owns Nam leave and blocking teacher conclusion. Ordinary sequential success/skipped/timeout advance. Final AllSuccess Parallel has only success -> And Gate -> success -> checkpoint `hellofriend.complete`. Final branch timeout, failed result, or parent skip/timeout ends without completion checkpoint. This prevents a missing spoken conclusion from claiming completion and satisfies the validator's single incoming Gate / no checkpoint before join rules. Nam leave explicitly maps timeout to Failed; dialogue timeout also fails AllSuccess.

All quests/timelines use 300s bounds; both blocking dialogues use 20s. Prompt route is `teacher-npc`. Quest binding IDs are exactly `hellofriend.say-hello`, `hellofriend.say-name`, `hellofriend.say-age`, `hellofriend.say-goodbye`; prompts remain metadata-owned.

## Shared director bindings

Original track fileIDs remain stable. Bind every Signal Track to the shared director's SignalReceiver.

| Timeline | Track fileID | Target |
| --- | --- | --- |
| NamHelloV2 | -9212684096936974165 | Door Animator |
| NamHelloV2 | -2741636429097944818 | Nam Animator |
| NamHelloV2 | -8150803732673837564 | Nam AudioSource |
| NamHelloV2 | -69902716413418626 | Nam uLipSync timeline event target |
| NamHelloV2 | -8286206441133768488 | SignalReceiver |
| NamHelloV2 | 900000000000000003 | Nam GameObject activation |
| NamSayNameV2 | -6127865725079595216 | Nam uLipSync timeline event target |
| NamSayNameV2 | 851944790667566098 | Nam AudioSource |
| NamSayAgeV2 | -6637694404628019855 | Nam uLipSync timeline event target |
| NamSayAgeV2 | -2121377961617490924 | Nam AudioSource |
| NamSayByeV2 | 2277660120681136779 | Nam uLipSync timeline event target |
| NamSayByeV2 | 692164842666734803 | Nam AudioSource |
| NamGoToV2 | -7679436240277635907 | Nam Animator |
| Other four timelines | 900000000000000001 | SignalReceiver |

Enter activation starts at zero and remains active after Stop (PostPlaybackState.Active). Initial Nam state stays scene-owned. Original door/Nam animation curves, audio references and lip sync clips are preserved; scene-scoped pose cleanup may be needed because director Stop restores animation properties.

Completion signal times: enter 8.6s, name 4.893673s, age 3.98932s, bye 9.183333s, leave 5.133333s. Every `next_quest` signal is after the original clip ends; fixed duration leaves another 0.1s for signal evaluation. This removes the legacy premature 3s advance and prevents enter animation truncation.

## Verification

`node Assets/Project/Scripts/Gameplay/LessonGraphV2/Tests/Editor/HelloFriendGraphAssetAudit.cjs`: RED on absent graph before implementation, then GREEN. Covers topology, ordinary outcome edges, final ownership/join boundaries, bounds, GUIDs, unique local IDs, linked emitters and post-clip signal times, enter active state.

Scoped `git -c core.fsmonitor=false diff --check`: passed. GitNexus detect_changes(all): medium, 23 touched symbols / 1 flow from existing unrelated dirty TTS cache work; new YAML/assets/static audit are unindexed, so it does not enumerate them. No existing production symbols modified; upstream symbol impact does not apply to additive assets/audit.

Unity not launched. Smallest manual checks: graph validates; initial Nam hidden through intro; Nam enters and door animates; all local utterances finish before each quest; Nam remains in place between timeline switches; farewell and teacher conclusion both finish before completion checkpoint; final skip/timeout does not emit completion.
