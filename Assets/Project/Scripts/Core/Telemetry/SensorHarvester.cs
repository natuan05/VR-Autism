using System;
using System.Collections.Generic;
using UnityEngine;
using VRAutism.Core.Models;
using VRAutism.Gameplay.Actions;

namespace VRAutism.Core.Telemetry
{
    /// <summary>
    /// Thu thập dữ liệu cảm biến và hành vi của trẻ trong môi trường VR.
    /// Ghi mẫu liên tục qua FixedUpdate vào bộ đệm và tổng hợp 2 giây 1 lần.
    /// </summary>
    public class SensorHarvester : MonoBehaviour
    {
        // ══════════════════════════════════════════════════════════════
        //  INSPECTOR FIELDS
        // ══════════════════════════════════════════════════════════════

        [Header("Tùy biến XR Rig")]
        public Transform leftHand;
        public Transform rightHand;

        [Header("Tùy biến Gaze Cone")]
        [Range(1f, 45f)]
        public float gazeConeHalfAngle = 5f;
        public float maxRaycastDistance = 20f;
        public LayerMask focusLayerMask = Physics.DefaultRaycastLayers;

        [Header("Tùy biến Proximity (Tay gần mục tiêu)")]
        public float handNearThreshold = 0.30f;

        // ══════════════════════════════════════════════════════════════
        //  PRIVATE STATE
        // ══════════════════════════════════════════════════════════════

        private Camera _mainCamera;
        private Transform _currentQuestTarget;
        private string _explorationTargetName = string.Empty;
        private Vector3 _targetVisualCenter;
        private bool _lessonGraphRuntimeEnabled;
        private bool _lessonGraphSamplingEnabled;
        private Transform[] _lessonGraphTargets = Array.Empty<Transform>();
        private string[] _lessonGraphTargetNames = Array.Empty<string>();
        private string _lessonGraphSessionId = string.Empty;
        private string _lessonGraphRunId = string.Empty;
        private string _lessonGraphNodeId = string.Empty;
        private string _lessonGraphActivationId = string.Empty;
        private string _lessonGraphBindingId = string.Empty;
        private string[] _lessonGraphBindingIds = Array.Empty<string>();
        private int _lessonGraphNodeIndex = -1;
        private string _lessonGraphStatus = string.Empty;
        private float _lessonGraphLastVisualHintTime = -1f;

        private Vector3 _lastHeadPos;
        private float _lastPitchX;
        private float _lastYawY;
        private Vector3 _lastLeftHandPos;
        private Vector3 _lastRightHandPos;

        // ── Bộ đệm RawSample ──
        private struct RawSample
        {
            public float headVelocity;
            public float angularVelX;
            public float angularVelY;
            public float leftHandVel;
            public float rightHandVel;
            public bool isInGazeCone;
            public string focusObjectName;
            public float handDistance;
        }

        private readonly RawSample[] _buffer = new RawSample[150]; // Dự phòng 150 mẫu
        private int _bufferCount = 0;

        // ══════════════════════════════════════════════════════════════
        //  LIFECYCLE
        // ══════════════════════════════════════════════════════════════

        private void Awake()
        {
            _mainCamera = Camera.main;
            if (_mainCamera == null)
                Debug.LogWarning("[SensorHarvester] Không tìm thấy Camera.main!");
        }

