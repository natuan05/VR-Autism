# Đề xuất schema Firestore cho phiên học VR

**Trạng thái** · Bản thiết kế đã rà soát theo mã hiện tại. Chưa triển khai. [Bản rút gọn](FIRESTORE_SESSIONS_PROPOSAL.md) · [Checklist](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md) · [Ví dụ kiểm tra](#vi-du).

<a id="pham-vi-gon"></a>

## 1. Quyết định triển khai

Một trẻ, một bài, một phiên. Đổi bài mở phiên mới. Giữ cách Unity chạy bài và chấm kết quả, Agent xử lý giọng nói, Web điều khiển và chuyên gia chốt phiên. Thay đổi chính nằm ở nơi ghi và cách Web đọc dữ liệu.

```text
sessions/{session_id}
│   child_profile_id, hosted_by, device_id
│   lesson_id, lesson_name, lesson_version, level_index, level_name, type, runtime
│   graph_id, run_id                         Chỉ khi chạy Lesson Graph
│   start_time, finish_time, duration
│   execution.status, execution.stop_reason  Kính
│   review.status, review.score, review.evaluation, review.notes
│   finalized_at, updatedAt                  Web
│   behavior_logs[], auto_alerts[], recording
├── runtime/lesson_snapshot                  Cấu hình đã áp dụng
├── runtime/tts_cache                        Giữ khi đang dùng
└── lesson_events/{event_id}                 Diễn biến và kết quả do kính ghi
```

| Dữ liệu hiện tại | Cách lưu mới | Web dùng để làm gì |
|---|---|---|
| `node_logs[]` và `v2_node_logs_by_id` | Bỏ cả hai. Ghi đủ thông tin vào sự kiện vào, ra hoặc hủy node. | Ghép theo `activation_id` để dựng từng lượt, kể cả lượt lặp. |
| `quest_logs[]` và `v2_quest_logs_by_id` | Bỏ cả hai. Giữ kết quả do bộ chạy quyết định trong sự kiện kết thúc tương ứng. | Dựng từng dòng câu hỏi hoặc nhiệm vụ theo cấu hình lúc học. |
| `lesson_events` | Giữ đường dẫn của Graph, dùng chung cho cả ba loại bài. | Hiển thị diễn biến, tính báo cáo và xuất chi tiết. |
| `completion_status`, `score`, `evaluation` | Tách `execution` và `review`. Số câu đúng lấy từ kết quả từng câu. | Hiển thị riêng kết quả máy và đánh giá chuyên gia. |

**Làm trong đợt đổi schema** · Ghi cấu hình tối thiểu, chuyển thông tin đang có sang sự kiện, thay bộ đọc và kiểm tra đầu ra. Web có thể dựng lại các bảng quen thuộc trong bộ nhớ. Không lưu lại các bảng đó, `summary` hay một collection cho mỗi lần thử.

**Bổ sung từng mục sau** · [Mục 6](#checklist) liệt kê dữ liệu cần thu thêm. Chỉ đưa một chỉ số mới vào báo cáo khi có đủ bằng chứng. Giữ nguyên LiveKit, RTDB, cách ghi video và luồng Agent trong đợt đầu.

### Hệ thống hiện đang làm gì?

| Luồng | Nguồn và thời điểm | Ý nghĩa cần giữ |
|---|---|---|
| Khám phá | [AnimalLessonManager](../../Assets/Project/Scripts/Gameplay/Exploration/AnimalLessonManager.cs#L160) lần lượt đổi mục tiêu, di chuyển camera, phát lời và bật UI nếu có. [TimeManager](../../Assets/Project/Scripts/Core/Manager/TimeManager.cs#L169) lưu cuối bài. | Hoàn thành chương trình trình chiếu. Chưa có bằng chứng trẻ đã xem hay trả lời. |
| Quiz | [QuizController](../../Assets/Project/Scripts/Gameplay/Quizzes/Controllers/QuizController.cs#L298) khóa câu ở lần xử lý đầu. [FirebaseManager](../../Assets/Project/Scripts/Cloud/FirebaseManager.cs#L101) giữ kết quả trong RAM rồi ghi cuối bài hoặc khi bị ngắt. | Kính biết lựa chọn, đúng, sai và bỏ qua. Điểm máy là số câu đúng. |
| Thực hành Graph | [Adapter](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryAdapterV2.cs#L108) quan sát vòng đời. [Reducer](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryReducerV2.cs#L20) dựng log. [Bộ ghi](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/FirebaseLessonTelemetrySinkV2.cs#L76) ghi sự kiện và cập nhật phiên theo lô. | Một lượt node có thể làm nhiệm vụ, chờ, nói hoặc điều phối. Kết thúc node và kết quả nhiệm vụ có ý nghĩa riêng. |
| Thực hành HelloFriend cũ | [Web](../../../VRA-web/src/lib/lesson-runtime.ts#L20) và [Unity](../../Assets/Project/Scripts/Gameplay/WaitingArea/SceneMenuController.cs#L382) vẫn cho phép `Greet_1` không có schema giọng nói trong scene `HelloFriend`. [QuestController](../../Assets/Project/Scripts/Gameplay/Actions/Controllers/QuestController.cs#L105) có mốc mở và kết quả. | Vẫn là bài thực hành. Chỉ dùng đường ghi này khi thực sự chạy bộ cũ. |
| Giọng nói | [Agent](../../LiveKitAgent/src/agent_v2.py#L1860) trả kết quả theo lượt qua LiveKit. [VoiceQuestSource](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Questing/Sources/VoiceQuestSourceV2.cs#L91) tiếp nhận. | Unity ghi kết quả cuối cùng. Không yêu cầu Agent ghi Firestore hoặc lưu transcript. |
| Chuyên gia | [Web](../../../VRA-web/src/actions/expert.ts#L336) kiểm tra người phụ trách, lưu đánh giá, nhãn, cảnh báo và video khi chốt. | Chuyên gia có thể chốt trước khi kính gửi xong. |

<a id="phien"></a>
<a id="document-goc"></a>

## 2. Document phiên và quyền ghi

Kiểu giờ tuyệt đối là Firestore `Timestamp`. Hậu tố `_ms` chỉ mili giây, `_s` và `_seconds` chỉ giây. Trường chưa xác nhận có thể thiếu. Khi đọc, dùng `null` cho giá trị chưa biết, chỉ dùng `0` khi xác nhận bằng 0. Bỏ nhóm không áp dụng.

| Trường | Bên ghi và thời điểm | Giá trị |
|---|---|---|
| `session_id` | [Web cấp ID khi mở bài](../../../VRA-web/src/lib/tts-session.ts#L81). | Lấy từ đường dẫn, thêm vào sự kiện và từng dòng xuất. Không lặp trên document cha. |
| `child_profile_id`, `hosted_by` | Web xác minh trẻ và UID người phụ trách khi mở hoặc chốt sớm. Kính nhận cùng ngữ cảnh. | ID dạng chuỗi. Kiểm tra khớp phiên, trẻ, chủ phiên và bài trước khi nhận dữ liệu muộn. |
| `device_id`, `lesson_id`, `lesson_name`, `level_index`, `level_name`, `lesson_version` | Kính xác nhận [bài đã nạp](../../Assets/Project/Scripts/Gameplay/WaitingArea/SceneMenuController.cs#L310) khi vào scene. | Chuỗi, riêng chỉ số là số nguyên. Web có thể điền ID bài khi mở. Không lấy phiên bản hiện tại của học liệu để điền vào phiên thiếu xác nhận. |
| `type`, `runtime` | Web biết loại bài lúc mở, kính xác nhận bộ chạy. | `theoretical → exploration`, `quiz → quiz`, `practical → lesson_graph` hoặc `legacy_hello_friend` theo điều kiện ở mục 1. Chỉ đổi `lesson_graph_v2` thành `lesson_graph` khi lưu phiên. Giữ tên hiện hành trên [gói LiveKit](../../LiveKitAgent/src/agent_v2.py#L664) và TTS. |
| `graph_id`, `run_id` | Kính lấy từ graph và lượt chạy. | Bỏ tiền tố `v2_` trên phiên. Hiện [graph_id là tên asset](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/LessonGraphRunner.cs#L1186), không đủ để phục dựng phiên bản graph. |
| `start_time`, `finish_time` | Kính ghi khi bắt đầu và kết thúc. Nếu Web chốt trước, dùng mốc bắt đầu Web đã quan sát làm tạm, kính cập nhật khi có mốc thực. | Để trống nếu chưa biết. Chỉ kính ghi `finish_time`. Không suy ngược giờ bắt đầu từ giờ đánh giá. Phiên chưa có `start_time` cần hiển thị riêng nếu danh sách sắp theo trường này. |
| `duration` | Kính ghi số giây do bộ chạy đo khi kết thúc. | Giữ nghĩa hiện nay. [Quiz và khám phá](../../Assets/Project/Scripts/Core/Manager/TimeManager.cs#L253) có thể dừng đồng hồ khi nghỉ. [Graph](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryAdapterV2.cs#L308) đo liên tục từ đầu lượt chạy. Không trừ nghỉ lần nữa. |
| `execution.status`, `execution.stop_reason` | Kính ghi theo vòng đời. Web có thể khởi tạo `unknown` nếu chưa có dữ liệu kính. | `running`, `paused`, `completed`, `cancelled`, `failed`, `unknown`. Giữ trạng thái gốc trong sự kiện. Chỉ ghi lý do dừng đã xác nhận. Gửi lệnh dừng chưa chứng minh bài đã dừng. |
| `review.status`, `review.score`, `review.evaluation`, `review.notes` | Chuyên gia phụ trách qua Web khi chốt hoặc sửa. | `success` hoặc `failed`, điểm 0–10, nhận xét, ghi chú riêng nếu có. [Biểu mẫu](../../../VRA-web/src/app/dashboard/expert/session/_components/SessionSummaryModal.tsx#L251) hiện có ba trường đầu. |
| `finalized_at`, `updatedAt` | Máy chủ Web đặt mốc chốt lần đầu và mốc cập nhật khi sửa. | Trong cùng [giao dịch chốt](../../../VRA-web/src/actions/expert.ts#L632), chỉ tăng `child_profiles.sessionCount` khi đặt `finalized_at` lần đầu. |
| `behavior_logs[]`, `auto_alerts[]`, `recording` | Web ghi khi chốt, cập nhật đúng phần được phép sau phiên. | Xem [mục 5](#nhan). |

**Hai thứ tự ghi** · Nếu Web chốt trước, kính chỉ bổ sung phần thực thi, cấu hình và log. Nếu kính kết thúc trước, Web giữ nguyên kết quả và thời gian kính. Mỗi bên chỉ cập nhật các trường thuộc quyền mình. Gửi lại bản cũ không được mở lại phiên đã kết thúc, ghi đè đánh giá hay phục hồi nhãn đã xóa.

Ví dụ hợp lệ khi chuyên gia chốt thành công dù kính đã dừng sớm. Trích các trường liên quan trên phiên.

```yaml
type: practical
runtime: lesson_graph
duration: 95
execution:
  status: cancelled
review:
  status: success
  score: 8
  evaluation: "Trẻ đã hoàn thành mục tiêu chính trước khi dừng."
```

<a id="cau-hinh"></a>
<a id="doi-chieu-con"></a>

## 3. Cấu hình thực tế · `runtime/lesson_snapshot`

Unity chụp một lần sau khi áp dụng mặc định, trước bước đầu. Giữ bản này cố định kể cả khi gửi lại. Giá trị chỉ biết lúc chạy hoặc thay đổi giữa bài được ghi ở sự kiện tương ứng. Web đọc tên, phiên bản bài và mã graph từ phiên cha.

| Phần | Trường và nguồn |
|---|---|
| Chung | `captured_at`, `scene_name`, `app_version`, `device_model`, `initial_volume` khi có. Đọc âm lượng thực tế sau khi [áp dụng lên AudioListener](../../Assets/Project/Scripts/Core/Manager/SessionContext.cs#L46). |
| Quiz | `planned_items[]` là danh sách duy nhất, mỗi phần tử có `question` và `answers[]` theo [thứ tự câu](../../Assets/Project/Scripts/Gameplay/Quizzes/Models/QuestionCollection.cs#L26) và [nút thật sự hiển thị](../../Assets/Project/Scripts/Gameplay/Quizzes/UI/QuizUIController.cs#L67). `activity_id` là vị trí từ 0 dạng chuỗi. Lấy `quiz.intro_delay_s`, `sound_gap_s`, `end_delay_s` sau [áp dụng mặc định](../../Assets/Project/Scripts/Gameplay/Quizzes/Controllers/QuizController.cs#L51). |
| Khám phá | `planned_items[]` theo thứ tự `animals[]`. Mỗi phần tử có `activity_id`, `kind = exploration_step`, `index`, `name`. Lưu `exploration.camera_move_speed` sau [giới hạn tốc độ](../../Assets/Project/Scripts/Gameplay/Exploration/AnimalLessonManager.cs#L222) và `exploration.sound_to_description_gap_s` theo giá trị controller dùng. |
| Thực hành Graph | Từ [graph đang chạy](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Data/LessonGraph.cs#L18), mỗi phần tử `planned_items[]` có `activity_id = node_id`, `kind = node`, `node_type`, `index`, tên nếu có. Giữ `binding_ids[]`, `timeout_s` theo [cấu hình Quest](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Data/NodeConfigs/QuestNodeConfig.cs#L15) nếu áp dụng. `-1` ở đây là tắt timeout. Lưu `lesson_voice_revision`, `child_phrase_revision` khi đã nạp. |
| Thực hành cũ | `planned_items[]` theo thứ tự Quest của scene, gồm `activity_id`, `kind = quest`, `index`, `name`. Dùng mã ổn định khi có, nếu thiếu dùng vị trí dạng chuỗi trong chính snapshot này. |

**Nhiệm vụ Graph** · Chỉ điền `task_id` trên bước quyết định kết quả khi xác định được liên kết. Ưu tiên dùng [mã nhiệm vụ đã có trong học liệu](../../../VRA-web/src/actions/lessons.ts#L59) nếu khớp duy nhất. Các bước chấm cùng một nhiệm vụ dùng chung mã. Một node có thể nhận nhiều `binding_id`. Giữ riêng mã nguồn tương tác và mã nhiệm vụ. Bước điều khiển thuần túy không có `task_id`.

Ví dụ `wash-wet-hands-loop` đang được [Web nhận diện riêng](../../../VRA-web/src/lib/session-reporting.ts#L236). Nếu chỉ có kết quả Loop, dùng Loop làm nguồn kết quả của nhiệm vụ đó. Nếu đã có Quest con quyết định kết quả, dùng Quest con và giữ Loop để theo dõi diễn biến. Cố định lựa chọn khi chụp cấu hình. Khi chưa ánh xạ được, vẫn hiển thị lượt node và kết quả Quest quan sát được, để trống tổng theo nhiệm vụ nếu có nguy cơ đếm trùng.

**Giọng nói** · [Web vẫn tạo `runtime/tts_cache`](../../../VRA-web/src/lib/tts-session.ts#L107) để chạy TTS. Đây là cấu hình giọng nói lúc mở bài. Không sao chép PIN, token hoặc thông tin xác thực sang `lesson_snapshot` hay gói nghiên cứu.

<a id="su-kien"></a>
<a id="luot-chay"></a>

## 4. Nhật ký · `lesson_events/{event_id}`

### 4.1. Khóa và thời gian

Trong đợt đầu, Unity ghi ở nơi đang nhận tín hiệu. Graph tiếp tục ghi theo lô. Quiz, khám phá và thực hành cũ có thể giữ cách gom trong RAM rồi gửi khi kết thúc hoặc dừng sớm. Cấp ID và lấy mốc lúc sự kiện xảy ra. Nếu ứng dụng tắt trước khi gửi, phần trong RAM vẫn có thể mất.

| Khóa | Ý nghĩa và cách ghi |
|---|---|
| `event_id`, `event_type`, `session_id`, `lesson_id` | Mỗi lần phát sinh có ID riêng, trùng ID document. Kiểm tra khóa cha. Gửi lại cùng sự kiện giữ nguyên ID và nội dung. |
| `source`, `sequence` | Đợt đầu `source = vr`. Unity cấp số tăng liên tục từ 1 trong phiên, giữ khi gửi lại. Dùng để xếp thứ tự, kể cả khi nhiều sự kiện có cùng mốc giờ. |
| `occurred_at`, `elapsed_ms` | `occurred_at` là Timestamp lúc quan sát, thay `occurred_at_utc`. `elapsed_ms` là độ lệch từ đầu phiên khi đã biết gốc giờ chung. Nếu chỉ có đồng hồ Graph, giữ `payload.run_elapsed_seconds` với đúng gốc lượt chạy. |
| `activity_id`, `activation_id` | Mã bước trong snapshot và mã của một lượt thực hiện. Quay lại bước cũ giữ mã bước, tạo mã lượt mới. Sự kiện cấp phiên có thể thiếu cả hai. |
| `run_id`, `graph_id`, `node_id`, `node_type`, `node_index` | Chỉ ghi khi có ngữ cảnh Graph. Giữ hai phiên bản lời thoại nếu đã có trên sự kiện. Không đưa `launch_token` vào nhật ký mới. |
| `command_id`, `command`, `binding_id`, `status`, `reason` | Giữ lệnh, nguồn, trạng thái gốc và lý do khi biết. Không tự tạo ID lệnh thay cho lệnh mà controller không nhận được ID. |
| `attempt_id`, `payload` | ID cơ hội phản hồi khi có ranh giới rõ. `payload` chỉ chứa dữ liệu của loại sự kiện tương ứng. |

[Khóa vòng đời hiện tại](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryContractsV2.cs#L300) dùng lượt và loại sự kiện. Hai lần chạm trong cùng lượt cần hai `event_id` khác nhau. Không dùng `command_id` hoặc `attempt_id` làm khóa document cho mọi mốc liên quan.

### 4.2. Ghi sự kiện nào để bỏ hai mảng?

| Tín hiệu | Sự kiện và dữ liệu cần giữ | Kết quả Web dựng được |
|---|---|---|
| Bắt đầu, nghỉ, tiếp tục, kết thúc | `LESSON_STARTED`, `LESSON_PAUSED`, `LESSON_RESUMED`, `LESSON_COMPLETED`, `LESSON_CANCELLED`, `LESSON_FAILED` theo xác nhận của bộ chạy. Chỉ ghi mốc quan sát được. | Diễn biến phiên. Giữ riêng trạng thái máy cuối trên phiên để tra cứu nhanh. |
| Graph vào và rời node | Giữ `NODE_ENTERED`, `NODE_COMPLETED`, `NODE_CANCELLED`, `CHECKPOINT_REACHED`. Ghi `status`, `reason`, `payload.completion_channel` khi kết thúc. Giữ `payload.duration_seconds` nếu bộ ghi đã đo. | Ghép theo lượt để lấy tên, chỉ số, giờ vào, giờ ra, thời lượng, trạng thái và kênh hoàn thành. Lượt chưa có sự kiện ra giữ mốc ra trống. |
| Graph nhận lệnh | Giữ `COMMAND_ACCEPTED`, `COMMAND_REJECTED` theo [kết quả xử lý](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryAdapterV2.cs#L181). | Đếm riêng lệnh gợi ý hình ảnh và lời nói đã chấp nhận theo `command_id`. |
| Quiz sẵn sàng và nộp | `ATTEMPT_STARTED`, `RESPONSE_OBSERVED` nếu có lựa chọn, `ATTEMPT_ENDED`. Ghi `payload.response.selected_index` từ 0 và `payload.outcome` ở các mốc tương ứng. Giữ các bộ đếm hiện có ở mốc cuối. | Một lượt và tối đa một kết quả cho mỗi vị trí câu. Kính chấm, Web ghép lựa chọn với nội dung. |
| Khám phá | Ghi `STIMULUS_SHOWN` khi thực sự trình chiếu một bước. Nếu chỉ mới đổi mục tiêu, chưa ghi mốc này. | Số bước đã trình chiếu. Không mở lần thử cho phần giới thiệu. |
| Thực hành cũ | `QUEST_STARTED` khi bắt đầu nhiệm vụ, `QUEST_COMPLETED` khi [controller trả kết quả](../../Assets/Project/Scripts/Gameplay/Actions/Controllers/QuestController.cs#L138), kèm `status` gốc kể cả bỏ qua. | Tên và chỉ số từ cấu hình, kết quả và số đo từ controller. Không tạo node Graph giả. |

**Các trường dễ mất khi bỏ mảng**

- [Log node](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryReducerV2.cs#L80) đang có tên, thời lượng và kênh hoàn thành mà [sự kiện hiện tại](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryReducerV2.cs#L215) chưa giữ đủ. Lấy tên từ cấu hình, thiếu thì hiển thị mã node. Ghi kênh ở mốc ra. [Executor](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/Executors/QuestNodeExecutor.cs#L70) biết binding thắng trước khi trả kết quả. Lấy tại đó nếu cần, không suy từ danh sách binding.
- Quiz và thực hành cũ giữ các số đo [TimeManager đang nhận](../../Assets/Project/Scripts/Core/Manager/TimeManager.cs#L146) trong `payload` mốc cuối khi có dữ liệu thật. Dùng `response_time_seconds`, `response_time_from_hint_seconds`, `hints_visual`, `hints_verbal`, `hints_physical`. Đổi giá trị báo thiếu `-1` thành trống. Khi bỏ qua Quiz, thời gian chờ tới lệnh bỏ qua không phải độ trễ phản hồi của trẻ.
- [Graph hiện cộng thời lượng các lượt](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/QuestLogCompatibilityMapperV2.cs#L18) vào `response_time`. Web cộng thời lượng các lượt của bước chấm nhiệm vụ, mỗi lượt một lần, và ghi rõ **thời gian thực hiện**. Không cộng cả thời gian của Loop cha lẫn Quest con. Chỉ tính khoảng từ lệnh gợi ý hình ảnh được chấp nhận gần nhất tới lúc kết thúc khi cả hai mốc cùng đồng hồ. Cả hai số đo đều chưa cho biết lúc trẻ phản hồi lần đầu.

<a id="quy-tac-lan-thu"></a>

### 4.3. Ví dụ một câu Quiz

Snapshot có `planned_items[0] = {"question":"Chọn B","answers":["B","A","C"]}`. Ba sự kiện có `activity_id = "0"`, `activation_id = "a1"`, `attempt_id = "t1"` và ID sự kiện riêng.

| Mốc từ đầu phiên | Sự kiện | Payload |
|---|---|---|
| 12.000 ms | `ATTEMPT_STARTED` | Nút đã sẵn sàng |
| 14.100 ms | `RESPONSE_OBSERVED` | `{"response":{"selected_index":0}}` |
| 14.200 ms | `ATTEMPT_ENDED` | `{"outcome":"correct"}` |

Web xuất lựa chọn B, `response_ms = 2100` và `completion_ms = 2200` nếu cùng đồng hồ. Nếu thiếu mốc phản hồi, giữ kết quả đã chấm và để trống lựa chọn cùng độ trễ. Nếu bỏ qua, chỉ ghi mở và đóng với `{"response":null,"outcome":"skipped"}`. [Unity đang truyền đáp án đúng để cập nhật giao diện](../../Assets/Project/Scripts/Gameplay/Quizzes/Controllers/QuizController.cs#L298), nên phải kiểm tra cờ bỏ qua trước khi lưu lựa chọn.

### 4.4. Ví dụ một nhiệm vụ Graph

Trong snapshot, bước `tap` có `node_type = Quest`, tên “Mở vòi” và `task_id = open_tap`. Nhật ký dưới đây chỉ trích các trường cần để đọc ví dụ.

| Thứ tự | Sự kiện | Lượt | Dữ liệu |
|---|---|---|---|
| 4 | `NODE_ENTERED` | a1 | `activity_id = tap` |
| 5 | `COMMAND_ACCEPTED` | a1 | `command_id = c1`, `command = VISUAL_HINT` |
| 6 | `NODE_COMPLETED` | a1 | `status = success`, `payload.duration_seconds = 8`, `payload.completion_channel = hold_touch` |

Web dựng được một lượt 8 giây, một nhiệm vụ hoàn thành và một lệnh gợi ý được chấp nhận. Chưa biết số lần thử hay gợi ý đã thực sự hiển thị. Nếu sự kiện 6 được gửi lại với cùng ID, cả ba kết quả giữ nguyên.

<a id="nhan"></a>

## 5. Web đọc, báo cáo và xuất dữ liệu

### Dùng chung một cách tính

Web lấy phiên, snapshot và nhật ký của chính phiên đó. Loại trùng `event_id`, sắp theo `sequence` của kính rồi dựng lượt và kết quả. Nếu cùng ID khác nội dung hoặc cùng số thứ tự có hai ID, báo xung đột thay vì cộng cả hai. Khi thiếu snapshot, chưa có kết thúc, thiếu mốc cần thiết hoặc còn khoảng trống trong chuỗi, chỉ hiển thị phần có bằng chứng. Đánh dấu kết quả liên quan là tạm thời. Mốc kết thúc bài tự nó chưa xác nhận đã tải đủ mọi dữ liệu.

| Đầu ra khi đọc | Quy tắc |
|---|---|
| Kết quả phiên | Chi tiết hiển thị riêng `execution.status` và `review.status`. Thống kê thực thi dùng kính. Báo cáo chuyên gia dùng đánh giá đã chốt. Điểm 0 là hợp lệ. Không dùng số câu đúng thay điểm chuyên gia. |
| Khám phá | Dùng trạng thái phiên. Đếm bước phân biệt theo `activity_id` có `STIMULUS_SHOWN`. Giữ từng lượt trình chiếu trong nhật ký. Không chấm đúng sai. |
| Quiz | `planned_count` bằng độ dài `planned_items[]`. Mỗi câu lấy lần nộp hợp lệ đầu tiên. Đếm `correct`, `incorrect`, `skipped` và câu chưa mở riêng. Độ chính xác bằng đúng / (đúng + sai). Mẫu số 0 trả `null`. Câu đã mở mà bị ngắt trước khi nộp giữ trạng thái chưa có kết quả. |
| Thực hành | Dựng lượt theo `activation_id`. Gộp nhiệm vụ theo `task_id` khi đã ánh xạ. Mỗi nhiệm vụ xong tính một lần. Nếu chưa xong, chỉ dùng kết luận cuối đã xác nhận. Bỏ qua cần mốc xác nhận. Hủy do nghỉ, lỗi kỹ thuật hoặc hủy nhánh song song không chứng minh trẻ làm sai. |
| Tỷ lệ hoàn thành | Đếm nhiệm vụ đã xong / số nhiệm vụ dự kiến trên đường đã chọn. Bài tuyến tính dùng danh sách nhiệm vụ đã xác định trong snapshot. Bài rẽ nhánh cần thêm dữ liệu ở mục 6. Tách nhiệm vụ ngoài nhánh và nhiệm vụ chưa tới do dừng sớm. Khi chưa xác định được mẫu số, trả `null`. |
| Lần thử | Chỉ đếm `attempt_id` có mốc mở và đóng cùng cơ hội. Đánh `attempt_index` từ 1 theo thứ tự mở trong từng nhiệm vụ hoặc câu. Tính độ trễ đến phản hồi hợp lệ đầu tiên và thời gian tới mốc đóng riêng. Thiếu số đo thì để trống chỉ số tương ứng. |
| Hỗ trợ | [Bộ ghi Graph cũ](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/QuestLogCompatibilityMapperV2.cs#L18) dùng lệnh đã chấp nhận để gán `assisted`. Giữ thông tin đó dưới nghĩa **đã nhận lệnh gợi ý**. [Quiz](../../Assets/Project/Scripts/Gameplay/Quizzes/Controllers/QuizController.cs#L114) có bộ đếm kích hoạt riêng. Chưa suy ra số gợi ý đã phát hay mức độc lập khi thiếu xác nhận. |

### Nhãn, cảnh báo, video và kỹ năng

| Dữ liệu | Cách giữ và liên kết |
|---|---|
| `behavior_logs[]` | Giữ `log_id`, `label_code`, `label_scope`, `custom_label`, `note`, `start_offset_sec`, `end_offset_sec`, `timestamp`, `source`, người gán, người sửa, mốc sửa và `deleted`. Phân biệt giờ gán với mốc hành vi. Giữ `quest_index`, `quest_binding_id`, `quest_title` khi biết. Chỉ sửa hoặc xóa mềm nhãn. |
| `auto_alerts[]` | Web tạo từ [dữ liệu trực tiếp](../../../VRA-web/src/app/dashboard/expert/_hooks/useLiveTelemetry.ts#L163). Giữ `id`, loại, nhóm, mức độ, thông báo, thời điểm, thời lượng, cờ và ngữ cảnh gốc. Khi xuất dùng `alert_id = id`. Ghi chú chuyên gia chuyển sang nhãn có `alert_id` trỏ về cảnh báo. |
| `recording` | Giữ [metadata hiện tại](../../../VRA-web/src/types/index.ts#L237) gồm đường dẫn Storage nội bộ, loại, dung lượng, thời lượng, âm thanh, trạng thái, người ghi và thông tin xóa. [`recorded_at`](../../../VRA-web/src/app/dashboard/expert/session/%5Bid%5D/page.tsx#L963) là lúc lập metadata sau tải. Không dùng làm giờ bắt đầu video. |
| `skill_assessments/post_{session_id}` | Giữ [đánh giá kỹ năng riêng](../../../VRA-web/src/actions/skill-assessments.ts#L483). `items[]` là căn cứ đếm số mục đã chấm. Có thể giữ `skill_assessment_count` hiện có cho giao diện. Đây không phải điểm phiên. |

### Những nơi phải đổi cùng bộ ghi

| Nơi đọc | Việc cần làm để tránh lệch kết quả |
|---|---|
| [Theo dõi Graph](../../../VRA-web/src/hooks/useLessonGraphTelemetryV2.ts#L41) và [bộ phân tích](../../../VRA-web/src/lib/lesson-graph-telemetry-v2.ts#L72) | Giữ trạng thái RTDB trực tiếp. Đổi truy vấn `occurred_at_utc` và điều kiện bắt buộc `launch_token`. Dựng lượt từ log thay vì theo dõi mảng node. Cửa sổ 100 sự kiện chỉ phục vụ màn hình trực tiếp. |
| [Lịch sử](../../../VRA-web/src/actions/history.ts#L157), [báo cáo](../../../VRA-web/src/lib/session-reporting.ts#L338), [biểu đồ hành vi](../../../VRA-web/src/app/dashboard/expert/reports/behavior/page.tsx#L68) | Đọc `runtime` và snapshot của phiên. Bỏ cách điền nhiệm vụ từ bài đang chỉnh sửa hoặc chia đều thời lượng. Dùng mốc thực. Không đổi thời gian thiếu thành 0. |
| [Báo cáo trung tâm](../../../VRA-web/src/actions/reports.ts#L83), [thống kê chuyên gia](../../../VRA-web/src/actions/expert.ts#L130), [chỉ mục](../../../VRA-web/firestore.indexes.json#L4) | Dùng `hosted_by` và trạng thái đúng nguồn. Truy vấn `start_time` bằng Timestamp, cùng biên ngày Việt Nam từ đầu ngày đến trước đầu ngày kế tiếp. Kiểm tra lại chỉ mục theo truy vấn. |
| [Gợi ý AI](../../../VRA-web/src/actions/ai-recommendations.ts#L213), [chatbot](../../../VRA-web/src/actions/chatbot.ts#L83) | Dùng cùng kết quả đã dựng và `review`. Không mặc định một phiên thiếu log là không làm được nhiệm vụ. Làm mới dữ liệu đã lưu tạm khi có kết quả muộn hoặc sửa đánh giá. |
| [API xuất](../../../VRA-web/src/app/api/research-export/route.ts#L725), [bộ chuẩn hóa](../../../VRA-web/src/lib/research-export.ts#L678), [đóng gói](../../../VRA-web/src/lib/research-export-client.ts#L182) | Đọc cả snapshot, lấy hết các trang thay giới hạn 500. Nếu đọc lỗi, báo thiếu thay vì xuất mảng rỗng như đã đủ. Giữ ID nối phiên, nhiệm vụ, lượt, lần thử, nhãn và tệp khi có. Tên bảng xuất cũ có thể giữ để Python tiếp tục đọc. Cập nhật từ điển và đơn vị tương ứng. |

**Ẩn danh** · Chỉ xuất các trường được phép ở từng cấp, gồm cả `payload` và cấu hình giọng nói. [Bộ lọc TTS hiện tại](../../../VRA-web/src/lib/research-export.ts#L886) vẫn giữ `pin`, `child_id` và `host_id` trong thử nghiệm dữ liệu giả. Loại chúng, `device_id`, token, URL ký và đường dẫn nội bộ. Dùng `child_code` và mã giả của chuyên gia. Giữ quyền truy cập media riêng.

<a id="checklist"></a>
<a id="thay-doi-lon"></a>

## 6. Bổ sung từng mục theo checklist

Các mục sau độc lập với việc đổi đường dẫn lưu. Có thể thực hiện riêng từng mục mà không thay đổi cách chấm bài.

| Mục | Bổ sung tại nguồn | Khi nào đủ để dùng |
|---|---|---|
| [1 · Node con, lặp và nhánh](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md#L24) | Ghi mốc vào, ra và hủy của [node con](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/StructuredFlowExecution.cs#L270) với `parent_activation_id`. Mỗi lượt có ID mới. Ghi `EDGE_TAKEN` tại [nơi chọn cạnh](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/LessonGraphRunner.cs#L701), kể cả Loop và Parallel. Giữ lượt nguồn, node nguồn, node đích và lượt đích khi biết. | Snapshot phải cho biết nhiệm vụ thuộc đường nào, kể cả phần chưa chạy. Lưu cạnh, điều kiện và quan hệ cha con cần thiết hoặc danh sách nhiệm vụ từng đường khi xác định được. Chỉ dùng tham chiếu nếu bản đích bất biến. |
| [3 · Phản hồi](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md#L39) | Dùng cùng ba mốc như Quiz khi nguồn thực sự mở và đóng cơ hội. Ghi `INTERACTION` với thao tác, vật và thời lượng giữ nếu có. Nối `utterance_id` khi phân biệt được phát ngôn. | [Thả tay ở 0,8 giây](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Questing/Sources/HoldTouchQuestSourceV2.cs#L46) rồi chạm lại trong cùng cơ hội vẫn là một lần thử. Tiếp tục sau nghỉ giữ ID nếu vẫn là cơ hội đó. Tách lỗi nhận dạng và lỗi thiết bị khỏi câu sai. |
| [3 · Hỗ trợ](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md#L41) | Liên kết `HINT_REQUESTED`, `HINT_STARTED`, `HINT_ENDED` bằng `hint_id`. Ghi nguồn, kênh và nội dung khi biết. Lấy mốc thực từ UI hoặc trình phát, kể cả [âm thanh cache trên kính](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Questing/Voice/LiveKitVoiceQuestTransportV2.cs#L207). | Đếm `hints_delivered` theo ID đã bắt đầu. Thiếu xác nhận kênh cần đo thì để trống. Mỗi nhiệm vụ hoàn thành có trợ giúp trước khi xong chỉ tăng `assisted_count` một lần. Chờ chuyên gia chốt thang mức độ. |
| [3 · Điều chỉnh](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md#L42) | Liên kết đề xuất, quyết định, giá trị thực áp dụng và kết quả sau đó bằng `adjustment_id`. Ghi nguồn, lý do và mốc có thật. | Web gửi lệnh, kính xác nhận áp dụng. Nếu đổi gói LiveKit, cập nhật hợp đồng Unity, Web và Agent cùng đợt. |
| [4 · Nhãn và cảnh báo](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md#L68) | Điền liên kết nhiệm vụ, lượt và lần thử ở [màn trực tiếp](../../../VRA-web/src/app/dashboard/expert/session/%5Bid%5D/page.tsx#L767) và [sau phiên](../../../VRA-web/src/app/dashboard/expert/reports/behavior/_components/BehaviorTimelineStudio.tsx#L489). Giữ liên kết khi chuẩn hóa và sửa nhãn. | Chỉ tính trợ giúp trực tiếp khi chuyên gia xác nhận đúng nhiệm vụ và mốc hành vi. `direct_help_given` là nhãn đề xuất. `needs_prompt` chỉ mô tả nhu cầu. |

<a id="tep"></a>

### Tracking, video và thời gian · mục 2

- Giữ [luồng tổng hợp mỗi 2 giây](../../Assets/Project/Scripts/Core/Telemetry/TelemetryStreamer.cs#L69). Ghi mẫu thô trước khi [bộ đệm bị xóa](../../Assets/Project/Scripts/Core/Telemetry/SensorHarvester.cs#L236). Theo [FEAT-14](../../../VRA-web/documents/tasks/feature/todo/FEAT-14-offline-local-sync-and-high-frequency-tracking-files.md), Storage lưu `tracking_raw.jsonl.gz`. Trên phiên, `telemetry_file` giữ đường dẫn, tần số mục tiêu và thực đo, số mẫu, số mẫu không hợp lệ, mốc thu và trạng thái tải.
- Mỗi mẫu có thứ tự, thời gian, gốc tọa độ, pose và độ hợp lệ của đầu, tay hoặc controller. Phân biệt tia hướng đầu với dữ liệu mắt. Chỉ thu khớp tay, mắt, lời nói và âm thanh riêng khi có thiết bị, quyền và nguồn phù hợp. Thử 50 Hz trên kính, ghi tần số đo được theo từng đoạn liên tục.
- Khi có đồng hồ liên tục từ đầu phiên, ghi `elapsed_seconds` gồm cả nghỉ. Web tính `active_seconds` bằng cách trừ hợp các khoảng nghỉ đã xác nhận. Thiếu cặp nghỉ và tiếp tục thì để trống. Khi căn video, lưu `recording.segments[]` với `session_start_ms`, `session_end_ms`, `media_start_ms`. Giữ các đoạn thiếu hình. Camera ngoài cần mốc chung và sai số.
- Phân biệt mất mạng, tháo kính, mất tracking, lỗi ghi và nghỉ chủ động. Chỉ ghi nguyên nhân có tín hiệu xác nhận. [Kiểm thử trên kính](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md#L99) gồm dừng ngay, tiếp tục, bỏ qua, chỉnh âm lượng, gợi ý và tải đồng thời POV, mic, tracking. Ghi hiệu năng vào biên bản thiết bị.

<a id="dong-bo"></a>

### Gửi bù và chất lượng · mục 5–6

[Hàng đợi Graph](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryWriterV2.cs#L191) đang thử lại trong bộ nhớ. [Đệm video Web](../../../VRA-web/src/lib/session-recording.ts#L189) có thể dùng RAM dự phòng. FEAT-14 bổ sung ghi bền trên kính và nháp Web theo trẻ, phiên. Khôi phục ID, thứ tự và tệp sau khi mở lại. Chỉ dọn khi đã nhận xác nhận đúng phiên.

Khi làm đối soát, kiểm tra riêng việc tải đủ tệp và chất lượng mẫu. Tệp đã tải đủ vẫn có thể thiếu 1,2 giây tracking. Chỉ xem xét `sync_status`, `data_quality` và cơ chế đóng từng nguồn (`required_sources`, `SOURCE_SEALED`) khi triển khai phần này. Chuyên gia vẫn chốt được phiên khi Agent im lặng hoặc chưa có tệp.

<a id="vi-du"></a>

## 7. Ví dụ và tiêu chí kiểm tra

Các ví dụ dưới đây là dữ liệu giả để kiểm tra bộ đọc. Mỗi dòng ghi rõ kết quả có thể kết luận ở thời điểm đó.

| Ca | Dữ liệu đầu vào | Kết quả mong đợi |
|---|---|---|
| Khám phá | Hai bước Mèo, Chó. Có hai mốc trình chiếu và kết thúc bình thường. | Hai bước đã trình chiếu, không có lần thử. Không kết luận trẻ đã nhìn. |
| Quiz dừng sớm | Bốn câu. Câu đầu như mục 4.3, câu hai sai, câu ba bỏ qua, câu bốn chưa mở. Nhật ký đủ. | Đúng 1, sai 1, bỏ qua 1, chưa mở 1. Độ chính xác 50%. Ba cơ hội đã đóng, hai lựa chọn. Nếu chỉ có bỏ qua thì độ chính xác trống. |
| Thực hành tuyến tính | A xong, B bỏ qua có xác nhận. Một node chờ giữa hai nhiệm vụ. | Hai nhiệm vụ, hoàn thành 1/2. Vẫn thấy node chờ trong diễn biến. |
| Lặp và dừng trước nhánh tiếp theo | A có ba cơ hội riêng, sai hai lần rồi đúng. Dừng ở bước chờ W. Snapshot mới chỉ liệt kê A, B, C. | A xong một lần. Chỉ đếm ba lần thử nếu có ba cặp mở và đóng. Chưa biết mẫu số. |
| Đủ cấu hình nhánh | Cùng log trên. Đường đã chọn là A → W → C, B chỉ ở nhánh khác. Nếu đường đã chọn là A → W → B → C thì cả B và C đều còn trên đường. | Trường hợp đầu được 1/2, B ngoài nhánh, C chưa tới. Trường hợp sau được 1/3. Chỉ ghi cạnh đã đi tới W chưa đủ phân biệt hai trường hợp. |
| Nghỉ và hỗ trợ | Đo liên tục 420 giây. Khoảng nghỉ 10–25 và 20–40 giây. Ba lệnh gợi ý được chấp nhận, hai gợi ý xác nhận bắt đầu cho A trước khi xong, một xác nhận chưa phát. | Khi đủ tín hiệu ở mục 6, hoạt động 390 giây, nhận 3 lệnh, phát 2 gợi ý, 1 nhiệm vụ có hỗ trợ. |
| Video nghỉ riêng | Ghi giây 10–30, tiếp tục từ 45. | Giây 35 thiếu hình. Giây 50 của phiên tương ứng giây 25 video nếu cùng tốc độ. |

**Trước khi bỏ bộ ghi cũ**

- [ ] So sánh kết quả trên cùng dữ liệu mẫu giữa bộ đọc cũ và mới. Kiểm tra cả HelloFriend cũ nếu còn mở được. Ghi rõ các chênh lệch do tách điểm, thời lượng hoặc nguồn xác nhận hỗ trợ.
- [ ] Không có hai mảng log và hai map trên document. Màn trực tiếp, lịch sử, báo cáo, AI và gói xuất vẫn đọc được dữ liệu đúng phạm vi. Sửa học liệu sau phiên không đổi kết quả cũ.
- [ ] Thử Web chốt trước và sau kính. Gửi lại cùng log theo thứ tự ngược vẫn giữ điểm, nhãn đã sửa, số phiên, lượt và kết quả. Khi mốc 13 đến trước 12, chưa kết luận chuỗi đã đủ.
- [ ] Xuất 503 sự kiện đủ 503 ID duy nhất, kiểm tra biên 00:00 giờ Việt Nam, liên kết giữa bảng và lọc định danh trong cả dữ liệu lồng.
- [ ] Khi triển khai FEAT-14, thử thêm tắt ứng dụng, đổi trẻ, gửi bù trùng, thiếu tệp, tệp đủ nhưng mất mẫu. Các bài thử này thuộc phần đồng bộ.

<a id="xoa-phien-cu"></a>

## 8. Chuyển sang schema mới

Giữ kế hoạch của bản gốc cho thời điểm chuyển hệ thống. Lịch sử bắt đầu từ phiên mới, không chuyển đổi phiên cũ. Đây là công việc vận hành riêng sau kiểm thử.

1. Thử bộ ghi và bộ đọc cùng nhau trên dữ liệu mẫu. Kiểm tra quyền trên phiên, document con, RTDB và Storage. Xác nhận đường ghi cũ đã dừng trước khi mở ghi mới.
2. Khóa tạo phiên và đồng bộ trong lúc chuyển. Chốt danh sách ID kể cả phiên chỉ có document con, tệp, yêu cầu mở phiên và trạng thái ghép kính còn tham chiếu đến ID cũ.
3. Theo danh sách đã chốt, xóa tệp phiên cũ, trạng thái và mẫu RTDB, đánh giá `post_{session_id}`, nhật ký và `runtime` trước khi xóa document cha. Vô hiệu hóa [yêu cầu mở phiên cũ](../../../VRA-web/src/actions/expert.ts#L303) để tránh tạo lại phiên khi chốt muộn. Giữ tài khoản, hồ sơ trẻ, học liệu, danh mục kỹ năng và tài nguyên chung.
4. Đối soát, đặt lại `child_profiles.sessionCount`, làm mới lịch sử và dữ liệu AI lưu tạm. Dọn nháp và hàng đợi cũ. Chỉ nhận ghi cho ID mới được cấp sau khi mở lại. Thử thiết bị ngoại tuyến gửi lại ID cũ và kiểm tra phiên mới đầu tiên tăng bộ đếm từ 0 lên 1.

<a id="nguon"></a>

## Phụ lục · Mẫu đối chiếu của bản gốc

Giữ số liệu tổng hợp đã ghi nhận ngày 24/12/2026 để giải thích sự khác biệt giữa ba loại bài. Lần rà soát thiết kế này chỉ dùng mã nguồn và dữ liệu giả.

Đọc Firestore theo `start_time` từ 16:06 ngày 24/11 đến 16:06 ngày 24/12/2026, giờ Việt Nam. Mẫu 77 phiên. Chuỗi thiếu múi giờ tạm dùng UTC+07:00. Loại mảng rỗng.

| Loại bài | Phiên | Phiên có kết quả nhiệm vụ | Phiên có log node | Phiên có `lesson_version` |
|---|---:|---:|---:|---:|
| Khám phá · `theoretical` | 18 | 0 | 0 | 12 |
| Trắc nghiệm · `quiz` | 8 | 8, tổng 73 dòng | 0 | 5 |
| Thực hành · `practical` | 51 | 46, tổng 185 dòng | 51, tổng 455 lượt | 4 |
| **Tổng** | **77** | **54** | **51** | **21** |

- 77 phiên có `session_id` trùng ID document. 51 phiên thực hành có `lesson_events` và `runtime/tts_cache` với 1.065 sự kiện.
- 69 phiên có `evaluation`, 7 có `expert_reviewed_at`, 4 có `recording`, 1 có `total_quests`. Chưa xác minh độ đầy đủ.
- 18 phiên khám phá có `quest_logs: []`. Quiz có 73 dòng gồm 27 đúng, 6 sai, 40 bỏ qua. Lesson Graph có 185 dòng gồm 128 thành công, 27 có hỗ trợ, 22 bỏ qua, 8 thất bại.
- 50 phiên có sự kiện kết thúc, cả 50 khớp `run_id`. Một phiên thiếu mốc cuối.

[Thiết kế cơ sở dữ liệu](DATABASE_SCHEMA_DESIGN.md) · [Bản quét Firestore](FIRESTORE_LIVE_SCHEMA.md). Các liên kết Web giả định hai repo cùng thư mục cha.
