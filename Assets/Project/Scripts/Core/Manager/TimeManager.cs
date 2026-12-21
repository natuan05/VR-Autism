using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using VRAutism.Core;
using UnityEngine;
using VRAutism.Quests;
using Debug = UnityEngine.Debug;
using VRAutism.Cloud;
using VRAutism.Cloud.Models;
using VRAutism.Core.Telemetry;
using VRAutism.Gameplay.Actions;
using VRAutism.Gameplay.LessonGraphV2.Runtime;

namespace VRAutism.Core
{
    public class TimeManager : MonoBehaviour
    {
        public static TimeManager Instance { get; private set; }

        [SerializeField] private DoubleVariable lessonTime;

        private Stopwatch _timer;
        private DateTime _startTime;

        // Tracks the current quest's start time to compute response_time
        private double _questStartSecond;
        private bool _v2SceneOwnsSessionPersistence;
        private bool _hasSavedSession;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            QuestController.OnActiveQuestCompleted -= LogQuestComplete;
        }

        private void Start()
        {
            _v2SceneOwnsSessionPersistence = LessonGraphSceneDefinitionV2.IsV2PersistenceOwned;
            QuestController.OnActiveQuestCompleted += LogQuestComplete;

            _startTime = DateTime.Now;

            var ctx = SessionContext.Instance;
            
            // Lấy metadata bài học từ SessionContext (đã được SceneMenuController fetch từ Firestore)
            string lessonId   = ctx != null ? ctx.LessonId : "";
            string lessonName = ctx != null ? ctx.LessonName : "";
            string levelName  = ctx != null ? ctx.LevelName : "";
            int levelIndex    = ctx != null ? ctx.LevelIndex : 0;
            string lessonType = ctx != null ? ctx.LessonType : "";
            string sessionId  = !string.IsNullOrEmpty(ctx?.SessionId) ? ctx.SessionId : Guid.NewGuid().ToString();
            string childId    = ctx != null ? ctx.ChildId : "";
            string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

            if (string.IsNullOrEmpty(lessonId))
            {
                Debug.LogWarning("[TimeManager] SessionContext không có LessonId — có thể đang chạy trực tiếp Scene để test.");
            }

            // The scene definition claims the V2 persistence boundary before Start can write,
            // including runs that later fail their readiness checks.
            if (!_v2SceneOwnsSessionPersistence)
            {
                FirebaseManager.Instance.BeginSession(
                    lessonId:   lessonId,
                    lessonName: lessonName,
                    levelName:  levelName,
                    levelIndex: levelIndex,
                    lessonType: lessonType,
                    sessionId:  sessionId,
                    childId:    childId,
                    hostId:     ctx != null ? ctx.HostId : ""
                );
            }

            bool startLegacyRemoteCommandListener = !_v2SceneOwnsSessionPersistence;
            bool needsLegacyCommands = string.Equals(lessonType, "quiz", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(lessonType, "theoretical", StringComparison.OrdinalIgnoreCase);
            if (startLegacyRemoteCommandListener && needsLegacyCommands && Cloud.RTDB.RemoteCommandListener.Instance == null)
            {
                var listenerObject = new GameObject("RemoteCommandListener (legacy lesson)");
                listenerObject.AddComponent<Cloud.RTDB.RemoteCommandListener>();
            }

            // Handshake: Báo cho Web Dashboard biết trẻ đã vào scene thành công.
            // Dùng SceneManager.GetActiveScene().name để luôn lấy đúng tên bài đang chạy,
            // bất kể loại bài là ActionManager hay QuizController.
            if (!string.IsNullOrEmpty(sessionId) && Cloud.RTDB.LiveSessionReporter.Instance != null)
            {
                Cloud.RTDB.LiveSessionReporter.Instance.SendLiveSessionHandshake(
                    sessionId,
                    currentScene,
                    startLegacyRemoteCommandListener: startLegacyRemoteCommandListener);
            }

            // [MỚI] Kích hoạt luồng Telemetry thu thập dữ liệu hành vi trẻ mỗi 2s
            if (!string.IsNullOrEmpty(sessionId) && TelemetryStreamer.Instance != null)
            {
                TelemetryStreamer.Instance.StartStreaming(sessionId);
            }

            Debug.Log("[TimeManager] Session started at: " + _startTime.ToString("yyyy-MM-dd HH:mm:ss"));
        }

        public void StartLessonTime()
        {
            _timer = new Stopwatch();
            _timer.Start();
            lessonTime.Value = TimeUtils.CurrentSecond;
        }

        /// <summary>Call when a new quest begins to capture its start timestamp.</summary>
        public void MarkQuestStart()
        {
            _questStartSecond = TimeUtils.CurrentSecond;
        }

        private void LogQuestComplete(object sender, ActiveQuestFinishedEventArgs e)
        {
            if (e == null) return;
            LogQuestComplete(
                e.QuestIndex,
                e.QuestName,
                e.CompletionStatus,
                e.HintsVerbal,
                e.HintsVisual,
                e.HintsPhysical,
                e.ResponseTimeFromHint
            );
        }

        /// <summary>
        /// Call when a quest is completed. Builds a QuestLogData and hands it
        /// to FirebaseManager's in-memory accumulator.
        /// </summary>
        public void LogQuestComplete(int questIndex, string questName, string completionStatus,
                                     int hintsVerbal = 0, int hintsVisual = 0, int hintsPhysical = 0,
                                     double responseTimeFromHint = -1.0)
        {
            double responseTime = TimeUtils.CurrentSecond - _questStartSecond;

            var log = new QuestLogData
            {
                index             = questIndex,
                quest_name        = questName,
                response_time     = responseTime,
                completion_status = completionStatus,
                hints_verbal      = hintsVerbal,
                hints_visual      = hintsVisual,
                hints_physical    = hintsPhysical,
                response_time_from_hint = responseTimeFromHint
            };

            if (!_v2SceneOwnsSessionPersistence)
                FirebaseManager.Instance.AccumulateQuestLog(log);
        }

        /// <summary>Gọi từ UnityEvent Inspector (không tham số). Defaults: success, score=0.</summary>
        public void SaveLessonTimeData() => SaveLessonTimeData("success", 0);

        /// <summary>Call when the lesson finishes. Finalises timing and triggers Firestore write.</summary>
        public void SaveLessonTimeData(string completionStatus = "success", int score = 0)
        {
            if (_hasSavedSession) return;
            _hasSavedSession = true;

            double durationSeconds;

            if (_timer != null)
            {
                _timer.Stop();
                durationSeconds = _timer.Elapsed.TotalSeconds;
            }
            else
            {
                durationSeconds = (DateTime.Now - _startTime).TotalSeconds;
                Debug.LogWarning("[TimeManager] SaveLessonTimeData: _timer was null, using _startTime fallback.");
            }

            if (!_v2SceneOwnsSessionPersistence)
                FirebaseManager.Instance.SaveSession(completionStatus, score, durationSeconds);
            Debug.Log($"[TimeManager] Lesson ended. Duration: {durationSeconds:F1}s, Status: {completionStatus}");

            if (!_v2SceneOwnsSessionPersistence)
            {
                // Legacy lessons own their ended signal here. V2's lifecycle component is
                // the sole owner of its terminal signal and stream teardown.
                var ctx = SessionContext.Instance;
                string sessionId = ctx != null ? ctx.SessionId : "";
                if (!string.IsNullOrEmpty(sessionId) && Cloud.RTDB.LiveSessionReporter.Instance != null)
                {
                    Cloud.RTDB.LiveSessionReporter.Instance.SendLiveSessionEnded(sessionId);
                }

                // [MỚI] Tắt thu thập chuỗi Telemetry
                if (TelemetryStreamer.Instance != null)
                {
                    TelemetryStreamer.Instance.StopStreaming();
                }
            }
        }

        /// <summary>
        /// Called by PairingManager when Web ends the session early (BUG-14).
        /// Merges completed quest_logs via transaction without overwriting Web's expert review
        /// and without re-emitting SendLiveSessionEnded.
        /// </summary>
        public void SaveInterruptedByWeb()
        {
            if (_v2SceneOwnsSessionPersistence || _hasSavedSession) return;
            _hasSavedSession = true;

            double durationSeconds;
            if (_timer != null)
            {
                _timer.Stop();
                durationSeconds = _timer.Elapsed.TotalSeconds;
            }
            else
            {
                durationSeconds = (DateTime.Now - _startTime).TotalSeconds;
            }

            if (FirebaseManager.Instance != null)
            {
                FirebaseManager.Instance.SaveInterruptedSession(durationSeconds);
            }

            if (TelemetryStreamer.Instance != null)
            {
                TelemetryStreamer.Instance.StopStreaming();
            }

            Debug.Log($"[TimeManager] Lesson interrupted by Web. Duration: {durationSeconds:F1}s");
        }


        public void StartQuestTime()
        {
            MarkQuestStart();
        }

        public void PauseLessonTimer()
        {
            if (_timer != null && _timer.IsRunning)
                _timer.Stop();
        }

        public void ResumeLessonTimer()
        {
            if (_timer != null && !_timer.IsRunning && !_hasSavedSession)
                _timer.Start();
        }

        public double GetTotalElapsedSeconds()
        {
            if (_timer != null) return _timer.Elapsed.TotalSeconds;
            return (DateTime.Now - _startTime).TotalSeconds;
        }
    }
}