        private void Start()
        {
            if (_mainCamera != null)
            {
                _lastHeadPos = _mainCamera.transform.position;
                _lastPitchX = _mainCamera.transform.eulerAngles.x;
                _lastYawY = _mainCamera.transform.eulerAngles.y;
            }

            if (leftHand != null)  _lastLeftHandPos  = leftHand.position;
            if (rightHand != null) _lastRightHandPos = rightHand.position;

            // Đọc cấu hình gaze_cone_angle từ SessionContext (nếu có)
            if (SessionContext.Instance != null && SessionContext.Instance.CurrentParams != null)
            {
                float configuredAngle = SessionContext.Instance.CurrentParams.Actions.GazeConeAngle;
                // Nếu giá trị hợp lệ trong khoảng [5, 15] độ
                if (configuredAngle >= 5f && configuredAngle <= 15f)
                {
                    gazeConeHalfAngle = configuredAngle / 2f;
                    Debug.Log($"[SensorHarvester] Áp dụng nón thị giác cố định từ Web: Góc toàn phần = {configuredAngle} độ (Nửa góc nón = {gazeConeHalfAngle} độ)");
                }
                else
                {
                    Debug.Log($"[SensorHarvester] Không cấu hình hoặc giá trị không hợp lệ ({configuredAngle}), sử dụng mặc định hệ thống: Nửa góc nón = {gazeConeHalfAngle} độ");
                }
            }
        }

        private void OnEnable()
        {
            QuestController.OnTargetTransformChanged += SetCurrentTarget;
        }

        private void OnDisable()
        {
            QuestController.OnTargetTransformChanged -= SetCurrentTarget;
            _explorationTargetName = string.Empty;
        }

        private void FixedUpdate()
        {
            if (_lessonGraphRuntimeEnabled && !_lessonGraphSamplingEnabled) return;
            SampleToBuffer();
        }

        // ══════════════════════════════════════════════════════════════
        //  PUBLIC API
        // ══════════════════════════════════════════════════════════════

        public void SetCurrentTarget(Transform target)
        {
            if (_lessonGraphRuntimeEnabled) return;
            if (ReferenceEquals(_currentQuestTarget, target)) return;

            ResetRawBuffer();
            _currentQuestTarget = target;
            if (target != null)
            {
                var col = target.GetComponentInChildren<Collider>();
                if (col != null)
                {
                    _targetVisualCenter = col.bounds.center;
                }
                else
                {
                    var rend = target.GetComponentInChildren<Renderer>();
                    _targetVisualCenter = rend != null ? rend.bounds.center : target.position;
                }
                Debug.Log($"[SensorHarvester] Mục tiêu mới: {target.name} | Tâm thực: {_targetVisualCenter}");
            }
        }

        /// <summary>
        /// Sets an exploration target label (e.g. "animal:Chicken") for free-exploration scenes
        /// that have neither Lesson Graph V2 nor QuestController. Ignored while V2 is active.
        /// </summary>
        public void SetExplorationTarget(string targetName)
        {
            if (_lessonGraphRuntimeEnabled) return;
            _explorationTargetName = string.IsNullOrWhiteSpace(targetName)
                ? string.Empty
                : targetName.Trim();
        }

        /// <summary>Clears any active exploration target label.</summary>
        public void ClearExplorationTarget()
        {
            _explorationTargetName = string.Empty;
        }

        /// <summary>Claims target ownership for a Lesson Graph V2 scene.</summary>
        public void SetLessonGraphRuntimeEnabled(bool enabled)
        {
            if (_lessonGraphRuntimeEnabled == enabled) return;

            _lessonGraphRuntimeEnabled = enabled;
            _lessonGraphSamplingEnabled = false;
            _currentQuestTarget = null;
            _explorationTargetName = string.Empty;
            _lessonGraphTargets = Array.Empty<Transform>();
            _lessonGraphTargetNames = Array.Empty<string>();
            _lessonGraphBindingIds = Array.Empty<string>();
            _lessonGraphBindingId = string.Empty;
            _lessonGraphStatus = enabled ? "cleared" : string.Empty;
            _lessonGraphSessionId = string.Empty;
            _lessonGraphRunId = string.Empty;
            _lessonGraphNodeId = string.Empty;
            _lessonGraphActivationId = string.Empty;
            _lessonGraphNodeIndex = -1;
            _lessonGraphLastVisualHintTime = -1f;
            ResetRawBuffer();
            ResetMovementBaselines();
        }

