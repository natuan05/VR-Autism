/* Dry-run by default. From repo root:
 * node Assets/Project/Scripts/Editor/migrate-hellofriend-v2.cjs --web-root D:/Lab/VRA-web
 * Add --apply only after the scene integration checks pass. No child documents are touched.
 */
'use strict';
const path = require('node:path');
const { createRequire } = require('node:module');
const fs = require('node:fs');
const { isDeepStrictEqual } = require('node:util');

const QUESTS = [
  { binding_id: 'hellofriend.say-hello', title: 'Chào bạn Nam', goal: 'Trẻ nói lời chào trực tiếp với bạn Nam.', default_phrases: ['Con hãy chào bạn Nam nhé.', 'Con có thể nói: Chào bạn Nam.'] },
  { binding_id: 'hellofriend.say-name', title: 'Giới thiệu tên', goal: 'Trẻ nói tên của mình với bạn Nam để làm quen.', default_phrases: ['Con hãy nói cho bạn Nam biết tên của con nhé.', 'Con có thể nói: Mình tên là, rồi nói tên của con.'] },
  { binding_id: 'hellofriend.say-age', title: 'Giới thiệu tuổi', goal: 'Trẻ nói tuổi của mình với bạn Nam.', default_phrases: ['Con hãy nói cho bạn Nam biết con mấy tuổi nhé.', 'Con có thể nói: Mình, rồi nói số tuổi của con.'] },
  { binding_id: 'hellofriend.say-goodbye', title: 'Tạm biệt bạn Nam', goal: 'Trẻ nói lời tạm biệt trực tiếp với bạn Nam.', default_phrases: ['Con hãy nói lời tạm biệt bạn Nam nhé.', 'Con có thể nói: Tạm biệt bạn Nam.'] },
];

function planMigration(before) {
  if (!before || before.type !== 'practical') throw new Error('Greet_1 must exist and be practical');
  if (!['HelloFriend', 'HelloFriend-V2'].includes(before.scene_name)) throw new Error('Unexpected Greet_1 scene_name');
  const old = Array.isArray(before.quests) ? before.quests : [];
  const legacy = ['greet-1.i-lai-gan-ban', 'greet-1.vay-tay-chao', 'greet-1.noi-xin-chao', 'greet-1.hoi-ten-ban', 'greet-1.bat-tay-ban'];
  const exactBindings = expected => old.length === expected.length && expected.every(id => old.some(q => q.binding_id === id));
  if (!exactBindings(legacy) && !exactBindings(QUESTS.map(q => q.binding_id))) throw new Error('Unexpected Greet_1 quest bindings; inspect before migrating');
  const quests = QUESTS.map(quest => ({
    ...(old.find(value => value.binding_id === quest.binding_id) || {}),
    ...quest,
  }));
  const patch = { scene_name: 'HelloFriend-V2', type: 'practical', voice_schema_version: 2, quests };
  const changed = Object.entries(patch).some(([key, value]) => JSON.stringify(before[key]) !== JSON.stringify(value));
  if (!changed) return null;
  const revision = before.voice_revision ?? 0;
  if (!Number.isSafeInteger(revision) || revision < 0 || revision === Number.MAX_SAFE_INTEGER) throw new Error('Invalid voice_revision');
  return { ...patch, voice_revision: revision + 1 };
}

async function main() {
  const args = process.argv.slice(2);
  const rootIndex = args.indexOf('--web-root');
  if (rootIndex < 0 || !args[rootIndex + 1]) throw new Error('Pass --web-root pointing to the authorized VRA-web checkout');
  const webRoot = path.resolve(args[rootIndex + 1]);
  const expectedIndex = args.indexOf('--expected-preview');
  const expected = expectedIndex >= 0 ? JSON.parse(fs.readFileSync(args[expectedIndex + 1], 'utf8')) : null;
  if (args.includes('--apply') && !expected) throw new Error('--apply requires --expected-preview from a reviewed dry-run');
  const requireWeb = createRequire(path.join(webRoot, 'package.json'));
  requireWeb('dotenv').config({ path: path.join(webRoot, '.env.local'), quiet: true });
  const admin = requireWeb('firebase-admin');
  const projectId = process.env.FIREBASE_PROJECT_ID || process.env.NEXT_PUBLIC_FIREBASE_PROJECT_ID;
  if (projectId !== 'vra-project-96d9c') throw new Error('Unexpected Firebase project; refusing migration');
  const { FIREBASE_CLIENT_EMAIL: clientEmail, FIREBASE_PRIVATE_KEY: key } = process.env;
  if (!clientEmail || !key) throw new Error('Missing local Firebase Admin credentials');
  const app = admin.initializeApp({ credential: admin.credential.cert({ projectId, clientEmail, privateKey: key.replace(/\\n/g, '\n') }) }, 'hellofriend-v2-migration');
  const timer = setTimeout(() => { console.error('Firestore deadline exceeded (30s); retry when network access is available.'); process.exit(1); }, 30000);
  try {
    const db = app.firestore();
    const ref = db.doc('lessons/Greet_1');
    const result = await db.runTransaction(async transaction => {
      const snapshot = await transaction.get(ref);
      const before = snapshot.data();
      const patch = planMigration(before);
      const scopedBefore = Object.fromEntries(['scene_name', 'type', 'voice_schema_version', 'voice_revision', 'quests'].filter(k => Object.hasOwn(before, k)).map(k => [k, before[k]]));
      if (patch && expected && (!isDeepStrictEqual(scopedBefore, expected.before) || !isDeepStrictEqual(patch, expected.patch))) throw new Error('Metadata changed since reviewed preview; dry-run and review again');
      if (args.includes('--apply') && patch) transaction.update(ref, patch);
      // Print only scoped lesson metadata, never credentials or child data.
      return { mode: args.includes('--apply') ? 'apply' : 'dry-run', document: ref.path, changed: !!patch,
        before: scopedBefore, patch };
    }, { maxAttempts: 1 });
    const output = JSON.stringify(result, null, 2);
    const outputIndex = args.indexOf('--output');
    if (outputIndex >= 0) {
      if (!args[outputIndex + 1]) throw new Error('Missing --output path');
      fs.writeFileSync(path.resolve(args[outputIndex + 1]), output + '\n', { flag: 'wx' });
    }
    console.log(output);
  } finally { clearTimeout(timer); await app.delete(); }
}

module.exports = { QUESTS, planMigration };
if (require.main === module) main().catch(error => { console.error(error.message); process.exitCode = 1; });
