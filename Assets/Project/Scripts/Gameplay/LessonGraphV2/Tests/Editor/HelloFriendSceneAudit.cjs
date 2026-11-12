// Startup wiring checks runnable without launching Unity.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '../../../../../../..');
const scenePath = 'Assets/Project/Scenes/HelloFriend-V2.unity';
const source = fs.readFileSync(path.join(root, scenePath), 'utf8').replace(/\r\n/g, '\n');
const docs = new Map();
for (const block of source.split(/(?=^--- !u!)/m)) {
  const header = block.match(/^--- !u!(\d+) &(-?\d+)/);
  if (!header) continue;
  assert.ok(!docs.has(header[2]), `Duplicate Unity fileID ${header[2]}`);
  docs.set(header[2], { type: header[1], block });
}
const components = (name) => [...docs.values()].filter(doc =>
  doc.type === '114' && doc.block.includes(`.${name}\n`));
function single(name) {
  const matches = components(name);
  assert.equal(matches.length, 1, `Expected one ${name}, got ${matches.length}`);
  assert.match(matches[0].block, /^  m_Enabled: 1$/m, `${name} disabled`);
  return matches[0].block;
}
function local(block, field) {
  const id = block.match(new RegExp(`^  ${field}: \\{fileID: (-?\\d+)\\}$`, 'm'))?.[1];
  assert.ok(id && id !== '0' && docs.has(id), `Unresolved ${field}: ${id}`);
  return docs.get(id).block;
}
function assertActive(block) {
  const go = local(block, 'm_GameObject');
  assert.match(go, /^  m_IsActive: 1$/m, 'Runtime host inactive');
  const transformRef = [...go.matchAll(/component: \{fileID: (-?\d+)\}/g)]
    .map(match => docs.get(match[1]))
    .find(doc => doc && (doc.type === '4' || doc.type === '224'));
  assert.ok(transformRef, 'Runtime host has no Transform');
  let transform = transformRef.block;
  const visited = new Set();
  while (true) {
    const parent = transform.match(/^  m_Father: \{fileID: (-?\d+)\}$/m)?.[1];
    if (!parent || parent === '0') break;
    assert.ok(!visited.has(parent), 'Hierarchy cycle');
    visited.add(parent);
    const parentTransform = docs.get(parent)?.block;
    assert.ok(parentTransform, `Missing parent Transform ${parent}`);
    // Stripped prefab transforms inherit their active state from the existing rig.
    if (!parentTransform.includes('  m_GameObject:')) break;
    assert.match(local(parentTransform, 'm_GameObject'), /^  m_IsActive: 1$/m, 'Inactive runtime ancestor');
    transform = parentTransform;
  }
}
const definition = single('LessonGraphSceneDefinitionV2');
assertActive(definition);
single('LessonGraphRuntimeOwnerV2');
for (const [field, type] of Object.entries({
  _runner: 'LessonGraphRunner', _bindings: 'LessonGraphBindings',
  _dialogueTransport: 'LiveKitDialogueTransportV2', _remoteBridge: 'LiveKitLessonRemoteBridgeV2',
  _timelinePlaybackController: 'TimelinePlaybackController',
})) {
  const component = local(definition, field);
  assert.ok(component.includes(`.${type}\n`), `${field} points to wrong component`);
  assertActive(component);
}
assert.match(definition, /_lessonGraph: \{fileID: 11400000, guid: 8e4f7b0ac1d24ed8957ea62c073a104f, type: 2\}/);
const bindings = local(definition, '_bindings');
const expectedBindings = ['say-hello', 'say-name', 'say-age', 'say-goodbye'].map(id => `hellofriend.${id}`);
const sources = components('VoiceQuestSourceV2');
assert.equal(sources.length, 4, 'Expected four voice quest sources');
for (const binding of expectedBindings) {
  const entry = bindings.match(new RegExp(`_bindingId: ${binding.replace('.', '\\.')}\\n\\s+_source: \\{fileID: (\\d+)\\}`));
  assert.ok(entry, `Missing binding ${binding}`);
  const quest = docs.get(entry[1])?.block;
  assert.ok(quest?.includes('.VoiceQuestSourceV2\n'), `${binding} must resolve to a voice source`);
  assert.match(quest, /_npcBindingId: teacher-npc/);
  assertActive(quest);
}
single('LiveKitVoiceQuestTransportV2');
single('LessonGraphLifecycleV2');
// The existing V2 scenes retain TimeManager.Start for the RTDB handshake,
// LiveKit connection and telemetry startup. Its legacy persistence is V2-gated.
const startup = [...docs.values()].filter(doc => doc.type === '114' &&
  doc.block.includes('guid: 0963498e461ea5a43b5129c9227aeeb2'));
assert.equal(startup.length, 1, 'Expected one active session handshake bootstrap (TimeManager)');
assert.match(startup[0].block, /^  m_Enabled: 1$/m);
assertActive(startup[0].block);
for (const file of ['Assets/Project/Scenes/LearnToAsk-V2.unity', scenePath]) {
  const sceneText = fs.readFileSync(path.join(root, file), 'utf8');
  assert.ok(!sceneText.includes('guid: defe48c3c69b6604386a88a3d23b8f32'),
    `${file}: V2 persistence must not retain a scene-local legacy FirebaseManager`);
  assert.ok(sceneText.includes('guid: 0963498e461ea5a43b5129c9227aeeb2'),
    `${file}: keep the session handshake bootstrap`);
  const sceneIds = new Set([...sceneText.matchAll(/^--- !u!\d+ &(-?\d+)/gm)].map(match => match[1]));
  for (const reference of sceneText.matchAll(/\{fileID: (-?\d+)\}/g)) {
    assert.ok(reference[1] === '0' || sceneIds.has(reference[1]),
      `${file}: dangling local or SceneRoots fileID ${reference[1]}`);
  }
}
const route = single('NpcAudioRouteBindingV2');
assert.match(route, /_npcBindingId: teacher-npc/);
local(route, '_audioSource');
const timeline = local(definition, '_timelinePlaybackController');
const director = local(timeline, '_director');
assert.match(director, /^PlayableDirector:$/m);
assert.match(director, /^  m_PlayOnAwake: 0$/m);
for (let i = 1; i <= 5; i++) {
  const guid = `c2c806df38024a2693679fa2ed76000${i}`;
  assert.ok(director.includes(guid), `Shared director has no output bindings for timeline ${i}`);
}
for (const [id, doc] of docs) {
  for (const reference of doc.block.matchAll(/\{fileID: (-?\d+)\}/g)) {
    assert.ok(reference[1] === '0' || docs.has(reference[1]), `Document ${id} has dangling local fileID ${reference[1]}`);
  }
}
for (const oldGuid of [
  '9cdd29a1c102e2e45b1ef7967436a7e0', // ActionManager
  'b67575af9a3c4d329142a6936583b928', // QuestController
  'ba743457ed6a32f4f90b843801cff7ea', // removed SpeechResponser
  '594251787b7580c439321879b35a9b30', // removed SpeechRecognition
]) assert.ok(!source.includes(oldGuid), `Legacy runtime remains: ${oldGuid}`);
assert.doesNotMatch(source, /m_MethodName: (SetNpc|SaySomething|StartRecording|StopRecording|StartResponse|StopResponse)\n/);
console.log(`PASS HelloFriend scene: V2 ownership, session handshake bootstrap, four voice bindings, NPC routing, five timeline bindings, ${docs.size} linked documents, no legacy action owners`);