        /// <summary>
        /// Installs the active V2 runner scope and resolved source transforms. Transitions
        /// discard any partial sampling window so one snapshot can never mix activations.
        /// </summary>
        public void SetLessonGraphScope(
            string sessionId,
            string runId,
            string nodeId,
            string activationId,
            int nodeIndex,
            string status,
            string[] bindingIds,
            Transform[] targets)
        {
            SetLessonGraphRuntimeEnabled(true);

            var normalizedStatus = status ?? string.Empty;
            bool isRunning = string.Equals(normalizedStatus, "running", StringComparison.Ordinal);
            var nextBindingIds = isRunning ? CopyNonEmpty(bindingIds) : Array.Empty<string>();
            var nextTargets = isRunning ? CopyLiveTargets(targets) : Array.Empty<Transform>();
            var nextTargetNames = GetTargetNames(nextTargets);

            bool newRun = !string.Equals(_lessonGraphSessionId, sessionId, StringComparison.Ordinal) ||
                          !string.Equals(_lessonGraphRunId, runId, StringComparison.Ordinal);
            bool scopeChanged = newRun ||
                !string.Equals(_lessonGraphNodeId, nodeId, StringComparison.Ordinal) ||
                !string.Equals(_lessonGraphActivationId, activationId, StringComparison.Ordinal) ||
                _lessonGraphNodeIndex != nodeIndex ||
                !string.Equals(_lessonGraphStatus, normalizedStatus, StringComparison.Ordinal) ||
                !SameStrings(_lessonGraphBindingIds, nextBindingIds) ||
                !SameTransforms(_lessonGraphTargets, nextTargets);

            if (scopeChanged)
            {
                ResetRawBuffer();
                ResetMovementBaselines();
            }
            if (newRun) _lessonGraphLastVisualHintTime = -1f;

            _lessonGraphSessionId = sessionId ?? string.Empty;
            _lessonGraphRunId = runId ?? string.Empty;
            _lessonGraphNodeId = nodeId ?? string.Empty;
            _lessonGraphActivationId = activationId ?? string.Empty;
            _lessonGraphNodeIndex = nodeIndex;
            _lessonGraphStatus = normalizedStatus;
            _lessonGraphSamplingEnabled = isRunning;
            _lessonGraphBindingIds = nextBindingIds;
            _lessonGraphBindingId = nextBindingIds.Length > 0 ? nextBindingIds[0] : string.Empty;
            _lessonGraphTargets = nextTargets;
            _lessonGraphTargetNames = nextTargetNames;
        }

        public void SetAcceptedVisualHintTime(float sessionElapsedSeconds)
        {
            if (_lessonGraphRuntimeEnabled && sessionElapsedSeconds >= 0f &&
                !float.IsNaN(sessionElapsedSeconds) && !float.IsInfinity(sessionElapsedSeconds))
            {
                _lessonGraphLastVisualHintTime = sessionElapsedSeconds;
            }
        }

        public void ClearLessonGraphScope()
        {
            if (!_lessonGraphRuntimeEnabled) return;
            SetLessonGraphScope(
                _lessonGraphSessionId,
                _lessonGraphRunId,
                _lessonGraphNodeId,
                _lessonGraphActivationId,
                _lessonGraphNodeIndex,
                "cleared",
                Array.Empty<string>(),
                Array.Empty<Transform>());
        }

