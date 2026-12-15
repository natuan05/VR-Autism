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
    }
}
