# Kế hoạch triển khai chi tiết: Tái cấu trúc Schema Firestore cho phiên học VR (Mục 1–5)

> **Tài liệu gốc làm chuẩn:** [FIRESTORE_SESSIONS_PROPOSAL.full.md](FIRESTORE_SESSIONS_PROPOSAL.full.md) (Mục 1–5; căn cứ kiểm thử tại Mục 7; kế hoạch chuyển đổi vận hành tham khảo Mục 8).  
> **Trạng thái:** Kế hoạch chi tiết chờ duyệt. Chưa chỉnh sửa mã nguồn, chưa sửa bản thiết kế, chưa thao tác dữ liệu.  
> **Phạm vi:** Tái cấu trúc dữ liệu phiên học trên cả ba hệ thống (**Unity VR Client**, **Next.js Web Dashboard**, **Python Voice Agent**), giữ nguyên logic nghiệp vụ, chấm điểm, xử lý giọng nói, LiveKit/RTDB và trải nghiệm sử dụng hiện có. **Chưa triển khai** các tính năng thu thập bổ sung thuộc Mục 6.

---

## Mục lục

1. [Ràng buộc toàn cục & Phân tích ảnh hưởng (GitNexus)](#1-rang-buoc-toan-cuc--phan-tich-anh-huong-gitnexus)
2. [Đối chiếu mã nguồn 3 hệ thống & Các điểm mâu thuẫn / thiếu dữ liệu](#2-doi-chieu-ma-nguon-3-he-thong--cac-diem-mau-thuan--thieu-du-lieu)
3. [Bảng mapping Schema hiện tại sang Schema mới](#3-bang-mapping-schema-hien-tai-sang-schema-moi)
4. [Tổng quan kiến trúc Phase & Thứ tự phụ thuộc](#4-tong-quan-kien-truc-phase--thu-tu-phu-thuoc)
5. [Kế hoạch triển khai chi tiết theo từng Phase và Task](#5-ke-hoach-trien-khai-chi-tiet-theo-tung-phase-va-task)
   - [Phase 0: Hợp đồng dữ liệu, Indexes, Rules & Contract Test Agent](#phase-0-hop-dong-du-lieu-indexes-rules--contract-test-agent)
   - [Phase 1: Bộ dựng dữ liệu chuẩn, Nạp subcollection & Giám sát trực tiếp phía Web](#phase-1-bo-dung-du-lieu-chuan-nap-subcollection--giam-sat-truc-tiep-phia-web)
   - [Phase 2: Chuẩn hóa Bộ ghi phía Unity cho cả 4 Runtime](#phase-2-chuan-hoa-bo-ghi-phia-unity-cho-ca-4-runtime)
   - [Phase 3: Chuẩn hóa Bộ ghi phía Web (Chốt phiên, Nhãn, Kỹ năng, Video)](#phase-3-chuan-hoa-bo-ghi-phia-web-chot-phien-nhan-ky-nang-video)
   - [Phase 4: Chuẩn hóa Bộ đọc Web (Lịch sử, Báo cáo, Thống kê, AI & Chatbot)](#phase-4-chuan-hoa-bo-doc-web-lich-su-bao-cao-thong-ke-ai--chatbot)
   - [Phase 5: Chuẩn hóa Xuất dữ liệu nghiên cứu & Ẩn danh hóa](#phase-5-chuan-hoa-xuat-du-lieu-nghien-cuu--an-danh-hoa)
   - [Phase 6: Kiểm thử đối soát (Mục 7), Dọn đường ghi cũ & Runbook chuyển đổi (Mục 8)](#phase-6-kiem-thu-doi-soat-muc-7-don-duong-ghi-cu--runbook-chuyen-doi-muc-8)
6. [Các rủi ro quan trọng](#6-cac-rui-ro-quan-trong)
7. [Những điểm cần người dùng quyết định](#7-nhung-diem-can-nguoi-dung-quyet-dinh)
8. [Những phần chủ động để lại cho Mục 6](#8-nhung-phan-chu-dong-de-lai-cho-muc-6)

---

## 1. Ràng buộc toàn cục & Phân tích ảnh hưởng (GitNexus)

### 1.1. Nguyên tắc bất biến bắt buộc (theo `AGENTS.md` và Mục 1–5)

- **Biên giới thư mục chỉnh sửa:**
  - Unity: chỉ sửa trong `Assets/Project/Scripts/` (không chạm `Assets/Plugins/`, `Assets/ReadyPlayerMe/`, `Assets/ThirdParty/`, `Packages/`).
  - Web: chỉ sửa trong `D:/Lab/VRA-web/src/`, `D:/Lab/VRA-web/firestore.indexes.json` và các script kiểm thử liên quan trong `D:/Lab/VRA-web/scripts/`.
  - Agent: chỉ sửa trong `LiveKitAgent/src/` và `LiveKitAgent/tests/`.
- **Giữ nguyên kênh truyền tải thời gian thực:** Không đổi giao thức LiveKit RTC / DataPacket (`SET_ACTIVE_QUEST`, `QUEST_MATCHED`, `VERBAL_HINT`, `SPEAK_SCRIPT`, `ON_REMINDER`, `LESSON_COMMAND`, `LESSON_STATE`), không đổi cấu trúc RTDB (`pairing_codes/{pin}`, `live_sessions/{sessionId}/vr_state`, `live_sessions/{sessionId}/lesson_graph`, `live_sessions/{sessionId}/commands`, `behavior_snapshots/{sessionId}`), không đổi luồng ghi video (`session-recordings/`) và không yêu cầu Python Agent ghi Firestore hay lưu transcript.
- **Quy ước định danh `runtime`:** Chỉ chuẩn hóa `"lesson_graph_v2"` thành `"lesson_graph"` khi lưu trên Firestore `sessions/{session_id}`. Giữ nguyên `"lesson_graph_v2"` trên LiveKit participant metadata, RTDB sensor snapshot và `runtime/tts_cache`.
- **Không lưu bảng tổng hợp thừa:** Loại bỏ hoàn toàn `quest_logs[]`, `node_logs[]`, `v2_node_logs_by_id`, `v2_quest_logs_by_id` trên document phiên; không tạo trường `summary` hay subcollection riêng cho từng lần thử.
- **Quy ước thời gian và giá trị trống:** Mọi mốc giờ tuyệt đối trên document mới dùng Firestore `Timestamp`. Hậu tố `_ms` là mili giây, `_s` và `_seconds` là giây. Khi đọc, giá trị chưa xác nhận trả về `null`; chỉ dùng `0` khi xác nhận thực sự bằng `0`.
- **Quy trình Unity theo `AGENTS.md`:** Agent viết mã và test, chạy kiểm tra tĩnh (`git diff --check`, `gitnexus detect-changes`), bàn giao bộ lọc EditMode Test và danh sách kiểm tra thủ công cho người dùng biên dịch/chạy trong Unity Editor (không chạy Unity batch mode trừ khi có yêu cầu).

### 1.2. Tóm tắt khảo sát & phân tích blast radius bằng GitNexus

Khảo sát trên hai kho mã đã lập chỉ mục trong nhóm `vr-platform`:
- `VR-Autism` (`D:\Lab\VR-Autism`, index tại commit `2bca89d`; 3 commit mới hơn tới `a5684cc` chỉ bổ sung file tài liệu trong `docs/`, do đó đồ thị mã nguồn khớp 100% với mã hiện hành).
- `VRA-web` (`D:\Lab\VRA-web`, index up-to-date tại commit `6445a88`).

| Hệ thống | Symbol lõi | Mức rủi ro GitNexus | Gọi trực tiếp (`d=1`) / Luồng ảnh hưởng | Ghi chú kiểm soát khi sửa |
|---|---|---:|---|---|
| **Unity** | `FirebaseLessonTelemetrySinkV2` | **CRITICAL** | 1 trực tiếp (`LessonGraphRuntimeOwnerV2`), 68 processes (gồm interface `ILessonTelemetrySinkV2` với 5 triển khai) | Giữ ổn định chữ ký `ILessonTelemetrySinkV2` hoặc chỉ bổ sung method snapshot tùy chọn để không phá mock test. |
| **Unity** | `LessonTelemetryAdapterV2`, `LessonTelemetryReducerV2`, `LessonTelemetryWriterV2` | **CRITICAL** | 1–2 trực tiếp, 30 processes | Chạy đủ toàn bộ 7 file Editor Test trong `LessonGraphV2/Tests/Editor/`. |
| **Unity** | `SessionData`, `QuestLogData`, `NodeLogData` | **CRITICAL** | 1–2 trực tiếp, 30 processes | Không xóa nóng `QuestLogData`/`NodeLogData` trước khi chuyển xong toàn bộ caller & test; tách bước dọn dẹp sang Phase 6. |
| **Unity** | `FirebaseManager`, `TimeManager`, `QuizController`, `AnimalLessonManager`, `QuestController` | **LOW** (graph) / **HIGH** (runtime) | Gọi qua Singleton `.Instance` và UnityEvent Inspector | Giữ chữ ký `TimeManager.SaveLessonTimeData()` không tham số vì scene gọi qua UnityEvent Inspector. |
| **Web** | `adaptSessionForReporting` (`src/lib/session-reporting.ts`) | **CRITICAL** | 13 caller trực tiếp, 8 processes (History, Expert/Parent/Center Reports, Stats, Radar, Research Export, AI) | Điểm hội tụ lớn nhất của Web; phải chốt bộ test đơn vị bao phủ toàn bộ ca Mục 7 trước khi chuyển caller. |
| **Web** | `getReviewedTeacherScore`, `normalizeSessionDurationSeconds` | **CRITICAL** | 10 caller / 4 caller, 7–8 processes | Thay đổi trả `null` thay vì `0` cho thời lượng thiếu tác động toàn bộ UI — cần rà mọi điểm format hiển thị. |
| **Web** | `getSessionDetail` (`src/actions/history.ts`) | **HIGH** | 4 caller trực tiếp (`expert/reports`, `parent/reports`, `expert/reports/behavior`, `expert/reports/alerts`) | Trả đủ `lesson_snapshot` + `lesson_events` (hoặc cấu trúc đã dựng) mà không làm phình payload không cần thiết. |
| **Web** | `finalizeSession`, `getExpertStats`, `getChildSessionHistory`, `getCenterReportsData`, `useLessonGraphTelemetryV2`, `normalizeExportSessionBundle`, `generateAIRecommendations`, `chatWithBot`, `saveSessionBehaviorLogs` | **LOW** (1–2 caller trực tiếp) | Khép kín theo từng màn hình/route | Dễ cô lập và kiểm thử hồi quy theo từng Vitest suite sẵn có. |

---

## 2. Đối chiếu mã nguồn 3 hệ thống & Các điểm mâu thuẫn / thiếu dữ liệu

### 2.1. Tổng quan hiện trạng trên 3 hệ thống

| Hệ thống | Luồng ghi hiện tại | Luồng đọc / sử dụng hiện tại | Khoảng cách chính so với Mục 1–5 |
|---|---|---|---|
| **Unity VR Client** (`Assets/Project/Scripts/`) | • **Lesson Graph**: `LessonGraphRuntimeOwnerV2` → `LessonTelemetryAdapterV2` → `LessonTelemetryReducerV2` → `LessonTelemetryWriterV2` → `FirebaseLessonTelemetrySinkV2` ghi `sessions/{id}` (kèm `node_logs[]`, `quest_logs[]`, `v2_node_logs_by_id`, `v2_quest_logs_by_id`, `v2_*`) và `lesson_events/{id}`.<br>• **Quiz / Exploration / Legacy HelloFriend**: `TimeManager` → `FirebaseManager` gom `quest_logs[]` trong RAM rồi ghi cuối bài (`SaveSession`) hoặc khi Web dừng sớm (`SaveInterruptedSession`). | Chỉ đọc `lessons/{lessonId}`, `child_profiles/{childId}`, `child_phrase_sets/{child}__{lesson}` lúc vào bài (`SceneMenuController.cs`) và gọi `/api/tts-cache/session`. | Chưa có `runtime/lesson_snapshot` cho cả 4 runtime; Quiz/Exploration/Legacy chưa ghi `lesson_events`; `start_time`/`finish_time`/`occurred_at_utc` đang là string; trộn `completion_status`/`score` với Web; còn `launch_token` trong `lesson_events`. |
| **Next.js Web Dashboard** (`D:/Lab/VRA-web/src/`) | • Mở bài: `tts-session.ts` tạo `runtime/tts_cache` (Graph) và `tts_cache_session_requests`.<br>• Chốt phiên: `expert.ts#finalizeSession` ghi `completion_status`, `score`, `evaluation`, `expert_reviewed_at`, `duration`, `finish_time`, `behavior_logs[]`, `auto_alerts[]`, `recording`.<br>• Hậu kỳ: `behavior-logs.ts`, `skill-assessments.ts`, `api/session-recordings/[sessionId]/route.ts`. | `useLessonGraphTelemetryV2.ts`, `history.ts`, `history-cache.ts`, `session-reporting.ts`, `reports.ts`, `expert.ts`, `parent.ts`, `analytics.ts`, `statsProcessor.ts`, `behavior/page.tsx`, `ai-recommendations.ts`, `chatbot.ts`, `api/research-export/route.ts` + `research-export*.ts`. | Đọc chủ yếu từ `quest_logs[]`/`node_logs[]` trên cha; fallback đọc `lessons/{id}` đang chỉnh sửa; chia đều thời lượng trên `behavior/page.tsx`; truy vấn `start_time` bằng string; `research-export` giới hạn 500 event, nuốt lỗi và lộ `pin`/`child_id`/`host_id` trong `tts_cache`. |
| **Python Voice Agent** (`LiveKitAgent/src/`) | **Không ghi Firestore.** Chỉ xử lý giọng nói qua LiveKit DataPacket và gọi Web API `/api/tts-cache/session`. | `agent_v2.py:676` đọc `lesson_runtime` trên LiveKit token metadata (`lesson_graph_v2` \| `quiz` \| `exploration` \| `legacy_hello_friend`). `lesson_telemetry_contract_v2.py` chỉ phục vụ bộ test contract (`tests/test_lesson_telemetry_contract_v2.py`). | Runtime `agent_v2.py` **giữ nguyên** (đúng Mục 2). Chỉ cần cập nhật validator trong `lesson_telemetry_contract_v2.py` và test tương ứng cho schema `lesson_events` mới. |

### 2.2. Các mâu thuẫn, thiếu dữ liệu và điểm không phù hợp phát hiện được — Đề xuất xử lý tối giản

| Mã | Vị trí thực tế trong mã nguồn | Mâu thuẫn / Thiếu hụt so với Mục 1–5 | Đề xuất xử lý tối giản (không mở rộng phạm vi) |
|---|---|---|---|
| **C1** | Toàn bộ 2 repo không có file `firestore.rules` (chỉ có `VRA-web/firestore.indexes.json`) | Không thể kiểm chứng hoặc kiểm thử tự động quyền ghi từ Unity Client SDK lên `sessions/{id}/runtime/lesson_snapshot` và `sessions/{id}/lesson_events/{event_id}`, cũng như giới hạn trường VR vs Web. | Export/bổ sung file `firestore.rules` (theo quy định hiện tại trên Firebase Console) và kiểm tra quyền trên Emulator trước cutover. VR chỉ được tạo/cập nhật field thực thi trên `sessions/{id}`, tạo bất biến `runtime/lesson_snapshot`, tạo/idempotent `lesson_events/{id}`; Web Admin SDK sở hữu `review`, `finalized_at`, `behavior_logs`, `auto_alerts`, `recording`. |
| **C2** | `Assets/.../LessonGraphV2/Data/LessonNodeData.cs:14-31`, `Bathroom-V2-LessonGraph_Schema2.asset:197-238`, `LearnToAsk-LessonGraph.asset:246`, `VRA-web/src/lib/session-reporting.test.ts:442-447` | Hai lệch dữ liệu: (1) `LessonNodeData` không có `node_name`, adapter truyền `string.Empty`; (2) `_completionBindingIds` trong Graph có hậu tố kênh tương tác (`.touch`, `.hold`, `.button`, ví dụ 6/6 nhiệm vụ `Bathroom-V2-LessonGraph_Schema2` là `washing-hand.*.touch`/`.hold`, `LearnToAsk` có `learntoask.move-position.hold`), trong khi `lessons/{lessonId}.quests[].binding_id` trên Firestore không có hậu tố (ví dụ `washing-hand.turn-on-water`). So khớp chuỗi nguyên bản sẽ trượt cả 6 nhiệm vụ rửa tay. | **Không sửa** `LessonNodeData` hay các `.asset` Graph. Tận dụng lần đọc `lessons/{lessonId}` tại `SceneMenuController.cs:182-195` để lưu `{ binding_id, title }` vào `SessionContext`. Khi chụp `runtime/lesson_snapshot`, giữ nguyên `binding_ids[]` gốc làm mã nguồn tương tác và ánh xạ `task_id`/`name` theo quy tắc 2 bước tất định: (1) khớp chính xác `binding_id` trước (phủ `HelloFriend` và các bước voice của `LearnToAsk`); (2) nếu 0 khớp, cắt đúng 1 hậu tố kênh đã biết (`.touch`, `.hold`, `.button`, `.voice`, `.gaze`) và chỉ nhận khi khớp **duy nhất** 1 nhiệm vụ trong `LessonQuests` (phủ đủ 6 nhiệm vụ rửa tay và `learntoask.move-position.hold`). Mơ hồ (>1 khớp) hoặc 0 khớp → để trống `task_id`, không đoán. |
| **C3** | `Assets/Project/Scenes/Bathroom-V2-LessonGraph_Schema2.asset:28-37,301-319`, `StructuredFlowExecution.cs` | Graph rửa tay có cả `wash-wet-hands` (`Quest`, binding `washing-hand.wet-hands.hold`) và `wash-wet-hands-loop` (`Loop` bọc `_bodyChildNodeId: wash-wet-hands`). Ở Mục 1–5, runner **chưa** phát sự kiện node con (thuộc Mục 6), nên chỉ có sự kiện của `wash-wet-hands-loop`. Nếu snapshot gắn `task_id` cho cả hai hoặc chỉ cho `wash-wet-hands`, Web sẽ đếm trùng hoặc mất kết quả bước 2. | Khi chụp `runtime/lesson_snapshot` ở giai đoạn Mục 1–5: xác định tập `bodyChildNodeId` thuộc `LoopNodeConfig` và `childNodeId` thuộc `ParallelNodeConfig`. Nếu `Loop` bọc một `Quest` con, giải `task_id`/`name` theo quy tắc C2 từ `_completionBindingIds` của `Quest` con và gắn `task_id`, `name`, `binding_ids` lên chính node `Loop` (`wash-wet-hands-loop`), còn `Quest` con bị bọc (`wash-wet-hands`) chỉ gắn `structured_parent_id: "wash-wet-hands-loop"` và **tuyệt đối không** gắn `task_id`. Khi Mục 6 bật log node con, chỉ đảo điểm gắn `task_id` trong bộ chụp snapshot. |
| **C4** | `LessonTelemetryContractsV2.cs:10-23`, `LessonTelemetryAdapterV2.cs`, `LessonGraphRuntimeOwnerV2.cs:268` | Thiếu sự kiện `LESSON_STARTED` trong Lesson Graph; `LessonGraphRuntimeOwnerV2` truyền `checkpointTelemetry: null` nên `CheckpointNodeExecutor` không phát `CHECKPOINT_REACHED` dù `LessonTelemetryEventTypeV2` đã khai báo. | Thêm hằng `LessonStarted = "LESSON_STARTED"` và phát đúng 1 lần trong `LessonTelemetryAdapterV2` khi bắt đầu run (`StartRunClock`). Truyền một adapter nhẹ implement `ICheckpointTelemetry` vào `LessonGraphExecutorRegistry` để chuyển tiếp `CheckpointMarker` thành sự kiện `CHECKPOINT_REACHED`. |
| **C5** | `LessonGraphRuntimeContracts.cs:27-39`, `QuestNodeExecutor.cs:70-80,348` | `QuestNodeExecutor` biết `result.BindingId` thắng cuộc (đặc biệt ở `HelloFriend-LessonGraph` có 2 binding/Quest), nhưng `NodeResult.Completed(...)` làm rơi mất trường này. | Thêm tham số tùy chọn `string winningBindingId = null` vào `NodeResult`, truyền `result.BindingId` ở `QuestNodeExecutor.cs:78` và lưu vào `binding_id` trên sự kiện `NODE_COMPLETED` (không suy từ danh sách binding). |
| **C6** | `QuizUIController.cs:25,67`, `QuestionCollection.cs:10-72`, `QuizController.cs:298-332` | `answerButtons` là `private`, `QuestionCollection` không expose danh sách câu hỏi để chụp snapshot; `SubmitSkippedAnswer()` đang gọi `SubmitAnswer(_currentQuestion.correctAnswer, true)` khiến dễ ghi nhầm `selected_index = correctAnswer` khi bỏ qua. | Expose read-only `QuizUIController.VisibleAnswerButtonCount` và `QuestionCollection.Questions`. Trong `QuizController.SubmitAnswer`, kiểm tra `if (!skipped)` trước khi ghi `RESPONSE_OBSERVED` và không tính `response_time_seconds` cho câu bỏ qua; khi bỏ qua chỉ ghi `ATTEMPT_STARTED` + `ATTEMPT_ENDED` với `payload: { response: null, outcome: "skipped", ... }`. |
| **C7** | `QuestController.cs:97-173`, `ActionManager.cs:28-49`, `TimeManager.cs:169` | Legacy `HelloFriend` gọi `StartQuestTime()` không truyền thông tin bước, và gọi `TimeManager.SaveLessonTimeData()` không tham số qua UnityEvent trong Inspector của scene. | Giữ nguyên chữ ký `TimeManager.SaveLessonTimeData()` cho Inspector. Bổ sung `TimeManager.RegisterLegacySnapshot(...)` (gọi tại `QuestController.StartRunningQuest()`) và `TimeManager.LogQuestStarted(int index, string questName)` (gọi tại `QuestController.ActivateQuest()`) để phát `QUEST_STARTED`; giữ nguyên `OnActiveQuestCompleted` để phát `QUEST_COMPLETED` với `status` gốc. |
| **C8** | `LessonTelemetryReducerV2.cs:240-252`, `LessonTelemetryContractsV2.cs:300-305` | Hàm băm `Lifecycle(sessionId, runId, activationId, eventType)` hiện tại **nuốt mất** lần `LESSON_PAUSED` / `LESSON_RESUMED` thứ 2 trong cùng lượt node (hoặc cấp phiên) vì cùng `activationId` + `eventType` sinh cùng `event_id`. | Chuyển cơ chế cấp `event_id` sang định danh duy nhất ngay lúc phát sinh (kèm `sequence` nguyên dương tăng liên tục từ 1 trong phiên), giữ cố định cả `event_id` và `sequence` khi retry trong `LessonTelemetryWriterV2` / `FirebaseManager`. Riêng `NODE_ENTERED`/`NODE_COMPLETED`/`NODE_CANCELLED` vẫn khóa theo lượt (`activation_id`) để tránh đóng 2 lần. |
| **C9** | `VRA-web/src/actions/reports.ts:87`, `history.ts:84`, `history-cache.ts:15`, `chatbot.ts:98` | • `reports.ts:87` so sánh `start_time >= startOfPeriodISO` (chuỗi) sẽ trả 0 dòng khi `start_time` là `Timestamp`.<br>• `history.ts` và `history-cache.ts` dùng `.orderBy("start_time", "desc")` sẽ **ẩn hoàn toàn** phiên Web chốt sớm chưa có `start_time`.<br>• `chatbot.ts:98` đưa thẳng `s.start_time` vào `JSON.stringify` sẽ in object Timestamp thô. | • Đổi truy vấn `reports.ts` sang `Timestamp` nửa mở `[startOfWindowVN, nextDayStartVN)`.<br>• Tại `history.ts`, truy vấn bổ sung các phiên thuộc `child_profile_id` thiếu `start_time` (hoặc hiển thị mục riêng "Phiên chưa có giờ bắt đầu" ở đầu trang 1 theo Mục 2).<br>• Chuyển đổi mọi `Timestamp` sang chuỗi ISO trước khi serialize cho Client/AI/Chatbot. |
| **C10** | `VRA-web/src/actions/expert.ts:132-140`, `center.ts:1035-1037`, `behavior-logs.ts:158`, `firestore.indexes.json:12-18,52-58` | • `getExpertStats` truy vấn sai tên trường `hostedBy` và `status == "in-progress"`.<br>• `getCenterSessions` truy vấn `centerId` + `startTime` (không tồn tại trên `sessions`, chỉ có test gọi).<br>• `behavior-logs.ts:158` đọc `sessionData.duration_seconds` thay vì `sessionData.duration`. | • Sửa `getExpertStats` sang `hosted_by` và `execution.status` (`in ["running", "paused"]`), cập nhật index `(hosted_by, execution.status)` trong `firestore.indexes.json`.<br>• Sửa `behavior-logs.ts:158` sang `sessionData.duration`.<br>• Với `getCenterSessions`: chuyển sang query theo `child_profiles` của trung tâm (như `reports.ts`) hoặc gỡ bỏ nếu không còn sử dụng (đưa vào Mục 7 — Điểm cần quyết định). |
| **C11** | `VRA-web/src/actions/expert.ts:221-269,436-442,470-475,577-590,632-653`, `SessionSummaryModal.tsx:118-120,216-222` | `finalizeSession` đang: (a) lấy `lesson_version` từ `lessons/{id}` hiện tại khi thiếu; (b) suy ngược `start_time` từ `reviewedDate - duration`; (c) ghi `finish_time` và `duration` từ Web; (d) lưu ghi chú chuyên gia của cảnh báo vào `auto_alerts[].note`; (e) không gọi `revalidateTag("sessions", { expire: 0 })`; (f) khi chốt sớm qua PIN (`verifyEarlySessionOwnership` Tier 1, dòng 249-269), chỉ trả `{ lessonId }` thiếu `lessonRuntime`, khiến `mapLessonRuntimeToSessionType(undefined)` ép Quiz/Exploration thành `"practical"`; (g) cho phép gọi lại `finalizeSession` ghi đè thẳng `review`, nên bản chốt cũ gửi bù vẫn có thể ghi đè điểm/đánh giá đã sửa (trái Mục 2). | Chấm dứt (a)–(c). Tách `alerts[].note` sang `behavior_logs[]` có `alert_id`. Dùng `finalized_at` làm mốc duy nhất tăng `sessionCount` lần đầu và gọi `revalidateTag("sessions", { expire: 0 })`. Với (f): sau khi Tier 1 xác minh PIN, đọc tiếp thông tin mở phiên (`runtime/tts_cache` / `tts_cache_session_requests`) để lấy `lesson_runtime`/`type`; bỏ mặc định `"practical"` khi thiếu `runtime` (để trống chờ kính bổ sung). Với (g): phân biệt thao tác chốt/gửi lại (`mode = "finalize"`, cấm ghi đè khi đã có `finalized_at`) với thao tác chủ động sửa đánh giá (`mode = "edit"` / `updateSessionReview` có kiểm tra `expectedUpdatedAt`). |
| **C12** | `VRA-web/src/actions/history.ts`, `reports.ts`, `parent.ts`, `analytics.ts`, `ai-recommendations.ts`, `chatbot.ts` | Khi bỏ `quest_logs[]` và `node_logs[]` trên document cha, mọi màn hình tổng hợp (lịch sử, báo cáo 7 ngày, radar, trend, AI, chatbot) sẽ không còn dữ liệu nhiệm vụ nếu chỉ đọc document cha. | Tạo **1 helper nạp dùng chung** `hydrateSessionsWithSubcollections` (đọc `runtime/lesson_snapshot` + phân trang `lesson_events` có giới hạn concurrency và cache theo phiên/tag `"sessions"`). Áp dụng đúng phạm vi từng màn hình (10 phiên/trang lịch sử, 7 ngày báo cáo trung tâm, 3 phiên AI, 10 phiên Chatbot, 5–30 phiên gần nhất cho Radar/Trend). |
| **C13** | `VRA-web/src/app/dashboard/expert/reports/behavior/page.tsx:68-109` | Đang chia đều `segLen = durationSec / rawQuests.length` và fallback sang `lesson_quests` hiện tại của bài học. | Dựng `questSegments` từ mốc thời gian thực của từng lượt (`NODE_ENTERED`..`NODE_COMPLETED`/`NODE_CANCELLED`, `ATTEMPT_STARTED`..`ATTEMPT_ENDED`, `QUEST_STARTED`..`QUEST_COMPLETED`, `STIMULUS_SHOWN`) trong `lesson_events` + `lesson_snapshot`. Khi không có mốc thực, không bịa khoảng chia đều. |
| **C14** | `VRA-web/src/app/api/research-export/route.ts:52,727-738`, `src/lib/research-export.ts:886-894` | Giới hạn cứng `limit(500)` trên `lesson_events`; `.catch(() => null)` nuốt lỗi đọc thành mảng rỗng `[]`; bộ lọc `tts_cache` để lọt `pin`, `child_id`, `host_id`; chưa đọc `runtime/lesson_snapshot`. | Phân trang `lesson_events` tới hết (`pageSize = 500`, `startAfter`); lỗi đọc subcollection phải báo lỗi tường minh (không trả rỗng giả đủ); đọc thêm `runtime/lesson_snapshot`; thay blacklist `tts_cache` bằng **strict allowlist** và lọc đệ quy `payload` của `lesson_events`. |
| **C15** | `VRA-web/src/actions/ai-recommendations.ts:152-153,395-408`, `LiveKitAgent/src/lesson_telemetry_contract_v2.py` | • AI cache chỉ so sánh mảng `basedOnSessionIds`, bỏ qua trường hợp kính gửi muộn hoặc chuyên gia sửa `review`.<br>• `lesson_telemetry_contract_v2.py` (contract test) còn đòi `occurred_at_utc`, `launch_token` và `validate_node_log_v2`. | • Bổ sung `basedOnSessionFingerprints` (kết hợp `id`, `updatedAt`, `execution.status`, `review.score`) vào `ai_recommendations/{childId}` để phát hiện dữ liệu mới/sửa.<br>• Cập nhật `lesson_telemetry_contract_v2.py` + `test_lesson_telemetry_contract_v2.py` khớp schema mới, giữ nguyên `validate_lesson_state_v2` (RTDB) và `agent_v2.py`. |
| **C16** | `Assets/Project/Scripts/Core/Manager/TimeManager.cs:74`, `QuizController.cs:172`, `AnimalLessonManager.cs:124`, `FirebaseManager.cs:68` | `TimeManager.Start()`, `QuizController.Start()` và `AnimalLessonManager.Start()` cùng chạy trong pha `Start()` không có thứ tự cố định; đồng thời `FirebaseManager.BeginSession()` luôn tạo mới và xóa sạch `_currentSession`. Nếu controller chạy trước `TimeManager.Start()`, `lesson_snapshot` và `LESSON_STARTED` bị rớt (do `_currentSession == null`) hoặc bị `BeginSession()` xóa sạch ngay sau đó. | Cung cấp `TimeManager.EnsureSessionInitialized()` (chạy trong `TimeManager.Start()` và đầu mọi API ghi `SetLessonSnapshot`/`StartLessonTime`/`RecordLessonEvent` — sau pha `OnEnable()` của `LessonGraphSceneDefinitionV2`), kết hợp `FirebaseManager.EnsureSessionStarted(...)` idempotent: gọi lại cùng `session_id` tuyệt đối không reset snapshot, bộ đệm sự kiện hay bộ đếm `sequence`. |

---

## 3. Bảng mapping Schema hiện tại sang Schema mới

### 3.1. Document gốc `sessions/{session_id}`

| Trường hiện tại | Trường mới | Kiểu mới | Nguồn dữ liệu | Bên ghi & thời điểm | Bên đọc chính | Cách thay thế / Ghi chú chuyển đổi |
|---|---|---|---|---|---|---|
| `session_id` (lặp trên doc) | *(Loại bỏ trên doc cha)* | — | Document ID từ đường dẫn `sessions/{session_id}` (Web cấp tại `tts-session.ts:81`) | Không ghi lặp vào field của doc cha | Web luôn lấy `doc.id`; thêm vào `lesson_events` và các bảng xuất | Tránh lệch giữa doc ID và payload. |
| `child_profile_id` | `child_profile_id` | `string` | Web xác minh khi mở/chốt; Unity nhận qua RTDB `pairing_codes` → `SessionContext.ChildId` | Web (chốt sớm) & Unity (lúc bắt đầu/ghi phiên) | Tất cả reader Web, Rules | Kiểm tra khớp trước khi chấp nhận dữ liệu muộn. |
| `hosted_by` *(và lỗi `hostedBy` ở một số query)* | `hosted_by` | `string` | UID chuyên gia phụ trách (`claims.uid` / `SessionContext.HostId`) | Web & Unity | `getExpertStats`, `finalizeSession`, `research-export`, Recording API | Loại bỏ mọi truy vấn/fallback đọc `hostedBy` sau cutover. |
| `device_id` | `device_id` | `string` | `SystemInfo.deviceUniqueIdentifier` trên kính VR | Chỉ Unity khi xác nhận vào scene | Chẩn đoán nội bộ (bị loại khỏi Research Export) | Không ghi nếu Web chốt sớm trước khi kính báo. |
| `lesson_id` | `lesson_id` | `string` | ID học liệu trong `lessons/{lesson_id}` | Web (khi mở/chốt sớm) & Unity (xác nhận nạp) | Tất cả reader Web | Kiểm tra khớp phiên–trẻ–chủ–bài. |
| `lesson_name`, `level_index`, `level_name`, `lesson_version` | `lesson_name`, `level_index`, `level_name`, `lesson_version` | `string`, `int`, `string`, `string` | Unity đọc từ `lessons/{lesson_id}` lúc vào scene (`SceneMenuController.cs:146-154`); riêng `lesson_version` có thể lấy từ `runtime/tts_cache` (Graph) | Unity (ưu tiên xác nhận); Web chỉ điền `lesson_name`/`level_name` từ bản xác nhận lúc mở hoặc `runtime/tts_cache` nếu chốt sớm | History, Reports, AI, Chatbot, Export, Skill Assessments | **Cấm** Web lấy `lesson_version` hiện tại của `lessons/{lesson_id}` để điền vào phiên thiếu xác nhận. |
| `type` | `type` | `"theoretical" \| "quiz" \| "practical"` | `lessons/{lesson_id}.type` (chụp lúc mở phiên trên `tts_cache_session_requests` / `runtime/tts_cache`) và kính xác nhận lúc vào scene | Web (chốt sớm — chỉ khi xác nhận từ thông tin mở phiên) & Unity | Reporting, Behavior Labels, AI, Export | Giữ nguyên 3 giá trị gốc. Khi chốt sớm thiếu thông tin mở phiên, để trống chờ kính bổ sung — **không** mặc định `"practical"`. |
| *(Chưa có trên cha; suy đoán qua `v2_run_id` / `node_logs`)* | `runtime` | `"exploration" \| "quiz" \| "lesson_graph" \| "legacy_hello_friend"` | Ánh xạ từ `type` + `voice_schema_version` + `scene_name` (`lesson-runtime.ts:20`, `SceneMenuController.cs:366`), lưu tại thông tin mở phiên (`runtime/tts_cache` / `tts_cache_session_requests`) | Web (lúc chốt sớm — lấy từ thông tin mở phiên; thiếu thì để trống chờ kính) & Unity (xác nhận bộ chạy) | `session-reporting.ts`, Reports, History, Export | Đổi `"lesson_graph_v2"` → `"lesson_graph"` **chỉ khi lưu Firestore**; giữ `"lesson_graph_v2"` trên LiveKit/RTDB/TTS. Không mặc định `"lesson_graph"` khi thiếu thông tin mở phiên. |
| `v2_graph_id`, `v2_run_id` | `graph_id`, `run_id` | `string` | `_graph.name` & `LessonGraphRunner` run GUID | Chỉ Unity khi `runtime == "lesson_graph"` | Live Debug, Export, Reporting | Bỏ tiền tố `v2_`; bỏ hẳn hai field này với 3 runtime còn lại. |
| `v2_launch_token` | *(Loại bỏ trên Firestore)* | — | Chỉ dùng trong RAM/RTDB/LiveKit | Không ghi lên Firestore | RTDB `live_sessions/{id}/lesson_graph` vẫn giữ | Tránh lưu token điều khiển phiên vào kho lâu dài/xuất nghiên cứu. |
| `v2_lesson_voice_revision`, `v2_child_phrase_revision` | *(Chuyển sang `runtime/lesson_snapshot` và giữ trên `lesson_events` nếu có)* | `int` | `LessonSessionContextV2` | Unity ghi vào `runtime/lesson_snapshot` | Export, Audit | Giảm nhiễu trên document cha. |
| `start_time` (ISO string / local string) | `start_time` | Firestore `Timestamp` | Unity chụp `UtcNow` khi bắt đầu phiên; nếu Web chốt sớm trước, dùng mốc Web quan sát (`startedAt` / `tts_cache.created_at`) làm tạm, Unity cập nhật khi có mốc thực | Unity (authoritative) / Web (tạm khi chưa có) | History, Reports 7 ngày, Stats, Trend, Export | **Cấm** suy ngược từ giờ đánh giá. Thiếu thì để trống và hiển thị nhóm riêng ở lịch sử. |
| `finish_time` (ISO string / local string) | `finish_time` | Firestore `Timestamp` | Unity chụp `UtcNow` khi kết thúc hoặc bị ngắt | **Chỉ Unity ghi** | Reports, AI sorting (kèm fallback), Export | Web tuyệt đối không tự điền `finish_time`. |
| `duration` (có lúc bị Web ghi đè bằng đồng hồ client) | `duration` | `number` (giây) | Unity đo bằng `TimeManager._timer` (Quiz/Exploration/Legacy — dừng khi pause) hoặc `_monotonicClock` (Graph — đo liên tục) | **Chỉ Unity ghi** khi kết thúc/ngắt | History, Reports, Stats, Behavior Timeline | Không khởi tạo `0` khi đang chạy; thiếu trả `null` khi đọc, không trừ nghỉ lần 2. |
| `completion_status` (trộn máy & chuyên gia) | `execution.status`, `execution.stop_reason` | `execution: { status: "running" \| "paused" \| "completed" \| "cancelled" \| "failed" \| "unknown", stop_reason?: string \| null }` | Unity cập nhật theo vòng đời chạy; Web chỉ khởi tạo `execution.status = "unknown"` nếu doc chưa tồn tại | Unity sở hữu `execution.*`; Web chỉ tạo giá trị khởi đầu `"unknown"` nếu chưa có | `getExpertStats`, History, Reports, Export | Gửi lại bản cũ không được mở lại trạng thái terminal (`completed`/`cancelled`/`failed`). Chỉ ghi `stop_reason` đã xác nhận. |
| `completion_status` (lúc chuyên gia chốt), `score`, `evaluation`, `notes` | `review.status`, `review.score`, `review.evaluation`, `review.notes` | `review: { status: "success" \| "failed", score: number (0..10), evaluation: string, notes?: string }` | Biểu mẫu chốt/sửa của chuyên gia (`SessionSummaryModal.tsx`) | **Chỉ Web Admin SDK ghi** (`finalizeSession` lần đầu / `updateSessionReview` khi chủ động sửa) | History, Reports, Stats, Trend, AI, Chatbot, Export | Điểm `0` là hợp lệ; không dùng số câu đúng Quiz làm `review.score`. Unity không bao giờ ghi/đè `review`. Gửi lại bản chốt cũ không được ghi đè `review`; sửa chủ động phải kiểm tra `expectedUpdatedAt`. |
| `expert_reviewed_at` (ISO string), `updatedAt` (ISO string), `createdAt` | `finalized_at`, `updatedAt` | Firestore `Timestamp` | Server Web đặt `finalized_at` ở lần chốt đầu tiên; đặt `updatedAt` ở mỗi lần chốt/sửa | **Chỉ Web Admin SDK ghi** | `finalizeSession` (giao dịch tăng `child_profiles.sessionCount` đúng 1 lần khi đặt `finalized_at` lần đầu), AI cache fingerprint | Thay thế hoàn toàn `expert_reviewed_at`. |
| `total_quests` | *(Loại bỏ trên doc cha)* | — | Lấy từ `runtime/lesson_snapshot.planned_items.length` (Quiz) hoặc số nhiệm vụ dự kiến trong `lesson_snapshot` (Thực hành) | Không ghi trên doc cha | `session-reporting.ts`, Export | Không lấy từ `lessons/{lesson_id}` đang sửa. |
| `video_url` | *(Loại bỏ)* | — | Thay bằng `recording` | Không ghi | — | Trường legacy đã được thay bởi `recording`. |
| `quest_logs[]`, `v2_quest_logs_by_id` | *(Loại bỏ hoàn toàn)* | — | Dựng trong bộ nhớ từ `runtime/lesson_snapshot` + `lesson_events` | Không ghi | Mọi reader Web đi qua `session-reporting.ts` | Giữ đúng kết quả từng câu/nhiệm vụ do bộ chạy quyết định trong sự kiện kết thúc. |
| `node_logs[]`, `v2_node_logs_by_id` | *(Loại bỏ hoàn toàn)* | — | Dựng trong bộ nhớ bằng cách ghép `NODE_ENTERED` với `NODE_COMPLETED` / `NODE_CANCELLED` theo `activation_id` | Không ghi | Live Debug Drawer, `session-reporting.ts`, Export | Hỗ trợ nhiều lượt lặp (mỗi lượt 1 `activation_id`). |
| `behavior_logs[]` | `behavior_logs[]` *(giữ + bổ sung `alert_id`)* | `Array<BehaviorLog>` | Chuyên gia gắn trực tiếp / hậu kỳ + ghi chú chuyển từ `auto_alerts[].note` | Chỉ Web (`finalizeSession`, `saveSessionBehaviorLogs`) | Behavior Timeline, Reports, AI, Chatbot, Export | Chỉ sửa hoặc xóa mềm (`deleted: true`). Ghi chú cảnh báo lưu thành nhãn có `alert_id`. |
| `auto_alerts[]` | `auto_alerts[]` *(bỏ `note` chuyên gia)* | `Array<AutoAlert>` | Web tạo từ telemetry trực tiếp (`useLiveTelemetry.ts`) | Chỉ Web khi chốt phiên (`finalizeSession`) | Alerts page, Reports, Radar, AI, Chatbot, Export (`alert_id = id`) | Giữ nguyên ngữ cảnh gốc (`id`, `type`, `group`, `severity`, `message`, `time_offset`, `duration_sec`, `timestamp`, `auto_detected`, `suppressed`, `quest_index`, ngữ cảnh runtime). |
| `recording` | `recording` *(giữ nguyên)* | `SessionRecordingMetadata` | Web sau khi tải video lên Storage (`finalizeSession`, `DELETE /api/session-recordings/[id]`) | Chỉ Web | Recording Player, Export | `recorded_at` là mốc lập metadata sau tải, không dùng làm giờ bắt đầu video. |
| `skill_assessment_count` | `skill_assessment_count` *(tùy chọn giữ cho UI)* | `number` | Đếm `items.length` từ `skill_assessments/post_{session_id}` | Chỉ Web (`upsertPostSessionSkillAssessment`) | Reports, Export | `skill_assessments/post_{session_id}.items[]` vẫn là nguồn sự thật. Không phải điểm phiên. |

---

### 3.2. Subcollection `sessions/{session_id}/runtime/lesson_snapshot` và `runtime/tts_cache`

Unity chụp `runtime/lesson_snapshot` **một lần duy nhất** sau khi áp dụng mặc định và trước bước đầu tiên; ghi kiểu create-once / bất biến (gửi lại không ghi đè).

| Nhóm | Trường | Kiểu | Nguồn thực tế trong Unity |
|---|---|---|---|
| **Chung (mọi runtime)** | `captured_at` | `Timestamp` | `DateTimeOffset.UtcNow` lúc chụp |
| | `scene_name` | `string` | `SceneManager.GetActiveScene().name` |
| | `app_version` | `string` | `Application.version` |
| | `device_model` | `string` | `SystemInfo.deviceModel` |
| | `initial_volume` | `number` (`0..1`) | `AudioListener.volume` sau khi `SessionContext.MaxVolume` áp dụng |
| | `planned_items[]` | `Array<object>` | Danh sách bước dự kiến theo đúng runtime bên dưới |
| **Quiz (`runtime = "quiz"`)** | `planned_items[i]` | `{ activity_id: string ("0","1",...), kind: "quiz_question", index: int, question: string, answers: string[] }` | `QuestionCollection.Questions` cắt `answers[]` theo `Math.Min(q.answers.Length, uiController.VisibleAnswerButtonCount)` — đúng nút thật sự hiển thị. *(Không lưu `correct_answer` nếu không cần, hoặc chỉ lưu nếu phục vụ đối chiếu — mặc định theo Mục 3 chỉ gồm `activity_id`, `kind`, `index`, `question`, `answers[]`).* |
| | `quiz` | `{ intro_delay_s: number, sound_gap_s: number, end_delay_s: number }` | `QuizController.SafeQuizIntroDelay`, `SafeQuizSoundGap`, `SafeQuizEndDelay` sau áp dụng mặc định & clamp `>= 0` |
| **Khám phá (`runtime = "exploration"`)** | `planned_items[i]` | `{ activity_id: string ("0","1",...), kind: "exploration_step", index: int, name: string }` | `AnimalLessonManager.animals[i]` (`name = animal.name.ToString()`) |
| | `exploration` | `{ camera_move_speed: number, sound_to_description_gap_s: number }` | `Mathf.Max(0.05f, EffectiveCameraMoveSpeed)` và `EffectiveSoundToDescriptionGap` |
| **Thực hành Graph (`runtime = "lesson_graph"`)** | `planned_items[i]` | `{ activity_id: node.Id, kind: "node", node_type: node.NodeType.ToString(), index: i, name?: string, task_id?: string, binding_ids?: string[], timeout_s?: number, structured_parent_id?: string }` | Từ `_graph.Nodes[i]`: giữ nguyên `binding_ids` gốc (`_completionBindingIds`) và `timeout_s` (`-1` = tắt timeout) từ `QuestNodeConfig`. Ánh xạ `task_id` và `name` từ `SessionContext.LessonQuests` (nạp từ `lessons/{lesson_id}.quests[]`) theo **quy tắc 2 bước tất định**: (1) tìm khớp chính xác `quest.binding_id` trong `binding_ids[]` (khớp `HelloFriend` và 4 bước voice của `LearnToAsk`); (2) nếu Bước 1 có 0 kết quả, cắt đúng 1 hậu tố kênh tương tác đã biết (`.touch`, `.hold`, `.button`, `.voice`, `.gaze`) trên từng phần tử `binding_ids[]` rồi đối chiếu `quest.binding_id` (khớp đủ 6 nhiệm vụ `Bathroom-V2-LessonGraph_Schema2` và `learntoask.move-position.hold`). Chỉ gán `task_id` khi tập kết quả khớp có **đúng 1 nhiệm vụ duy nhất**; giữ riêng `binding_ids[]` (mã nguồn tương tác) và `task_id` (mã nhiệm vụ học liệu). Với `LoopNodeConfig` bọc `Quest` con (như `wash-wet-hands-loop` bọc `wash-wet-hands`), giải `task_id`/`name` từ `binding_ids` của `Quest` con và gắn `task_id`, `name`, `binding_ids` lên **chính node `Loop`** (ở Mục 1–5), đồng thời gắn `structured_parent_id: loopNode.Id` và **không gắn `task_id`** trên `Quest` con để tránh đếm trùng Loop. Node điều khiển thuần túy (Timeline/Dialogue/Wait/Checkpoint/Gate/Parallel không bọc Quest) không có `task_id`. |
| | `lesson_voice_revision`, `child_phrase_revision` | `int` | `LessonSessionContextV2.LessonVoiceRevision`, `ChildPhraseRevision` |
| **Thực hành cũ (`runtime = "legacy_hello_friend"`)** | `planned_items[i]` | `{ activity_id: string, kind: "quest", index: i, name: string, task_id: string }` | `QuestController.Quests[i]`: `activity_id = quest.Id > 0 ? quest.Id.ToString() : i.ToString()`, `name = quest.Name`, `task_id = activity_id` (khớp với `lessons/{lesson_id}.quests` nếu có mã ổn định) |
| **`runtime/tts_cache`** | *(Giữ nguyên cấu trúc hiện hành tại `tts-session.ts:108-120`)* | Document riêng | Web tạo khi mở phiên `lesson_graph_v2`. **Không sao chép** `pin`, `child_id`, `host_id`, token sang `lesson_snapshot` hay gói nghiên cứu. |

---

### 3.3. Subcollection `sessions/{session_id}/lesson_events/{event_id}`

#### A. Khóa chung (Envelope)

| Trường | Kiểu | Quy tắc ghi | Thay thế cho trường cũ |
|---|---|---|---|
| `event_id` | `string` | Trùng ID document. Cấp ngay lúc sự kiện xảy ra, cố định toàn bộ nội dung (kể cả `occurred_at`) và giữ nguyên khi retry. Ghi lại cùng `event_id` + cùng nội dung → bỏ qua (idempotent); cùng `event_id` + khác nội dung → **từ chối ngay lúc ghi** (bộ ghi Unity + Firestore Rules), tuyệt đối không ghi đè. | `event_id` (sửa lỗi hash trùng khi lặp `LESSON_PAUSED`/`RESUMED` và lỗi `MergeAll` ghi đè xung đột) |
| `event_type` | `string` | Xem bảng B bên dưới. | `event_type` |
| `session_id`, `lesson_id` | `string` | Bắt buộc, kiểm tra khớp document cha. | `session_id`, `lesson_id` |
| `source` | `"vr"` | Cố định `"vr"` trong đợt Mục 1–5. | *(Mới)* |
| `sequence` | `int` (≥ 1) | Số nguyên tăng liên tục từ `1` trong phiên do Unity cấp lúc sự kiện xảy ra; giữ nguyên khi gửi lại. Dùng để xếp thứ tự chính xác và phát hiện thiếu khoảng trống. | *(Mới)* |
| `occurred_at` | Firestore `Timestamp` | Mốc quan sát UTC lúc sự kiện xảy ra. | Thay `occurred_at_utc` (string) |
| `elapsed_ms` | `int` (≥ 0) | Độ lệch mili giây từ gốc đồng hồ phiên liên tục `_sessionClock` trên Unity. | Thay `elapsed_seconds` ở cấp gốc |
| `activity_id` | `string` (tùy chọn) | Khớp `planned_items[].activity_id` trong `runtime/lesson_snapshot`. Sự kiện cấp phiên có thể bỏ trống. | *(Mới — nối nhất quán 4 runtime)* |
| `activation_id` | `string` (tùy chọn) | Mã duy nhất cho một lượt thực hiện bước/node. Quay lại bước cũ giữ `activity_id`, tạo `activation_id` mới. | `activation_id` |
| `run_id`, `graph_id`, `node_id`, `node_type`, `node_index` | `string`, `int` (chỉ khi có ngữ cảnh Graph) | Chỉ ghi cho `runtime == "lesson_graph"`. Bỏ với Quiz/Exploration/Legacy. | Giữ cho Graph; không ghi chuỗi rỗng/index `-1` vô nghĩa cho loại bài khác |
| `lesson_voice_revision`, `child_phrase_revision` | `int` (tùy chọn, Graph) | Giữ trên sự kiện Graph khi đã có trong ngữ cảnh. | Giữ từ `LessonAuditEventDataV2` |
| `command_id`, `command`, `binding_id` | `string` (tùy chọn) | Chỉ ghi khi controller thực sự nhận được. Không tự bịa `command_id`. `binding_id` ghi trên `COMMAND_*` và `NODE_COMPLETED` (binding thắng từ `QuestNodeExecutor`). | Giữ từ `LessonAuditEventDataV2` |
| `status`, `reason` | `string` (tùy chọn) | Trạng thái gốc của bộ chạy và lý do khi biết. | Giữ từ `LessonAuditEventDataV2` |
| `attempt_id` | `string` (tùy chọn) | ID cơ hội phản hồi khi có ranh giới mở–đóng rõ (Quiz trong Mục 1–5). | *(Mới)* |
| `payload` | `map` (tùy chọn) | Chỉ chứa trường đặc thù của từng `event_type`. Bỏ các trường thiếu (không dùng `-1` để báo thiếu). | Thay các trường rải rác từ `node_logs[]`/`quest_logs[]` |
| *(Bị loại bỏ)* | `launch_token`, `occurred_at_utc`, `elapsed_seconds` | Không ghi lên `lesson_events` mới. Với Graph, đồng hồ lượt chạy lưu tại `payload.run_elapsed_seconds`. | Đáp ứng Mục 4.1 |

#### B. Các loại sự kiện & `payload` theo từng Runtime (thay thế `quest_logs[]` và `node_logs[]`)

| Nhóm / Runtime | `event_type` | Thời điểm phát sinh trong Unity | Trường chính & `payload` | Web dựng được gì |
|---|---|---|---|---|
| **Chung (4 runtime)** | `LESSON_STARTED` | Bắt đầu chạy phiên (`TimeManager.StartLessonTime` / `LessonTelemetryAdapterV2.StartRunClock`) | `status: "running"`; Graph kèm `payload.run_elapsed_seconds` | Mốc bắt đầu diễn biến |
| | `LESSON_PAUSED`, `LESSON_RESUMED` | `TimeManager.PauseLessonTimer`/`ResumeLessonTimer` (Quiz/Exploration/Legacy) hoặc `LessonTelemetryAdapterV2.OnStateChanged` (Graph) | `status: "paused" \| "running"`; Graph kèm `payload.run_elapsed_seconds` | Dòng thời gian nghỉ/tiếp tục |
| | `LESSON_COMPLETED`, `LESSON_CANCELLED`, `LESSON_FAILED` | `TimeManager.SaveLessonTimeData` / `SaveInterruptedByWeb` hoặc `LessonTelemetryAdapterV2.OnLessonCompleted` / `CaptureSceneUnload` | `status`, `reason` (nếu có xác nhận), `payload: { duration_seconds, run_elapsed_seconds? }` | Kết thúc thực thi xác nhận |
| **Lesson Graph** | `NODE_ENTERED` | `LessonGraphRunner.NodeEntered` | `activity_id = node_id`, `activation_id`, `node_*`, `status: "running"`, `payload: { run_elapsed_seconds }` | Giờ vào lượt node |
| | `NODE_COMPLETED` | `LessonGraphRunner.NodeCompleted` | `activity_id = node_id`, `activation_id`, `node_*`, `status` (`success`/`skipped`/`timeout`/`failed`), `binding_id` (binding thắng nếu có), `payload: { duration_seconds, completion_channel, run_elapsed_seconds }` | Giờ ra, thời lượng, trạng thái, kênh hoàn thành & kết quả nhiệm vụ |
| | `NODE_CANCELLED` | `LessonGraphRunner.NodeCancelled` | `activity_id = node_id`, `activation_id`, `node_*`, `status: "cancelled"`, `reason` (`PAUSE`/`CANCELLED`/…), `payload: { duration_seconds?, run_elapsed_seconds }` | Ghi nhận lượt bị hủy (không coi là trẻ làm sai) |
| | `CHECKPOINT_REACHED` | `CheckpointNodeExecutor` qua `ICheckpointTelemetry` | `activity_id = node_id`, `activation_id`, `node_*`, `payload: { checkpoint_id, run_elapsed_seconds }` | Mốc checkpoint đạt được |
| | `COMMAND_ACCEPTED`, `COMMAND_REJECTED` | `LessonGraphRunner.CommandEvaluated` | `command_id`, `command`, `binding_id`, `status`, `reason`, `activity_id?`, `activation_id?`, `payload: { run_elapsed_seconds }` | Đếm `VERBAL_HINT` / `VISUAL_HINT` đã chấp nhận (khử trùng theo `command_id`), gắn nghĩa **đã nhận lệnh gợi ý**, tính khoảng từ `VISUAL_HINT` gần nhất tới mốc ra cùng đồng hồ |
| **Quiz** | `ATTEMPT_STARTED` | `QuizController.PresentQuestion()` sau `SetupUIForQuestion` | `activity_id = index.ToString()`, `activation_id`, `attempt_id` | Mở cơ hội trả lời cho câu hỏi |
| | `RESPONSE_OBSERVED` | `QuizController.SubmitAnswer(idx, skipped=false)` (**chỉ khi `!skipped`**) | `activity_id`, `activation_id`, `attempt_id`, `payload: { response: { selected_index: idx } }` | Lựa chọn của trẻ ghép với `snapshot.planned_items[i].answers[idx]` và độ trễ `response_ms` |
| | `ATTEMPT_ENDED` | `QuizController.SubmitAnswer(idx, skipped)` | `activity_id`, `activation_id`, `attempt_id`, `status` (`correct`/`incorrect`/`skipped`), `payload: { outcome: "correct" \| "incorrect" \| "skipped", response: skipped ? null : { selected_index: idx }, response_time_seconds? (chỉ khi !skipped), hints_visual, hints_verbal, hints_physical: 0 }` | Kết quả câu hỏi, bộ đếm gợi ý, tính `correct`/`incorrect`/`skipped`/`unopened` và `accuracy = correct / (correct + incorrect)` |
| **Khám phá** | `STIMULUS_SHOWN` | `AnimalLessonManager.IELesson()` ngay sau `MoveCameraToAnimal` kết thúc và bắt đầu phát `descriptionSound` / bật `introUI` | `activity_id = i.ToString()`, `activation_id`, `payload: { step_index: i, name: animal.name.ToString() }` | Đếm số bước phân biệt đã trình chiếu; không mở attempt, không chấm đúng/sai |
| **Thực hành cũ (`HelloFriend`)** | `QUEST_STARTED` | `QuestController.ActivateQuest()` | `activity_id`, `activation_id`, `payload: { quest_index: curQuestId, quest_name: quest.Name }` | Mốc bắt đầu nhiệm vụ trên timeline |
| | `QUEST_COMPLETED` | `QuestController.CompleteActiveQuest(status)` | `activity_id`, `activation_id`, `status` (`success`/`skipped`/…), `payload: { quest_index, quest_name, response_time_seconds?, response_time_from_hint_seconds? (bỏ nếu -1), hints_visual, hints_verbal, hints_physical }` | Kết quả và số đo từ controller; không tạo node Graph giả |

---

### 3.4. Ma trận quyền sở hữu ghi & Hai thứ tự ghi (Concurrency Contract)

| Tình huống | Bên ghi trước | Bên ghi sau & Điều kiện bảo vệ trong Transaction |
|---|---|---|
| **Trường hợp A: Kính kết thúc trước → Web chốt sau** | Unity ghi `sessions/{id}` (`execution`, `start_time`, `finish_time`, `duration`, metadata bài), `runtime/lesson_snapshot`, `lesson_events/*`. | `finalizeSession` kiểm tra doc tồn tại + khớp `child_profile_id` & `hosted_by`; **chỉ merge** `review`, `finalized_at` (nếu chưa có), `updatedAt`, `behavior_logs`, `auto_alerts`, `recording`. Tuyệt đối không sửa `execution`, `start_time`, `finish_time`, `duration`, `runtime`, `graph_id`, `run_id`. |
| **Trường hợp B: Web chốt sớm trước → Kính gửi muộn / bị ngắt** | `finalizeSession` xác minh quyền sở hữu (RTDB pairing → bổ sung thông tin mở phiên từ `runtime/tts_cache` / `tts_cache_session_requests`), tạo doc với `child_profile_id`, `hosted_by`, `lesson_id`, `type` và `runtime` (chỉ khi xác nhận được từ thông tin mở phiên; thiếu thì để trống chờ kính), `start_time` (chỉ nếu Web đã quan sát), `execution: { status: "unknown" }`, `review`, `finalized_at`, `updatedAt`, `behavior_logs`, `auto_alerts`, `recording`, và tăng `child_profiles.sessionCount` +1. | Unity kiểm tra doc tồn tại: **chỉ merge** `device_id`, metadata bài xác nhận (`lesson_name`, `level_index`, `level_name`, `lesson_version`), `type`, `runtime`, `graph_id`, `run_id`, `start_time` (cập nhật mốc thực của kính), `finish_time`, `duration`, `execution` (chỉ cập nhật nếu `execution.status` hiện tại chưa terminal: `running`/`paused`/`unknown`). Ghi `runtime/lesson_snapshot` (nếu chưa có) và `lesson_events/*`. **Tuyệt đối không chạm** `review`, `finalized_at`, `behavior_logs`, `auto_alerts`, `recording`, `updatedAt`. |
| **Trường hợp C: Retry / bản cũ đến muộn** | Phiên đã có `execution.status` thuộc `{completed, cancelled, failed}` hoặc đã có `finalized_at`. | • **Unity retry batch cũ:** không đổi `execution.status`/`finish_time`/`duration` khi đã terminal; `runtime/lesson_snapshot` giữ bất biến; với `lesson_events/{event_id}`, **cùng ID và cùng nội dung thì bỏ qua (idempotent), khác nội dung thì từ chối ngay lúc ghi** (không ghi đè).<br>• **Web gửi lại `finalizeSession` (`mode = "finalize"`):** thấy đã có `finalized_at` → **không** ghi đè `review` (kể cả khi điểm/nhận xét đã bị sửa sau đó), **không** tăng `sessionCount`, **không** ghi đè `finalized_at`, **không** phục hồi nhãn `behavior_logs` đã xóa mềm (cùng nội dung `review` → idempotent no-op; khác nội dung `review` → từ chối `SESSION_ALREADY_FINALIZED`). Chỉ thao tác **chủ động sửa đánh giá** (`mode = "edit"` / `updateSessionReview`) kèm `expectedUpdatedAt` khớp `updatedAt` hiện tại mới được cập nhật `review` & `updatedAt`. |

---

## 4. Tổng quan kiến trúc Phase & Thứ tự phụ thuộc

```mermaid
flowchart TD
    P0["Phase 0: Contracts, Indexes, Rules & Agent Validator"]
    P1["Phase 1: Web Core Reconstructor, Loader & Live Telemetry"]
    P2["Phase 2: Unity Writers - 4 Runtimes & Snapshot/Events"]
    P3["Phase 3: Web Writers - Finalize, Behavior Logs, Skills, Recording"]
    P4["Phase 4: Web Readers - History, Reports, Stats, AI & Chatbot"]
    P5["Phase 5: Research Export & Strict De-identification"]
    P6["Phase 6: Verification (Sec 7), Legacy Cleanup & Cutover Runbook (Sec 8)"]

    P0 --> P1
    P0 --> P2
    P0 --> P3
    P1 --> P4
    P1 --> P5
    P3 --> P4
    P2 --> P6
    P3 --> P6
    P4 --> P6
    P5 --> P6
```

**Lý do chọn thứ tự này:**
1. **Phase 0** khóa chặt hợp đồng kiểu dữ liệu, chỉ mục Firestore và Security Rules trước để Unity, Web và Agent dùng cùng một chuẩn tên trường, kiểu dữ liệu và giá trị enum.
2. **Phase 1** xây bộ dựng dữ liệu chuẩn phía Web (`session-reporting.ts`) kèm bộ test đầy đủ các ca Mục 7 trước khi động vào các trang UI hay bộ ghi.
3. **Phase 2 (Unity)** và **Phase 3 (Web Writers)** có thể phát triển song song ngay sau Phase 0 vì hợp đồng ghi hai chiều đã chốt rõ quyền sở hữu trường.
4. **Phase 4 (Web Readers)** và **Phase 5 (Research Export)** tái sử dụng cùng 1 bộ nạp + bộ dựng từ Phase 1, tránh lặp logic và tránh lệch số liệu giữa Lịch sử, Báo cáo, Thống kê, AI và Xuất nghiên cứu.
5. **Phase 6** thực hiện kiểm thử đối soát trên dữ liệu mẫu (Mục 7), chỉ gỡ bỏ đường ghi/đọc cũ sau khi mọi kiểm tra đạt, rồi cung cấp runbook vận hành chuyển đổi (Mục 8) cho giai đoạn cutover riêng.

---

## 5. Kế hoạch triển khai chi tiết theo từng Phase và Task

---

### Phase 0: Hợp đồng dữ liệu, Indexes, Rules & Contract Test Agent

#### Task 0.1 — Chuẩn hóa kiểu dữ liệu TypeScript & helper chuẩn hóa `runtime` phía Web

- **Phụ thuộc:** Không (Task khởi đầu).
- **Mục tiêu:** Định nghĩa đầy đủ kiểu dữ liệu cho schema Firestore mới (`SessionExecution`, `SessionReview`, `LessonSnapshotDocument`, `LessonEventDocument`, `FirestoreSessionRuntime`) mà không làm gãy giá trị `"lesson_graph_v2"` đang dùng cho LiveKit/RTDB/TTS.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\lib\lesson-runtime.ts`: `LessonRuntime`, `resolveLessonRuntime`, thêm `FirestoreSessionRuntime`, `toFirestoreSessionRuntime(runtime)`.
  - `D:\Lab\VRA-web\src\types\index.ts`: `Session`, `SessionSummary`, `BehaviorLog` (bổ sung `alert_id?: string | null`), `AutoAlert`, thêm `SessionExecution`, `SessionReview`, `SessionExecutionStatus`, `SessionReviewStatus`.
  - `D:\Lab\VRA-web\src\types\lesson-graph-v2.ts`: giữ nguyên `LessonStateV2`/`LessonCommandV2`/`LessonSensorSnapshotV2` (RTDB/LiveKit); thêm hoặc cập nhật `LessonEventDocument` (hoặc tách sang `src/types/session-events.ts` nếu gọn hơn) và đánh dấu `@deprecated` cho `NodeLogDataV2`/`LessonAuditEventV2` cũ.
  - `D:\Lab\VRA-web\src\types\session-reporting.ts`: `SessionReportingRecord` (bổ sung trường tùy chọn `lesson_snapshot?: LessonSnapshotDocument | null`, `lesson_events?: LessonEventDocument[]`, `execution?: SessionExecution`, `review?: SessionReview`, `runtime?: FirestoreSessionRuntime`).
- **Hiện trạng và thay đổi cụ thể:**
  - Hiện tại `Session` (`src/types/index.ts:254-284`) chỉ có các trường phẳng cũ (`completion_status`, `score`, `evaluation`, `expert_reviewed_at`, `quest_logs`, `session_id`).
  - Bổ sung kiểu:
    - `FirestoreSessionRuntime = "exploration" | "quiz" | "lesson_graph" | "legacy_hello_friend"`.
    - `toFirestoreSessionRuntime(runtime: LessonRuntime): FirestoreSessionRuntime` đổi `"lesson_graph_v2" → "lesson_graph"`, giữ nguyên 3 giá trị còn lại.
    - `SessionExecution = { status: "running" | "paused" | "completed" | "cancelled" | "failed" | "unknown"; stop_reason?: string | null }`.
    - `SessionReview = { status: "success" | "failed"; score: number; evaluation: string; notes?: string }`.
    - `LessonSnapshotDocument` và `LessonSnapshotPlannedItem` khớp đúng bảng Mục 3.2.
    - `LessonEventDocument` khớp đúng bảng Mục 3.3 (`occurred_at: FirestoreTimestamp`, `source: "vr"`, `sequence: number`, `elapsed_ms?: number | null`, `activity_id?`, `activation_id?`, `attempt_id?`, `payload?: Record<string, unknown>`, không chứa `launch_token`).
    - Trên `BehaviorLog`: thêm `alert_id?: string | null`.
  - Trong giai đoạn chuyển tiếp trước Task 6.2, giữ các field cũ trên `Session` ở dạng optional (`?`) để tránh lỗi biên dịch dây chuyền khi triển khai từng Phase.
- **Ảnh hưởng tới các thành phần khác:** Toàn bộ các file Web import từ `@/types`, `@/types/session-reporting`, `@/lib/lesson-runtime`. Không ảnh hưởng LiveKit token hay RTDB vì `LessonRuntime` giữ nguyên.
- **Tiêu chí nghiệm thu:**
  - `toFirestoreSessionRuntime("lesson_graph_v2") === "lesson_graph"` và 3 runtime còn lại giữ nguyên.
  - `npx tsc --noEmit` tại `D:\Lab\VRA-web` không phát sinh lỗi kiểu mới.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Cập nhật `D:\Lab\VRA-web\src\lib\lesson-runtime.test.ts` test ánh xạ 4 runtime sang `FirestoreSessionRuntime`.
  - Chạy `npm run test -- src/lib/lesson-runtime.test.ts` và `npx tsc --noEmit`.

---

#### Task 0.2 — Cập nhật `firestore.indexes.json` và chuẩn hóa Firestore Security Rules

- **Phụ thuộc:** Task 0.1.
- **Mục tiêu:** Đảm bảo mọi truy vấn Firestore mới (bao gồm `hosted_by` + `execution.status`, `child_profile_id` + `start_time` kiểu `Timestamp`, `lesson_events` sắp theo `sequence` / `occurred_at`) đều có chỉ mục hợp lệ và Security Rules cho phép đúng phạm vi ghi/đọc của VR client vs Web.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\firestore.indexes.json`
  - Tài liệu/file rules: export rules hiện hành từ Firebase Console (đề xuất lưu vào `D:\Lab\VRA-web\firestore.rules` để kiểm soát phiên bản, xác nhận với người dùng ở Mục 7).
- **Hiện trạng và thay đổi cụ thể:**
  - Trong `firestore.indexes.json`:
    - Giữ index `sessions(child_profile_id ASC, start_time DESC)` (dùng cho `history.ts`, `history-cache.ts`, `reports.ts`).
    - Thay index chết `sessions(hostedBy ASC, status ASC)` (dòng 11-18) bằng `sessions(hosted_by ASC, execution.status ASC)` (dùng cho `getExpertStats` ở Task 4.3).
    - Đánh giá index chết `sessions(centerId ASC, startTime DESC)` (dòng 51-58): chỉ giữ lại nếu còn query, ngược lại xóa bỏ cùng Task 4.3 sau khi chốt `getCenterSessions`.
    - Kiểm tra `lesson_events`: các truy vấn đơn trường `orderBy("occurred_at", "desc")` (live monitor) và `orderBy("sequence", "asc")` (nạp/xuất) đều được single-field index tự động của Firestore hỗ trợ, không cần composite index thừa; nếu sau này lọc thêm theo `run_id`, sẽ chỉ bổ sung khi có truy vấn thực.
    - Nếu chọn phương án truy vấn phiên thiếu `start_time` theo `child_profile_id` + `finalized_at DESC` (xem Mục 7 — Quyết định #2), bổ sung index `sessions(child_profile_id ASC, finalized_at DESC)`.
  - Trong Firestore Security Rules (kiểm tra trên Firebase Console / Emulator):
    - `sessions/{sessionId}`: VR client chỉ được create/update các field thực thi thuộc quyền VR (`child_profile_id`, `hosted_by`, `device_id`, `lesson_id`, `lesson_name`, `lesson_version`, `level_index`, `level_name`, `type`, `runtime`, `graph_id`, `run_id`, `start_time`, `finish_time`, `duration`, `execution`), **cấm** VR sửa `review`, `finalized_at`, `behavior_logs`, `auto_alerts`, `recording`, `skill_assessment_count`, `updatedAt`.
    - `sessions/{sessionId}/runtime/lesson_snapshot`: cho phép VR tạo 1 lần (immutable sau khi tồn tại — `allow update, delete: if false` phía client).
    - `sessions/{sessionId}/runtime/tts_cache`: chỉ Admin SDK ghi; client không ghi đè.
    - `sessions/{sessionId}/lesson_events/{eventId}`:
      - `allow create`: hợp lệ khi là sự kiện VR (`request.resource.data.event_id == eventId`, `request.resource.data.session_id == sessionId`, `request.resource.data.source == "vr"`, `request.resource.data.sequence is int && request.resource.data.sequence >= 1`, không chứa `launch_token`).
      - `allow update`: **chỉ cho phép khi toàn bộ nội dung giống hệt bản đang lưu** (`request.resource.data == resource.data` — tức gửi lại cùng `event_id` và cùng nội dung thì bỏ qua như idempotent no-op; nếu cùng `event_id` nhưng **khác bất kỳ nội dung nào** thì **từ chối ngay lúc ghi bằng `PERMISSION_DENIED`**, bảo toàn nguyên bản ghi gốc!).
      - `allow delete: if false`.
      - `allow read`: chuyên gia được phân công/chủ phiên (dùng cho `useLessonGraphTelemetryV2` ở màn Live).
- **Ảnh hưởng tới các thành phần khác:** Toàn bộ luồng ghi từ Unity Client SDK, listener Firestore phía client Web (`useLessonGraphTelemetryV2`), và các query Server Actions (`reports.ts`, `history.ts`, `expert.ts`).
- **Tiêu chí nghiệm thu:**
  - `firestore.indexes.json` hợp lệ cú pháp JSON và khớp 100% với mọi query của Web.
  - Rules được xác minh trên Firestore Emulator cho 6 kịch bản: (1) VR ghi `execution` + `lesson_snapshot` + `lesson_events`; (2) VR bị chặn nếu cố sửa `review`; (3) VR bị chặn ghi đè `lesson_snapshot` đã tồn tại; (4) VR gửi lại cùng `event_id` với **cùng nội dung** được chấp nhận như idempotent no-op; (5) VR gửi lại cùng `event_id` với **khác nội dung** bị từ chối ngay (`PERMISSION_DENIED`) và bản gốc giữ nguyên; (6) chuyên gia đọc `lesson_events` phiên mình phụ trách và bị chặn đọc phiên trẻ khác.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Kiểm tra JSON bằng Node/Firebase CLI (`firebase deploy --only firestore:indexes --dry-run` nếu có CLI hoặc test trên Firestore Emulator).

---

#### Task 0.3 — Cập nhật hợp đồng kiểm thử phía Python Agent & xác minh bất biến `agent_v2.py`

- **Phụ thuộc:** Task 0.1.
- **Mục tiêu:** Đồng bộ validator kiểm thử hợp đồng telemetry phía Python (`lesson_telemetry_contract_v2.py`) theo schema `lesson_events` mới, đồng thời xác nhận `agent_v2.py` giữ nguyên hành vi và tên `lesson_runtime = "lesson_graph_v2"` trên LiveKit/TTS.
- **File và symbol liên quan:**
  - `LiveKitAgent/src/lesson_telemetry_contract_v2.py`: `AUDIT_TEXT_FIELDS`, `validate_lesson_state_v2`, `validate_lesson_audit_event_v2`, `validate_node_log_v2`.
  - `LiveKitAgent/tests/test_lesson_telemetry_contract_v2.py`.
  - Chỉ đọc xác minh (không sửa logic): `LiveKitAgent/src/agent_v2.py` (dòng 649-684, 1850-2175), `LiveKitAgent/src/tts_cache_client_v1.py`.
- **Hiện trạng và thay đổi cụ thể:**
  - `validate_lesson_state_v2`: **giữ nguyên** vì validate RTDB `live_sessions/{id}/lesson_graph` (vẫn giữ `launch_token`, `updated_at_utc`, `contract_version: 2`).
  - `validate_lesson_audit_event_v2`: cập nhật để validate cấu trúc `lesson_events` mới:
    - Bắt buộc: `event_id`, `event_type`, `session_id`, `lesson_id`, `source == "vr"`, `sequence` (int ≥ 1), `occurred_at` (chấp nhận đối tượng `datetime` UTC hoặc chuỗi UTC ISO khi biểu diễn JSON), `elapsed_ms` (int ≥ 0 hoặc tùy chọn nếu có `payload.run_elapsed_seconds`).
    - Cấm xuất hiện `launch_token` trên sự kiện mới (raise `TelemetryContractError` nếu có `launch_token`).
    - Hỗ trợ `activity_id`, `activation_id`, `attempt_id`, `payload` (dict tùy chọn); chỉ yêu cầu `run_id`/`graph_id`/`node_*` khi là sự kiện Graph (`NODE_*`, `CHECKPOINT_REACHED`, `COMMAND_*`).
  - `validate_node_log_v2`: đánh dấu deprecated hoặc loại bỏ trong Task 6.2 sau khi dọn bộ ghi cũ; trong Phase 0 cập nhật test chính sang `validate_lesson_audit_event_v2` và thêm test cho sự kiện Quiz/Exploration/Legacy/Graph.
- **Ảnh hưởng tới các thành phần khác:** Không ảnh hưởng runtime của `agent_v2.py` (đã xác minh qua grep: chỉ `tests/test_lesson_telemetry_contract_v2.py` import module này).
- **Tiêu chí nghiệm thu:**
  - Toàn bộ bộ test Python trong `LiveKitAgent/tests/` chạy xanh 100%, bao gồm test `agent_v2.py` và test hợp đồng telemetry mới.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Chạy `pytest` trong `LiveKitAgent/` (cụ thể `pytest tests/test_lesson_telemetry_contract_v2.py` và toàn bộ `pytest tests/`).

---

### Phase 1: Bộ dựng dữ liệu chuẩn, Nạp subcollection & Giám sát trực tiếp phía Web

#### Task 1.1 — Xây dựng bộ dựng dữ liệu chuẩn dùng chung trong `src/lib/session-reporting.ts`

- **Phụ thuộc:** Task 0.1.
- **Mục tiêu:** Biến `src/lib/session-reporting.ts` thành **nguồn chân lý duy nhất** để dựng lại lượt node, nhiệm vụ/câu hỏi, lần thử, bước khám phá, trạng thái thực thi vs đánh giá chuyên gia và cờ dữ liệu tạm thời từ `{ session, lesson_snapshot, lesson_events }`, đáp ứng toàn bộ quy tắc Mục 5 và mọi ca kiểm thử Mục 7.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\lib\session-reporting.ts`:
    - Cập nhật `ReportingRuntime` (chuẩn hóa `"lesson_graph"` thay vì/song song `"lesson_graph_v2"`), `ReportingQuest`, `ReportingSession`.
    - Bổ sung `ReportingNodeTurn`, `ReportingAttempt`, `ReportingExplorationStep`, `DataIntegrityStatus` (`conflicts[]`, `hasSequenceGap`, `missingSnapshot`, `missingTerminalEvent`, `isProvisional`).
    - Cập nhật `adaptSessionForReporting(value, options)` để đọc ưu tiên từ `lesson_snapshot` + `lesson_events` + `execution` + `review`.
    - Cập nhật `getReviewedTeacherScore(value)` đọc `review.score` (yêu cầu `review` hợp lệ, chấp nhận điểm `0`, không rơi về `score` máy).
    - Cập nhật `normalizeSessionDurationSeconds(rawDuration, startTime, finishTime)` — trả về `number | null`, **không ép thiếu về `0`**, không tự trừ `finish - start` nếu không có yêu cầu (chỉ lấy `duration` kính đo ≥ 0).
  - `D:\Lab\VRA-web\src\lib\session-reporting.test.ts`.
- **Hiện trạng và thay đổi cụ thể:**
  - Hiện tại `adaptSessionForReporting` đọc `source.node_logs`, `source.quest_logs`, `source.completion_status`, `source.score`, `source.total_quests`, `source.lesson_quests` (từ bài đang sửa!).
  - Triển khai quy trình dựng dữ liệu thuần túy (pure function) bên trong `session-reporting.ts`:
    1. **Khử trùng & kiểm tra toàn vẹn `lesson_events`:**
       - Lưu ý phân tầng trách nhiệm: **xung đột cùng `event_id` khác nội dung bị chặn ngay lúc ghi** (Firestore Rules ở Task 0.2 và bộ ghi Unity ở Task 2.2/2.3), không đợi ghi đè rồi mới phát hiện ở Web. Tại `session-reporting.ts`, kiểm tra đọc đóng vai trò **phòng vệ bậc 2**:
         - Loại trùng theo `event_id` trên mảng đầu vào (ví dụ từ stream/export/test fixture); nếu đầu vào chứa 2 bản ghi cùng `event_id` nhưng khác nội dung cốt lõi (`event_type`/`sequence`/`activity_id`/`status`/`payload`) → ghi nhận vào `integrity.conflicts` và **không cộng đúp**.
         - Nếu cùng `sequence` xuất hiện ở **hai `event_id` khác nhau** trong Firestore (trường hợp Rules trên từng document đơn lẻ không chặn được) → ghi nhận vào `integrity.conflicts` và **không cộng đúp**.
       - Sắp xếp theo `sequence` tăng dần (tie-break theo `occurred_at`, `event_id`).
       - Kiểm tra khoảng trống chuỗi `sequence` (thiếu số từ `1..maxSeq`, hoặc ví dụ mốc 13 đến trước 12) → đặt `hasSequenceGap = true`, `isProvisional = true`.
       - Thiếu `lesson_snapshot`, chưa có sự kiện kết thúc (`LESSON_COMPLETED`/`CANCELLED`/`FAILED`) hoặc thiếu mốc cần thiết → chỉ kết luận phần có bằng chứng, đặt `isProvisional = true`.
    2. **Tách `execution` và `review`:**
       - `executionStatus`: lấy từ `session.execution?.status` (ưu tiên) hoặc sự kiện terminal cuối trong `lesson_events`; giá trị chuẩn: `running | paused | completed | cancelled | failed | unknown`.
       - `review`: lấy từ `session.review` (`status: "success" | "failed"`, `score: 0..10`, `evaluation`, `notes`). `getReviewedTeacherScore()` chỉ trả số từ `review.score` khi `review` tồn tại và `0 <= score <= 10` (chấp nhận `0`!).
       - Giữ rõ: thống kê thực thi dùng `executionStatus`, báo cáo/điểm chuyên gia dùng `review`.
    3. **Dựng theo 4 runtime:**
       - **`exploration` (`theoretical`)**: không tạo `attempts` và không chấm đúng/sai. Đếm số bước phân biệt theo `activity_id` có `STIMULUS_SHOWN`; giữ từng lượt trình chiếu (`explorationSteps[]`). Nếu `planned_items` có N bước thì có thể đối chiếu `shownDistinctCount / plannedCount`, nhưng `completionPercent` theo trạng thái thực thi phiên (`completed` → 100%, terminal khác → 0%, chưa xác định → `null`).
       - **`quiz`**: `plannedCount = snapshot.planned_items.length`. Mỗi vị trí câu hỏi (`activity_id = "0"..`) gom các sự kiện theo `attempt_id`; chỉ đếm cơ hội có đủ `ATTEMPT_STARTED` + `ATTEMPT_ENDED`. Với mỗi câu lấy **lần nộp hợp lệ đầu tiên** (`ATTEMPT_ENDED`). Đếm riêng `correct`, `incorrect`, `skipped`, `openedNoResult` (đã có `ATTEMPT_STARTED` nhưng bị ngắt trước `ATTEMPT_ENDED`), `notReached` (chưa mở). `accuracyPercent = (correct + incorrect) > 0 ? Math.round(correct / (correct + incorrect) * 100) : null` (mẫu số 0 trả `null`!). Ghép `selected_index` với `snapshot.planned_items[i].answers[selected_index]`; tính `responseMs` (khi có `RESPONSE_OBSERVED` cùng đồng hồ `elapsed_ms`) và `completionMs` (`ATTEMPT_ENDED.elapsed_ms - ATTEMPT_STARTED.elapsed_ms`).
       - **`lesson_graph` (`practical`)**:
         - Dựng danh sách `nodeTurns[]` bằng cách ghép `NODE_ENTERED` với `NODE_COMPLETED` hoặc `NODE_CANCELLED` theo `activation_id`. Lượt chưa có sự kiện ra giữ `exitedAt = null`, `durationSeconds = null`. Tên lấy từ `snapshot.planned_items` (theo `activity_id`), thiếu thì hiển thị `node_id`. Lưu `completionChannel`, `winningBindingId`, `startOffsetSec` (`elapsed_ms / 1000`), `endOffsetSec`.
         - Gộp nhiệm vụ theo `task_id` đã cố định trong `snapshot.planned_items[]` (chỉ bước có `task_id` mới là nhiệm vụ chấm; node điều khiển thuần túy và `Quest` con đã có `structured_parent_id` không có `task_id` chỉ hiện ở `nodeTurns[]`). Mỗi `task_id` hoàn thành tính **1 lần**; nếu chưa xong dùng kết luận cuối đã xác nhận; `NODE_CANCELLED` do nghỉ/lỗi/hủy nhánh không chứng minh trẻ làm sai. Trường hợp phòng vệ nếu dữ liệu có cả lượt `Loop` lẫn `Quest` con cùng `task_id`, chỉ lấy bước quyết định kết quả và không đếm trùng Loop.
         - Thời gian thực hiện nhiệm vụ = tổng `duration_seconds` của các lượt thuộc chính bước quyết định kết quả (mỗi `activation_id` 1 lần, không cộng cả Loop cha lẫn Quest con).
         - Hỗ trợ: đếm `COMMAND_ACCEPTED` với `command == "VERBAL_HINT"` / `"VISUAL_HINT"` khử trùng theo `command_id` trên các lượt của nhiệm vụ → gắn cờ `receivedHintCommand` (map sang thuộc tính tương thích UI `assisted` với chú thích rõ nghĩa là **đã nhận lệnh gợi ý**). Khoảng thời gian từ lệnh `VISUAL_HINT` gần nhất tới lúc kết thúc chỉ tính khi hai mốc cùng đồng hồ (`run_elapsed_seconds` hoặc `elapsed_ms`), nếu không có trả `null`.
         - Tỷ lệ hoàn thành: `completedTasks / plannedTaskCount` chỉ tính khi `snapshot` xác định được danh sách nhiệm vụ tuyến tính rõ ràng (không rẽ nhánh mơ hồ); khi chưa xác định mẫu số trả `null`.
       - **`legacy_hello_friend` (`practical`)**:
         - Ghép `QUEST_STARTED` và `QUEST_COMPLETED` theo `activation_id` (hoặc `activity_id`). Lấy tên & chỉ số từ `snapshot.planned_items[]`; giữ `status` gốc (`success`, `skipped`, …), số đo `response_time_seconds`, `response_time_from_hint_seconds` (`null` nếu thiếu), `hints_visual`, `hints_verbal`, `hints_physical`. Không dựng `nodeTurns` giả.
- **Ảnh hưởng tới các thành phần khác:** Rủi ro **CRITICAL** (13 caller trực tiếp). Cần kiểm tra chặt kiểu trả về của `ReportingSession` và `ReportingQuest` để giữ tương thích với UI charts/tables trong khi bổ sung thêm trường mới (`executionStatus`, `review`, `nodeTurns`, `explorationSteps`, `integrity`).
- **Tiêu chí nghiệm thu:**
  - Bao phủ 100% các ca kiểm thử của Mục 7 (Khám phá, Quiz dừng sớm 4 câu, Thực hành tuyến tính + Wait node, **đủ 6 nhiệm vụ rửa tay `WashingHand_2` gồm `wash-wet-hands-loop` không đếm trùng Loop và không phát sinh `not_reached` giả**, Lặp 3 cơ hội + dừng trước nhánh chưa biết mẫu số, xung đột `event_id`/`sequence`, sự kiện 13 đến trước 12 đánh dấu `isProvisional`, điểm `0` hợp lệ, độ chính xác mẫu số 0 trả `null`).
  - Không còn phụ thuộc vào `lessons/{id}` đang chỉnh sửa hay `quest_logs[]`/`node_logs[]` trên document cha.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Viết test suite mới toàn diện trong `D:\Lab\VRA-web\src\lib\session-reporting.test.ts` (và giữ riêng block test đối chiếu với fixture cũ tới Task 6.2).
  - Chạy `npm run test -- src/lib/session-reporting.test.ts`.

---

#### Task 1.2 — Tạo helper nạp subcollection dùng chung phía Server (Hydration & Pagination)

- **Phụ thuộc:** Task 0.1, Task 1.1.
- **Mục tiêu:** Cung cấp đúng **1 module gọn nhẹ** phía server để nạp `runtime/lesson_snapshot` và toàn bộ `lesson_events` (phân trang không giới hạn 500, không nuốt lỗi) cho một phiên hoặc danh sách phiên, dùng chung cho History, Reports, Stats, AI, Chatbot và Research Export — tránh viết lặp logic truy vấn Firestore ở 7 nơi.
- **File và symbol liên quan:**
  - Tạo mới (gọn nhẹ, 1 file): `D:\Lab\VRA-web\src\lib\session-subcollections.ts` (chỉ server-only):
    - `fetchAllSessionLessonEvents(sessionId, options?: { pageSize?: number })`: phân trang `sessions/{id}/lesson_events` bằng `orderBy(FieldPath.documentId())` + `startAfter(lastDoc)` (pageSize 500) cho đến khi hết trang; trả `{ events, complete: true }` hoặc ném lỗi / trả `{ error }` (tuyệt đối không nuốt lỗi trả `[]`!).
    - `fetchSessionLessonSnapshot(sessionId)`: đọc `sessions/{id}/runtime/lesson_snapshot`, phân biệt rõ `not_found` (`null`) vs lỗi đọc (`error`).
    - `hydrateSessionRecord(sessionId, rawSessionData, options?)`: nạp song song snapshot + events (trừ khi caller yêu cầu `includeTtsCache`), serialize mọi `Timestamp` sang ISO string an toàn cho RSC/Client, gắn `lesson_snapshot` + `lesson_events` vào `SessionReportingRecord`.
    - `hydrateSessionRecordsBatch(entries, options?: { concurrency?: number })`: chạy `hydrateSessionRecord` với concurrency giới hạn (mặc định 8–10) để tránh bão kết nối Firestore.
  - Tạo test: `D:\Lab\VRA-web\src\lib\session-subcollections.test.ts`.
- **Hiện trạng và thay đổi cụ thể:**
  - Hiện chưa có helper dùng chung; chỉ có `api/research-export/route.ts:725-751` đọc `lesson_events` với `.limit(500).get().catch(() => null)` (gây cắt cụt >500 event và nuốt lỗi).
  - Phân trang dùng `orderBy(admin.firestore.FieldPath.documentId())` đảm bảo mọi document trong `lesson_events` đều được quét hết ngay cả khi một bản ghi thiếu `sequence`, sau đó bộ dựng ở Task 1.1 sắp xếp lại theo `sequence`.
- **Ảnh hưởng tới các thành phần khác:** Là nền tảng cho Phase 4 (`history.ts`, `history-cache.ts`, `reports.ts`, `ai-recommendations.ts`, `chatbot.ts`) và Phase 5 (`api/research-export/route.ts`).
- **Tiêu chí nghiệm thu:**
  - Nạp 503 event qua 2 trang (500 + 3) trả đủ 503 ID duy nhất.
  - Khi Firestore ném lỗi ở trang 2 hoặc lúc đọc `lesson_snapshot`, trả rõ trạng thái lỗi (`throw` hoặc `{ ok: false, error }`), không trả mảng rỗng giả như đã đủ.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Mock `adminDb` trong `src/lib/session-subcollections.test.ts` test các case: 0 event, 500 event, 503 event, thiếu `lesson_snapshot`, lỗi mạng ở trang 2.
  - Chạy `npm run test -- src/lib/session-subcollections.test.ts`.

---

#### Task 1.3 — Cập nhật Giám sát trực tiếp Lesson Graph trên Web (bỏ theo dõi `node_logs[]` trên cha)

- **Phụ thuộc:** Task 0.1, Task 1.1.
- **Mục tiêu:** Chuyển hook và drawer theo dõi trực tiếp Lesson Graph sang đọc `lesson_events` theo schema mới (`occurred_at`, không bắt buộc `launch_token`), dựng lượt node trong RAM từ `lesson_events` thay vì nghe `sessions/{id}.node_logs`, giữ nguyên hoàn toàn luồng trạng thái RTDB trực tiếp.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\hooks\useLessonGraphTelemetryV2.ts`: `firebaseSources`, `useLessonGraphTelemetryV2`.
  - `D:\Lab\VRA-web\src\lib\lesson-graph-telemetry-v2.ts`: `parseLessonAuditEventsV2`, `parseLessonNodeLogsV2` → thay bằng hàm dựng lượt từ `lesson_events` (tái sử dụng logic ghép `activation_id` từ `session-reporting.ts` hoặc helper thuần trong file này), `LessonGraphTelemetrySourcesV2`, `createLessonGraphTelemetrySubscriptionV2`.
  - `D:\Lab\VRA-web\src\app\dashboard\expert\_components\live\NodeGraphDebugDrawer.tsx`: cập nhật hiển thị `occurred_at` (chuyển ISO/giờ địa phương), `nodeLogs` dựng từ `lesson_events` (kể cả lượt đang mở có `exitedAt = null`).
  - Test: `D:\Lab\VRA-web\src\lib\lesson-graph-telemetry-v2.test.ts`, `D:\Lab\VRA-web\src\app\dashboard\expert\session\LiveSessionUi.test.tsx`.
- **Hiện trạng và thay đổi cụ thể:**
  - Hiện tại `useLessonGraphTelemetryV2.ts:41-57`:
    - `subscribeNodeLogs` gắn `onSnapshot(doc(db, "sessions", sessionId))` chỉ để lấy `snapshot.data().node_logs` → **Gỡ bỏ listener này** (giảm luôn 1 realtime Firestore listener thừa trên doc cha!).
    - `subscribeAuditEvents` truy vấn `orderBy("occurred_at_utc", "desc"), limit(100)` → **Đổi sang** `orderBy("occurred_at", "desc"), limit(100)` (cửa sổ 100 sự kiện chỉ phục vụ màn trực tiếp đúng Mục 5).
    - Tùy chọn đọc 1 lần `doc(db, "sessions", sessionId, "runtime", "lesson_snapshot")` (hoặc `onSnapshot` nhẹ) để lấy tên bước cho `NodeGraphDebugDrawer`.
  - Trong `lesson-graph-telemetry-v2.ts:72-132`:
    - Bỏ điều kiện bắt buộc `!nonblank(value.launch_token)` và `!nonblank(value.occurred_at_utc)`.
    - Chấp nhận `occurred_at` dạng Firestore `Timestamp` hoặc ISO string, `sequence` (int ≥ 1), `source: "vr"`, `elapsed_ms` và/hoặc `payload.run_elapsed_seconds`.
    - Dựng `nodeLogs` (các lượt node) trực tiếp từ `auditEvents` (ghép `NODE_ENTERED` với `NODE_COMPLETED` / `NODE_CANCELLED` theo `activation_id`, sắp theo `sequence`).
  - Giữ nguyên hoàn toàn `subscribeState` đọc RTDB `live_sessions/${sessionId}/lesson_graph` và `parseLessonGraphStateV2` (RTDB vẫn có `launch_token` và `updated_at_utc`).
- **Ảnh hưởng tới các thành phần khác:** Chỉ ảnh hưởng màn `src/app/dashboard/expert/session/[id]/page.tsx` và `NodeGraphDebugDrawer.tsx` (GitNexus impact: `LOW`, 1 caller trực tiếp).
- **Tiêu chí nghiệm thu:**
  - Không còn đọc `sessions/{id}.node_logs` trong màn hình Live.
  - `NodeGraphDebugDrawer` hiển thị đúng tiến trình node, thời lượng lượt và danh sách `COMMAND_REJECTED` khi chỉ có `lesson_events` theo schema mới (không có `launch_token`, dùng `occurred_at` Timestamp).
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Cập nhật `src/lib/lesson-graph-telemetry-v2.test.ts` và `LiveSessionUi.test.tsx`.
  - Chạy `npm run test -- src/lib/lesson-graph-telemetry-v2.test.ts src/app/dashboard/expert/session/LiveSessionUi.test.tsx`.

---

### Phase 2: Chuẩn hóa Bộ ghi phía Unity cho cả 4 Runtime

#### Task 2.1 — Truyền metadata nhiệm vụ & runtime xác nhận qua `SceneMenuController` và `SessionContext`

- **Phụ thuộc:** Task 0.1.
- **Mục tiêu:** Đảm bảo Unity có đủ thông tin `runtime` chuẩn hóa (`exploration` | `quiz` | `lesson_graph` | `legacy_hello_friend`) và metadata nhiệm vụ từ `lessons/{lessonId}.quests[]` (`binding_id`, `title`) ngay trong `SessionContext` trước khi vào scene, để chụp `runtime/lesson_snapshot` chính xác mà không cần đọc lại Firestore trong scene.
- **File và symbol liên quan:**
  - `Assets/Project/Scripts/Core/Manager/SessionContext.cs`: thêm `public string LessonRuntime { get; set; } = "";` và `public List<SessionLessonQuestMeta> LessonQuests { get; set; } = new List<SessionLessonQuestMeta>();` (clear trong `Clear()`).
  - `Assets/Project/Scripts/Gameplay/WaitingArea/SceneMenuController.cs`: `LoadRemoteLesson` (dòng 169-232, 310-337), `TryValidateLessonRuntime` (dòng 366-394).
- **Hiện trạng và thay đổi cụ thể:**
  - `SceneMenuController.cs:182-195` đã đọc `doc.GetValue<object>("quests")` cho bài V2 nhưng mới lấy `binding_id`, `goal`, `default_phrases` và bỏ qua `title`.
  - Mở rộng đọc thêm `title` (và `id` nếu có) cho mọi bài có mảng `quests` trong `lessons/{lessonId}` vào danh sách `LessonQuests` trên `SessionContext`.
  - Suy ra `SessionContext.LessonRuntime` ngay sau `TryValidateLessonRuntime`:
    - `lessonType == "theoretical"` → `"exploration"`
    - `lessonType == "quiz"` → `"quiz"`
    - `lessonType == "practical" && isV2Lesson` → `"lesson_graph"`
    - `lessonType == "practical" && !isV2Lesson` (`Greet_1` / `HelloFriend`) → `"legacy_hello_friend"`
  - Trường hợp chạy trực tiếp Scene trong Unity Editor để test (không qua Lobby): các bộ ghi vẫn fallback an toàn theo loại scene (`LessonGraph` → `"lesson_graph"`, `QuizController` → `"quiz"`, `AnimalLessonManager` → `"exploration"`, `QuestController` → `"legacy_hello_friend"`).
- **Ảnh hưởng tới các thành phần khác:** Ảnh hưởng trực tiếp Task 2.2, Task 2.3 và Task 2.4; không đổi chữ ký LiveKit token hay RTDB pairing.
- **Tiêu chí nghiệm thu:**
  - `SessionContext.Clear()` xóa sạch `LessonRuntime` và `LessonQuests` khi kết thúc/ngắt phiên.
  - Không thay đổi điều kiện hợp lệ của `TryValidateLessonRuntime` (vẫn cho phép `Greet_1` + `HelloFriend` cũ).
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Viết EditMode test cho ánh xạ runtime và trích xuất `LessonQuests` từ dictionary Firestore.
  - Kiểm tra trong Unity Editor khi mở lần lượt 4 loại bài học từ Lobby.

---

#### Task 2.2 — Tái cấu trúc Pipeline Telemetry của Lesson Graph (bỏ mảng/map, thêm snapshot & schema sự kiện mới)

- **Phụ thuộc:** Task 0.2, Task 2.1.
- **Mục tiêu:** Chuyển toàn bộ bộ ghi Lesson Graph sang schema Mục 2–4: ghi `runtime/lesson_snapshot` 1 lần bất biến, ghi `lesson_events/{event_id}` đủ thông tin (không mất `duration_seconds`, `completion_channel`, `binding_id` thắng, có `LESSON_STARTED` và `CHECKPOINT_REACHED`, có `sequence` và `occurred_at` Timestamp, bỏ `launch_token`), và cập nhật document cha chỉ gồm trường `execution` + metadata thực thi (bỏ `node_logs[]`, `quest_logs[]`, `v2_*_by_id`, `score`, `completion_status`).
- **File và symbol liên quan:**
  - `Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/LessonGraphRuntimeContracts.cs`: `NodeResult` (thêm `WinningBindingId` tùy chọn ở `NodeResult.Completed`).
  - `Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/Executors/QuestNodeExecutor.cs`: dòng 78 truyền `result.BindingId` vào `NodeResult`.
  - `Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/LessonGraphRuntimeOwnerV2.cs`: dòng 267-288 (tạo `LessonSnapshot` trước khi gọi `_runner.StartLessonAsync()`, nối `ICheckpointTelemetry` tới `LessonTelemetryAdapterV2`).
  - `Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryContractsV2.cs`:
    - Thêm `LessonTelemetryEventTypeV2.LessonStarted = "LESSON_STARTED"`.
    - Cập nhật `LessonLifecycleEventV2` (thêm `WinningBindingId`, `CheckpointId`, `ElapsedMs`, `RunElapsedSeconds`).
    - Chuyển `LessonAuditEventDataV2` (hoặc model mới dùng chung `LessonEventRecord`) sang schema Mục 4.1: `event_id`, `event_type`, `session_id`, `lesson_id`, `source = "vr"`, `sequence`, `occurred_at` (`Timestamp`), `elapsed_ms`, `activity_id`, `activation_id`, `run_id`, `graph_id`, `node_id`, `node_type`, `node_index`, `command_id`, `command`, `binding_id`, `status`, `reason`, `lesson_voice_revision`, `child_phrase_revision`, `payload` (`Dictionary<string, object>`). **Bỏ** `launch_token`, `occurred_at_utc`, `elapsed_seconds`.
    - Cập nhật `TelemetryWriteBatchV2`: bổ sung `lesson_snapshot` (tùy chọn, ghi 1 lần) và **bỏ** `node_logs_by_id`, `quest_logs_by_id` (lưu ý: `state_projection` cho RTDB giữ nguyên!).
  - `Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryAdapterV2.cs`:
    - Giữ đồng hồ phiên liên tục `_sessionClock` (tính `elapsed_ms`) song song `_monotonicClock` theo run (ghi `payload.run_elapsed_seconds`).
    - Cấp `sequence` nguyên dương tăng liên tục từ 1 cho mỗi sự kiện.
    - Phát `LESSON_STARTED` khi bắt đầu run đầu tiên.
    - Implement/nhận `OnCheckpointReached(CheckpointMarker)` phát `CHECKPOINT_REACHED` với `payload.checkpoint_id`.
    - Sửa `CreateNode` điền `node_name` từ lookup `SessionContext.LessonQuests` (nếu khớp) thay vì `string.Empty`.
    - Lưu `OpenNode` (giờ vào `ElapsedSeconds`) ngay trong adapter/reducer để tính `payload.duration_seconds` ghi trực tiếp vào `NODE_COMPLETED` và `NODE_CANCELLED`, cùng `payload.completion_channel` và `binding_id = WinningBindingId`.
    - Xử lý trường hợp `CaptureSceneUnload()` khi còn node đang mở: nếu runner chưa emit `NodeCancelled` cho node mở, không bịa trạng thái thành công — để lượt node mở giữ nguyên không có sự kiện ra (hoặc nhận đúng `NodeCancelled` đã emit từ `runner.AbortLesson()` ở dòng 370 `LessonGraphRuntimeOwnerV2.cs`).
  - `Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryReducerV2.cs`:
    - Tinh gọn: không dựng `NodeLogData` và không gọi `QuestLogCompatibilityMapperV2` nữa!
    - Sửa `GetAuditId` (C8): mỗi sự kiện lặp lại (`LESSON_PAUSED`, `LESSON_RESUMED`, `COMMAND_*`, …) có `event_id` duy nhất gắn theo `sequence`/lần phát sinh, giữ nguyên khi retry; sự kiện 1-lần-mỗi-lượt vẫn khử trùng đúng.
    - Ghi `payload.duration_seconds`, `payload.completion_channel`, `payload.run_elapsed_seconds`, `payload.checkpoint_id` vào sự kiện tương ứng.
  - `Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryWriterV2.cs`:
    - Cập nhật `MergeInto`, `CopyBatch`, `IsEmpty`, `HasFirestoreWrites` để chuyển `lesson_snapshot` và `audit_events_by_id` (bỏ copy `node_logs_by_id`/`quest_logs_by_id`, giữ nguyên `state_projection` cho RTDB).
    - **Chặn xung đột `event_id` ngay trong hàng đợi RAM (`MergeInto`):** nếu `event_id` đã có trong batch đang chờ: nội dung cốt lõi giống hệt → **bỏ qua (no-op)**; nội dung khác → **từ chối ngay (log error, giữ bản gốc, không ghi đè)**.
  - `Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/FirebaseLessonTelemetrySinkV2.cs`:
    - Thêm hàm xây dựng `runtime/lesson_snapshot` (bất biến: chỉ tạo 1 lần nếu document chưa tồn tại):
      - `captured_at` (`Timestamp`), `scene_name`, `app_version`, `device_model`, `initial_volume` (`AudioListener.volume`), `lesson_voice_revision`, `child_phrase_revision`, `planned_items[]`.
      - **Ánh xạ `task_id` theo quy tắc C2 + C3 (tách hàm pure static để dễ viết EditMode test):**
        1. Quét `LoopNodeConfig._bodyChildNodeId` (và `ParallelNodeConfig._branches[]._childNodeId`) để đánh dấu `structured_parent_id` trên node con.
        2. Với mỗi `Quest` độc lập (không bị `Loop` bọc) và mỗi `Loop` bọc 1 `Quest` con (ở Mục 1–5): lấy danh sách `_completionBindingIds` của `Quest` đó làm `binding_ids[]` (giữ nguyên mã nguồn tương tác có hậu tố `.touch`/`.hold`/`.button`), rồi đối chiếu với `SessionContext.LessonQuests` theo 2 bước tất định:
           - *Bước 1 (Exact match):* tìm các `quest.binding_id` khớp chính xác với một phần tử trong `binding_ids[]`. Nếu đúng 1 nhiệm vụ khớp → gán `task_id = quest.binding_id` và `name = quest.title`. Nếu >1 → mơ hồ, bỏ trống `task_id`.
           - *Bước 2 (Strip 1 channel suffix):* nếu Bước 1 cho 0 kết quả, cắt đúng 1 hậu tố kênh đã biết (`.touch`, `.hold`, `.button`, `.voice`, `.gaze`) trên từng phần tử `binding_ids[]` và đối chiếu lại `quest.binding_id`. Nếu đúng 1 nhiệm vụ khớp → gán `task_id = quest.binding_id` và `name = quest.title` (phủ trọn 6/6 nhiệm vụ `Bathroom-V2-LessonGraph_Schema2` và `learntoask.move-position.hold`). Nếu 0 hoặc >1 → bỏ trống `task_id`.
        3. Gắn `task_id` lên chính `Loop` bọc `Quest` (ví dụ `wash-wet-hands-loop` → `task_id: "washing-hand.wet-hands"`), và **tuyệt đối không** gắn `task_id` lên `Quest` con bị bọc (`wash-wet-hands` chỉ có `structured_parent_id: "wash-wet-hands-loop"`) để không đếm trùng Loop.
    - Cập nhật `UpsertBatchAsync` và `BuildSessionPatch`:
      - **Chặn ghi đè xung đột `lesson_events/{event_id}` ngay lúc ghi:** cố định `occurred_at` (`Timestamp.FromDateTime(...)`) và toàn bộ `Dictionary<string, object>` ngay khi phát sinh sự kiện (không dùng `ServerTimestamp` và không thay đổi giá trị khi retry). **Bỏ `SetOptions.MergeAll`** tại `eventDocument.SetAsync(...)` — dùng ghi toàn bộ document `eventDocument.SetAsync(eventMap)` phối hợp với Firestore Rule `allow update: if request.resource.data == resource.data` (Task 0.2):
        - Gửi lại cùng `event_id` và **cùng nội dung** → thành công như idempotent no-op (0 lượt đọc phụ).
        - Gửi lại cùng `event_id` nhưng **khác nội dung** → bị Firestore từ chối ngay (`PERMISSION_DENIED`), bản gốc nguyên vẹn; sink ghi nhận lỗi xung đột bất biến và không lặp retry vô hạn làm nghẽn các sự kiện hợp lệ khác trong hàng đợi.
      - Cập nhật `sessions/{session_id}` trong transaction:
        - **Bỏ** `session_id`, `completion_status`, `score`, `node_logs`, `quest_logs`, `v2_node_logs_by_id`, `v2_quest_logs_by_id`, `v2_graph_id`, `v2_run_id`, `v2_launch_token`, `v2_lesson_voice_revision`, `v2_child_phrase_revision`.
        - **Ghi** `child_profile_id`, `hosted_by`, `device_id`, `lesson_id`, `lesson_name`, `lesson_version`, `level_name`, `level_index`, `type`, `runtime: "lesson_graph"`, `graph_id`, `run_id`, `start_time` (`Timestamp` — chỉ ghi khi chưa có hoặc thay thế mốc tạm của Web nếu phiên chưa có xác nhận kính; bảo toàn khi retry).
        - **Quản lý `execution`:** đọc `existing["execution"]` map; chỉ kiểm tra `IsTerminalExecutionStatus(existingExecutionStatus)` (`completed` | `cancelled` | `failed`) — **không** kiểm tra `review.status`! Nếu chưa terminal:
          - Trạng thái trung gian: cập nhật `execution: { status: "running" | "paused" }`.
          - Sự kiện terminal (`LESSON_COMPLETED` / `LESSON_CANCELLED` / `LESSON_FAILED`): cập nhật `execution: { status, stop_reason? }`, `finish_time` (`Timestamp`), `duration` (`terminal.run_elapsed_seconds`).
        - **Tuyệt đối không chạm** `review`, `finalized_at`, `updatedAt`, `behavior_logs`, `auto_alerts`, `recording`.
      - Giữ nguyên hoàn toàn `WriteStateAsync` và `ToRtdbState` (RTDB `live_sessions/{id}/lesson_graph`).
  - Editor Tests cần cập nhật đồng bộ:
    - `FirebaseLessonTelemetrySinkV2Tests.cs`
    - `LessonTelemetryAdapterV2Tests.cs`
    - `LessonTelemetryReducerV2Tests.cs`
    - `LessonTelemetrySerializationV2Tests.cs`
    - `LessonTelemetryWriterV2Tests.cs`
- **Ảnh hưởng tới các thành phần khác:** Rủi ro **CRITICAL** trên pipeline Lesson Graph Unity. Không ảnh hưởng `LessonGraphRunner` state machine, LiveKit commands hay RTDB `lesson_graph`.
- **Tiêu chí nghiệm thu:**
  - Document `sessions/{id}` của bài Graph **không có** `node_logs`, `quest_logs`, `v2_*`, `completion_status`, `score`, `session_id`.
  - `sessions/{id}/runtime/lesson_snapshot` tồn tại sau batch đầu và không bị thay đổi khi gửi lại; trên `Bathroom-V2-LessonGraph_Schema2`, **cả 6 nhiệm vụ rửa tay** (`turn-on-water`, `wet-hands` trên `wash-wet-hands-loop`, `dispense-soap`, `rub-hands`, `turn-off-water`, `dry-hands`) đều ánh xạ đúng `task_id` & `name`, giữ nguyên `binding_ids[]` có `.touch`/`.hold`, và `wash-wet-hands` không có `task_id` (tổng = 6, không đếm trùng Loop).
  - Trên `HelloFriend-LessonGraph` (4 nhiệm vụ mỗi nhiệm vụ 2 binding voice + `.button`, `closing_parallel` không có `task_id`) và `LearnToAsk-LessonGraph` (`.hold` + voice/`.button`), ánh xạ `task_id` khớp 100%; trường hợp khớp mơ hồ (>1 nhiệm vụ) để trống `task_id`.
  - `sessions/{id}/lesson_events/*` có `source = "vr"`, `sequence` liên tục từ 1, `occurred_at` kiểu `Timestamp`, `payload.duration_seconds` và `payload.completion_channel` trên `NODE_COMPLETED`, `binding_id` thắng cuộc, có `LESSON_STARTED`, `CHECKPOINT_REACHED`, và 2 lần `LESSON_PAUSED` sinh 2 `event_id` khác nhau.
  - Cùng `event_id` + cùng nội dung → bỏ qua (idempotent); cùng `event_id` + khác nội dung → bị từ chối ngay lúc ghi (trong `MergeInto` và Firestore), không ghi đè bản gốc.
  - Khi Web đã chốt sớm (`review.status = "success"`, `execution.status = "unknown"`), Unity vẫn ghi đủ `execution.status = "cancelled"`, `finish_time`, `duration` (cùng `type`/`runtime` nếu Web chưa có) mà giữ nguyên `review` và `behavior_logs`.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Chạy bộ lọc Unity EditMode Tests: `FirebaseLessonTelemetrySinkV2Tests`, `LessonTelemetryAdapterV2Tests`, `LessonTelemetryReducerV2Tests`, `LessonTelemetrySerializationV2Tests`, `LessonTelemetryWriterV2Tests`, `LessonGraphSensorLifecycleV2Tests` (bổ sung test case cho 6 nhiệm vụ `Bathroom-V2-LessonGraph_Schema2`, `HelloFriend-LessonGraph`, `LearnToAsk-LessonGraph`, case mơ hồ, và case trùng/xung đột `event_id`).
  - Test thủ công 1 phiên `Bathroom` (rửa tay — kiểm tra đủ 6 nhiệm vụ & `wash-wet-hands-loop`) và 1 phiên `HelloFriend` V2 (kiểm tra 2 binding voice + button và `CHECKPOINT_REACHED`).

---

#### Task 2.3 — Tái cấu trúc `FirebaseManager` & `TimeManager` cho 3 Runtime còn lại (Quiz, Khám phá, Thực hành cũ)

- **Phụ thuộc:** Task 0.2, Task 2.1.
- **Mục tiêu:** Nâng cấp `FirebaseManager.cs` và `TimeManager.cs` từ bộ gom `quest_logs[]` sang bộ gom RAM gồm `{ sessionMetadata, lessonSnapshot, bufferedLessonEvents[] }`, ghi một đợt an toàn (WriteBatch / Transaction) khi kết thúc bài hoặc khi Web ngắt sớm (`SaveInterruptedByWeb`), tuân thủ chặt chẽ phân tách `execution` / `review` và kiểu `Timestamp`.
- **File và symbol liên quan:**
  - `Assets/Project/Scripts/Cloud/FirebaseManager.cs`: nâng cấp `BeginSession` thành **idempotent theo `session_id`** (bổ sung `EnsureSessionStarted(...)`): nếu `_currentSession` đã khởi tạo cho đúng `session_id` đó, **tuyệt đối không reset** `lessonSnapshot`, `bufferedLessonEvents`, `_sequence` hay `start_time` (chỉ bổ sung metadata còn trống nếu cần); chỉ khởi tạo bộ đệm mới khi `_currentSession == null` hoặc đổi sang `session_id` khác. Thêm `SetLessonSnapshot(Dictionary<string, object> snapshot)` (create-once trong RAM, gọi lại cùng phiên không ghi đè), `RecordEvent(...)` (tự cấp `sequence` tăng dần từ 1, `event_id` duy nhất, `occurred_at = Timestamp.GetCurrentTimestamp()`, `elapsed_ms`, kèm kiểm tra xung đột `event_id`: trùng ID + trùng nội dung → bỏ qua, trùng ID + khác nội dung → từ chối & log lỗi không ghi đè). Cập nhật `SaveSession`, `SaveInterruptedSession` bỏ ghi `quest_logs[]`, `node_logs[]`, `completion_status`, `score`, `total_quests`, `session_id`, `video_url`.
  - `Assets/Project/Scripts/Cloud/Models/SessionData.cs`: cập nhật hoặc chuyển sang `Dictionary<string, object>` có kiểm soát trong `FirebaseManager` (đánh dấu các trường cũ `quest_logs`/`node_logs`/`completion_status`/`score`/`total_quests` để dọn ở Task 6.2).
  - `Assets/Project/Scripts/Core/Manager/TimeManager.cs`:
    - **Chống race condition pha `Start()` (xem C16):** bổ sung `public bool EnsureSessionInitialized()` dùng cờ `_sessionInitialized` theo scene:
      - Chạy trong `TimeManager.Start()` **và** được gọi đầu tiên ở mọi điểm ghi trước khi chạm `FirebaseManager` (`StartLessonTime()`, `SetLessonSnapshot(...)`, `RecordLessonEvent(...)`, `LogQuestStarted(...)`, `LogQuestComplete(...)`).
      - Vì mọi lệnh gọi đều diễn ra trong/sau pha `Start()` (khi toàn bộ `Awake()` và `OnEnable()` — gồm `LessonGraphSceneDefinitionV2.OnEnable()` — đã chạy xong), `_v2SceneOwnsSessionPersistence = LessonGraphSceneDefinitionV2.IsV2PersistenceOwned` luôn chính xác tuyệt đối.
      - Lần gọi đầu tiên trong scene khởi tạo `_activeSessionId`, `_startTimeUtc`, `_sessionClock` (đồng hồ liên tục cho `elapsed_ms`) và gọi `FirebaseManager.Instance?.EnsureSessionStarted(...)` (nếu `!_v2SceneOwnsSessionPersistence`). Mọi lần gọi `EnsureSessionInitialized()` tiếp theo trong cùng scene (ví dụ `TimeManager.Start()` chạy sau `QuizController.Start()` hoặc `AnimalLessonManager.Start()`) trở thành **no-op**, không reset snapshot, không xóa `LESSON_STARTED` và không reset `_sessionClock`!
    - Giữ `_timer` (`Stopwatch` dừng khi pause) cho `duration` đúng theo Mục 2.
    - `StartLessonTime()`: gọi `EnsureSessionInitialized()`, khởi động `_timer` và phát `LESSON_STARTED` (đảm bảo chỉ phát 1 lần trong phiên).
    - `PauseLessonTimer()` / `ResumeLessonTimer()`: phát `LESSON_PAUSED` / `LESSON_RESUMED` (khi `!_v2SceneOwnsSessionPersistence` và trạng thái thực sự đổi).
    - `SaveLessonTimeData()` (giữ overload không tham số cho Inspector!) và `SaveLessonTimeData(string completionStatus = "success", int score = 0)`: map `"success"` → `execution.status = "completed"` + sự kiện `LESSON_COMPLETED`; `"failed"` → `"failed"` + `LESSON_FAILED`; khác → `"cancelled"` + `LESSON_CANCELLED`. **Không ghi `score` vào document cha.**
    - `SaveInterruptedByWeb()`: gọi `EnsureSessionInitialized()` nếu chưa khởi tạo, ghi `execution.status = "cancelled"`, `execution.stop_reason = "ended_by_web"` (chỉ khi xác nhận từ `PairingManager` khi Web xóa `current_session_id`), phát `LESSON_CANCELLED`, flush toàn bộ `lesson_snapshot` + `bufferedLessonEvents[]` trong RAM vào Firestore bằng transaction bảo vệ `review`/`behavior_logs`/`auto_alerts`/`recording`.
    - Thêm API gọn cho controllers: `SetLessonSnapshot(...)`, `RecordLessonEvent(...)`, `LogQuestStarted(...)`, và cập nhật `LogQuestComplete(...)` (cho Legacy HelloFriend) sang phát `QUEST_COMPLETED` thay vì `AccumulateQuestLog`.
- **Hiện trạng và thay đổi cụ thể:**
  - `FirebaseManager.SaveSession` hiện dùng `docRef.SetAsync(session, SetOptions.MergeAll)` ghi đè `completion_status` và `score` của Web. Phải chuyển sang `RunTransactionAsync` (giống `SaveInterruptedSession` nhưng kiểm tra `execution.status` thay vì `expert_reviewed_at`/`evaluation`) + tạo `runtime/lesson_snapshot` bất biến (chỉ ghi khi chưa tồn tại) và ghi các document trong `lesson_events/{event_id}` bằng full-document `Set` (**không** dùng `SetOptions.MergeAll`, chia lô `WriteBatch` ≤ 450 lệnh/batch nếu nhiều sự kiện để không chạm giới hạn 500, phối hợp Rules Task 0.2 từ chối ngay khi cùng `event_id` khác nội dung).
  - Bảo vệ đồng thời hai trường hợp khởi tạo: (1) `QuizController.Start()` / `AnimalLessonManager.Start()` chạy trước `TimeManager.Start()` — `EnsureSessionInitialized()` + `EnsureSessionStarted()` đảm bảo `lesson_snapshot` và `LESSON_STARTED` (sequence 1) không bao giờ bị rớt hoặc bị `TimeManager.Start()` xóa; (2) `FirebaseManager._isReady` chưa kịp sẵn sàng lúc vào scene — vẫn gom `lessonSnapshot` và `bufferedLessonEvents` vào RAM (cấp `sequence`, `event_id`, `occurred_at` ngay lúc xảy ra) và chỉ cần `_isReady` lúc flush cuối bài.
  - Chuẩn hóa `start_time` và `finish_time` sang `Timestamp.FromDateTime(utcDateTime)` thay vì `DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")`.
- **Ảnh hưởng tới các thành phần khác:** Ảnh hưởng trực tiếp `QuizController`, `AnimalLessonManager`, `QuestController`, `PairingManager` (`SaveInterruptedByWeb`), `RemoteCommandListener` (`PauseLessonTimer`/`ResumeLessonTimer`). Không ảnh hưởng Lesson Graph vì `EnsureSessionInitialized()` kiểm tra `LessonGraphSceneDefinitionV2.IsV2PersistenceOwned` sau `OnEnable()`.
- **Tiêu chí nghiệm thu:**
  - `sessions/{id}` của Quiz/Exploration/Legacy có `runtime` đúng (`"quiz"` / `"exploration"` / `"legacy_hello_friend"`), `start_time` và `finish_time` là Firestore `Timestamp`, `execution: { status, stop_reason? }`, không có `quest_logs`, `node_logs`, `score`, `completion_status`, `total_quests`, `session_id`.
  - Dù `QuizController.Start()` / `AnimalLessonManager.Start()` chạy **trước** hay **sau** `TimeManager.Start()`, `runtime/lesson_snapshot` và sự kiện đầu tiên `LESSON_STARTED` (`sequence = 1`) đều được giữ nguyên vẹn và flush đầy đủ; gọi lại `BeginSession`/`EnsureSessionStarted` cùng `session_id` không reset bộ đệm.
  - Ghi lại sự kiện cùng `event_id` + cùng nội dung được bỏ qua; cùng `event_id` + khác nội dung bị từ chối ngay lúc ghi, không ghi đè bản gốc.
  - Khi Web chốt trước rồi ngắt sớm (`SaveInterruptedByWeb`), `review` và `behavior_logs` của Web còn nguyên 100%, đồng thời `runtime/lesson_snapshot`, `lesson_events/*`, `execution.status = "cancelled"`, `finish_time`, `duration` (và `type`/`runtime` nếu Web để trống) của kính vẫn được bổ sung đầy đủ.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Viết EditMode unit test cho: (a) hàm dựng patch transaction (`BuildLegacySessionPatch` tách thành static pure helper giống `FirebaseLessonTelemetrySinkV2.BuildSessionPatch`) test đủ 2 thứ tự ghi và retry; (b) thứ tự khởi tạo ngược (`SetLessonSnapshot` + `StartLessonTime` trước `TimeManager.Start()` / gọi lại `BeginSession` cùng `session_id`) xác nhận không mất snapshot và `LESSON_STARTED`; (c) xung đột `event_id` bị chặn ngay không ghi đè.
  - Kiểm tra trong Unity Editor với scene Quiz, Exploration, HelloFriend cũ.

---

#### Task 2.4 — Tích hợp chụp Snapshot và phát Sự kiện vào Quiz, Khám phá và Thực hành cũ

- **Phụ thuộc:** Task 2.3.
- **Mục tiêu:** Bổ sung đúng các điểm gọi chụp `runtime/lesson_snapshot` và phát sự kiện đặc thù vào 3 controller gameplay hiện có mà **không thay đổi logic gameplay hay UI**.
- **File và symbol liên quan:**
  - **Quiz:**
    - `Assets/Project/Scripts/Gameplay/Quizzes/Models/QuestionCollection.cs`: thêm `public IReadOnlyList<QuizQuestionData> Questions => _questions;`.
    - `Assets/Project/Scripts/Gameplay/Quizzes/UI/QuizUIController.cs`: thêm `public int VisibleAnswerButtonCount => answerButtons != null ? answerButtons.Length : 0;`.
    - `Assets/Project/Scripts/Gameplay/Quizzes/Controllers/QuizController.cs`:
      - Tại `Start()` (sau `questionCollection.LoadFromConfig(quizConfig)`, trước `PlayIntroAndStartQuiz`): gọi qua `TimeManager.Instance.SetLessonSnapshot(...)` (tự động gọi `EnsureSessionInitialized()` trước khi ghi vào `FirebaseManager` để tránh race với `TimeManager.Start()`) để chụp `runtime/lesson_snapshot` (`planned_items[]` gồm `activity_id = i.ToString()`, `kind = "quiz_question"`, `index = i`, `question`, `answers` cắt đúng `Math.Min(q.answers.Length, uiController.VisibleAnswerButtonCount)`; nhóm `quiz: { intro_delay_s, sound_gap_s, end_delay_s }`), sau đó gọi `TimeManager.Instance.StartLessonTime()` (phát `LESSON_STARTED`). Bỏ lời gọi `FirebaseManager.Instance.SetTotalQuests(...)`.
      - Tại `PresentQuestion()` (ngay sau `uiController.SetupUIForQuestion(_currentQuestion)` và `TimeManager.Instance.MarkQuestStart()`): tạo mới `_currentActivationId` và `_currentAttemptId`, phát `ATTEMPT_STARTED` với `activity_id = _currentQuestionIndex.ToString()`.
      - Tại `SubmitAnswer(int answerIndex, bool skipped)`:
        - **Nếu `!skipped`:** phát `RESPONSE_OBSERVED` với `payload: { response: { selected_index: answerIndex } }`, rồi phát `ATTEMPT_ENDED` với `status = isCorrect ? "correct" : "incorrect"`, `payload: { outcome: isCorrect ? "correct" : "incorrect", response: { selected_index: answerIndex }, response_time_seconds: elapsedForQuestion, hints_visual: _currentQuestHintsVisual, hints_verbal: _currentQuestHintsVerbal, hints_physical: 0 }`.
        - **Nếu `skipped`:** **KHÔNG** phát `RESPONSE_OBSERVED`; chỉ phát `ATTEMPT_ENDED` với `status = "skipped"`, `payload: { outcome: "skipped", response: null, hints_visual: _currentQuestHintsVisual, hints_verbal: _currentQuestHintsVerbal, hints_physical: 0 }` (không ghi `response_time_seconds` vì thời gian chờ lệnh bỏ qua không phải độ trễ phản hồi của trẻ!).
        - Bỏ lời gọi `TimeManager.Instance.LogQuestComplete(...)` trong `QuizController` (đã thay bằng 2–3 sự kiện trên).
      - Lưu ý khi dừng sớm giữa câu hỏi: câu đã mở (`ATTEMPT_STARTED`) chưa nộp sẽ không có `ATTEMPT_ENDED` → Web dựng đúng trạng thái chưa có kết quả; các câu sau đó không có sự kiện → Web dựng đúng trạng thái chưa mở.
  - **Khám phá:**
    - `Assets/Project/Scripts/Gameplay/Exploration/AnimalLessonManager.cs`:
      - Tại `StartLesson()` (trước `StartCoroutine(IELesson())`): gọi `TimeManager.Instance.SetLessonSnapshot(...)` (tự động gọi `EnsureSessionInitialized()` trước khi ghi để tránh race với `TimeManager.Start()`) để chụp `runtime/lesson_snapshot` (`planned_items[]` từ `animals[]`: `activity_id = i.ToString()`, `kind = "exploration_step"`, `index = i`, `name = animals[i].name.ToString()`; nhóm `exploration: { camera_move_speed: Mathf.Max(0.05f, EffectiveCameraMoveSpeed), sound_to_description_gap_s: EffectiveSoundToDescriptionGap }`), rồi gọi `TimeManager.Instance.StartLessonTime()`.
      - Tại `IELesson()` (sau dòng 164 `yield return MoveCameraToAnimal(animal.cameraPos);`, ngay khi bắt đầu phát `descriptionSound` / bật `introUI`, **không** phát tại dòng 163 `SetExplorationAnimalTarget`): tạo `activation_id` mới và phát `STIMULUS_SHOWN` với `activity_id = i.ToString()`, `payload: { step_index: i, name: animal.name.ToString() }`.
      - Không mở attempt và không chấm đúng/sai.
  - **Thực hành cũ (`HelloFriend`):**
    - `Assets/Project/Scripts/Gameplay/Actions/Controllers/QuestController.cs`:
      - Tại `StartRunningQuest()` (trước `ActivateQuest()`): gọi `TimeManager.Instance?.SetLessonSnapshot(...)` (tự động gọi `EnsureSessionInitialized()`) để chụp `runtime/lesson_snapshot` từ `quests[]` (`activity_id = quest.Id > 0 ? quest.Id.ToString() : i.ToString()`, `kind = "quest"`, `index = i`, `name = quest.Name`, `task_id = activity_id`), rồi gọi `TimeManager.Instance?.StartLessonTime()`.
      - Tại `ActivateQuest()`: sinh `_currentActivationId`, gọi `TimeManager.Instance?.LogQuestStarted(curQuestId, activityId, _currentActivationId, quest.Name)` để phát `QUEST_STARTED`.
      - Tại `CompleteActiveQuest(string status = "success")`: truyền kèm `activityId` và `_currentActivationId` qua `ActiveQuestFinishedEventArgs` (hoặc giữ constructor cũ kèm tham số tùy chọn) để `TimeManager` phát `QUEST_COMPLETED` với `status` gốc (`"success"` / `"skipped"` / …), đổi `responseTimeFromHint == -1` thành bỏ field (không lưu `-1`), giữ `response_time_seconds`, `hints_visual`, `hints_verbal`, `hints_physical`.
- **Ảnh hưởng tới các thành phần khác:** Không đổi cơ chế di chuyển camera, âm thanh, chấm điểm hiển thị `quiz_score` trong VR UI hay RTDB telemetry của cả 3 loại bài.
- **Tiêu chí nghiệm thu:**
  - **Quiz:** 4 câu (1 đúng, 1 sai, 1 skip, 1 chưa mở do dừng sớm) sinh đúng: `LESSON_STARTED` + 3 `ATTEMPT_STARTED` + 2 `RESPONSE_OBSERVED` + 3 `ATTEMPT_ENDED` + `LESSON_CANCELLED`; câu skip có `response: null`, không có `RESPONSE_OBSERVED` và không bị lưu `selected_index = correctAnswer`.
  - **Khám phá:** Nếu dừng sớm khi camera đang di chuyển tới con vật thứ 2 (chưa phát mô tả/UI), chỉ có 1 `STIMULUS_SHOWN` cho con vật thứ 1.
  - **HelloFriend cũ:** Sinh đúng `QUEST_STARTED` → `QUEST_COMPLETED` theo từng quest, kể cả `status = "skipped"`, không tạo `node_id`/`node_type` giả.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Viết EditMode test cho logic tạo `planned_items[]` (cắt `answers[]` theo `VisibleAnswerButtonCount`, clamp `camera_move_speed`, bỏ sentinel `-1`).
  - Kiểm tra thủ công trong Unity Editor cho 3 scene mẫu (`Farm-Quiz`, `Farm`/`Grassland`, `HelloFriend` legacy) và đối chiếu document sinh ra trên Firestore Emulator/Dev.

---

### Phase 3: Chuẩn hóa Bộ ghi phía Web (Chốt phiên, Nhãn, Kỹ năng, Video)

#### Task 3.1 — Tái cấu trúc `finalizeSession`, phân tách gửi lại vs chủ động sửa đánh giá và sửa chốt sớm qua PIN

- **Phụ thuộc:** Task 0.1, Task 0.2.
- **Mục tiêu:** Chuyển hoàn toàn `finalizeSession` sang schema mới: tách `review` khỏi `execution`, dùng `Timestamp` cho `finalized_at`/`updatedAt`/`start_time` (tạm), chỉ tăng `sessionCount` khi đặt `finalized_at` lần đầu, **phân biệt rõ thao tác chốt/gửi lại với thao tác chủ động sửa đánh giá** (ngăn bản chốt cũ ghi đè điểm/nhận xét đã sửa đúng Mục 2), sửa lỗi chốt sớm qua PIN nhận nhầm Quiz/Exploration thành `practical`, ngừng điền ngược `lesson_version`/`start_time`/`finish_time`/`duration`, tách `alerts[].note` sang `behavior_logs[]` có `alert_id`, và làm mới cache `"sessions"`.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\lib\tts-session.ts`: `persistSnapshot` (dòng 108-132), `launchCompatibility` (dòng 136-157) và `prepareTtsSessionLaunch` (dòng 244-260) — lưu thống nhất `lesson_runtime`, `lesson_type` (`lesson.type`), `lesson_version`, `lesson_name`, `level_name`, `created_at` đã xác nhận tại lúc mở phiên vào `tts_cache_session_requests` cho **cả 4 runtime** (và giữ đồng bộ trên `runtime/tts_cache` cho `lesson_graph_v2`) để hỗ trợ trường hợp chốt sớm mà không phải đọc ngược `lessons/{id}` hiện tại hay đoán mặc định `runtime`.
  - `D:\Lab\VRA-web\src\actions\expert.ts`: `finalizeSession`, bổ sung `updateSessionReview` (hoặc tham số `mode: "finalize" | "edit"` + `expectedUpdatedAt` trên `finalizeSession`), `verifyEarlySessionOwnership`, `mapLessonRuntimeToSessionType`.
  - `D:\Lab\VRA-web\src\app\dashboard\expert\session\_components\SessionSummaryModal.tsx`: xem lại `SessionSummaryPayload` (hiện có 3 trường `status`, `score`, `evaluation`; giữ nguyên UI, hỗ trợ truyền thêm `notes?: string` nếu sau này cần).
  - `D:\Lab\VRA-web\src\app\dashboard\expert\session\[id]\page.tsx`: `handleFinalSave` (gọi `finalizeSession` với mặc định `mode: "finalize"`; không cần truyền `totalQuests` hay dựa vào `duration` để ghi đè kính; vẫn truyền `startedAt` Web quan sát được nếu có).
  - Test: `D:\Lab\VRA-web\src\actions\expert.test.ts`.
- **Hiện trạng và thay đổi cụ thể:**
  - Trong `finalizeSession` và luồng sửa đánh giá:
    1. **Phân tách rõ gửi lại bản chốt cũ (`mode = "finalize"`, mặc định) với chủ động sửa đánh giá (`mode = "edit"` / `updateSessionReview`):**
       - Kiểm tra phiên đã chốt bằng `Boolean(machineSession.finalized_at)`.
       - **Khi `mode === "finalize"` (chốt phiên từ phòng Live, bao gồm gửi lại / retry do mạng chậm):**
         - Nếu `!wasAlreadyFinalized`: ghi `review`, `finalized_at: Timestamp.fromDate(reviewedDate)`, `updatedAt: Timestamp.fromDate(reviewedDate)`, `auto_alerts`, `behavior_logs`, `recording`, và tăng `child_profiles.sessionCount` bằng `FieldValue.increment(1)`.
         - Nếu `wasAlreadyFinalized` (**đã có `finalized_at`**): **tuyệt đối không ghi đè `review`**, **không ghi đè `finalized_at`**, **không tăng `sessionCount`**, **không ghi đè `auto_alerts` hay phục hồi nhãn `behavior_logs` đã xóa mềm (`deleted: true`)**!
           - Nếu `review` gửi lại trùng khớp hoàn toàn với `machineSession.review` hiện tại → trả `{ success: true, sessionId, alreadyFinalized: true }` (idempotent no-op, không ghi gì thêm).
           - Nếu `review` gửi lại **khác** với `machineSession.review` đang lưu (ví dụ gửi bù bản chốt cũ sau khi chuyên gia đã sửa đánh giá) → **từ chối ghi đè**, trả `{ success: false, code: "SESSION_ALREADY_FINALIZED", error: "Phiên đã được chốt trước đó; vui lòng dùng thao tác chỉnh sửa đánh giá." }`.
       - **Khi chủ động sửa đánh giá sau phiên (`mode === "edit"` hoặc action `updateSessionReview(childId, sessionId, { expectedUpdatedAt, status, score, evaluation, notes? })`):**
         - Yêu cầu phiên đã có `finalized_at` và bắt buộc kiểm tra khóa lạc quan `expectedUpdatedAt` khớp với `machineSession.updatedAt` hiện tại (so sánh epoch mili giây) để tránh bản sửa cũ ghi đè bản mới hơn.
         - Nếu lệch `expectedUpdatedAt` → trả `{ success: false, code: "REVIEW_CONFLICT", error: "..." }`.
         - Nếu khớp → chỉ cập nhật `review` và `updatedAt: Timestamp.fromDate(reviewedDate)` (giữ nguyên 100% `finalized_at`, `child_profiles.sessionCount`, `execution`, `behavior_logs`, `auto_alerts`, `recording`).
    2. **Chỉ ghi trường thuộc quyền Web (khi chốt lần đầu `mode === "finalize"`):**
       - `review`: `{ status: data.status === "failed" ? "failed" : "success", score: data.score, evaluation: data.evaluation, ...(notes ? { notes } : {}) }`.
       - `finalized_at`, `updatedAt`: `admin.firestore.Timestamp.fromDate(reviewedDate)`.
       - `auto_alerts`: loại bỏ trường `note` trên từng phần tử alert trước khi lưu.
       - `behavior_logs`: nối thêm các nhãn được chuyển từ `data.alerts` có `note.trim().length > 0` với `{ label_code: "note", alert_id: alert.id, start_offset_sec: alert.time_offset, note: alert.note.trim(), source: "live", labeled_by_uid: session.uid, labeled_by_name: actorDisplayName, timestamp: reviewedAt }`. Nếu trên doc đã có `behavior_logs` hậu kỳ (từ màn quản trị/nhãn), merge theo `log_id` và bảo toàn trạng thái `deleted: true`.
       - `recording`: giữ nguyên kiểm định Storage hiện tại.
    3. **Trường hợp chốt sớm (`!sessionDoc.exists`) — sửa lỗi nhận nhầm `runtime`/`type` qua PIN:**
       - Tách xác minh quyền sở hữu với bước lấy metadata mở phiên trong `verifyEarlySessionOwnership`:
         - Khi **Tier 1 (RTDB `pairing_codes/{pin}`)** xác minh quyền sở hữu thành công (`status === "paired"`, khớp `current_session_id`, `current_child_id`, `host_id`), **không return sớm với chỉ `{ lessonId }`**! Tiếp tục đọc bổ sung từ **Tier 2 (`sessions/{sessionId}/runtime/tts_cache`)** và/hoặc **Tier 3 (`tts_cache_session_requests` khớp `session_id`, `child_id`, `host_id`)** để lấy `lessonRuntime`, `lessonType`, `lessonVersion`, `lessonName`, `levelName`, `startedAtIso` đã chụp tại lúc mở phiên.
         - Nếu Tier 1 không khớp (PIN đã xóa/ngắt), giữ fallback xác minh quyền sở hữu qua Tier 2 → Tier 3 như hiện tại.
       - **Bỏ hoàn toàn fallback mặc định `"practical"`:** sửa `mapLessonRuntimeToSessionType(runtime)` trả `undefined` khi `runtime` thiếu hoặc không thuộc `{ "quiz", "exploration", "lesson_graph_v2", "lesson_graph", "legacy_hello_friend" }`; tương tự `toFirestoreSessionRuntime(runtime)` trả `undefined` khi thiếu.
       - Ghi tối thiểu khi tạo doc chốt sớm: `child_profile_id`, `hosted_by`, `lesson_id`, `execution: { status: "unknown" }`, kèm `runtime` và `type` **chỉ khi xác nhận được từ thông tin mở phiên** (`runtime/tts_cache` hoặc `tts_cache_session_requests`); nếu thiếu thì **bỏ trống `runtime` (và `type` nếu chưa xác nhận)** để chờ kính VR gửi bổ sung!
       - `lesson_name` / `level_name` / `lesson_version`: chỉ lấy từ bản xác nhận lúc mở phiên (`runtime/tts_cache` hoặc `tts_cache_session_requests`), **tuyệt đối bỏ** đoạn đọc `lessons/{resolvedLessonId}` hiện tại để điền ngược `lesson_version` (`expert.ts:436-442, 577-590`)! Thiếu xác nhận thì để trống cho tới khi kính gửi bổ sung.
       - `start_time`: chỉ ghi `Timestamp.fromDate(...)` khi có `data.startedAt` hợp lệ hoặc `earlyProof.startedAtIso` hợp lệ. **Tuyệt đối bỏ** đoạn tính ngược `reviewedDate - duration` (`expert.ts:470-475`) — nếu chưa biết, để trống trường `start_time`!
       - **Tuyệt đối bỏ** việc ghi `finish_time`, `duration`, `total_quests`, `session_id`, `score` (root), `evaluation` (root), `completion_status` (root), `expert_reviewed_at`.
    4. **Trường hợp phiên đã tồn tại (`sessionDoc.exists`):**
       - Kiểm tra khớp `child_profile_id` và `hosted_by` (chỉ chấp nhận `hosted_by`).
       - Nếu doc chưa có `execution`, mới khởi tạo `execution: { status: "unknown" }`; nếu đã có `execution` của kính thì giữ nguyên.
    5. **Làm mới cache:** gọi thêm `revalidateTag("sessions", { expire: 0 })` cùng các `revalidatePath(...)` hiện có.
- **Ảnh hưởng tới các thành phần khác:** Ảnh hưởng trực tiếp `handleFinalSave` (`session/[id]/page.tsx`), `tts-session.ts`, `child_profiles.sessionCount`, lịch sử & báo cáo đọc `review`. GitNexus impact: `LOW` (1 caller trực tiếp).
- **Tiêu chí nghiệm thu:**
  - Chốt lần 1 (`mode = "finalize"`): đặt `finalized_at` (`Timestamp`), `review`, `updatedAt`, tăng `sessionCount` +1.
  - Gửi lại cùng bản chốt (`mode = "finalize"`, cùng nội dung `review`): idempotent no-op, giữ nguyên `finalized_at`, `review`, `behavior_logs` (không phục hồi nhãn `deleted: true`), **không** tăng `sessionCount`.
  - Gửi bù bản chốt cũ khác nội dung sau khi chuyên gia đã sửa đánh giá (`mode = "finalize"`): **bị từ chối (`SESSION_ALREADY_FINALIZED`)**, **không ghi đè** `review.score`/`review.evaluation`/`review.status`, không phục hồi nhãn đã xóa mềm, không tăng `sessionCount`.
  - Chủ động sửa đánh giá (`mode = "edit"` / `updateSessionReview`): thành công khi `expectedUpdatedAt` khớp `updatedAt` hiện tại (chỉ cập nhật `review` & `updatedAt`, giữ `finalized_at`, `sessionCount`, `behavior_logs`), và bị từ chối (`REVIEW_CONFLICT`) khi `expectedUpdatedAt` cũ/lệch.
  - Chốt sớm qua PIN (Tier 1) cho Quiz và Exploration lấy đúng `runtime: "quiz"` / `"exploration"` và `type: "quiz"` / `"theoretical"` từ thông tin mở phiên; nếu thông tin mở phiên thiếu `runtime`, **để trống** `runtime` & `type` chờ kính bổ sung (không gán nhầm `"practical"` / `"lesson_graph"`).
  - Chốt sớm trước kính không ghi `finish_time`, `duration`, `lesson_version` từ `lessons/{id}`, không suy ngược `start_time`; đặt `execution.status = "unknown"`.
  - `alerts` có `note` được tách sang `behavior_logs[]` với `alert_id === alert.id`.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Cập nhật & mở rộng `D:\Lab\VRA-web\src\actions\expert.test.ts` phủ đủ 7 ca trên (gồm chốt sớm qua PIN cho Quiz, Exploration, Graph và trường hợp thiếu launch record; retry trùng vs gửi bù bản cũ bị từ chối vs sửa chủ động khớp/lệch `expectedUpdatedAt`).
  - Cập nhật `D:\Lab\VRA-web\src\lib\tts-session.test.ts` xác nhận `tts_cache_session_requests` lưu đủ `lesson_runtime`, `lesson_type`, `lesson_version`, `lesson_name`, `level_name`.
  - Chạy `npm run test -- src/actions/expert.test.ts src/lib/tts-session.test.ts`.

---

#### Task 3.2 — Chuẩn hóa `behavior-logs`, `behavior-labels`, `skill-assessments` và `session-recordings`

- **Phụ thuộc:** Task 0.1, Task 3.1.
- **Mục tiêu:** Bảo toàn trường `alert_id` trên `behavior_logs[]`, sửa lỗi đọc `duration_seconds` thành `duration` khi kiểm tra biên nhãn, đồng bộ `updatedAt` + cache invalidation `"sessions"`, và đảm bảo API upload video tương thích trường hợp Web chốt sớm (khi `sessions/{id}` chưa tồn tại và `pin` đã có/không có).
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\lib\behavior-labels.ts`: `SanitizedBehaviorLogEntry`, `BehaviorLogMutationInput`, `validateBehaviorLogMutationInput`, `normalizeBehaviorLogEntry`, `normalizeLiveBehaviorLogs` — bổ sung và giữ nguyên `alert_id?: string | null` (kiểm tra string sạch, dài ≤ 120, không chứa `/`).
  - `D:\Lab\VRA-web\src\actions\behavior-logs.ts`:
    - Sửa dòng 158: đọc `sessionData.duration` thay vì `sessionData.duration_seconds`.
    - Giữ `prev.alert_id` khi `update` / `sync` / `soft_delete`.
    - Ghi `updatedAt: admin.firestore.Timestamp.now()` và gọi `revalidateTag("sessions", { expire: 0 })`.
  - `D:\Lab\VRA-web\src\actions\skill-assessments.ts`:
    - `upsertPostSessionSkillAssessment` (dòng 517-521): giữ `skill_assessment_count: verifiedSkills.items.length`, cập nhật `updatedAt: admin.firestore.Timestamp.now()`, gọi `revalidateTag("sessions", { expire: 0 })`.
  - `D:\Lab\VRA-web\src\app\api\session-recordings\upload-url\route.ts`: giữ xác minh quyền qua `hosted_by` (bỏ fallback `hostedBy` ở Phase 6) và fallback `runtime/tts_cache` / `tts_cache_session_requests` khi `sessions/{id}` chưa được kính tạo.
  - `D:\Lab\VRA-web\src\app\api\session-recordings\[sessionId]\route.ts`: cập nhật `updatedAt: admin.firestore.Timestamp.now()` và `revalidateTag("sessions", { expire: 0 })` khi xóa video.
- **Ảnh hưởng tới các thành phần khác:** `BehaviorTimelineStudio.tsx`, `SessionSkillAssessmentSection.tsx`, `SessionRecordingPlayer.tsx`, `research-export.ts`.
- **Tiêu chí nghiệm thu:**
  - Chỉnh sửa hoặc xóa mềm nhãn hành vi gắn `alert_id` không làm mất `alert_id`.
  - Khi phiên không có video nhưng có `duration = 120`, thêm nhãn tại giây 150 bị chặn hợp lệ (trước đây lỗi đọc `duration_seconds` làm `maxAllowedSec = 0` bỏ qua kiểm tra!).
  - Mọi cập nhật hậu kỳ làm mới cache `"sessions"`.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Chạy `npm run test -- src/actions/skill-assessments.test.ts src/lib/session-recording.test.ts` + bổ sung unit test cho `behavior-labels.ts` (`alert_id`) và `behavior-logs.ts` (`duration`).

---

### Phase 4: Chuẩn hóa Bộ đọc Web (Lịch sử, Báo cáo, Thống kê, AI & Chatbot)

#### Task 4.1 — Cập nhật Lịch sử & Chi tiết phiên (`history.ts`, `history-cache.ts` và các trang History)

- **Phụ thuộc:** Task 1.1, Task 1.2, Task 3.1.
- **Mục tiêu:** Loại bỏ hoàn toàn việc đọc `lessons/{lesson_id}` hiện hành để điền ngược nhiệm vụ; nạp `lesson_snapshot` + `lesson_events` qua helper dùng chung; xử lý hiển thị riêng các phiên chưa có `start_time` đúng Mục 2; và hiển thị rõ ràng trạng thái thực thi vs điểm đánh giá chuyên gia trên trang lịch sử Expert & Parent.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\actions\history.ts`: `getChildSessionHistory`, `getSessionDetail`, `getCachedChildSessions`.
  - `D:\Lab\VRA-web\src\lib\history-cache.ts`: `getCachedChildSessionsCache`, `getChildSessionCheckpointsCache`.
  - `D:\Lab\VRA-web\src\app\dashboard\expert\history\page.tsx`
  - `D:\Lab\VRA-web\src\app\dashboard\parent\history\page.tsx`
  - `D:\Lab\VRA-web\src\app\dashboard\parent\_components\RecentSessions.tsx`
  - Test: `D:\Lab\VRA-web\src\actions\history.test.ts`, `D:\Lab\VRA-web\src\app\dashboard\expert\history\page.test.tsx`.
- **Hiện trạng và thay đổi cụ thể:**
  - **`getChildSessionHistory` (`history.ts:51-194`):**
    - Bỏ hoàn toàn khối đọc `adminDb.collection("lessons").doc(lessonId)` (dòng 130-155) và không gắn `lesson_quests`/`total_quests` từ bài đang sửa!
    - Sau khi lấy tối đa 10 document `sessions` của trang hiện tại, gọi `hydrateSessionRecordsBatch` (Task 1.2) để đính kèm `lesson_snapshot` + `lesson_events` (chỉ cho 10 phiên của trang đó — kiểm soát chặt chi phí đọc!).
    - **Xử lý phiên thiếu `start_time` (Mục 2):** Truy vấn `.orderBy("start_time", "desc")` bỏ qua document không có `start_time`. Trả thêm `unscheduledSessions` (hoặc truy vấn riêng các phiên có `child_profile_id == childId` và `finalized_at != null` chưa có `start_time` ở trang 1) để UI hiển thị thành khu vực riêng *"Phiên chưa xác định giờ bắt đầu"*, không bị mất âm thầm!
    - Chuẩn hóa `start_time`, `finish_time`, `finalized_at`, `updatedAt` sang ISO string hoặc `""`/`null`; giữ `duration: number | null` (không ép về `0`).
  - **`getSessionDetail` (`history.ts:196-263`):**
    - Bỏ hoàn toàn khối đọc `lessons/{lesson_id}` (dòng 220-247).
    - Nạp `lesson_snapshot` + `lesson_events` qua `hydrateSessionRecord` (Task 1.2), trả đủ để các trang `reports`, `behavior`, `alerts` dựng cùng một kết quả.
  - **`history-cache.ts`:**
    - `getCachedChildSessionsCache`: nạp `sessions` (tối đa 50 gần nhất) kèm hydrate gọn (`lesson_snapshot` + `lesson_events` hoặc chỉ các trường cần thiết đã dựng sẵn `ReportingSession` rút gọn để nhẹ bộ nhớ cache RSC), gắn tag `["sessions"]` và tự động được làm mới bởi `revalidateTag("sessions", { expire: 0 })` ở Phase 3.
  - **Trang History (`expert/history/page.tsx`, `parent/history/page.tsx`, `RecentSessions.tsx`):**
    - Dùng `adaptSessionForReporting(session)` và `getReviewedTeacherScore(session)` mới:
      - Badge trạng thái hiển thị rõ theo `report.executionStatus` (và hiển thị nhãn đánh giá chuyên gia `review.status` nếu khác với `execution.status`, ví dụ kính dừng sớm `cancelled` nhưng chuyên gia chốt `success` — đúng ví dụ Mục 2!).
      - Với bài Khám phá: hiển thị số bước đã trình chiếu (`shownSteps / plannedSteps`) hoặc trạng thái buổi thay vì chấm điểm nhiệm vụ.
      - Với Quiz: hiển thị rõ đúng/tổng và độ chính xác (hoặc `—` nếu mẫu số 0).
      - Hiển thị mục riêng cho `unscheduledSessions` (nếu có) khi không có `start_time`.
- **Ảnh hưởng tới các thành phần khác:** Rủi ro **HIGH** (`getSessionDetail` có 4 caller trực tiếp; `getCachedChildSessions` dùng bởi `parent.ts` và `analytics.ts`).
- **Tiêu chí nghiệm thu:**
  - Sửa tiêu đề/số lượng quest trong `lessons/{lesson_id}` sau khi phiên kết thúc **không làm thay đổi** hiển thị phiên cũ trong Lịch sử và Chi tiết phiên.
  - Phiên chốt sớm thiếu `start_time` vẫn hiện ra ở nhóm riêng, không biến mất khỏi lịch sử.
  - Phiên chưa có `duration` hiển thị `"Chưa có"`, không hiển thị `"0 giây"`.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Cập nhật `src/actions/history.test.ts` và `src/app/dashboard/expert/history/page.test.tsx`.
  - Chạy `npm run test -- src/actions/history.test.ts src/app/dashboard/expert/history/page.test.tsx`.

---

#### Task 4.2 — Cập nhật Báo cáo chi tiết phiên & Timeline hành vi (`reports`, `behavior`, `alerts`)

- **Phụ thuộc:** Task 1.1, Task 4.1.
- **Mục tiêu:** Hiển thị tách bạch kết quả thực thi của kính và đánh giá chuyên gia trên báo cáo chi tiết Expert & Parent; thay thế cách chia đều thời lượng trên `behavior/page.tsx` bằng mốc thời gian thực từ `lesson_events`; hiển thị cảnh báo tạm thời khi dữ liệu phiên chưa đầy đủ (`isProvisional`).
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\app\dashboard\expert\reports\page.tsx`
  - `D:\Lab\VRA-web\src\app\dashboard\parent\reports\page.tsx`
  - `D:\Lab\VRA-web\src\app\dashboard\expert\reports\behavior\page.tsx`
  - `D:\Lab\VRA-web\src\app\dashboard\expert\reports\alerts\page.tsx`
  - Test: `D:\Lab\VRA-web\src\app\dashboard\expert\reports\ExpertReportsChartsUi.test.tsx`.
- **Hiện trạng và thay đổi cụ thể:**
  - **`expert/reports/page.tsx` và `parent/reports/page.tsx`:**
    - Đọc nhận xét chuyên gia từ `session.review?.evaluation` (thay vì `session.evaluation`).
    - Hiển thị tách biệt 2 trạng thái trên header/KPI: **Thực thi trên kính** (`execution.status`, ví dụ Hoàn thành / Dừng sớm / Lỗi / Chưa rõ) và **Đánh giá chuyên gia** (`review.status`, `review.score`, nhận xét).
    - Nếu `report.integrity.isProvisional` là `true` (thiếu snapshot, chưa có mốc kết thúc, có khoảng trống `sequence` hoặc xung đột), hiển thị banner nhỏ cảnh báo dữ liệu phiên đang là **kết quả tạm thời** (không chặn xem báo cáo).
    - Dùng tên bước từ `report.quests[i].name` (đã dựng từ `lesson_snapshot`), chỉ fallback sang `glossary.getQuestDisplayName` khi tên là mã kỹ thuật; **bỏ** đọc `session.lesson_quests`.
    - Với bài Khám phá: hiển thị số bước đã trình chiếu (`shownDistinctCount`) từ `report.explorationSteps`, không kết luận trẻ đã nhìn hay trả lời.
    - Với bài Thực hành Graph: nhãn chú thích ghi rõ **Thời gian thực hiện** và **Đã nhận lệnh gợi ý** (đúng Mục 4.2 & Mục 5).
  - **`expert/reports/behavior/page.tsx`:**
    - Xóa bỏ hoàn toàn đoạn `const segLen = durationSec / rawQuests.length` và khối fallback `lessonQuests` (dòng 68-109)!
    - Gọi `adaptSessionForReporting(session)` để lấy danh sách phân đoạn bước theo mốc thực (`startOffsetSec`, `endOffsetSec`) từ `report.nodeTurns` (Graph — lọc các bước nhiệm vụ hoặc hiện toàn bộ lượt có mốc thực), `report.quests` (Quiz / Legacy HelloFriend), hoặc `report.explorationSteps` (Khám phá). Các bước chưa có mốc thực bị bỏ qua khỏi thanh phân đoạn thay vì bịa khoảng chia đều.
    - Sửa `durationSec` sử dụng `report.durationSeconds` (`null` fallback sang `recording.duration_sec`, chỉ dùng 60 làm khung hiển thị tối thiểu của thanh trượt timeline nếu cả hai đều trống).
  - **`expert/reports/alerts/page.tsx`:**
    - Đọc ghi chú chuyên gia liên kết cảnh báo từ `session.behavior_logs` có `alert_id === alert.id` (chưa `deleted`) thay vì chỉ đọc `alert.note` cũ.
- **Ảnh hưởng tới các thành phần khác:** Không đổi cấu trúc props của Recharts components (`ExpertReactionSpeedChart`, `ExpertHintsBarChart`, `BehaviorTimelineStudio`), chỉ cấp dữ liệu chính xác hơn.
- **Tiêu chí nghiệm thu:**
  - `behavior/page.tsx` hiển thị phân đoạn nhiệm vụ đúng giây bắt đầu/kết thúc thực từ `lesson_events`.
  - Báo cáo hiển thị đồng thời `execution.status = "cancelled"` và `review.status = "success", score = 8` mà không ghi đè lẫn nhau.
  - Phiên có điểm `review.score = 0` hiển thị `"0/10"`, không hiển thị `"Chưa chấm"`.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Cập nhật `ExpertReportsChartsUi.test.tsx` kiểm tra trường hợp điểm 0, tách `execution`/`review`, `isProvisional`, Quiz có câu bỏ qua/chưa mở.
  - Chạy `npm run test -- src/app/dashboard/expert/reports/ExpertReportsChartsUi.test.tsx`.

---

#### Task 4.3 — Cập nhật Báo cáo trung tâm, Thống kê chuyên gia, Phụ huynh & `statsProcessor`

- **Phụ thuộc:** Task 0.2, Task 1.1, Task 1.2, Task 4.1.
- **Mục tiêu:** Sửa toàn bộ truy vấn thống kê dùng đúng `Timestamp` biên ngày Việt Nam, dùng đúng `hosted_by` và `execution.status`, tách rạch ròi điểm chuyên gia (`review.score`) khỏi điểm máy/độ chính xác Quiz, và cấp đủ dữ liệu đã dựng cho Radar/Trend/Center Reports.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\actions\reports.ts`: `buildVietnamSevenDayWindow`, `getCenterReportsData`.
  - `D:\Lab\VRA-web\src\actions\expert.ts`: `getExpertStats` (dòng 114-161).
  - `D:\Lab\VRA-web\src\actions\parent.ts`: `getChildStats`, `getChildDashboardAnalytics`, `getChildHeatmapData`.
  - `D:\Lab\VRA-web\src\actions\analytics.ts`: `getChildAlertStats`.
  - `D:\Lab\VRA-web\src\lib\analytics\statsProcessor.ts`: `calculateRadarData`, `calculateTrendData`.
  - `D:\Lab\VRA-web\src\actions\center.ts`: `getCenterSessions` (dòng 1029-1049 — sửa theo quyết định Mục 7).
  - Components: `ChildProgressChart.tsx`, `ChildIndependenceChart.tsx`, `ChildIntensityChart.tsx`.
  - Tests: `src/actions/reports.test.ts`, `src/actions/expert.test.ts`, `src/actions/parent.test.ts`, `src/lib/analytics/statsProcessor.test.ts`, `src/actions/center.test.ts`.
- **Hiện trạng và thay đổi cụ thể:**
  - **`reports.ts` (`getCenterReportsData`):**
    - Đổi `buildVietnamSevenDayWindow` trả `startTimestamp = admin.firestore.Timestamp.fromDate(new Date(`${days[0].key}T00:00:00.000+07:00`))` và `endExclusiveTimestamp = admin.firestore.Timestamp.fromDate(new Date(`${nextDayKey}T00:00:00.000+07:00`))` (nửa mở `[đầu ngày VN, trước đầu ngày kế tiếp)` đúng Mục 5).
    - Truy vấn `.where("child_profile_id", "in", chunk).where("start_time", ">=", startTimestamp).where("start_time", "<", endExclusiveTimestamp).orderBy("start_time", "desc")`.
    - Gọi `hydrateSessionRecordsBatch` nạp `lesson_snapshot` + `lesson_events` cho các phiên trong 7 ngày để `adaptSessionForReporting` tính đúng `completionPercent`, `durationSeconds`, và `independenceRate` (lưu ý chú thích ngữ nghĩa: ở Mục 1–5 chỉ biết nhiệm vụ hoàn thành không có lệnh gợi ý được chấp nhận, không khẳng định độc lập tuyệt đối).
    - `avgTeacherScore` dùng `averageKnownTeacherScorePercent(sessions)` đọc từ `review.score`.
  - **`expert.ts` (`getExpertStats`):**
    - Sửa truy vấn 2: `.where("hosted_by", "==", session.uid).count().get()`.
    - Sửa truy vấn 3 (active sessions): `.where("hosted_by", "==", session.uid).where("execution.status", "in", ["running", "paused"]).count().get()` (khớp index `(hosted_by, execution.status)` tạo ở Task 0.2).
  - **`statsProcessor.ts` & `parent.ts`:**
    - `calculateTrendData`: dòng 138 đang làm `const trendScore = teacherPercent ?? report.accuracyPercent;` — **bỏ fallback trộn `accuracyPercent` vào điểm chuyên gia** (theo Mục 5: *"Không dùng số câu đúng thay điểm chuyên gia"*); dùng riêng `teacherPercent` cho trục điểm đánh giá chuyên gia (hoặc chỉ tính trung bình trên phiên đã có `review.score`). Tương tự trong `parent.ts:132-133` (`avgScore`): dùng `averageKnownTeacherScorePercent(sessions)` (không rơi về `accuracyPercent` Quiz).
    - `parent.ts:130,135`: tổng thời lượng cộng trên các phiên có `report.durationSeconds !== null`, không dùng `s.duration || 0` khi thiếu.
    - `calculateRadarData`: dùng `report.quests` đã dựng từ `lesson_snapshot` + `lesson_events` (đã hydrate qua `getCachedChildSessionsCache`), giữ nguyên công thức radar hiện tại.
- **Ảnh hưởng tới các thành phần khác:** Rủi ro **CRITICAL** trên `statsProcessor` và `reports.ts`; các trang Dashboard Center, Expert, Parent đều nhận số liệu chuẩn hóa từ đây.
- **Tiêu chí nghiệm thu:**
  - Truy vấn biên 00:00:00+07:00 và 23:59:59.999+07:00 giờ Việt Nam phân đúng ngày trên `reports.ts` và `statsProcessor.ts`.
  - `getExpertStats` đếm đúng tổng phiên theo `hosted_by` và phiên đang chạy theo `execution.status`.
  - Phiên Quiz chưa chấm chuyên gia không bị lấy `accuracyPercent` làm điểm đánh giá chuyên gia trên biểu đồ tiến độ.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Cập nhật và chạy `npm run test -- src/actions/reports.test.ts src/actions/expert.test.ts src/actions/parent.test.ts src/lib/analytics/statsProcessor.test.ts`.

---

#### Task 4.4 — Cập nhật Gợi ý AI và Chatbot (`ai-recommendations.ts`, `ai-recent-sessions.ts`, `chatbot.ts`)

- **Phụ thuộc:** Task 1.1, Task 1.2, Task 3.1.
- **Mục tiêu:** Đưa đúng dữ liệu đã dựng (`lesson_snapshot` + `lesson_events` + `execution` + `review`) vào ngữ cảnh AI và Chatbot; không mặc định phiên thiếu log là trẻ không làm được nhiệm vụ; tự phát hiện thay đổi để làm mới cache AI khi có kết quả muộn từ kính hoặc chuyên gia sửa đánh giá.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\lib\ai-recent-sessions.ts`: cập nhật `sortSessionsByFinishTimeDesc` / `selectRecentSessions` thêm bộ chọn mốc thời gian fallback (`finish_time ?? start_time ?? finalized_at ?? updatedAt`) để phiên Web chốt sớm (chưa có `finish_time`) vẫn xếp đúng vị trí gần nhất; thêm helper tạo fingerprint `buildSessionCacheFingerprint(session)`.
  - `D:\Lab\VRA-web\src\actions\ai-recommendations.ts`:
    - `getLatestSessionIds` → bổ sung `getLatestSessionFingerprints` trả `{ ids, fingerprints }` (mỗi fingerprint gồm `id|updatedAtIso|finishTimeIso|executionStatus|reviewScore`).
    - `getCachedAIRecommendations`: so sánh cả `basedOnSessionIds` và `basedOnSessionFingerprints` (nếu cache cũ thiếu fingerprint thì đánh dấu `hasNewSessionData = true`) → phát hiện ngay khi kính gửi log muộn hoặc chuyên gia sửa `review`.
    - `generateAIRecommendations`: chọn 3 phiên gần nhất trước, sau đó mới gọi `hydrateSessionRecordsBatch` cho đúng 3 phiên đó (tiết kiệm tối đa Firestore read!). Xây payload gửi Gemini gồm `execution_status`, `review` (`status`, `score`, `evaluation`, `notes`), `telemetry_status` (`"complete" | "provisional" | "missing"`), `quests` đã dựng (chỉ khi có bằng chứng; khi `telemetry_status === "missing"`, không gửi mảng rỗng hàm ý làm 0/N mà ghi rõ chưa có dữ liệu nhật ký chi tiết!).
    - Bổ sung chỉ dẫn ngắn trong `systemInstruction`: không suy luận trẻ thất bại nếu phiên thiếu nhật ký nhiệm vụ (`telemetry_status !== "complete"`).
  - `D:\Lab\VRA-web\src\actions\chatbot.ts`:
    - Chọn 10 phiên gần nhất (fallback `finish_time ?? start_time ?? finalized_at`), hydrate 10 phiên đó qua `hydrateSessionRecordsBatch`.
    - Đọc `review.score`, `review.evaluation`, `execution.status`, `report.completionPercent`, `report.accuracyPercent`, `telemetry_status`.
    - Chuyển đổi `start_time` (`Timestamp`) sang chuỗi ngày/ISO Việt Nam sạch trước khi `JSON.stringify(childContext)`.
  - `D:\Lab\VRA-web\src\types\index.ts`: thêm `basedOnSessionFingerprints?: string[]` vào `AIRecommendationCache`.
  - Test: `D:\Lab\VRA-web\src\lib\ai-recent-sessions.test.ts`.
- **Ảnh hưởng tới các thành phần khác:** `SuggestionsClient.tsx`, `GenerateButton.tsx`, `VraChatbot.tsx` (GitNexus impact: `LOW`, giao diện giữ nguyên).
- **Tiêu chí nghiệm thu:**
  - Sửa `review.score` hoặc kính gửi `finish_time` muộn trên 1 trong 3 phiên gần nhất → `getCachedAIRecommendations` trả `hasNewSessionData: true`.
  - Phiên không có `lesson_events` gửi vào AI có `telemetry_status: "missing"` thay vì bị đánh giá làm sai nhiệm vụ.
  - Chatbot không còn serialize object `{ _seconds, _nanoseconds }` cho `date`.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Cập nhật `src/lib/ai-recent-sessions.test.ts` (test Timestamp, fallback khi thiếu `finish_time`, fingerprint đổi khi `updatedAt`/`review` đổi).
  - Chạy `npm run test -- src/lib/ai-recent-sessions.test.ts`.

---

### Phase 5: Chuẩn hóa Xuất dữ liệu nghiên cứu & Ẩn danh hóa

#### Task 5.1 — Nạp toàn phần không cắt cụt và không nuốt lỗi trong `/api/research-export`

- **Phụ thuộc:** Task 1.2, Task 3.1.
- **Mục tiêu:** Sửa triệt để hai lỗ hổng nghiêm trọng của API xuất nghiên cứu: (1) giới hạn 500 `lesson_events`, (2) nuốt lỗi đọc subcollection trả mảng rỗng; đồng thời đọc thêm `runtime/lesson_snapshot` và xác định ranh giới lọc theo `Timestamp` chuẩn.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\app\api\research-export\route.ts`:
    - Bỏ hằng `MAX_LESSON_EVENTS_PER_SESSION = 500` ở dòng 52.
    - Thay khối `sessionSubData` (dòng 725-751) bằng việc gọi `fetchSessionLessonSnapshot` + `fetchAllSessionLessonEvents` (từ Task 1.2) song song với đọc `runtime/tts_cache`.
    - **Xử lý lỗi fail-closed / báo thiếu minh bạch:** không dùng `.catch(() => null)` để biến lỗi đọc thành mảng rỗng. Nếu đọc `lesson_events` hoặc `lesson_snapshot` ném lỗi Firestore: trả HTTP `503` với mã lỗi `EXPORT_DATA_READ_FAILED` (hoặc ghi nhận rõ trong `manifest.read_errors` nếu người dùng chọn xuất kèm cảnh báo — mặc định ưu tiên fail-closed `503` để không xuất thiếu âm thầm, đồng thời báo trạng thái thiếu snapshot/sự kiện do chưa ghi vào cột `data_completeness` của từng phiên).
    - Bỏ đọc `lessons/{lessonId}` để chắp vá `lesson_quests` cho phiên; chỉ giữ đọc `lessons` cho phần `manifest.lesson_versions` metadata chung (skill_codes), tuyệt đối không ghi đè `lesson_version` hay danh sách nhiệm vụ của phiên cũ.
    - Bỏ lọc `d.hostedBy`, dùng `d.hosted_by` (giữ đọc `behavior_logs` để thu thập `knownExpertNames` cho PII scrubbing).
    - Xác minh `planDeterministicExportBatches` xử lý đúng `start_time` kiểu `Timestamp` và ranh giới ngày Việt Nam `[00:00:00+07:00, 00:00:00+07:00 ngày kế tiếp)`.
  - Test: `D:\Lab\VRA-web\src\app\api\research-export\route.test.ts`.
- **Ảnh hưởng tới các thành phần khác:** Trực tiếp cấp dữ liệu đầu vào cho `normalizeExportSessionBundle` (Task 5.2).
- **Tiêu chí nghiệm thu:**
  - Phiên có **503** `lesson_events` xuất đủ 503 sự kiện với 503 `event_id` duy nhất (đúng checklist Mục 7).
  - Khi mock Firestore ném lỗi ở `lesson_events` hoặc `runtime/lesson_snapshot`, API không trả mảng rỗng giả như đã đủ.
  - Phiên lúc `23:59:59+07:00` ngày D và `00:00:00+07:00` ngày D+1 được phân đúng biên ngày Việt Nam.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Cập nhật `src/app/api/research-export/route.test.ts` thêm test 503 events, lỗi đọc subcollection, biên 00:00 giờ Việt Nam.
  - Chạy `npm run test -- src/app/api/research-export/route.test.ts`.

---

#### Task 5.2 — Cập nhật bộ chuẩn hóa, ẩn danh allowlist, đóng gói & Từ điển dữ liệu Research Export

- **Phụ thuộc:** Task 1.1, Task 5.1.
- **Mục tiêu:** Dựng toàn bộ bảng xuất (`sessions`, `quest_logs`, `node_logs`, `lesson_events`, `behavior_logs`, `auto_alerts`, `session_metadata`) từ schema mới (giữ tên bảng cũ để script Python tiếp tục đọc), áp dụng ẩn danh allowlist chặt ở mọi tầng (gồm cả `payload` và `runtime/tts_cache`), và cập nhật từ điển dữ liệu cùng đơn vị đo.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\lib\research-export.ts`: `SessionExportSourceInput` (bổ sung `lessonSnapshot?: Record<string, unknown> | null`), `normalizeExportSessionBundle`, `buildResearchExportPayload`.
  - `D:\Lab\VRA-web\src\lib\research-export-dictionary.ts`: cập nhật các interface (`ExportSessionRow`, `ExportSessionMetadataRecord`, `ExportQuestLogRow`, `ExportNodeLogRow`, `ExportLessonEventRow`, `ExportBehaviorLogRow`) và `buildResearchDataDictionary`.
  - `D:\Lab\VRA-web\src\lib\research-export-format.ts`: cập nhật danh sách cột CSV tương ứng.
  - `D:\Lab\VRA-web\src\lib\research-export-client.ts`: đóng gói thêm `lesson_snapshot.json` trong thư mục từng phiên (hoặc trong `session_metadata.json` + JSONL `record_type: "lesson_snapshot"`), giữ nguyên các file quen thuộc (`sessions.csv`, `quest_logs.csv`, `node_logs.jsonl`, `lesson_events.jsonl`, `behavior_logs.csv`, `auto_alerts.csv`, `skill_assessments.csv`).
  - Tests: `src/lib/research-export.test.ts`, `src/lib/research-export-client.test.ts`.
- **Hiện trạng và thay đổi cụ thể:**
  - **Dựng lại bảng từ `lesson_snapshot` + `lesson_events`:**
    - `sessions.csv`: tách rõ cột `execution_status`, `execution_stop_reason`, `review_status`, `evaluation_score` (từ `review.score`), `runtime`, `graph_id`, `run_id`, `finalized_at`, `data_provisional` (giữ `completion_status` tương thích = `execution_status` hoặc cập nhật ghi chú rõ trong data dictionary). Không lấy `lesson_version` từ `lessonMeta` nếu phiên thiếu!
    - `quest_logs.csv`: dựng từ `report.quests` (Task 1.1), bổ sung cột khóa nối `activity_id`, `task_id`, `attempt_id` (Quiz), `selected_index`, `selected_answer`, `response_ms`, `completion_ms`, `received_hint_command` (bên cạnh `assisted` tương thích).
    - `node_logs.jsonl`: dựng từ `report.nodeTurns` (thay vì đọc `sessionData.node_logs` vốn đã bỏ!), bổ sung `activation_id`, `activity_id`, `task_id`, `winning_binding_id`, `entered_at`, `exited_at` (rỗng nếu chưa có sự kiện ra).
    - `lesson_events.jsonl`: xuất đủ khóa `event_id`, `event_type`, `session_id`, `source`, `sequence`, `occurred_at`, `elapsed_ms`, `activity_id`, `activation_id`, `attempt_id`, `run_id`, `graph_id`, `node_id`, `node_type`, `node_index`, `command_id`, `command`, `binding_id`, `status`, `reason`, `payload_json`.
    - `behavior_logs.csv`: bổ sung cột liên kết `alert_id`, `quest_index`, `quest_binding_id`, `quest_title`.
    - `auto_alerts.csv`: đảm bảo `alert_id = alert.id` (khi có) để khớp 1-1 với `behavior_logs.alert_id`.
    - `session_metadata.json`: thay `lesson_params_snapshot` cũ bằng `lesson_snapshot` đã lọc allowlist; đọc `evaluation` & `notes` từ `session.review`.
  - **Ẩn danh hóa chặt bằng Allowlist (Mục 5 — xử lý lỗ hổng `research-export.ts:886`):**
    - Thay toàn bộ bộ lọc regex blacklist cho `runtime/tts_cache` bằng **allowlist tường minh**: chỉ giữ `{ schema_version, lesson_id, lesson_version, lesson_runtime, created_at, config: pickSafeTtsConfig(...) }` — loại triệt để `pin`, `child_id`, `host_id`, `session_id` thô nếu không cần (hoặc chỉ giữ `session_id` làm khóa nối bảng), URL ký, token, đường dẫn nội bộ.
    - Viết hàm đệ quy `sanitizeAllowedPayload(eventType, payload, scrubOpts)` cho `lesson_events.payload` và `lesson_snapshot`: chỉ cho phép các khóa đã khai báo theo schema Mục 3 & 4; loại bỏ tuyệt đối mọi khóa chứa `pin`, `device_id`, `child_id`, `host_id`, `uid`, `token`, `launch_token`, `storage_path`, `signed_url`, `email`, `phone`, đồng thời scrub PII trên text tự do.
    - Xác minh `recording_meta` không xuất `storage_path` và `recorded_by` UID thật (chỉ xuất `mime_type`, `size_bytes`, `duration_sec`, `has_audio`, `audio_mode`, `recorded_at`, `status`).
  - **Cập nhật `buildResearchDataDictionary`:** mô tả đầy đủ các cột mới, đơn vị (`ms`, `seconds`, `score_0_10`, `percent_0_100`), khóa chính/khóa ngoại nối giữa 7 bảng (`session_id`, `activity_id`, `task_id`, `activation_id`, `attempt_id`, `alert_id`, `behavior_log_id`), và ý nghĩa phân tách `execution` vs `review`.
- **Ảnh hưởng tới các thành phần khác:** Giữ nguyên tên các file CSV/JSONL cũ trong gói ZIP để pipeline phân tích Python hiện có tiếp tục chạy, chỉ thêm cột phụ và `lesson_snapshot`.
- **Tiêu chí nghiệm thu:**
  - Test rò rỉ định danh (negative security test) xác nhận kết quả xuất (kể cả trong JSON lồng của `runtime_tts_cache`, `lesson_snapshot`, `lesson_events.payload_json`) **không chứa** bất kỳ giá trị nào của `pin`, `child_id` (raw doc ID), `host_id` (raw UID), `device_id`, `launch_token`, `storage_path`, signed URL hay tên thật trẻ/chuyên gia.
  - Khóa nối khớp 100% giữa `sessions`, `quest_logs`, `node_logs`, `lesson_events`, `behavior_logs`, `auto_alerts`, `skill_assessments`.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Cập nhật `src/lib/research-export.test.ts` và `src/lib/research-export-client.test.ts` với fixture có chứa `pin`, `child_id`, `host_id`, `device_id`, `launch_token` nằm sâu trong `tts_cache` và `payload`.
  - Chạy `npm run test -- src/lib/research-export.test.ts src/lib/research-export-client.test.ts src/app/api/research-export/route.test.ts`.

---

### Phase 6: Kiểm thử đối soát (Mục 7), Dọn đường ghi cũ & Runbook chuyển đổi (Mục 8)

#### Task 6.1 — Kiểm thử tổng thể theo Mục 7 & cập nhật NFR/Seed fixtures

- **Phụ thuộc:** Phase 2, Phase 3, Phase 4, Phase 5.
- **Mục tiêu:** Chạy và xác minh đầy đủ mọi tiêu chí kiểm tra của Mục 7 trên cả dữ liệu giả lập (Unit/Emulator) và đối chiếu liên hệ thống, đồng thời cập nhật kịch bản kiểm thử NFR (`nfr-data01`) và script seed dữ liệu thử nghiệm sang schema mới.
- **File và symbol liên quan:**
  - `D:\Lab\VRA-web\src\actions\nfr-data01.emulator.test.ts` và `D:\Lab\VRA-web\scripts\nfr-data01.mjs` (cập nhật kiểm tra `execution`, `review`, `lesson_snapshot`, `lesson_events` có `LESSON_STARTED` + `LESSON_COMPLETED`, `finalized_at`).
  - `D:\Lab\VRA-web\scripts\seed_test_sessions.ts` (cập nhật mẫu seed tạo `sessions/{id}` + `runtime/lesson_snapshot` + `lesson_events/*` thay vì `quest_logs[]`).
  - Bộ test tích hợp cho danh sách kiểm tra Mục 7:
    1. **Ca Khám phá:** 2 bước Mèo, Chó; 2 `STIMULUS_SHOWN` + `LESSON_COMPLETED` → 2 bước trình chiếu, 0 lần thử, không chấm đúng/sai.
    2. **Ca Quiz dừng sớm:** 4 câu (câu 1 đúng kèm `ATTEMPT_STARTED`→`RESPONSE_OBSERVED`→`ATTEMPT_ENDED`, câu 2 sai, câu 3 skip không có `RESPONSE_OBSERVED`, câu 4 chưa mở) → đúng 1, sai 1, bỏ qua 1, chưa mở 1, độ chính xác 50%; biến thể chỉ có skip → độ chính xác `null`.
    3. **Ca Thực hành tuyến tính & 6 nhiệm vụ Rửa tay (`WashingHand_2`):** (a) A xong, B bỏ qua có xác nhận, 1 node `Wait` ở giữa → 2 nhiệm vụ, hoàn thành 1/2, node `Wait` vẫn hiện trong `nodeTurns`; (b) đủ 6 nhiệm vụ của `Bathroom-V2-LessonGraph_Schema2` (`.touch`/`.hold` khớp `washing-hand.*`, bước 2 đi qua `wash-wet-hands-loop`) → đủ 6 nhiệm vụ, không đếm trùng Loop.
    4. **Ca Lặp & dừng trước nhánh:** A lặp 3 cơ hội riêng (2 sai, 1 đúng), dừng ở node chờ W, snapshot chỉ liệt kê A, B, C → A xong 1 lần, đếm 3 lần thử khi có đủ 3 cặp mở–đóng, tỷ lệ hoàn thành trả `null` khi chưa xác định mẫu số nhánh.
    5. **Ca Hai thứ tự ghi, Chốt sớm qua PIN & Idempotency/Chặn xung đột:** Web chốt trước kính (kể cả qua PIN với Quiz/Exploration không bị gán nhầm `practical`, và khi thiếu launch record thì để trống chờ kính) và Web chốt sau kính; gửi lại cùng log theo thứ tự ngược → điểm `review.score`, nhãn đã sửa/xóa mềm, `child_profiles.sessionCount`, số lượt và kết quả giữ nguyên; gửi bù bản chốt cũ sau khi đánh giá đã sửa bị từ chối (không ghi đè `review`); ghi sự kiện cùng `event_id` khác nội dung bị từ chối ngay lúc ghi; khi `sequence = 13` đến trước `12` → chưa kết luận chuỗi đã đủ (`isProvisional = true`).
    6. **Ca Xuất 503 sự kiện & Ẩn danh:** đủ 503 `event_id` duy nhất, kiểm tra biên `00:00` giờ Việt Nam, kiểm tra khóa nối giữa bảng và lọc sạch định danh ở mọi cấp lồng.
    7. **Ca Bất biến học liệu:** Sửa `lessons/{lesson_id}` (đổi tên/số quest/version) sau khi phiên kết thúc → màn hình lịch sử, báo cáo và gói xuất của phiên cũ không đổi.
    8. **Ca `HelloFriend` cũ (`Greet_1`):** nếu vẫn mở được, kiểm tra tạo đúng `runtime: "legacy_hello_friend"`, `lesson_snapshot`, `QUEST_STARTED`/`QUEST_COMPLETED` và dựng báo cáo khớp.
- **Ảnh hưởng tới các thành phần khác:** Đảm bảo không còn test/script nào trong repo lệ thuộc vào schema cũ.
- **Tiêu chí nghiệm thu:**
  - 100% Vitest (Web), 100% Pytest (Agent), 100% EditMode Tests (Unity — người dùng chạy theo bộ lọc bàn giao) đạt xanh.
  - Có bảng so sánh đối chiếu giữa bộ đọc cũ và mới trên tập mẫu, ghi rõ các chênh lệch có chủ đích (tách điểm máy/chuyên gia, thời lượng `null` thay vì `0`, nghĩa "đã nhận lệnh gợi ý").
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Web: `npm run test`, `npx tsc --noEmit`, `npm run lint`, và chạy Emulator test `nfr-data01.emulator.test.ts` nếu có Firestore Emulator cục bộ.
  - Agent: `pytest` trong `LiveKitAgent/`.
  - GitNexus: chạy `node .gitnexus/run.cjs detect-changes` trên cả `VR-Autism` và `VRA-web` xác nhận phạm vi thay đổi khớp dự kiến.

---

#### Task 6.2 — Gỡ bỏ hoàn toàn đường ghi cũ và mã tương thích thừa

- **Phụ thuộc:** Task 6.1 (chỉ thực hiện sau khi toàn bộ tiêu chí kiểm thử Mục 7 đạt).
- **Mục tiêu:** Loại bỏ mã chết của schema cũ để ngăn ghi nhầm `quest_logs[]`, `node_logs[]` hay map `v2_*_by_id` trở lại Firestore.
- **File và symbol liên quan:**
  - **Unity:**
    - Xóa hoặc ngừng tham chiếu `Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/QuestLogCompatibilityMapperV2.cs`.
    - Dọn các thuộc tính cũ đã bỏ khỏi `Assets/Project/Scripts/Cloud/Models/SessionData.cs`; gỡ `QuestLogData.cs` và `NodeLogData.cs` nếu không còn bất kỳ caller/test nào tham chiếu (kiểm tra bằng GitNexus `impact` trước khi xóa!).
  - **Web:**
    - Dọn nhánh đọc fallback cũ (`quest_logs[]`/`node_logs[]`/`completion_status`/`score` root/`evaluation` root/`hostedBy`) khỏi `session-reporting.ts`, `types/index.ts`, `research-export.ts`, `expert.ts`, `session-recordings/*` (chỉ sau khi xác nhận theo Mục 8 rằng hệ thống chuyển sạch sang phiên mới, không giữ dữ liệu phiên cũ).
  - **Agent:**
    - Xóa `validate_node_log_v2` và `NODE_LOG_TEXT_FIELDS` trong `LiveKitAgent/src/lesson_telemetry_contract_v2.py` nếu không còn test tham chiếu.
- **Ảnh hưởng tới các thành phần khác:** Cần chạy `gitnexus impact` trên từng symbol trước khi xóa và `gitnexus analyze` sau khi xóa file lớn để cập nhật chỉ mục đồ thị.
- **Tiêu chí nghiệm thu:**
  - Không còn bất kỳ đường ghi nào tạo `quest_logs`, `node_logs`, `v2_node_logs_by_id`, `v2_quest_logs_by_id`, `v2_launch_token`, `occurred_at_utc` trên Firestore.
  - Build/typecheck/test cả 3 hệ thống xanh sạch.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Quét chuỗi `quest_logs|node_logs|v2_node_logs_by_id|v2_quest_logs_by_id|occurred_at_utc` trong thư mục writer Unity & Web xác nhận không còn lệnh ghi (chỉ còn tên bảng/cột CSV xuất nghiên cứu).
  - Chạy lại toàn bộ test hồi quy + `git diff --check` + `gitnexus detect-changes`.

---

#### Task 6.3 — Lập Runbook vận hành chuyển đổi & xử lý dữ liệu cũ (Tham khảo Mục 8 — CHƯA THỰC THI XÓA)

- **Phụ thuộc:** Task 6.1, Task 6.2.
- **Mục tiêu:** Chuẩn bị quy trình vận hành an toàn, có kiểm đếm và đối soát cho thời điểm cutover sang schema mới (không chuyển đổi phiên cũ; bắt đầu lịch sử từ phiên mới theo Mục 8). **Tuyệt đối không thực thi xóa trong giai đoạn lập kế hoạch hay phát triển code.**
- **File và symbol liên quan:**
  - Tạo script dry-run kiểm đếm & runbook vận hành (khi bước vào giai đoạn triển khai, ví dụ `D:\Lab\VRA-web\scripts\cutover-sessions-schema.ts` với chế độ mặc định `--dry-run` bắt buộc và cờ xác nhận tường minh).
- **Hiện trạng và thay đổi cụ thể:**
  - Hiện tại hệ thống chưa có script kiểm đếm hay dọn dẹp đồng bộ nhiều tầng (Firestore doc cha + subcollections mồ côi + `tts_cache_session_requests` + `skill_assessments/post_*` + RTDB + Storage + cache AI).
  - Xây dựng script và runbook 4 bước chuẩn theo Mục 8 (CHỈ áp dụng cho nhóm phiên cũ; **GIỮ NGUYÊN** `users`/`system_admins`/`centers`/`center_managers`/`experts`/`parents`, `child_profiles`, `lessons`, `child_phrase_sets`, `skills`, `tts_configuration`, tài nguyên chung):
    1. **Kiểm tra tiền cutover:** Chạy thử bộ ghi Unity mới + bộ đọc Web mới trên môi trường staging/emulator; xác nhận Rules trên Firestore, RTDB, Storage; phát hành bản build VR mới và dừng hoàn toàn phiên bản VR cũ trước khi mở ghi mới.
    2. **Khóa tạo phiên & chốt danh sách (Inventory Freeze):** Khóa tạm API `/api/tts-cache/session/launch` và ngắt đồng bộ; chạy chế độ `--dry-run` thu thập danh sách hợp nhất mọi `session_id` từ: `sessions` (kể cả document cha đã bị thiếu nhưng còn subcollection `runtime`/`lesson_events` — dùng `listDocuments()` của Admin SDK!), `tts_cache_session_requests`, `skill_assessments` (`post_*`), RTDB `live_sessions/`, **`behavior_snapshots/`** (dữ liệu cảm biến từ `TelemetryUploader.cs:51` & `rtdb.ts:339`), `pairing_codes/` (và kiểm tra tồn đọng legacy `webrtc_signaling/` nếu có), cùng Firebase Storage prefix **`session-recordings/`** (theo `RECORDING_STORAGE_PREFIX` tại `src/lib/session-recording.ts:7`; giữ nguyên `lesson_image/`). Lưu biên bản danh sách ID ra file kiểm toán.
    3. **Xóa theo thứ tự từ lá lên gốc (chỉ khi người dùng phê duyệt lệnh chạy thực):** Firebase Storage (**`session-recordings/{centerId}/{childId}/{sessionId}.*`**) → RTDB **`behavior_snapshots/{sessionId}`**, `live_sessions/{sessionId}` (cùng `webrtc_signaling/{sessionId}` nếu tồn đọng) & reset tham chiếu `current_session_id` trên `pairing_codes/{pin}` → Firestore `skill_assessments/post_{sessionId}` → subcollections `sessions/{sessionId}/lesson_events/*` và `sessions/{sessionId}/runtime/*` → document cha `sessions/{sessionId}` → vô hiệu hóa/xóa `tts_cache_session_requests` cũ (ngăn `finalizeSession` chốt muộn tạo lại phiên cũ qua Tier 3 ở `expert.ts:303`).
    4. **Đối soát & mở lại hệ thống:** Đặt lại `child_profiles.sessionCount = 0` (và `centers.sessionCount` nếu có dùng), xóa/làm mới `ai_recommendations/*`, làm mới Next.js cache tag `"sessions"`, dọn nháp cục bộ (IndexedDB video trên trình duyệt, hàng đợi trên kính). Kiểm tra 2 bài test nghiệm thu sau cutover:
       - Thiết bị ngoại tuyến cố gửi lại `session_id` cũ (hoặc Web gửi chốt muộn request cũ) bị từ chối/không tạo lại phiên rác.
       - Mở và chốt phiên mới đầu tiên trên một trẻ xác nhận `child_profiles.sessionCount` tăng đúng từ `0` lên `1`, toàn bộ màn Live/History/Reports/AI/Export hoạt động trọn vẹn.
- **Ảnh hưởng tới các thành phần khác:** Ảnh hưởng toàn bộ dữ liệu phiên vận hành trên Firestore, RTDB, Storage và bộ đếm `child_profiles.sessionCount` khi chạy thực tế; không ảnh hưởng mã nguồn runtime nếu chỉ chạy `--dry-run`.
- **Tiêu chí nghiệm thu (ở bước lập kế hoạch/script):**
  - Chế độ `--dry-run` liệt kê chính xác 100% số lượng tài nguyên từng loại, phát hiện được cả phiên chỉ còn subcollection (`listDocuments()`), và không thực hiện bất kỳ thao tác ghi/xóa nào.
  - Không động chạm bất kỳ collection tài khoản, hồ sơ trẻ (ngoài reset `sessionCount`), học liệu hay danh mục kỹ năng.
- **Cách kiểm thử và kiểm tra hồi quy:**
  - Chạy thử toàn bộ 4 bước cutover trên **Firestore + RTDB Emulator cục bộ** chứa dữ liệu giả lập (gồm cả 1 phiên mồ côi chỉ có `runtime/tts_cache` không có doc cha, 1 `post_{sessionId}`, 1 request mở phiên cũ, 1 nhánh `behavior_snapshots/{sessionId}` và đường dẫn mock `session-recordings/...`) để xác minh sạch 100% trước khi dùng ở môi trường thật.

---

## 6. Các rủi ro quan trọng

1. **Tăng số lượt đọc Firestore (Read Amplification) khi bỏ `quest_logs[]`/`node_logs[]` trên document cha:**
   - Khi chuyển sang dựng từ `runtime/lesson_snapshot` + `lesson_events`, mỗi phiên cần ít nhất 2 lượt truy vấn subcollection (1 doc `lesson_snapshot` + N doc `lesson_events`). Nếu không giới hạn phạm vi nạp (ví dụ nạp hết lịch sử 100 phiên của trẻ hoặc toàn bộ trung tâm), chi phí đọc và độ trễ trang sẽ tăng vọt (nhắc lại sự cố `doc/investigation-firestore-read-spike-oct-2026.md`).
   - *Giảm thiểu:* Chỉ hydrate đúng tập phiên cần thiết (10 phiên/trang lịch sử, 7 ngày ở báo cáo trung tâm, 3 phiên ở AI, 10 phiên ở Chatbot, tối đa 5–30 phiên gần nhất cho Radar/Trend) và dùng cache `unstable_cache` kèm `revalidateTag("sessions", { expire: 0 })`.
2. **Thiếu `firestore.rules` trong repo dễ gây lỗi `PERMISSION_DENIED` khi chạy kính thật:**
   - Hiện Unity chưa từng ghi `sessions/{id}/runtime/lesson_snapshot` và Quiz/Exploration/Legacy chưa từng ghi `sessions/{id}/lesson_events/*`. Nếu Rules trên Firebase Console đang ràng buộc đường dẫn hẹp hoặc cấm tạo subcollection từ client, kính VR sẽ thất bại hàng loạt khi lưu phiên.
   - *Giảm thiểu:* Phải kiểm tra và cập nhật `firestore.rules` ngay ở Phase 0 trước khi chạy thử nghiệm Unity.
3. **Lệch kiểu `Timestamp` vs `string` trên trường `start_time` gây truy vấn trả 0 dòng hoặc ẩn phiên:**
   - Firestore không trộn so sánh `Timestamp` và `string` trong cùng một query phạm vi (`>=`, `<`). Đồng thời `.orderBy("start_time", "desc")` bỏ qua mọi document thiếu `start_time` (khi Web chốt sớm chưa quan sát được mốc bắt đầu).
   - *Giảm thiểu:* Đồng loạt chuyển bộ ghi sang `Timestamp` + thực hiện cutover sạch theo Mục 8 (không để dữ liệu cũ lẫn lộn chuỗi và Timestamp trong cùng collection); đồng thời tách riêng nhóm phiên thiếu `start_time` ở giao diện Lịch sử.
4. **Rủi ro mất dữ liệu trong RAM với Quiz, Khám phá và Thực hành cũ nếu kính tắt đột ngột:**
   - Theo Mục 4.1, đợt đầu vẫn giữ cách gom trong RAM và gửi cuối bài / khi bị ngắt cho 3 runtime này. Nếu app crash hoặc hết pin đột ngột trước `SaveSession`/`SaveInterruptedByWeb`, các sự kiện trong RAM vẫn có thể mất.
   - *Giảm thiểu:* Chấp nhận trong phạm vi Mục 1–5; giải quyết triệt để bằng hàng đợi bền cục bộ (FEAT-14) thuộc Mục 6.
5. **Xung đột phiên bản client VR cũ & mới trong giai đoạn chuyển đổi:**
   - Nếu một kính VR chưa cập nhật app mới vẫn gửi `quest_logs[]`, `completion_status`, `start_time` dạng chuỗi sau khi Web đã chuyển sang bộ đọc mới, dữ liệu sẽ không tương thích hoặc làm bẩn chỉ mục.
   - *Giảm thiểu:* Khóa tạo phiên khi cutover và bắt buộc cập nhật toàn bộ kính VR trước khi mở lại hệ thống (Task 6.3).
6. **Rủi ro ánh xạ `task_id` cho node `Loop` (`wash-wet-hands-loop`) và các Graph tương lai:**
   - Nếu graph mới thêm node `Quest` có `binding_id` chưa khai báo trong `lessons/{lesson_id}.quests[]`, việc suy `task_id` có thể không khớp duy nhất.
   - *Giảm thiểu:* Theo đúng Mục 3, khi không khớp duy nhất thì không tự đoán `task_id`; Web vẫn hiển thị lượt node và kết quả Quest quan sát được, để trống tỷ lệ theo nhiệm vụ thay vì đếm sai.
7. **Rủi ro thay đổi ngữ nghĩa hiển thị trên UI/Báo cáo khiến chuyên gia hiểu nhầm là lỗi:**
   - Trước đây điểm chuyên gia trên biểu đồ xu hướng rơi về `accuracyPercent` của Quiz, thời lượng thiếu hiện `0`, và câu `assisted` được gọi là "có hỗ trợ". Sau tái cấu trúc: tách điểm máy và điểm chuyên gia, thời lượng thiếu hiện `—` / `Chưa có`, hỗ trợ trên Graph mang nghĩa "đã nhận lệnh gợi ý".
   - *Giảm thiểu:* Lập biên bản so sánh rõ ràng ở Task 6.2 và đồng bộ chú thích ngắn gọn trên giao diện.

---

## 7. Những điểm cần người dùng quyết định

1. **Quản lý `firestore.rules` trong repository:**
   - Bạn muốn export bản `firestore.rules` hiện đang chạy trên Firebase Console về lưu trong `D:\Lab\VRA-web\firestore.rules` để quản lý phiên bản và chạy test trên Emulator ở Phase 0, hay bạn sẽ tự cập nhật trực tiếp trên Firebase Console theo danh sách quyền trong kế hoạch?
   - *Khuyến nghị:* Export về `D:\Lab\VRA-web\firestore.rules` và kiểm thử trên Firestore Emulator trước khi deploy.
2. **Cách hiển thị & truy vấn các phiên chốt sớm chưa có `start_time` trên trang Lịch sử:**
   - Khi Web chốt sớm mà không có mốc bắt đầu thực (không được suy ngược từ giờ đánh giá), Firestore `.orderBy("start_time", "desc")` sẽ không trả về document thiếu `start_time`.
   - Lựa chọn A *(Khuyến nghị — đúng Mục 2)*: Thêm một truy vấn phụ nhẹ cho trang 1 (hoặc query theo `child_profile_id` + `finalized_at desc` rồi lọc `!doc.start_time`, cần thêm 1 composite index `(child_profile_id ASC, finalized_at DESC)`) và hiển thị thành khối riêng *"Phiên chưa xác định giờ bắt đầu"* phía trên danh sách lịch sử.
   - Lựa chọn B: Chuyển toàn bộ phân trang Lịch sử sang sắp xếp theo trường thời điểm khác (ví dụ `updatedAt`) — nhưng điều này lệch với thiết kế sắp xếp theo `start_time`.
3. **Số phận của hàm `getCenterSessions` (`D:\Lab\VRA-web\src\actions\center.ts:1029`) và index chết `(centerId, startTime)`:**
   - Hiện hàm này truy vấn 2 trường không tồn tại (`centerId`, `startTime`) trên `sessions` và chỉ được gọi trong `center.test.ts` (không có trang UI nào gọi).
   - Lựa chọn A *(Khuyến nghị)*: Sửa `getCenterSessions` truy vấn qua danh sách `child_profiles` của trung tâm (giống `reports.ts`) dùng `start_time` `Timestamp`, và gỡ index chết `(centerId, startTime)` khỏi `firestore.indexes.json`.
   - Lựa chọn B: Đánh dấu deprecated / gỡ hẳn `getCenterSessions` nếu không còn nhu cầu sử dụng.
4. **Cơ chế xử lý lỗi đọc subcollection trong `/api/research-export`:**
   - Khi đọc `lesson_events` hoặc `runtime/lesson_snapshot` gặp lỗi Firestore (timeout/permission):
   - Lựa chọn A *(Khuyến nghị — an toàn dữ liệu nghiên cứu)*: Fail-closed trả HTTP `503` (`EXPORT_DATA_READ_FAILED`) để nhà nghiên cứu thử lại thay vì tải về gói dữ liệu thiếu.
   - Lựa chọn B: Vẫn trả HTTP `200` nhưng đánh dấu `subcollection_read_errors[]` trong `manifest.json` và gắn `events_read_status = "error"` trên dòng phiên tương ứng (tuyệt đối không đánh dấu như đã đủ).
5. **Trường `review.notes` trên giao diện `SessionSummaryModal.tsx`:**
   - Hiện biểu mẫu chốt phiên chỉ có 3 trường (`status`, `score`, `evaluation`). Trong đợt Mục 1–5, bạn có muốn giữ nguyên giao diện 3 trường này (chỉ hỗ trợ đọc/ghi `review.notes` trong schema nếu truyền vào), hay muốn thêm ô nhập "Ghi chú riêng" lên `SessionSummaryModal` ngay trong đợt này?
   - *Khuyến nghị:* Giữ nguyên UI 3 trường theo nguyên tắc giữ trải nghiệm hiện tại; schema hỗ trợ sẵn `review.notes` tùy chọn.
6. **Phạm vi xóa `skill_assessments` khi cutover (Mục 8):**
   - Khi thực hiện cutover ở Task 6.3, chỉ xóa các bản ghi `skill_assessments/post_{session_id}` gắn với phiên cũ và **giữ nguyên** các bản ghi `baseline` / `follow_up` (không gắn phiên), hay xóa toàn bộ `skill_assessments` để làm lại từ đầu?
   - *Khuyến nghị:* Chỉ xóa `post_{session_id}` theo đúng Mục 8 (*"xóa ... đánh giá `post_{session_id}`"*), giữ nguyên `baseline` và `follow_up`.

---

## 8. Những phần chủ động để lại cho Mục 6

Theo đúng phạm vi yêu cầu, các hạng mục sau **chủ động chưa triển khai** trong kế hoạch Mục 1–5, nhưng schema mới đã chừa sẵn cấu trúc (`lesson_snapshot`, `lesson_events` + `payload`, `attempt_id`, `activation_id`, `behavior_logs`) để bổ sung dần mà không phải đổi đường dẫn lưu:

1. **Node con, lặp chi tiết và đồ thị nhánh (Checklist Mục 1):**
   - Ghi `NODE_ENTERED`/`NODE_COMPLETED`/`NODE_CANCELLED` cho node con trong `StructuredFlowExecution.cs` với `parent_activation_id`.
   - Ghi `EDGE_TAKEN` tại `LessonGraphRunner.cs` (kể cả Loop và Parallel) kèm lượt nguồn/đích.
   - Bổ sung cấu trúc cạnh/điều kiện/nhánh vào `runtime/lesson_snapshot` để tính tỷ lệ hoàn thành trên bài rẽ nhánh (tách nhiệm vụ ngoài nhánh vs chưa tới do dừng sớm).
2. **Chi tiết phản hồi & nhiều cơ hội trong Lesson Graph (Checklist Mục 3):**
   - Mở/đóng nhiều `attempt_id` cho các nguồn tương tác trong Graph (`HoldTouchQuestSourceV2`, `VoiceQuestSourceV2`, …).
   - Ghi sự kiện `INTERACTION` (thao tác, vật thể, thời lượng giữ), nối `utterance_id`, và tách lỗi nhận dạng/lỗi thiết bị khỏi câu trả lời sai.
3. **Chuỗi xác nhận thực phát gợi ý (Checklist Mục 3):**
   - Liên kết `HINT_REQUESTED` → `HINT_STARTED` → `HINT_ENDED` bằng `hint_id` lấy mốc thực từ UI/trình phát âm thanh (bao gồm âm thanh cache trên kính).
   - Tính `hints_delivered`, mức độ hỗ trợ (`assisted_count` theo gợi ý thực phát) và thang mức độ độc lập sau khi chuyên gia chốt quy ước.
4. **Theo dõi điều chỉnh tham số giữa phiên (Checklist Mục 3):**
   - Liên kết đề xuất, quyết định, giá trị áp dụng thực và kết quả sau điều chỉnh bằng `adjustment_id` (kể cả khi mở rộng gói LiveKit).
5. **Liên kết sâu nhãn hành vi & cảnh báo tới từng lượt/lần thử (Checklist Mục 4):**
   - Tự động điền `task_id`/`activation_id`/`attempt_id` trên màn trực tiếp (`session/[id]/page.tsx`) và màn hậu kỳ (`BehaviorTimelineStudio.tsx`).
   - Áp dụng nhãn `direct_help_given` để tính chỉ số trợ giúp trực tiếp.
6. **Tracking tần số cao 50 Hz, căn chỉnh phân đoạn video và đồng hồ hoạt động (Checklist Mục 2):**
   - Ghi mẫu thô trước khi xóa bộ đệm `SensorHarvester`, tải tệp `tracking_raw.jsonl.gz` lên Storage và gắn metadata `telemetry_file` trên phiên (theo `FEAT-14`).
   - Ghi `recording.segments[]` (`session_start_ms`, `session_end_ms`, `media_start_ms`) khi tạm dừng/tiếp tục ghi hình và tính `active_seconds` bằng cách trừ hợp các khoảng nghỉ đã xác nhận.
   - Phân tách nguyên nhân mất kết nối/tháo kính/mất tracking/lỗi ghi và biên bản hiệu năng kiểm thử trên kính thật.
7. **Gửi bù ngoại tuyến bền vững & Đối soát chất lượng đồng bộ (Checklist Mục 5–6 / FEAT-14):**
   - Hàng đợi ghi bền trên bộ nhớ cục bộ kính VR và bản nháp Web bền theo trẻ–phiên (khôi phục `event_id`, `sequence`, tệp sau khi tắt app).
   - Các trường đối soát chất lượng `sync_status`, `data_quality`, cơ chế chốt từng nguồn (`required_sources`, `SOURCE_SEALED`) và bài kiểm thử mất mẫu trong tệp tracking.