        /// <summary>
        /// Được gọi mỗi 2 giây từ TelemetryStreamer.
        /// Tổng hợp toàn bộ mẫu trong bộ đệm thành 1 bản ghi duy nhất, reset bộ đệm.
        /// </summary>
        public AggregatedSnapshot AggregateAndFlush(float sessionTimeOffset)
        {
            AggregatedSnapshot snapshot = new AggregatedSnapshot();
            snapshot.time_offset = sessionTimeOffset;

            if (_lessonGraphRuntimeEnabled)
            {
                snapshot.runtime = "lesson_graph_v2";
                snapshot.session_id = _lessonGraphSessionId;
                snapshot.run_id = _lessonGraphRunId;
                snapshot.node_id = _lessonGraphNodeId;
                snapshot.activation_id = _lessonGraphActivationId;
                snapshot.binding_id = _lessonGraphBindingId;
                snapshot.active_binding_ids = CopyNonEmpty(_lessonGraphBindingIds);
                snapshot.node_index = _lessonGraphNodeIndex;
                snapshot.status = _lessonGraphStatus;
                snapshot.last_visual_hint_time = _lessonGraphLastVisualHintTime;
                snapshot.expected_target = _lessonGraphTargetNames.Length == 0
                    ? "None"
                    : string.Join(", ", _lessonGraphTargetNames);
            }
            else if (QuestController.Instance != null)
            {
                snapshot.last_visual_hint_time = QuestController.Instance.GetLastVisualHintOrQuestStartTime();
                snapshot.expected_target = GetLegacyTargetName();
            }
            else
            {
                snapshot.last_visual_hint_time = -1f;
                string legacyTarget = GetLegacyTargetName();
                snapshot.expected_target =
                    string.Equals(legacyTarget, "None", StringComparison.Ordinal) &&
                    !string.IsNullOrEmpty(_explorationTargetName)
                        ? _explorationTargetName
                        : legacyTarget;
            }

            if (_bufferCount == 0)
            {
                snapshot.focus_object = "None";
                return snapshot;
            }

            float sumHeadVel = 0, sumAngX = 0, sumAngY = 0, sumLeft = 0, sumRight = 0;
            float peakHeadVel = 0, peakAngX = 0, peakAngY = 0, peakLeft = 0, peakRight = 0;

            int focusCount = 0;
            int nearCount = 0;
            float minDist = float.MaxValue;

            Dictionary<string, int> focusFreq = new Dictionary<string, int>();

            for (int i = 0; i < _bufferCount; i++)
            {
                var s = _buffer[i];

                sumHeadVel += s.headVelocity;
                sumAngX += s.angularVelX;
                sumAngY += s.angularVelY;
                sumLeft += s.leftHandVel;
                sumRight += s.rightHandVel;

                if (s.headVelocity > peakHeadVel) peakHeadVel = s.headVelocity;
                if (s.angularVelX > peakAngX) peakAngX = s.angularVelX;
                if (s.angularVelY > peakAngY) peakAngY = s.angularVelY;
                if (s.leftHandVel > peakLeft) peakLeft = s.leftHandVel;
                if (s.rightHandVel > peakRight) peakRight = s.rightHandVel;

                if (s.isInGazeCone) focusCount++;

                if (s.handDistance >= 0f)
                {
                    if (s.handDistance <= handNearThreshold) nearCount++;
                    if (s.handDistance < minDist) minDist = s.handDistance;
                }

                string obj = string.IsNullOrEmpty(s.focusObjectName) ? "None" : s.focusObjectName;
                if (focusFreq.ContainsKey(obj)) focusFreq[obj]++;
                else focusFreq[obj] = 1;
            }

            snapshot.head_vel_avg = sumHeadVel / _bufferCount;
            snapshot.head_vel_peak = peakHeadVel;
            snapshot.ang_vel_x_avg = sumAngX / _bufferCount;
            snapshot.ang_vel_x_peak = peakAngX;
            snapshot.ang_vel_y_avg = sumAngY / _bufferCount;
            snapshot.ang_vel_y_peak = peakAngY;
            snapshot.left_hand_vel_avg = sumLeft / _bufferCount;
            snapshot.left_hand_vel_peak = peakLeft;
            snapshot.right_hand_vel_avg = sumRight / _bufferCount;
            snapshot.right_hand_vel_peak = peakRight;

            snapshot.focus_ratio = (float)focusCount / _bufferCount;
            snapshot.hand_near_ratio = (float)nearCount / _bufferCount;
            snapshot.min_hand_dist = minDist == float.MaxValue ? -1f : minDist;

            string dominantObj = "None";
            int maxFreq = -1;
            foreach (var kvp in focusFreq)
            {
                if (kvp.Value > maxFreq)
                {
                    maxFreq = kvp.Value;
                    dominantObj = kvp.Key;
                }
            }
            snapshot.focus_object = dominantObj;

            // Reset
            ResetRawBuffer();
            return snapshot;
        }

