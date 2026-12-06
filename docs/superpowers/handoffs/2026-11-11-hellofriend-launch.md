# HelloFriend V2 launch handoff

## Changes
- `ProjectSettings/EditorBuildSettings.asset`: disable only legacy HelloFriend, enable HelloFriend-V2 with existing scene GUID `23c4337d92d6ba940b5d0e095d9ee179`.
- `Assets/Project/Scripts/Editor/migrate-hellofriend-v2.cjs`: bounded, dry-run-by-default Firebase Admin migration; targets only `lessons/Greet_1`. Explicit apply requires reviewed preview and transaction verifies relevant fields have not changed. Repeat after success is a no-op.
- `docs/superpowers/handoffs/2026-11-11-hellofriend-metadata-preview.json`: exact scoped before metadata and proposed patch. No credentials, child data, or thumbnail access token.

## Metadata
Actual canonical metadata has five obsolete movement/gesture quests, without schema/revision. Approved patch replaces these with four conversation quests: `hellofriend.say-hello`, `hellofriend.say-name`, `hellofriend.say-age`, `hellofriend.say-goodbye`; scene `HelloFriend-V2`, type `practical`, schema 2, revision 1. Teacher opening uses the first default phrase; manual hints use default phrases. Child speaks to Nam, teacher prompts via scene route `teacher-npc`. Only explicit patch fields change; unrelated lesson metadata and all child phrase collections remain untouched.

Unity and web already route practical/schema-2 lessons to LessonGraph V2. No shared launch policy edits needed.

## Verification
- Node assertions passed for exact legacy preview, four bindings, revision increment, repeat no-op, retention of extra canonical quest fields, rejection of unknown shapes.
- Scoped `git diff --check` passed (Git emitted existing fsmonitor and line-ending notices).
- GitNexus `detect_changes(scope: all)` ran: medium aggregate dirty-workspace risk, 23 changed indexed symbols, one pre-existing audio-cache flow. No existing runtime symbol edited by this task; untracked migration/assets are not represented by the old index.
- Read-only Firestore dry-run succeeded using authorized local web admin credentials with narrow network escalation. Sandbox-only access cannot resolve Firestore DNS.
- Unity compilation/headset launch not run. Smallest acceptance: launch Greet_1, confirm HelloFriend-V2 loads, four conversational openings/hints and recognition work through teacher-npc.

## Applied external action
After parent scene-ready verification, applied the exact reviewed preview to `lessons/Greet_1` on 2026-11-11 with:

```powershell
node Assets/Project/Scripts/Editor/migrate-hellofriend-v2.cjs --web-root D:/Lab/VRA-web --apply --expected-preview docs/superpowers/handoffs/2026-11-11-hellofriend-metadata-preview.json
```

Transaction completed successfully. Follow-up read-only dry-run returned `changed: false`, `patch: null`, scene `HelloFriend-V2`, type `practical`, schema 2, revision 1, and all four exact conversation bindings. Readback saved in `docs/superpowers/handoffs/2026-11-11-hellofriend-metadata-readback.json`. Original preview retained for rollback reference. No child document or unrelated lesson field was written.
