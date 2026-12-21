using System;
using System.IO;
using System.Collections.Generic;
using Firebase;
using Firebase.Firestore;
using Firebase.Extensions;
using UnityEngine;
using VRAutism.Cloud.Models;

namespace VRAutism.Cloud
{
    /// <summary>
    /// Manages all Firebase read/write for the VR app.
    /// 
    /// Architecture:
    ///   - Cloud Firestore: Persistent storage (sessions, quest_logs). Written ONCE in bulk at session end.
    ///   - Realtime DB:     Reserved for Phase 2 live features (pairing codes, remote commands).
    ///
    /// Data flow:
    ///   Gameplay → AccumulateQuestLog() [RAM] → SaveSession() → Firestore (one batch write)
    /// </summary>
    public class FirebaseManager : MonoBehaviour
    {
        public static FirebaseManager Instance { get; private set; }

        private FirebaseFirestore _db;
        private bool _isReady;

        // In-memory accumulator — populated during the lesson, written at end
        private SessionData _currentSession;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task.Result == DependencyStatus.Available)
                {
                    _db = FirebaseFirestore.DefaultInstance;
                    _isReady = true;
                    Debug.Log("[FirebaseManager] Firestore ready.");
                }
                else
                {
                    Debug.LogError("[FirebaseManager] Firebase init failed: " + task.Result);
                }
            });
        }

        // ─────────────────────────────────────────────────────────────────────
        // SESSION LIFECYCLE
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>Call this at lesson start to initialise the in-memory session container.</summary>
        public void BeginSession(string lessonId, string lessonName, string levelName, int levelIndex, string lessonType, string sessionId = null, string childId = null, string hostId = null, string lessonVersion = null)
        {
            string resolvedVersion = !string.IsNullOrEmpty(lessonVersion)
                ? lessonVersion
                : (VRAutism.Core.SessionContext.Instance?.LessonVersion ?? "");

            _currentSession = new SessionData
            {
                session_id       = string.IsNullOrEmpty(sessionId) ? Guid.NewGuid().ToString() : sessionId,
                child_profile_id = childId ?? "",
                hosted_by        = hostId ?? "",
                device_id        = SystemInfo.deviceUniqueIdentifier,
                lesson_id        = lessonId,
                lesson_version   = resolvedVersion,
                lesson_name      = lessonName,
                level_name       = levelName,
                level_index      = levelIndex,
                type             = lessonType,
                start_time       = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"),
                completion_status = "aborted",   // default; overwritten on success
                quest_logs       = new List<QuestLogData>()
            };

            Debug.Log($"[FirebaseManager] Session started: {_currentSession.session_id}");
        }

        /// <summary>
        /// Records the total configured quests/questions for the active session (e.g. Quiz total questions).
        /// </summary>
        public void SetTotalQuests(int totalQuests)
        {
            if (_currentSession == null || totalQuests <= 0) return;
            _currentSession.total_quests = totalQuests;
        }

        /// <summary>
        /// Accumulates a completed quest's data into RAM.
        /// Called by QuestController after each quest finishes.
        /// </summary>
        public void AccumulateQuestLog(QuestLogData log)
        {
            if (_currentSession == null)
            {
                Debug.LogError("[FirebaseManager] AccumulateQuestLog called before BeginSession.");
                return;
            }
            _currentSession.quest_logs.Add(log);
        }

        /// <summary>
        /// Finalises and bulk-writes the entire session to Firestore.
        /// Call this once at the very end of the lesson.
        /// </summary>
        public void SaveSession(string completionStatus, int score, double durationSeconds)
        {
            if (!_isReady || _currentSession == null)
            {
                Debug.LogError("[FirebaseManager] SaveSession called before Firebase was ready or BeginSession was called.");
                return;
            }

            SessionData session = _currentSession;
            session.finish_time       = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
            session.duration          = durationSeconds;
            session.completion_status = completionStatus;
            session.score             = score;

            // Merge with existing teacher review fields while retaining Firestore's offline write queue.
            DocumentReference docRef = _db
                .Collection(FirebasePaths.Sessions)
                .Document(session.session_id);

            docRef.SetAsync(session, SetOptions.MergeAll).ContinueWithOnMainThread(task =>
            {
                if (task.IsCompletedSuccessfully)
                {
                    Debug.Log($"[FirebaseManager] Session saved: {session.session_id}");
                    if (ReferenceEquals(_currentSession, session))
                        _currentSession = null;
                }
                else
                {
                    Debug.LogError("[FirebaseManager] Failed to save session: " + task.Exception);
                }
            });
        }

        /// <summary>
        /// Saves an early-stopped (interrupted) legacy session using a Firestore transaction
        /// so machine-owned fields (quest_logs, lesson metadata) are merged without overwriting
        /// an expert's already-submitted score, evaluation, or completion_status (BUG-14).
        /// </summary>
        public void SaveInterruptedSession(double durationSeconds)
        {
            if (!_isReady || _currentSession == null)
            {
                Debug.LogWarning("[FirebaseManager] SaveInterruptedSession skipped: Firebase not ready or no active session.");
                return;
            }

            SessionData session = _currentSession;
            _currentSession = null;

            if (string.IsNullOrEmpty(session.session_id))
                return;

            string finishTime = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
            var questLogs = new List<Dictionary<string, object>>();
            if (session.quest_logs != null)
            {
                foreach (QuestLogData q in session.quest_logs)
                {
                    if (q == null) continue;
                    questLogs.Add(new Dictionary<string, object>
                    {
                        ["index"] = q.index,
                        ["quest_name"] = q.quest_name ?? "",
                        ["response_time"] = q.response_time,
                        ["completion_status"] = q.completion_status ?? "",
                        ["hints_verbal"] = q.hints_verbal,
                        ["hints_visual"] = q.hints_visual,
                        ["hints_physical"] = q.hints_physical,
                        ["response_time_from_hint"] = q.response_time_from_hint
                    });
                }
            }

            DocumentReference docRef = _db
                .Collection(FirebasePaths.Sessions)
                .Document(session.session_id);

            _db.RunTransactionAsync(async transaction =>
            {
                DocumentSnapshot snapshot = await transaction.GetSnapshotAsync(docRef);
                IDictionary<string, object> existing = snapshot.Exists ? snapshot.ToDictionary() : null;
                bool hasExpertReview = existing != null &&
                    (existing.ContainsKey("expert_reviewed_at") || existing.ContainsKey("evaluation"));

                var patch = new Dictionary<string, object>
                {
                    ["session_id"] = session.session_id,
                    ["child_profile_id"] = session.child_profile_id ?? "",
                    ["hosted_by"] = session.hosted_by ?? "",
                    ["device_id"] = session.device_id ?? "",
                    ["lesson_id"] = session.lesson_id ?? "",
                    ["lesson_version"] = session.lesson_version ?? "",
                    ["lesson_name"] = session.lesson_name ?? "",
                    ["level_name"] = session.level_name ?? "",
                    ["level_index"] = session.level_index,
                    ["type"] = session.type ?? "",
                    ["start_time"] = session.start_time ?? finishTime,
                    ["quest_logs"] = questLogs
                };

                if (session.total_quests > 0)
                    patch["total_quests"] = session.total_quests;
                if (!hasExpertReview && (existing == null || !existing.ContainsKey("completion_status")))
                    patch["completion_status"] = "interrupted";
                if (!hasExpertReview && (existing == null || !existing.ContainsKey("score")))
                    patch["score"] = 0;
                if (existing == null || !existing.ContainsKey("duration"))
                    patch["duration"] = durationSeconds;
                if (existing == null || !existing.ContainsKey("finish_time"))
                    patch["finish_time"] = finishTime;

                transaction.Set(docRef, patch, SetOptions.MergeAll);
            }).ContinueWithOnMainThread(task =>
            {
                if (task.IsCompletedSuccessfully)
                {
                    Debug.Log($"[FirebaseManager] Interrupted session merged: {session.session_id} ({questLogs.Count} quests)");
                }
                else
                {
                    Debug.LogError("[FirebaseManager] Failed to merge interrupted session: " + task.Exception);
                }
            });
        }
    }
}