        // ══════════════════════════════════════════════════════════════
        //  PRIVATE LOGIC
        // ══════════════════════════════════════════════════════════════

        private void SampleToBuffer()
        {
            if (_lessonGraphRuntimeEnabled && !_lessonGraphSamplingEnabled) return;
            if (_bufferCount >= _buffer.Length) return; // Prevent out-of-bounds

            float dt = Time.fixedDeltaTime;
            if (dt <= 0f) dt = 0.02f;

            RawSample sample = new RawSample();
            sample.focusObjectName = "None";
            sample.handDistance = -1f;

            if (_mainCamera != null)
            {
                Vector3 headPos = _mainCamera.transform.position;
                sample.headVelocity = Vector3.Distance(headPos, _lastHeadPos) / dt;
                _lastHeadPos = headPos;

                float pitchX = _mainCamera.transform.eulerAngles.x;
                float yawY = _mainCamera.transform.eulerAngles.y;

                sample.angularVelX = Mathf.Abs(Mathf.DeltaAngle(_lastPitchX, pitchX)) / dt;
                sample.angularVelY = Mathf.Abs(Mathf.DeltaAngle(_lastYawY, yawY)) / dt;

                _lastPitchX = pitchX;
                _lastYawY = yawY;

                // ── Gaze Raycast ──
                string raycastObjName = "None";
                Transform raycastHitTransform = null;
                Ray ray = new Ray(headPos, _mainCamera.transform.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxRaycastDistance, focusLayerMask))
                {
                    raycastHitTransform = hit.collider.transform;
                    if (_lessonGraphRuntimeEnabled)
                    {
                        raycastObjName = hit.collider.gameObject.name;
                    }
                    else
                    {
                        var questHit = hit.collider.GetComponentInParent<Quest>();
                        raycastObjName = questHit != null ? questHit.Name : hit.collider.gameObject.name;
                    }
                }

                // ── Gaze Cone ──
                if (_lessonGraphRuntimeEnabled)
                {
                    string focusedTargetName = FindLessonGraphTargetName(raycastHitTransform);
                    if (focusedTargetName == null)
                    {
                        for (int i = 0; i < _lessonGraphTargets.Length; i++)
                        {
                            Transform target = _lessonGraphTargets[i];
                            if (target == null) continue;
                            Vector3 targetCenter = GetTargetCenter(target);
                            float angleToTarget = Vector3.Angle(_mainCamera.transform.forward, targetCenter - headPos);
                            if (angleToTarget <= gazeConeHalfAngle)
                            {
                                focusedTargetName = _lessonGraphTargetNames[i];
                                break;
                            }
                        }
                    }

                    sample.isInGazeCone = focusedTargetName != null;
                    sample.focusObjectName = focusedTargetName ?? raycastObjName;
                }
                else if (_currentQuestTarget != null)
                {
                    var col = _currentQuestTarget.GetComponentInChildren<Collider>();
                    if (col != null) _targetVisualCenter = col.bounds.center;

                    Vector3 dirToTarget = _targetVisualCenter - headPos;
                    float angleToTarget = Vector3.Angle(_mainCamera.transform.forward, dirToTarget);

                    var currentQuest = _currentQuestTarget.GetComponent<Quest>();
                    string expectedTargetName = currentQuest != null ? currentQuest.Name : _currentQuestTarget.name;

                    bool inGazeCone = (angleToTarget <= gazeConeHalfAngle);
                    bool raycastHitTarget = (raycastObjName != "None" && raycastObjName == expectedTargetName);

                    if (inGazeCone || raycastHitTarget)
                    {
                        sample.isInGazeCone = true;
                        sample.focusObjectName = expectedTargetName;
                    }
                    else
                    {
                        sample.isInGazeCone = false;
                        sample.focusObjectName = raycastObjName;
                    }
                }
                else
                {
                    sample.isInGazeCone = false;
                    sample.focusObjectName = raycastObjName;
                }
            }

            if (leftHand != null)
            {
                sample.leftHandVel = Vector3.Distance(leftHand.position, _lastLeftHandPos) / dt;
                _lastLeftHandPos = leftHand.position;
            }

            if (rightHand != null)
            {
                sample.rightHandVel = Vector3.Distance(rightHand.position, _lastRightHandPos) / dt;
                _lastRightHandPos = rightHand.position;
            }

            if (_lessonGraphRuntimeEnabled)
            {
                sample.handDistance = GetHandDistanceToLessonGraphTargets();
            }
            else if (_currentQuestTarget != null)
            {
                var col = _currentQuestTarget.GetComponentInChildren<Collider>();

                float leftDist = float.MaxValue;
                if (leftHand != null)
                {
                    // Lấy điểm gần nhất trên bề mặt collider của vật
                    Vector3 targetPos = col != null ? col.ClosestPoint(leftHand.position) : _targetVisualCenter;
                    leftDist = Vector3.Distance(leftHand.position, targetPos);
                }

                float rightDist = float.MaxValue;
                if (rightHand != null)
                {
                    // Lấy điểm gần nhất trên bề mặt collider của vật
                    Vector3 targetPos = col != null ? col.ClosestPoint(rightHand.position) : _targetVisualCenter;
                    rightDist = Vector3.Distance(rightHand.position, targetPos);
                }

                sample.handDistance = Mathf.Min(leftDist, rightDist);
            }

            _buffer[_bufferCount++] = sample;
        }

        private string GetLegacyTargetName()
        {
            if (_currentQuestTarget == null) return "None";
            var currentQuest = _currentQuestTarget.GetComponent<Quest>();
            return currentQuest != null ? currentQuest.Name : _currentQuestTarget.name;
        }

        private static string[] CopyNonEmpty(string[] values)
        {
            if (values == null || values.Length == 0) return Array.Empty<string>();
            var copy = new List<string>(values.Length);
            for (int i = 0; i < values.Length; i++)
                if (!string.IsNullOrWhiteSpace(values[i])) copy.Add(values[i]);
            return copy.ToArray();
        }

        private static Transform[] CopyLiveTargets(Transform[] targets)
        {
            if (targets == null || targets.Length == 0) return Array.Empty<Transform>();
            var copy = new List<Transform>(targets.Length);
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null) copy.Add(targets[i]);
            return copy.ToArray();
        }

        private static string[] GetTargetNames(Transform[] targets)
        {
            if (targets == null || targets.Length == 0) return Array.Empty<string>();
            var names = new string[targets.Length];
            for (int i = 0; i < targets.Length; i++) names[i] = targets[i].name;
            return names;
        }

        private static bool SameStrings(string[] left, string[] right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left == null || right == null || left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (!string.Equals(left[i], right[i], StringComparison.Ordinal)) return false;
            return true;
        }

        private static bool SameTransforms(Transform[] left, Transform[] right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left == null || right == null || left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (!ReferenceEquals(left[i], right[i])) return false;
            return true;
        }

        private string FindLessonGraphTargetName(Transform hitTransform)
        {
            if (hitTransform == null) return null;
            for (int i = 0; i < _lessonGraphTargets.Length; i++)
            {
                Transform target = _lessonGraphTargets[i];
                if (target != null && (hitTransform == target || hitTransform.IsChildOf(target)))
                    return _lessonGraphTargetNames[i];
            }
            return null;
        }

        private float GetHandDistanceToLessonGraphTargets()
        {
            float minimumDistance = float.MaxValue;
            for (int i = 0; i < _lessonGraphTargets.Length; i++)
            {
                Transform target = _lessonGraphTargets[i];
                if (target == null) continue;
                Collider targetCollider = target.GetComponentInChildren<Collider>();
                Vector3 targetCenter = GetTargetCenter(target);

                if (leftHand != null)
                {
                    Vector3 closest = targetCollider != null ? targetCollider.ClosestPoint(leftHand.position) : targetCenter;
                    minimumDistance = Mathf.Min(minimumDistance, Vector3.Distance(leftHand.position, closest));
                }
                if (rightHand != null)
                {
                    Vector3 closest = targetCollider != null ? targetCollider.ClosestPoint(rightHand.position) : targetCenter;
                    minimumDistance = Mathf.Min(minimumDistance, Vector3.Distance(rightHand.position, closest));
                }
            }
            return minimumDistance == float.MaxValue ? -1f : minimumDistance;
        }

        private static Vector3 GetTargetCenter(Transform target)
        {
            var collider = target.GetComponentInChildren<Collider>();
            if (collider != null) return collider.bounds.center;
            var renderer = target.GetComponentInChildren<Renderer>();
            return renderer != null ? renderer.bounds.center : target.position;
        }

        private void ResetRawBuffer()
        {
            _bufferCount = 0;
        }

        private void ResetMovementBaselines()
        {
            if (_mainCamera != null)
            {
                _lastHeadPos = _mainCamera.transform.position;
                _lastPitchX = _mainCamera.transform.eulerAngles.x;
                _lastYawY = _mainCamera.transform.eulerAngles.y;
            }
            if (leftHand != null) _lastLeftHandPos = leftHand.position;
            if (rightHand != null) _lastRightHandPos = rightHand.position;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (_mainCamera == null) _mainCamera = GetComponentInChildren<Camera>();
            if (_mainCamera == null) return;

            Gizmos.color = Color.yellow;
            Vector3 camPos = _mainCamera.transform.position;
            Vector3 forward = _mainCamera.transform.forward;
            Gizmos.DrawRay(camPos, forward * maxRaycastDistance);

            bool isFocusing = false;
            string raycastObjName = "None";
            if (Physics.Raycast(camPos, forward, out RaycastHit hit, maxRaycastDistance, focusLayerMask))
            {
                var questHit = hit.collider.GetComponentInParent<Quest>();
                raycastObjName = questHit != null ? questHit.Name : hit.collider.gameObject.name;
            }

            if (_currentQuestTarget != null)
            {
                var col = _currentQuestTarget.GetComponentInChildren<Collider>();
                if (col != null)
                {
                    _targetVisualCenter = col.bounds.center;
                }
                else
                {
                    var rend = _currentQuestTarget.GetComponentInChildren<Renderer>();
                    _targetVisualCenter = rend != null ? rend.bounds.center : _currentQuestTarget.position;
                }

                Vector3 dirToTarget = _targetVisualCenter - camPos;

                var currentQuest = _currentQuestTarget.GetComponent<Quest>();
                string targetName = currentQuest != null ? currentQuest.Name : _currentQuestTarget.name;

                float angle = Vector3.Angle(forward, dirToTarget);
                
                isFocusing = (angle <= gazeConeHalfAngle) || (raycastObjName != "None" && raycastObjName == targetName);
            }

            Gizmos.color = isFocusing ? Color.green : new Color(1, 0, 0, 0.4f);
            
            int segments = 12;
            float radHalfAngle = gazeConeHalfAngle * Mathf.Deg2Rad;
            float radius = Mathf.Tan(radHalfAngle) * maxRaycastDistance;

            for (int i = 0; i < segments; i++)
            {
                float angle = i * 2 * Mathf.PI / segments;
                float nextAngle = (i + 1) * 2 * Mathf.PI / segments;

                Vector3 p1Rel = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, maxRaycastDistance);
                Vector3 p2Rel = new Vector3(Mathf.Cos(nextAngle) * radius, Mathf.Sin(nextAngle) * radius, maxRaycastDistance);

                Vector3 p1World = _mainCamera.transform.TransformPoint(p1Rel);
                Vector3 p2World = _mainCamera.transform.TransformPoint(p2Rel);

                Gizmos.DrawLine(camPos, p1World);
                Gizmos.DrawLine(p1World, p2World);
            }

            if (_currentQuestTarget != null)
            {
                Gizmos.color = isFocusing ? Color.green : Color.gray;
                Gizmos.DrawLine(camPos, _targetVisualCenter);
            }
        }
#endif
    }
}
