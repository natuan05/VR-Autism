# Đề xuất schema Firestore cho phiên học VR

**Trạng thái** · Đề xuất sau rà soát ngày 24/12/2026. Chưa áp dụng vào Firestore, Unity hoặc Web.

**Phạm vi** · Mục 1, 2, 3, 5 và 6 của [checklist gốc](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md). Bổ sung [thiết kế cơ sở dữ liệu](DATABASE_SCHEMA_DESIGN.md). [Bản quét Firestore](FIRESTORE_LIVE_SCHEMA.md) lập ngày 02/09/2026.

**Quyết định** · Một trẻ, một bài, một phiên. Ba loại bài dùng chung document phiên. Ghi vào `lesson_events` theo [phạm vi tối giản](#pham-vi-gon).

**Phiên cũ** · Xóa toàn bộ dữ liệu phiên cũ sau triển khai, trước khi mở lại. Bỏ chuyển đổi và bộ đọc tương thích. Lịch sử bắt đầu từ phiên mới. Xem [phạm vi xóa và cách kiểm tra](#xoa-phien-cu).

**Ví dụ** · [ví dụ document chính](#document-goc) · [bảng so sánh các trường con](#doi-chieu-con). **[MỚI]** bổ sung, **[ĐỔI]** đổi cách lưu.

**Tra cứu theo nhóm** · [Trường trên phiên](#phien) · [Cấu hình](#cau-hinh) · [Lượt chạy](#luot-chay) · [Lần thử](#quy-tac-lan-thu) · [Sự kiện](#su-kien) · [Nhãn và cảnh báo](#nhan) · [File, tracking và media](#tep) · [Đồng bộ](#dong-bo) · [Thay đổi lớn](#thay-doi-lon).

## 1. Kết quả kiểm tra hệ thống hiện tại

### Mẫu đối chiếu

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

### Các điểm cần sửa sau review

| Phạm vi | Bằng chứng | Quyết định |
|---|---|---|
| Phiên | 51 phiên thực hành, mỗi phiên một `run_id`. | Bỏ `runs`. Đổi bài mở phiên mới. Ghi đổi nhánh hoặc độ khó vào log. |
| Lượt | Tiếp tục có thể mở lượt mới. Node nhận nhiều nguồn. | Tách lượt, lần thử và thao tác. Ghi lượt cha, quan hệ tiếp tục và nguồn hoàn thành. |
| Nhiệm vụ | Trong 455 lượt node có 186 Quest, còn lại gồm hội thoại, chờ, timeline, checkpoint và điều khiển. | Dùng mã nhiệm vụ ổn định và danh sách dự kiến. Loại trùng do lặp và node con. |
| Kết quả | Cùng `run_id`, 5 lượt hủy và 1 lỗi có `completion_status = success`. Thêm 1 lượt hủy có `failed`. | Tách kết quả kính, đánh giá và mốc chốt. |
| Điểm | Điểm chuyên gia 0–10 ghi vào `score`. 7/8 phiên Quiz lệch số câu đúng. | Số câu đúng vào `summary.quiz.correct_count`, điểm chuyên gia vào `review.score`. |
| Có thể suy ra số gợi ý đã phát từ lệnh được chấp nhận | Gợi ý lời nói được chấp nhận khi gửi thành công. Chưa có xác nhận phát cho từng lệnh trong log cũ. | Liên kết yêu cầu, chấp nhận và hiển thị/phát bằng `hint_id`. Thiếu xác nhận thì số đã phát là `null`. |
| Thời lượng | Quiz và khám phá có thể tạm dừng đồng hồ, Lesson Graph chạy liên tục. 26 phiên thiếu múi giờ. | Đo tổng, tính thời gian hoạt động khi đọc. Chuẩn hóa kiểu thời gian và truy vấn Web. |
| Video | Web gán `recorded_at` lúc lưu metadata. Video có thể nghỉ riêng. | Căn từng đoạn với phiên. Giữ metadata phân quyền và xóa. |
| Chất lượng | Kính có thể xóa đệm khi đổi mục tiêu. Tải đủ tệp vẫn có thể thiếu mẫu. | Ghi khoảng thiếu và nguyên nhân riêng với đồng bộ. |
| Quyền sửa | Nhãn có thể qua nhiều lần thử. | Giữ hai mảng. Chuyên gia sửa hoặc xóa mềm nhãn. Giữ cảnh báo máy. |

**Thử trên kính** · Tháo kính, mất tracking, mất mạng, đổi trẻ, ghi đồng thời tracking, POV và mic.

### Phạm vi thay đổi so với Firestore hiện tại

| Đường dẫn hiện có | Thay đổi khi áp dụng |
|---|---|
| `sessions/{session_id}` | Giữ khóa và bài. Tách `duration`, `completion_status`, `score`, `evaluation` theo nguồn. `lesson_events` thay `node_logs`, `quest_logs` và các map tương ứng. |
| `sessions/{session_id}/lesson_events/{event_id}` | Ba loại bài dùng chung. Giữ ID khi gửi bù. |
| `sessions/{session_id}/runtime/tts_cache` | Giữ đường dẫn hiện tại và bổ sung document cùng cấp `lesson_snapshot`. |
| `lessons`, `child_profiles`, `child_phrase_sets` | Chỉ lấy cấu hình đã áp dụng. |
| `skill_assessments`, `skills` | Giữ danh mục và liên kết mới. Xóa đánh giá sau phiên của phiên cũ. |
| RTDB `live_sessions`, `behavior_snapshots` | Giám sát qua RTDB. Storage giữ tệp, Firestore giữ metadata. |

<a id="pham-vi-gon"></a>

## Phạm vi sau khi so với checklist

**Triển khai** · `runtime/lesson_snapshot` lưu cấu hình, `lesson_events` lưu diễn biến. Web tính báo cáo khi đọc. Giữ `behavior_logs[]`, `auto_alerts[]`, `recording` và tối đa một tệp tracking qua `telemetry_file`.

```text
sessions/{session_id}
│   behavior_logs[]                  Giữ mảng nhãn và bổ sung khóa liên kết khi biết
│   auto_alerts[]                    Giữ cảnh báo gốc của máy
│   recording                        Giữ metadata video Web nếu có ghi
│   telemetry_file                    Bổ sung theo FEAT-14 khi có file tracking
│   execution.status và review.status Tách kết quả kính và kết luận chuyên gia
├── runtime/lesson_snapshot           Thêm cấu hình thật mà kính áp dụng
├── runtime/tts_cache                 Giữ khi bài sử dụng
└── lesson_events/{event_id}          Thêm mốc node con, nhánh, phản hồi, hỗ trợ và điều khiển
```

### Quyết định triển khai

**Chuẩn triển khai** · Dùng cây trên và bảng dưới. Các collection mở rộng ở mục 2–3 chỉ để đối chiếu.

| Quyết định | Trường hoặc cấu trúc | Cách lưu |
|---|---|---|
| **Giữ mảng** | `behavior_logs[]`, `auto_alerts[]` | Checklist dòng 68. Điền mã nhiệm vụ, `attempt_id` nếu biết, `alert_id` khi nối cảnh báo. Chuyên gia chỉ sửa nhãn. |
| **Dùng log có sẵn** | `activities/{activation_id}` | Ghi vào, ra, lặp và chuyển cạnh trong `lesson_events` với `activation_id`. Node con thêm `parent_activation_id`. Chỉ tách sau khi đo chi phí đọc. |
| **Giữ mã lần thử** | `attempt_id`, `attempts/{attempt_id}` | Checklist dòng 39–43 yêu cầu phân biệt từng lần thử. Cho nguồn có ranh giới rõ, ghi sự kiện mở, phản hồi và kết thúc cùng `attempt_id`. Có thể dựng bảng lần thử khi xuất. Chỉ cần document riêng khi có luồng đọc hoặc sửa độc lập. |
| **Tính khi đọc hoặc xuất** | `summary.*`, `attempt_index`, `response_ms`, `completion_ms`, `active_seconds` | Tính từ cấu hình và log. Giữ thời lượng đo trực tiếp cùng đơn vị. Thiếu bằng chứng thì để trống. |
| **Bỏ chỉ số chưa thể quan sát** | `summary.exploration.steps_viewed` | Chỉ đếm bước đã trình chiếu. Hướng camera chưa chứng minh trẻ đã xem. |
| **Một danh sách cho Quiz** | `planned_items[]` | Quiz lưu câu và đáp án theo thứ tự hiển thị. Graph lưu tiêu chí thực. Chỉ tham chiếu bản bất biến. |
| **Đối soát ngay trong nhật ký** | `recording`, `telemetry_file`, `lesson_events` | Mỗi nguồn gửi một sự kiện `SOURCE_SEALED` khi đóng luồng. Máy chủ đối chiếu thứ tự sự kiện và các tệp đã xác nhận theo mục 3.9. Hàng đợi gửi bù nằm trên thiết bị. |
| **Hoãn các khóa không có nguồn** | `previous_session_id`, `resume_of_activation_id`, `branch_id`, `iteration_index` | Khi đổi bài, chỉ nối hai phiên qua sự kiện có xác nhận. Dùng khóa lượt tiếp tục, nhánh và số vòng khi runner thực sự cung cấp. Vẫn phải ghi chuyển nhánh mỗi lần, kể cả khi chỉ có node nguồn và đích. |
| **Đối soát sau phiên** | `data_quality.tracking_gap_ms`, `data_quality.missing_files`, số đo FPS, độ trễ và nhiệt | Giữ khoảng thiếu, số mẫu và xác nhận gửi bù. Tổng hợp sau phiên. Ghi hiệu năng vào biên bản thiết bị. |
| **Chuẩn hóa thời gian** | `start_time`, `finish_time` | Dùng Firestore `Timestamp` ngay từ phiên đầu. Đổi truy vấn lịch sử, báo cáo và chỉ mục cùng lúc. |

### Một lần thử cần lưu gì nếu chưa tách collection?

Ví dụ cần bổ sung vào Quiz. Trong `lesson_events`, cùng `activation_id = act_01` và `attempt_id = try_01`, mỗi sự kiện có ID riêng.

| Mốc từ đầu phiên | Sự kiện | Bằng chứng |
|---|---|---|
| 12.000 ms | `ATTEMPT_STARTED` | Câu sẵn sàng nhận đáp án. |
| 14.100 ms | `RESPONSE_OBSERVED` | Chọn đáp án thứ hai, ghi `response.selected_index = 1`. |
| 14.200 ms | `ATTEMPT_ENDED` | Kính chấm sai. |

Ghép theo ID lần thử. Phản hồi sau **2.100 ms**, hoàn thành sau **2.200 ms**. Thiếu mốc phản hồi thì giữ kết quả, để trống độ trễ. Gửi bù cùng ID chỉ tính một lần.

### Ranh giới của lần thử

Bài giữ tay hai giây. Thả ở 0,8 giây rồi chạm lại trong cùng cơ hội tính hai thao tác, một lần thử. Chỉ cấp ID mới khi mở cơ hội khác. Chưa rõ ranh giới thì ghi thao tác, để trống số lần thử.

### Các thay đổi lớn vẫn cần giữ

- **Mục 1 và 3.** Ghi cấu hình thật, node con, nhánh, ID lần thử, phản hồi, trợ giúp đã hiển thị hoặc phát và kết quả điều chỉnh theo nguồn. Mức hỗ trợ cần thống nhất với chuyên gia. Lưu bằng chứng gốc ngay khi đo được.
- **Mục 2.** Ghi mốc, độ hợp lệ và tọa độ tracking. Tách hướng đầu và mắt. Thu khớp tay, mắt, âm thanh riêng khi đủ điều kiện và được phép. Căn mốc camera ngoài.
- **Mục 5 và 6.** Lưu bền trên kính, nháp trên Web. Gửi bù, kiểm tra thiếu và trùng. Xuất đủ trang, giữ ID nối bảng.

**Căn cứ đối chiếu** · [Nhiệm vụ và hỗ trợ](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md#L39) · [Giữ mảng nhãn](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md#L68) · [Chốt phiên](../../../VRA-web/src/actions/expert.ts#L539) · [Báo cáo](../../../VRA-web/src/lib/session-reporting.ts#L349) · [Đồng bộ và kiểm tra](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md#L94)

## 2. Phương án mở rộng để đối chiếu

> **Cây mở rộng đã hoãn.** Dùng [phạm vi tối giản](#pham-vi-gon) để triển khai. Hai ví dụ YAML tách phiên và báo cáo.

### Cách đọc dấu thay đổi

| Ký hiệu | Ý nghĩa khi so với Firestore hiện tại |
|---|---|
| **[MỚI]** | Thêm trường, document hoặc collection. |
| **[ĐỔI]** | Đổi tên, vị trí, kiểu, đơn vị hoặc ý nghĩa. |
| **[MỞ RỘNG]** | Bổ sung tại đường dẫn hiện có. |
| Không có dấu | Giữ nguyên. |

Trong ví dụ YAML, đọc dấu ở cuối mỗi dòng. Dấu của nhóm và của từng trường con có thể khác nhau. Chẳng hạn `execution` gom trạng thái thực thi, còn `execution.stop_reason` bổ sung lý do dừng bài.

### Cây mở rộng để tham khảo

```text
sessions/{session_id}                    Thông tin phiên, kết quả thực thi và đánh giá
├── runtime/lesson_snapshot              [MỚI] Cấu hình thực tế lúc bắt đầu
├── runtime/tts_cache                    Cấu hình giọng nói hiện có
├── activities/{activation_id}           [MỚI] Tách lượt chạy từ node_logs, mở rộng cho cả ba loại bài
├── attempts/{attempt_id}                [MỚI] Mỗi cơ hội trẻ phản hồi
├── lesson_events/{event_id}             [MỞ RỘNG] Liên kết lần thử và bổ sung sự kiện
├── behavior_logs/{log_id}               [ĐỔI] Chuyển từ mảng behavior_logs[] sang từng document
├── auto_alerts/{alert_id}               [ĐỔI] Chuyển từ mảng auto_alerts[] sang từng document
└── files/{file_id}                      [MỚI] Quản lý tracking, âm thanh và video từng file
```

Document chính lưu thông tin tra cứu. Dùng `lesson_graph`, `graph_id`, `run_id`. Giữ `lesson_version` để truy vết học liệu.

<a id="document-goc"></a>

### Document chính

Phiên thực hành giả lập đã đồng bộ. ID minh họa, `<Timestamp>` là kiểu Firestore.

```yaml
child_profile_id: "child_01"
hosted_by: "expert_01"
device_id: "device_01"

lesson_id: "lesson_handwashing"
lesson_name: "Rửa tay"
lesson_version: "1.0.0"
level_index: 2
level_name: "Mức 2"
type: "practical"
runtime: "lesson_graph"           # [MỚI] Lưu trực tiếp loại bộ chạy trên phiên
graph_id: "handwashing"           # [ĐỔI] Bỏ tiền tố cũ của mã graph
run_id: "run_01"                  # [ĐỔI] Bỏ tiền tố cũ của mã lượt chạy

start_time: <Timestamp>           # [ĐỔI] Chuẩn hóa thành Timestamp
finish_time: <Timestamp>          # [ĐỔI] Chuẩn hóa thành Timestamp
elapsed_seconds: 420              # [MỚI]

execution:                        # [ĐỔI] Tách trạng thái thực thi khỏi đánh giá
  status: "completed"             # [ĐỔI] Dùng kết quả thực thi từ kính
  stop_reason: null               # [MỚI]

review:                           # [ĐỔI] Gom phần chuyên gia chốt phiên
  status: "success"               # [ĐỔI] Tách kết luận khỏi completion_status
  score: 8                        # [ĐỔI] Chỉ lấy điểm do chuyên gia chấm
  evaluation: "Trẻ hoàn thành hai nhiệm vụ sau khi được hỗ trợ."  # [ĐỔI] Từ evaluation

finalized_at: <Timestamp>         # [MỚI]
sync_status: "synced"             # [MỚI]
data_quality:                     # [MỚI]
  status: "partial"               # [MỚI]
  tracking_gap_ms: 1200           # [MỚI]
  missing_files: 0                # [MỚI]
  checked_at: <Timestamp>         # [MỚI]
```

### Đầu ra báo cáo do Web tính

Web tính `active_seconds` và `summary` từ cấu hình và nhật ký. Ví dụ 420 giây gồm 30 giây nghỉ đã xác nhận.

```yaml
active_seconds: 390
summary:
  tasks:
    planned_count: 8
    completed_count: 7
    assisted_count: 2
    skipped_count: 1
    not_reached_count: 0
    failed_count: 0
    excluded_count: 0
  attempts_total: 11
  hints_accepted: 3
  hints_delivered: 2
```

### Quy tắc ghi phiên và dựng báo cáo

| Nhóm | Bên ghi và quy tắc |
|---|---|
| Định danh | Giữ `child_profile_id`, `hosted_by`, `device_id` và thông tin bài trên phiên. Web lấy `session_id` từ đường dẫn, thêm `session_id` khi xuất. |
| Bài học | `type` dùng `theoretical`, `quiz`, `practical`. `runtime` tương ứng là `exploration`, `quiz`, `lesson_graph`. Web xác định khi mở bài, kính xác nhận khi chạy. `run_id` và `graph_id` chỉ áp dụng cho Lesson Graph. |
| Thời gian | `start_time` và `finish_time` là giờ tuyệt đối. Chỉ kính xác nhận `finish_time`. Kính đo `elapsed_seconds` kể cả lúc nghỉ. Web tính `active_seconds`. |
| Thực thi | Kính ghi `execution.status` theo vòng đời, ví dụ `running`, `paused`, `completed`, `cancelled`, `failed`. Ghi lý do dừng riêng. Khi thiếu xác nhận kết thúc từ kính, lưu trạng thái chưa xác định kèm nguồn bằng chứng. |
| Tổng hợp | Web tính `summary` khi đọc hoặc xuất. Dùng `null` khi thiếu dữ kiện, chỉ dùng 0 khi xác nhận được giá trị 0. |
| Đánh giá | `hosted_by` chốt `review.status` và `review.score` từ 0–10. Web đặt `finalized_at` và tăng bộ đếm phiên một lần. Đếm kỹ năng đã chấm từ `items[]` trong `skill_assessments/post_{session_id}` khi đọc. |
| Đồng bộ và chất lượng | `sync_status` theo dõi tải lên. `data_quality` kiểm tra chất lượng riêng. Ví dụ đủ tệp nhưng thiếu 1,2 giây tracking. |

**Thời lượng.** Kính đo `elapsed_seconds`. Web suy ra `active_seconds` khi đủ mốc nghỉ.

**[HOÃN]** `previous_session_id` cần xác nhận đổi bài cùng trẻ.

### Cách tính theo loại bài

| Loại | Đơn vị hoạt động | Kết quả tổng hợp |
|---|---|---|
| Khám phá | Một bước trình chiếu. Chỉ mở lần thử khi cần phản hồi. | Báo cáo trạng thái phiên và số bước đã trình chiếu. |
| Quiz | Mỗi phần tử của `planned_items[]` là một câu. Lấy lựa chọn và kết quả từ sự kiện cùng lần thử. | `summary.quiz.planned_count` là số phần tử của danh sách. Đếm riêng câu đúng, sai, bỏ qua và chưa mở. Độ chính xác bằng số đúng chia cho số đúng cộng số sai. Mẫu số bằng 0 thì để trống. |
| Lesson Graph | Ghi cả node điều khiển, node con và vòng lặp. Chỉ chấm nhiệm vụ có tiêu chí. | **[MỚI]** `summary.tasks` gộp theo mã nhiệm vụ. Hoàn thành gồm cả có hỗ trợ. Tách ngoài nhánh, chưa tới, bỏ qua và thất bại. |

## 3. Đặc tả từng trường và căn cứ

> Tra cây mục 2, rồi xem nguồn và quyền ghi. **Mới B** và **Mới C** cần tín hiệu hoặc quyết định mới. YAML minh họa khi đủ dữ liệu.

### 3.1. Cách đọc và mức độ sẵn sàng

**Quyết định quan trọng nhất** · Có thể triển khai trước kết quả máy, đánh giá, cấu hình và nhật ký có bằng chứng. Chỉ bật đếm lần thử trên tương tác đã định nghĩa được lúc mở và đóng. Hãy đọc [quy tắc từng loại tương tác](#quy-tac-lan-thu) trước khi dùng `attempts_total` để so sánh các phiên.

| Mã | Bằng chứng cho trường | Cách triển khai |
|---|---|---|
| Giữ | Đã có | Dùng lại. |
| **[ĐỔI]** | Có tín hiệu tương ứng | Đổi kiểu, vị trí hoặc nghĩa. |
| **[MỚI] A** | Đã có nguồn hoặc công thức | Bổ sung ghi, xác thực hoặc tính tổng. |
| **[MỚI] B** | Cần tín hiệu tại nguồn | Sửa runner, Web, Agent hoặc bộ ghi. Thiếu tín hiệu thì để trống. |
| **[MỚI] C** | Phụ thuộc phần cứng, quyền thu hoặc quy tắc chuyên môn | Chỉ bật khi đủ điều kiện. |

**Mới A/B/C** và **Đổi** dùng chung cho các bảng. Đường dẫn tương đối từ document đang xét.

- `str` chuỗi, `int` số nguyên, `num` số hữu hạn, `bool` đúng/sai, `ts` Firestore Timestamp, `map` object, `T[]` danh sách. `?` cho phép thiếu hoặc chưa rõ. Chỉ ghi khi áp dụng. Đang chạy có thể thiếu mốc cuối. `{id}` là khóa document.
- ID chi tiết duy nhất trong phiên, trùng ID document nếu ghi lặp. Khi xuất bảng rời, lấy từ phiên mã trẻ ẩn danh, bài, phiên và khóa liên kết.
- Ghi `0` khi đo được 0. Dùng `null` khi chưa rõ. Bỏ nhóm không áp dụng. Thiếu bằng chứng thì không gán 0.
- **Căn cứ** gồm [mã và tài liệu ở mục 5](#nguon) cùng mẫu mục 1. Tên mới, tập giá trị mới và thứ tự ghi dưới đây là đề xuất. Nhóm **Mới C** cần được chốt trước khi đưa vào hợp đồng dùng chung.

<a id="phien"></a>

### 3.2. `sessions/{session_id}` · document chính

**Mốc ghi** · Web cấp ID và chốt đánh giá. Kính ghi theo lượt trong Lesson Graph. Quiz và khám phá cần chuyển từ đệm RAM sang ghi bền để gửi bù. Một số khóa có thể thiếu trước khi nhận bản ghi từ kính.

#### Định danh và bài học

| Trường | Kiểu | Thay đổi | Nguồn, thời điểm ghi và ràng buộc |
|---|---|---|---|
| `session_id` | str | **Đổi** | Lấy ID từ đường dẫn cho Web, kính, hàng đợi và gói xuất. Bỏ bản sao trên phiên. |
| `child_profile_id` | str | Giữ | Web xác minh trẻ lúc mở hoặc chốt sớm. Kính nhận qua ghép phiên. Từ chối gửi bù sai trẻ. |
| `hosted_by` | str | Giữ | UID người phụ trách phiên. Web chỉ cho phép người có UID này chốt phiên. |
| `device_id` | str? | Giữ | Kính ghi khi tạo phiên. Có thể thiếu khi Web tạo trước. Loại khỏi gói ẩn danh. |
| `lesson_id`, `lesson_name` | str | Giữ | ID và tên bài lúc chạy. Chờ kính xác nhận nếu Web chốt trước. |
| `level_index`, `level_name` | int?, str? | Giữ | Giữ chỉ số và tên Unity đã nạp. |
| `lesson_version` | str? | Giữ | Chỉ ghi phiên bản kính xác nhận đã chạy. |
| `type` | str | Giữ | Ba giá trị ở mục 2. Ghi bộ chạy ở `runtime`. |
| `runtime` | str? | **Mới A** | Kính xác nhận `lesson_graph`, `quiz` hoặc `exploration` khi vào scene. |
| `graph_id`, `run_id` | str? | **Đổi** | Chỉ dùng cho graph. Lấy từ metadata và lượt chạy, bỏ tiền tố phiên bản cũ. |
| `updatedAt` | ts? | **Đổi** | Thời điểm Web cập nhật document. |
| `previous_session_id` | str? | **Mới B** | Chỉ nối khi xác nhận đổi bài cùng trẻ. ID ghép kính chưa đủ. |

#### Vòng đời, thời gian và đánh giá

| Trường | Kiểu | Thay đổi | Nguồn, thời điểm ghi và ràng buộc |
|---|---|---|---|
| `start_time`, `finish_time` | ts, ts? | **Đổi** | Ghi và truy vấn bằng Firestore `Timestamp`. Để trống `finish_time` tới khi kính xác nhận, kể cả khi Web chốt trước. |
| `elapsed_seconds` | num? | **Mới B** | Kính đo từ đầu phiên bằng đồng hồ liên tục, kể cả tạm dừng. Để trống nếu thiếu mốc đo. |
| `execution.status` | str | **Đổi** | Kính ghi `running`, `paused`, `completed`, `cancelled`, `failed`. Web chốt sớm có thể dùng `unknown`. Giữ trạng thái gốc theo bộ chạy trong sự kiện. |
| `execution.stop_reason` | str? | **Mới B** | Chỉ ghi nguyên nhân đã xác nhận. Mất kết nối và có lệnh dừng đều có thể xảy ra trước khi biết bài đã dừng hay chưa. |
| `review.status` | str? | **Đổi** | Chuyên gia chọn `success` hoặc `failed`. Giữ riêng `execution.status`. |
| `review.score` | num? | **Đổi** | Chuyên gia chấm 0–10 trên Web, độc lập với kết quả Quiz. |
| `review.evaluation` | str? | **Đổi** | Nhận xét khi chốt. |
| `review.notes` | str? | **Đổi** | Ghi chú tự do của phiên, tách khỏi nhận xét lúc chốt. |
| `finalized_at` | ts? | **Mới A** | Server Web đặt một lần khi chốt. Giữ nguyên khi sửa và gửi bù. |

**Chốt một lần.** Web chỉ tăng `child_profiles.sessionCount` khi đặt `finalized_at` lần đầu trong cùng giao dịch. Kiểm thử cả hai thứ tự gửi.

#### Chỉ số tính khi đọc hoặc xuất

**[TÍNH KHI ĐỌC]** Chỉ xuất chỉ số khi đọc hoặc báo cáo. Đánh dấu tạm thời trong lúc gửi bù.

| Trường trong `summary` | Kiểu | Thay đổi | Điều kiện và công thức |
|---|---|---|---|
| `quiz.planned_count`, `tasks.planned_count` | int? | **Đổi** | Quiz đếm số câu trong `planned_items[]`. Lesson Graph đếm các `task_id` phân biệt có tiêu chí đánh giá trên đường thực hiện, loại nhiệm vụ chỉ thuộc nhánh bị loại. |
| `quiz.correct_count`, `quiz.incorrect_count` | int? | **Mới A** | Mỗi câu một kết quả. Quiz khóa sau lần nộp đầu. |
| `quiz.skipped_count`, `quiz.not_reached_count` | int? | **Mới A/B** | Tách bỏ qua có xác nhận và chưa mở. Chờ đủ log để kết luận. |
| `tasks.completed_count`, `tasks.skipped_count` | int? | **Mới A** | Mỗi `task_id` một kết quả. Ưu tiên hoàn thành, nếu chưa xong dùng kết luận cuối. Bỏ qua cần xác nhận. |
| `tasks.assisted_count` | int? | **Mới B** | Đếm mỗi nhiệm vụ đã hoàn thành có hỗ trợ được xác nhận một lần. Nếu thiếu bằng chứng để phân loại thì để trống tổng này. |
| `tasks.not_reached_count` | int? | **Mới B** | Đếm nhiệm vụ chưa tới trên nhánh dự kiến đã xác định. |
| `tasks.failed_count`, `tasks.excluded_count` | int? | **Mới B** | Tách thất bại và ngoài nhánh. Cần mã nhiệm vụ trong snapshot. |
| `attempts_total` | int? | **Mới C** | Đếm ID cơ hội phản hồi hợp lệ, loại thao tác và lượt vào node. |
| `hints_accepted` | int? | **Mới A** | Loại trùng mã lệnh trong lượt chạy. Ghi phạm vi quan sát nếu thiếu kênh. |
| `hints_delivered` | int? | **Mới B** | Đếm `hint_id` đã hiển thị hoặc bắt đầu phát. Thiếu xác nhận kênh bắt buộc thì tổng là `null`. |

#### Quy tắc tính báo cáo

- **Thời gian hoạt động.** `active_seconds` bằng `elapsed_seconds` trừ hợp các khoảng nghỉ đã xác nhận. Kết quả từ 0 đến `elapsed_seconds`. Thiếu cặp nghỉ và tiếp tục thì để trống.
- **Nhiệm vụ.** Mỗi `task_id` tính một lần kể cả lượt lặp và node con. Sai hai lần rồi đúng tính một nhiệm vụ xong và ba `attempt_id`. Tỷ lệ hoàn thành bằng `completed_count` chia `planned_count`.
- **Nhánh.** Đếm riêng `excluded_count` ngoài đường đã chọn. Dừng sớm vẫn tính nhiệm vụ dự kiến chưa mở. Bỏ qua cần xác nhận, thất bại cần kết luận cuối. Thiếu nhánh, kết quả, mốc đóng hoặc mẫu số bằng 0 thì để trống chỉ số liên quan.
- **Hỗ trợ.** Đếm mỗi nhiệm vụ hoàn thành vào `tasks.assisted_count` một lần khi có `HINT_STARTED` xác nhận hiển thị, bắt đầu phát hoặc chuyên gia xác nhận trợ giúp trực tiếp cho nhiệm vụ trước khi xong. Chấp nhận lệnh chỉ tăng `hints_accepted`. Để trống `assistance_level` tới khi duyệt thang.

<a id="cau-hinh"></a>

### 3.3. Cấu hình thực thi

**Đường dẫn** · `sessions/{session_id}/runtime/lesson_snapshot`. Đọc `lesson_id`, `lesson_version`, `graph_id` từ phiên cha. Kính xác nhận và giữ cố định khi mở bài. Chỉ lưu cấu hình đã bật.

**[MỚI]** Kính ghi `runtime/lesson_snapshot` trước bước đầu, sau khi component áp dụng mặc định. `-1` có thể dùng thiết lập cục bộ, ở node khác `-1` tắt timeout.

| Trường | Kiểu | Mức | Nguồn và ràng buộc |
|---|---|---|---|
| `captured_at`, `scene_name`, `app_version`, `device_model` | ts, str, str, str | **Mới A** | Ghi mốc chụp, scene, ứng dụng và thiết bị. |
| `lesson_voice_revision`, `child_phrase_revision` | int?, int? | **Đổi** | Lấy hai phiên bản cấu hình lời thoại lúc mở bài. Các sự kiện graph hiện đã ghi hai giá trị này. |
| `initial_volume` | num? | **Mới A** | Giá trị thực lúc mở. Không suy ra dB từ mức volume trong ứng dụng. |
| `quiz.intro_delay_s`, `quiz.sound_gap_s`, `quiz.end_delay_s` | num? | **Mới B** | Độ trễ sau mặc định, tính bằng giây khi dùng. |
| `exploration.camera_move_speed`, `exploration.sound_to_description_gap_s` | num? | **Mới B** | Giá trị sau giới hạn tốc độ của bộ điều khiển. |
| `planned_items[]` | map[] | **Mới B** | Quiz chỉ giữ `question:str` và `answers:str[]` theo thứ tự hiển thị. Graph và khám phá dùng `activity_id:str`, `kind:str`, `index:int`, `task_id:str?`, `criterion_ref:str?`. Cùng nhiệm vụ dùng chung `task_id`. |
| `graph_asset_ref`, `graph_hash` | str? | **Mới C** | Chỉ dùng khi phục dựng được graph bất biến gồm node, cạnh, điều kiện, cấu hình lồng và ràng buộc. Hash chỉ đối chiếu. Hiện thiếu kho này. |
| `capture_sources[]` | map[] | **Mới C** | Mỗi nguồn có `kind:str`, `enabled:bool`, `expected:bool`, `target_hz:num?`. Kết hợp cấu hình, khả năng thiết bị và phạm vi được phép thu. Chỉ đánh dấu dự kiến khi nguồn được yêu cầu và đã bật. |

Giữ `runtime/tts_cache` của Web. `config` chỉ mô tả giọng nói. Loại token và thông tin ghép kính khỏi snapshot và gói xuất. Cố định cấu hình đầu bài, ghi thay đổi trong log. `previous_session_id` cần xác nhận.

**Nguồn** · [nạp thông tin lúc mở bài](../../Assets/Project/Scripts/Gameplay/WaitingArea/SceneMenuController.cs#L117), [giá trị mặc định](../../Assets/Project/Scripts/Core/Models/LessonParameters.cs#L12) và [cấu hình giọng nói của Web](../../../VRA-web/src/lib/tts-session.ts#L107).

#### Cách xác minh snapshot

1. Tại scene, đọc giá trị sau khi bộ điều khiển áp dụng cấu hình. Quiz cần đối chiếu từng nút trả lời với cấu hình đã nạp. Khám phá cần ghi tốc độ đã qua giới hạn. Graph cần phân biệt thời gian chờ node với thời gian nhắc khi im lặng. Trường `default_lesson_params` từ hồ sơ chỉ là một trong các đầu vào.
2. **[MỚI B]** Quiz đọc `QuizConfig` sau khi [nạp câu hỏi](../../Assets/Project/Scripts/Gameplay/Quizzes/Controllers/QuizController.cs#L181). Giữ thứ tự chạy và [thứ tự nút hiển thị](../../Assets/Project/Scripts/Gameplay/Quizzes/UI/QuizUIController.cs#L74). `activity_id` là vị trí câu từ 0 trong `planned_items[]`, dạng chuỗi. Kính [chấm khi trẻ trả lời](../../Assets/Project/Scripts/Gameplay/Quizzes/Controllers/QuizController.cs#L310) và gửi kết quả qua `ATTEMPT_ENDED`. Xuất theo vị trí câu và `response.selected_index`.
3. **[MỚI B] Graph.** `graph.nodes[]` giữ `node_id:str`, `timeout_s:num?`, `binding_ids:str[]`, `hints_enabled:bool?`, `reminder_interval_s:num?`. Giữ cấu hình dự kiến của nhánh chưa chạy. Ghi giá trị chỉ biết khi vào node trong sự kiện.
4. **[MỚI B] Căn giờ.** Đọc `clock_origin_utc:ts` và `clock_origin_ms:int` cùng lúc để nối UTC với đồng hồ kính. Căn lại sau khởi động. Đánh dấu đoạn chưa nối, tách giờ gửi và nhận.

<a id="doi-chieu-con"></a>

### Đối chiếu trường của từng collection con

`attempts.binding_id` giữ nguồn thao tác. `attempts.response` bổ sung phản hồi. Tệp kế thừa metadata từ `recording` trên phiên.

| Đường dẫn dưới phiên | **[MỚI]** Trường bổ sung | **[ĐỔI]** Đổi tên hoặc chuyển nơi lưu | Giữ tại chỗ |
|---|---|---|---|
| `runtime/lesson_snapshot` | Cấu hình, bước, nhánh, hash graph, cảm biến theo mục 3.3. | Phiên bản lời thoại khi mở bài. | — |
| `activities/{activation_id}` | `activity_id`, `kind`, `parent_activation_id`, `resume_of_activation_id`, `branch_id`, `iteration_index` | Từ `node_logs[]` lấy `activation_id` làm khóa lượt. Giữ `run_id`, `node_id`, `node_type`, `status`, `completion_channel`. Đổi `entered_at_utc` và `exited_at_utc` thành `entered_at` và `exited_at` khi xuất. | — |
| `attempts/{attempt_id}` | `attempt_id`, `activity_id`, `attempt_index`, `started_at`, `ended_at`, `response`, `outcome`, `response_ms`, `completion_ms`, `assistance_level` | Dùng `activation_id` và `binding_id` từ kính khi có. | — |
| `lesson_events/{event_id}` | **`activity_id`**, **`attempt_id`**, **`hint_id`**, **`source`**, **`received_at`**, **`sequence`**, **`payload`** | `occurred_at_utc` → `occurred_at` kiểu Timestamp. `elapsed_seconds` → `elapsed_ms` sau khi căn giờ phiên. | `event_id`, `event_type`, `run_id`, `node_id`, `activation_id`, `binding_id`, `command_id` và ngữ cảnh khi có. |
| `behavior_logs/{log_id}` | `attempt_id` cho lần thử, `alert_id` cho cảnh báo. | Giữ `behavior_logs[]`. Mỗi nhãn có mã, thời gian, người gán, ghi chú, sửa và xóa mềm. | — |
| `auto_alerts/{alert_id}` | — | Giữ `auto_alerts[]`. Cấp ID ổn định và khóa liên kết khi tạo. | — |
| `files/{file_id}` | `file_id`, `kind`, mốc căn giờ từng đoạn `session_start_ms`, `session_end_ms`, `media_start_ms`. | Giữ `storage_path`, `mime_type`, `size_bytes`, `status`, `recorded_by`, `audio_mode` và metadata phát, xóa từ `recording`. | — |

<a id="luot-chay"></a>

### 3.4. `activities/{activation_id}` · lượt kích hoạt

**[DỰNG TỪ SỰ KIỆN]** Mỗi lượt kích hoạt tương ứng một dòng xuất. Lấy mốc vào, ra, khóa cha và chuyển nhánh từ log. Thiếu mốc ra thì để trống.

**[MỚI] Bảng xuất.** Vào bước mở lượt. Rời, hủy hoặc lỗi đóng lượt. Kính cấp ID riêng mỗi vòng. Ghi lúc mở câu Quiz và giới thiệu đối tượng khám phá.

| Trường | Kiểu | Thay đổi | Nguồn và điều kiện |
|---|---|---|---|
| `activation_id` | str | **Đổi** | Giữ ID node, cấp mới cho Quiz và khám phá. Xuất cùng dữ liệu chi tiết. |
| `activity_id` | str | **Mới B** | Giữ mã qua vòng lặp. Graph dùng ID node. Quiz dùng vị trí từ 0 trong `planned_items[]` dạng chuỗi. |
| `kind` | str | **Mới A** | `node`, `question` hoặc `exploration_step` theo bộ chạy. |
| `run_id`, `node_id`, `node_type`, `node_name`, `node_index` | str?, str?, str?, str?, int? | **Đổi** | Giữ ngữ cảnh Graph. Chỉ số hiển thị có thể đổi. |
| `parent_activation_id` | str? | **Mới B** | Node con nhận ID lượt cha. Node chính để trống. |
| `resume_of_activation_id` | str? | **Mới B** | Chỉ nối khi runner xác nhận tiếp tục. Tên và thứ tự chưa đủ. |
| `branch_id`, `iteration_index` | str?, int? | **Mới B** | Ghi cạnh lúc chọn nhánh, đếm vòng từ 0. |
| `entered_at`, `exited_at` | ts, ts? | **Đổi** | Giữ hai mốc UTC. Bổ sung ở node con, Quiz và khám phá. |
| `status`, `completion_channel` | str, str? | **Đổi** | Giữ kết quả và kênh hoàn thành. Ghi mã gốc lúc đóng. Chấm trẻ theo phản hồi. |
| `duration_seconds`, `elapsed_seconds` | num?, num? | **Đổi** | Giữ thời lượng và mốc nguồn. Chỉ quy đổi khi đã căn giờ. |
| `event_id`, `lesson_id`, `graph_id`, `session_id` | str? | **Đổi** | Dùng khóa có thật. ID cha phải khớp đường dẫn. |

**[Bổ sung lớn] Node con và nhánh.** Ghi ngay khi mở, đóng, hủy node con và chọn cạnh. Nhánh song song bị hủy do nhánh khác đã xong thì không tính sai.

<a id="quy-tac-lan-thu"></a>

### 3.5. `attempts/{attempt_id}` · lần thử có bằng chứng

**[GIỮ ID, HOÃN COLLECTION]** Mỗi nhóm sự kiện cùng `attempt_id` tạo một dòng xuất. Giữ ID riêng từng sự kiện.

`activities` mô tả bước đang chạy. `lesson_events` ghi thao tác. Chỉ dựng `attempts` khi biết mốc mở và đóng cơ hội phản hồi.

**[MỚI] Quy tắc nghiệp vụ.** Một dòng trong bảng xuất biểu diễn một cơ hội phản hồi được bộ chạy mở và đóng theo quy tắc của nhiệm vụ. `attempt_id` do kính tạo và giữ ổn định lúc gửi lại. Mỗi lần thử tham chiếu lượt kích hoạt lúc mở. Các sự kiện bên trong giữ cả mã lần thử và mã lượt thực tế tại thời điểm phát sinh.

| Loại tương tác | Tín hiệu thực tế | Giới hạn và thay đổi cần làm |
|---|---|---|
| Quiz | Mở câu, nhận chỉ số lựa chọn và cờ bỏ qua. Bộ điều khiển khóa câu khi đã xử lý. | **Mới B** · Mở một cơ hội khi câu sẵn sàng trả lời. Đóng ở lần nộp hợp lệ đầu hoặc bỏ qua. Ghi trước khi đổi câu. Khi bỏ qua, Unity truyền đáp án đúng để cập nhật UI, phải lưu `response = null`. |
| Chạm, bấm, giữ | Thả sớm có thể đặt lại bộ đếm. | **Mới C** · Xác định mốc cho phép, thử lại và đóng. Thiếu mốc thì ghi chạm, thả hoặc reset. Không đếm theo collider hay khung hình. |
| Giọng nói | Kính xác nhận khớp. Agent xử lý lời nói, hủy và lỗi. | **Mới C** · Tách phát ngôn, lỗi STT và cơ hội. Loại lỗi kỹ thuật và gói gửi lại khỏi số câu sai. |
| Khám phá, điều khiển | Giới thiệu hoặc điều phối. | Chỉ mở khi cần phản hồi. Loại Wait, Parallel và cổng rẽ nhánh khỏi điểm trẻ. |

| Trường | Kiểu | Thay đổi | Quy tắc ghi |
|---|---|---|---|
| `attempt_id`, `attempt_index` | str, int | **Mới B/C** | ID lần thử và số thứ tự từ 1 theo nhiệm vụ trong phiên. Cấp một lần khi mở. Dùng lại ID nếu chỉ tiếp tục sau nghỉ. |
| `activity_id`, `activation_id` | str, str | **Mới B** | Bước và lượt mở từ `activities/{activation_id}`. Nối các lượt tiếp tục qua sự kiện. |
| `binding_id`, `completion_channel` | str?, str? | **Đổi** | Executor ghi nguồn thực sự hoàn thành và kênh tương ứng. |
| `started_at`, `ended_at` | ts, ts? | **Mới B** | Kính ghi mốc mở và đóng. Thiếu xác nhận kỹ thuật thì chờ đối soát. |
| `response` | map? | **Mới B** | Quiz lưu `selected_index:int` tính từ 0 trong `answers[]` đã hiển thị. Khi bỏ qua, ghi `response = null` dù Unity dùng đáp án đúng để cập nhật giao diện. Thao tác dùng `action:str`, `object_id:str?`. Giọng nói tham chiếu `utterance_id:str` nếu có. |
| `outcome` | str? | **Mới B** | `correct`, `incorrect`, `completed`, `skipped`, `no_response`, `refused`, `unknown`. Chỉ chuyên gia xác nhận từ chối. Timeout kỹ thuật chưa đủ. |
| `end_reason` | str? | **Mới B** | `submitted`, `skip_command`, `timeout`, `interrupted`, `technical_error`. Lỗi thiết bị chưa rõ kết quả thì để `outcome` chưa biết. |
| `response_ms` | int? | **Mới B** | Từ lúc sẵn sàng đến phản hồi hợp lệ đầu tiên theo đồng hồ nguồn. |
| `completion_ms` | int? | **Mới B** | Từ lúc mở đến hoàn thành trên cùng đồng hồ. Nếu loại nghỉ, chỉ trừ khoảng đã xác nhận và ghi cách đo trong snapshot. |
| `assistance_level` | str? | **Mới C** | Để trống đến khi chuyên gia thống nhất thang đánh giá. Vẫn xuất bằng chứng hỗ trợ và kết quả đúng/sai riêng. |

**Ví dụ đếm.** Bài cho thử lại sau khi hết giờ.

| Bước | Lượt kích hoạt | Lần thử | Bằng chứng |
|---|---|---|---|
| `wash_hands` | `act_01` | `try_01` | Hết giờ phản hồi. |
| `wash_hands` | `act_01` | `try_02` | Bài thực sự yêu cầu lại. Có xác nhận gợi ý rồi mới hoàn thành. |
| `wash_hands` | `act_02` | `try_03` | Graph quay lại, mở cơ hội mới. |

Tổng một nhiệm vụ, hai lượt, ba lần thử. Thả rồi chạm lại trong cùng cơ hội vẫn là một lần thử.

<a id="su-kien"></a>

### 3.6. `lesson_events/{event_id}` · dữ kiện theo thời gian

**[MỞ RỘNG]** Giữ loại hiện có, giới hạn khóa `payload` theo sự kiện.

Mỗi thao tác có ID riêng dù cùng `activation_id`. Giữ ID khi gửi bù.

| Trường | Kiểu | Thay đổi | Nguồn và điều kiện |
|---|---|---|---|
| `event_id`, `event_type`, `session_id`, `lesson_id` | str | Giữ | Cấp ID một lần. Khóa cha khớp đường dẫn và phiên. |
| `run_id`, `graph_id`, `node_id`, `node_type`, `node_index`, `activation_id` | str? trừ index int? | Giữ | Chỉ ghi khi có thật. Sự kiện cấp phiên có thể thiếu node. |
| `command_id`, `command`, `binding_id`, `status`, `reason` | str? | Giữ | Gắn lệnh, nguồn hoặc kết quả khi có. Xuyên suốt dùng một ID lệnh. |
| `lesson_voice_revision`, `child_phrase_revision` | int? | Giữ | Giữ phiên bản lời thoại từ audit graph. `launch_token` chỉ kiểm tra khởi chạy, loại khỏi nghiên cứu và gói xuất. |
| `activity_id`, `attempt_id`, `hint_id` | str? | **Mới B** | Chỉ gắn đúng phạm vi. Hỗ trợ ngoài nhiệm vụ có thể thiếu lần thử. |
| `target_activation_id`, `effective_activation_id` | str? | **Mới B** | Ghi một lần ID đích từ lệnh và ID node con thực thi từ executor. |
| `source`, `sequence` | str, int | **Mới B** | Mỗi nguồn (`vr`, `web`, `agent`) đếm liên tục từ 1 theo phiên. Khôi phục khi mở lại. Gửi bù giữ ID và thứ tự. |
| `occurred_at`, `elapsed_ms` | ts, int? | **Đổi** | Đổi từ `occurred_at_utc` và `elapsed_seconds` khi biết gốc giờ. Adapter hiện đo lúc quan sát vòng đời và theo đồng hồ lượt chạy. Sự kiện thao tác mới cần lấy giờ ngay tại nguồn. |
| `received_at` | ts? | **Mới A** | Server giữ lần nhận đầu. Gửi lại giữ nguyên mốc phát sinh. |
| `payload` | map? | **Mới B** | Chỉ nhận khóa của từng loại sự kiện bên dưới. |

**Khóa theo loại trong `payload`.** Tên in đậm là sự kiện mới. ID chung xem bảng trên.

| Mốc | Dữ liệu cần ghi | Bằng chứng hoặc việc phải làm |
|---|---|---|
| Vào/ra node, hủy, tạm dừng, tiếp tục, kết thúc bài, checkpoint, lệnh được chấp nhận/từ chối | Giữ `NODE_ENTERED`, `NODE_COMPLETED`, `NODE_CANCELLED`, `LESSON_PAUSED`, `LESSON_RESUMED`, các loại kết thúc và audit lệnh. | Giữ các sự kiện đã phát. Không mặc định mọi loại khai báo trong code đều đã xuất hiện ở mọi bài. |
| **Mới B** · Mở bài và rẽ nhánh | `SESSION_STARTED`, `LESSON_STARTED`, `EDGE_TAKEN`, `LOOP_ITERATION`. Kính ghi `SESSION_STARTED` với `payload.required_sources:str[]`. Cạnh có `from_activation_id:str`, `to_activation_id:str?`, `from_node_id:str`, `to_node_id:str`, `edge_id:str?`, `condition_result:bool?`, `iteration_index:int?`. | Ghi khi chọn cạnh và mở đích, gồm node con và nhánh song song. Nếu thiếu ID, dùng vị trí cạnh trong graph bất biến. |
| **Mới B** · Hướng dẫn, kích thích và thao tác | `STIMULUS_SHOWN`, `INSTRUCTION_STARTED`, `INSTRUCTION_ENDED`, `INTERACTION`. `content_ref:str?`, `action:str?`, `object_id:str?`, `object_state:map?`, `position_m:num[]?`, `active_hint_ids:str[]?`. | Bổ sung tại trình hiển thị, phát lời và nguồn thao tác. Ghi đúng đối tượng và bối cảnh quan sát được. Nguồn chỉ phát tín hiệu thành công sẽ bỏ sót chạm sai nếu thiếu bộ quan sát bổ sung. |
| **Mới B/C** · Cơ hội phản hồi | `ATTEMPT_STARTED`, `RESPONSE_OBSERVED`, `ATTEMPT_ENDED` có `attempt_id`. Dùng `response`, `outcome`, `end_reason` như mục 3.5. | Giữ mốc mở và phản hồi đầu. Ghép cùng ID khi đủ mốc. |
| **Mới B** · Kết quả từng lần giữ | `INTERACTION` có `action = hold_released` và `duration_ms:int?` trong `payload`. | Ghi khi mất tiếp xúc hợp lệ cuối. Giữ lần thử nếu bài vẫn chờ. |
| **Mới B** · Gợi ý và trợ giúp | `HINT_REQUESTED`, `HINT_STARTED`, `HINT_ENDED` dùng cùng `hint_id` cho một gợi ý. `channel:str`, `initiator:str`, `content_ref:str?`. | Chỉ ghi `HINT_STARTED` khi đã hiển thị hoặc bắt đầu phát, kể cả tự động. Nối đúng nhiệm vụ. Cần xác nhận kết thúc. |
| **Mới C** · Điều chỉnh | `ADJUSTMENT_PROPOSED`, `ADJUSTMENT_APPLIED`, `ADJUSTMENT_FOLLOWUP`. `adjustment_id:str`, `before:map?`, `proposed:map?`, `applied:map?`, `decided_by:str?`, `reason:str?`, `result_event_id:str?`. | Nối Web, nguồn đề xuất và kính. Giữ trạng thái trước, quyết định và kết quả. Chờ xác nhận áp dụng. |
| **Mới B/C** · Điều khiển và sự cố | `COMMAND_APPLIED`, `CONNECTION_CHANGED`, `TRACKING_CHANGED`, `HEADSET_PRESENCE_CHANGED`, `ORIGIN_CHANGED`, `APP_INTERRUPTED`. `signal:str`, `previous:str?`, `current:str?`, `reason:str?`, `origin_id:str?`. | Tách gửi, nhận và thực thi. Cần tín hiệu tháo kính. Phân biệt mất mạng, mất tracking và tắt app. Thiếu mốc cuối chưa đủ kết luận. |
| **Mới B** · Đóng luồng theo nguồn | `SOURCE_SEALED` có `payload.expected_file_ids:str[]`. Dùng `source` và `sequence` của sự kiện này làm nguồn và số thứ tự cuối. | Mỗi nguồn bắt buộc đóng một lần. Dùng `[]` khi không có tệp. Đối soát theo mục 3.9. |

**Quiz, câu đầu.** Ghi `ATTEMPT_STARTED`, `RESPONSE_OBSERVED`, `ATTEMPT_ENDED` vào `lesson_events` với `activity_id = "0"`, chung `activation_id` và `attempt_id`. Ví dụ chọn đáp án thứ hai và sai thì ghi `response.selected_index = 1` khi phản hồi, `outcome = incorrect` khi đóng. Bỏ qua ghi `response = null` và `outcome = skipped`. Gửi bù giữ ID.

**Xác nhận.** `HINT_STARTED` và `HINT_ENDED` cần callback tại UI hoặc trình phát. Kiểm tra hiển thị trực tiếp với visual và bắt đầu phát sau LiveKit với verbal. Tách `target_activation_id` và `effective_activation_id` khi chuyển lệnh từ cha tới con.

<a id="nhan"></a>

### 3.7. Nhãn chuyên gia và cảnh báo máy

**Hỗ trợ trực tiếp.** Đề xuất nhãn `direct_help_given` (Đã hỗ trợ trực tiếp) trên Web. Chỉ tính nhãn còn hiệu lực, đúng nhiệm vụ. Dùng thời điểm hành vi `start_offset_sec` kể cả khi chuyên gia gán nhãn sau phiên. Nhãn `needs_prompt` (Cần trợ giúp) chỉ mô tả nhu cầu.

**[GIỮ MẢNG]** Ghi liên kết trên từng phần tử `behavior_logs[]`. Đường dẫn dưới minh họa cách tách nếu cần. Khi chuyển ghi chú chuyên gia ra khỏi cảnh báo, giữ liên kết với ID cảnh báo gốc.

**Đường dẫn** · `behavior_logs/{log_id}` và `auto_alerts/{alert_id}` cùng phiên. Phân quyền theo nguồn.

Web chuẩn hóa nhãn khi chốt, cho sửa sau phiên. Tách mốc hành vi và lúc gán nhãn.

| Document và trường | Kiểu | Thay đổi | Nguồn và quy tắc |
|---|---|---|---|
| `behavior_logs/{log_id}` · `log_id`, `label_code`, `label_scope`, `custom_label`, `note` | str, str, str, str?, str | **Đổi** | Web cấp ID ổn định. Chỉ dùng `label_code` khi ghi, đọc và xuất. Áp dụng danh mục, phạm vi và giới hạn của Web. |
| `start_offset_sec`, `end_offset_sec` | num, num? | **Đổi** | Giây từ mốc quan sát. Nhãn điểm hoặc đang mở để trống mốc cuối. Khi có, kết thúc phải từ mốc đầu trở đi. |
| `timestamp`, `source`, `labeled_by_uid`, `labeled_by_name` | ts, str, str, str? | **Đổi** | Mốc gán, nguồn `live` hoặc `post_session` và người ghi đã xác thực. Xuất bỏ tên, thay UID. |
| `updated_at`, `updated_by_uid`, `updated_by_name`, `deleted` | ts?, str?, str?, bool? | **Đổi** | Sửa và xóa mềm. Muốn giữ từng lần sửa thì ghi thêm sự kiện với `log_id` và mốc sửa. |
| `quest_index`, `quest_binding_id`, `quest_title` | int?, str?, str? | **Đổi** | Bổ sung tham chiếu đúng nhiệm vụ trên cả hai màn hình. |
| `activity_id`, `activation_id`, `attempt_id`, `alert_id` trên nhãn | str? | **Mới B** | Chuyên gia xác nhận hoặc Web chọn. Nhãn qua nhiều lượt giữ khoảng thật. Ghi chú trỏ cảnh báo gốc. |
| `auto_alerts/{alert_id}` · `type`, `group`, `severity`, `message`, `auto_detected`, `suppressed` | str, str?, str, str, bool, bool | **Đổi** | Web tạo cảnh báo từ luồng trực tiếp. Giữ ID ổn định và cảnh báo gốc. Nối ghi chú qua `alert_id`. |
| `timestamp`, `time_offset`, `duration_sec`, `quest_index` | ts, num, num, int? | **Đổi** | Thời điểm phát hiện trên Web, độ lệch và thời lượng giây. Độ chính xác phụ thuộc bản tổng hợp. |
| `runtime`, `session_id`, `run_id`, `node_id`, `activation_id` trong cảnh báo | str? | **Đổi** | Có khóa thì nối ngữ cảnh, thiếu thì hiển thị theo thời gian. |

**Web** · Chuyển `note` sang nhãn liên kết cảnh báo. Điền ba khóa nhiệm vụ khi biết ở cả hai giao diện. Căn riêng mốc video nếu trình ghi tạm nghỉ.

<a id="tep"></a>

### 3.8. `files/{file_id}` · quyền truy cập và đồng bộ file

**[TÁI DÙNG]** Video giữ `recording`. Tracking dùng `telemetry_file` trên document phiên theo FEAT-14, với đường dẫn Storage, tần số thực, số mẫu, mốc và trạng thái xác nhận.  Căn giờ từng đoạn ghi khi cần, chỉ mở collection riêng khi phải quản lý nhiều file độc lập.

**[PHƯƠNG ÁN NHIỀU FILE]** Hoãn tách document tới khi nhiều tệp hoặc phần cần gửi bù độc lập. Server kiểm tra tệp, phiên và quyền trước xác nhận.

| Trường | Kiểu | Thay đổi | Quy tắc |
|---|---|---|---|
| `file_id`, `kind`, `source`, `part_index` | str, str, str, int? | **Mới B** | Tạo khóa trước upload. Loại `tracking`, `pov`, `audio`, `external_video`. Ghi nguồn, đánh số phần từ 0. Thử lại giữ khóa. |
| `storage_path`, `mime_type`, `size_bytes` | str?, str, int? | **Đổi** | Server kiểm tra trẻ, phiên, định dạng và dung lượng sau tải. Lưu đường dẫn nội bộ. |
| `status`, `recorded_by`, `recorded_at`, `deleted_at`, `deleted_by` | str, str?, ts?, ts?, str? | **Đổi** | `ready`, `failed`, `deleted` hoặc `pending` trước tải. Web xác thực UID người ghi. Tệp máy có thể thiếu UID. |
| `duration_sec`, `has_audio`, `audio_mode` | num?, bool?, str? | **Đổi** | `full_mix`, `tts_only`, `video_only`. Âm trộn chưa phân biệt từng người. |
| `capture_start_ms`, `capture_end_ms`, `verified_at` | int?, int?, ts? | **Mới B** | Ghi lúc thu, server kiểm tra tải lên. `recorded_at` là lúc lưu metadata. |
| `segments[]` | map[]? | **Mới C** | Mỗi đoạn có `session_start_ms:int`, `session_end_ms:int`, `media_start_ms:int`, `clock_anchor_id:str?`. Tạo đoạn mới khi ghi lại sau khi nghỉ. Chỉ căn khi biết quan hệ thời gian của nguồn. |
| `sampling_rate_hz`, `target_rate_hz`, `sample_count`, `invalid_count` | num?, num?, int?, int? | **Mới B** | Tracking dùng (số mẫu − 1) chia thời gian giữa mẫu đầu và cuối trong cùng đoạn liên tục, tính bằng giây. Cần ít nhất hai mẫu, khoảng dương. Tách mẫu thiếu và tỷ lệ hợp lệ. |
| `audio_source`, `capture_scope_ref` | str?, str? | **Mới C** | Ghi nguồn và phạm vi thu. Chỉ thu khi đủ quyền. Không gán âm trộn cho riêng trẻ. |

**[THAY ĐỔI LỚN] Đồng bộ media.** Cần điểm ghi khi MediaRecorder thực sự bắt đầu, nghỉ và tiếp tục, cùng căn đồng hồ VR–Web. Đề xuất sự kiện `CLOCK_ANCHOR` có `clock_anchor_id:str`, `source_elapsed_ms:int`, `session_elapsed_ms:int`, `uncertainty_ms:int?`. Chỉ tính mốc giữa các nguồn có căn cứ đối chiếu. Camera ngoài có thể dùng mốc quan sát chung và ghi sai số. Khi thiếu căn cứ, để trống độ lệch.

**Ví dụ.** Ghi từ giây 10 đến 30, nghỉ đến 45 rồi ghi tiếp. Hai đoạn video bắt đầu ở giây 0 và 20. Nếu đúng tốc độ, giây 50 của phiên ứng với giây 25 video. Giây 35 thiếu hình.

#### Tracking thô · định dạng bên trong file trên Storage

Giữ RTDB tổng hợp mỗi 2 giây. **[MỚI B/C] FEAT-14** dùng `tracking_raw.jsonl.gz` trên Storage. JSONL gồm cấu hình đầu tệp, các mẫu và mốc đặt lại gốc. Cần bổ sung ghi bền trên kính.

| Trường | Kiểu | Nguồn và điều kiện |
|---|---|---|
| `session_id`, `file_id`, `space`, `position_unit`, `rotation_order` | str, str, str, str, str | **Mới B** · Header. Đề xuất chuẩn hóa theo hệ gốc XR có định danh, mét và quaternion `xyzw`. Cần xác minh biến đổi thực tế của rig trước khi dùng. |
| `sequence`, `elapsed_ms`, `captured_at_utc`, `origin_id` | int, int, str, str | **Mới B** · Số mẫu, mốc kính, UTC ISO kèm múi giờ và ID gốc. Tách lúc Unity đọc pose khỏi mốc phần cứng SDK. |
| `activation_id`, `attempt_id`, `target_id` | str? | **Mới B** · Điền khi ngữ cảnh xác định được. Trong hoạt động song song, ưu tiên ID từ nguồn thiết bị hoặc để trống khi không xác định duy nhất. |
| `head`, `left`, `right` | map? | **Mới B** · `source:str`, `position_m:num[3]?`, `rotation_xyzw:num[4]?`, `tracking_valid:bool?`, `device_time_ms:num?`. Phân biệt HMD, tay, controller và transform đại diện. Thiếu SDK thì để trống. |
| `head_ray` | map? | **Mới B** · `origin_m:num[3]`, `direction:num[3]`, `hit_object_id:str?`, `target_in_cone:bool?`. Dùng hướng camera. Khi ray trượt, tách mục tiêu trong hình nón khỏi vật ray chạm. |
| `eye_gaze` | map? | **Mới C** · `supported:bool`, `valid:bool?`, `origin_m:num[3]?`, `direction:num[3]?`, `device_time_ms:num?`. Cần SDK, thiết bị và quyền thu. Tách hướng đầu và mắt. |
| `left.joints`, `right.joints` | map[]? | **Mới C** · `joint_id:str`, `position_m:num[3]?`, `rotation_xyzw:num[4]?`, `valid:bool` khi SDK hỗ trợ. |
| `origin_id`, `origin_position_m`, `origin_rotation_xyzw` | str, num[3]?, num[4]? | **Mới B** · Đổi gốc tạo mốc mới. Ghi biến đổi nếu có, thiếu thì tách đoạn tính vận tốc. |

**Trên kính.** Nhịp danh định 50 Hz, đệm 150 mẫu, có thể ngừng khi đổi trạng thái. Ghi thô trước khi xóa đệm. Tách nghỉ chủ động, mất tracking, thiếu hỗ trợ thiết bị và lỗi ghi. Đo FPS kính riêng với video.

#### Giọng nói và đoạn âm thanh

**[MỚI C]** `lesson_events` ghi `UTTERANCE_STARTED`, `UTTERANCE_ENDED`, `RECOGNITION_RESULT` hoặc `RECOGNITION_ERROR`. Bổ sung `payload` tại Agent, kính và trình ghi.

| Trường | Kiểu | Khi được ghi |
|---|---|---|
| `utterance_id`, `speaker`, `file_id` | str, str, str? | ID phát ngôn và nguồn đã xác định, ví dụ NPC, chuyên gia hoặc trẻ. Để nguồn chưa biết nếu chỉ có âm trộn. Liên kết file khi có đoạn âm tương ứng. |
| `speech_start_ms`, `speech_end_ms` | int? | Dùng mốc phát ngôn thực tế, tách khỏi giờ tạo transcript. |
| `transcript`, `recognition_error`, `confidence` | str?, str?, num? | Lấy từ nhận dạng được phép. Thiếu độ tin cậy thì bỏ trống. Giữ nguyên nội dung nếu có, tránh suy từ kết quả nhiệm vụ. |

Kiểm tra quyền thu và đọc trước khi tách track, lưu lời trẻ hoặc xuất transcript. Phát qua LiveKit, dùng chung nguồn mic trên kính. Nối lời thoại, Agent và lần thử khi có căn cứ.

<a id="dong-bo"></a>

### 3.9. Đồng bộ, kiểm tra chất lượng và hiệu năng

**Nguồn bắt buộc.** Kính ghi `SESSION_STARTED.payload.required_sources` gồm `vr`, thêm `web` khi bật log điều khiển hoặc video, `agent` khi cần Agent xác nhận. Máy chủ kiểm tra cả nguồn im lặng. Thiếu `SESSION_STARTED` thì giữ `pending`. Mỗi nguồn đóng một lần bằng `SOURCE_SEALED`.

1. `sequence` của `SOURCE_SEALED` là số cuối. Mốc đóng số 13 yêu cầu đủ 1–13 gồm 12 sự kiện và mốc đóng. Gửi lại giữ ID, số và danh sách tệp.
2. `payload.expected_file_ids[]` liệt kê cả tệp chờ tải. Dùng `recording` và `telemetry_file` làm mã video và tracking trong phiên. Server xác minh theo đường dẫn. Nguồn tắt ghi tệp gửi mảng rỗng.
3. Chỉ báo `synced` khi mọi nguồn bắt buộc đủ mốc đóng, chuỗi liên tục và tệp xác minh. Đối soát lại khi có dữ liệu muộn.

**[MỚI C] FEAT-14.** VR hiện có bộ đệm cảm biến và cơ chế thử lại nhật ký trong bộ nhớ. Web có lưu tạm đoạn video, có thể dùng RAM dự phòng. Cần triển khai lưu trên đĩa, phục hồi sau khởi động lại, xác nhận file và đối soát dữ liệu trong cùng phiên.

| Nơi ghi | Trường và kiểu | Quy tắc |
|---|---|---|
| Document phiên | `sync_status:str` | Server đặt `pending` khi thiếu mốc hoặc dữ liệu, `uploading` khi tải, `error` khi lỗi, `synced` khi đủ. |
| Document phiên | `data_quality.status:str`, `data_quality.checked_at:ts?` | `unchecked`, `complete`, `partial`, `unknown`. Kiểm tra sau phiên và khi có dữ liệu muộn. |
| Document phiên | `data_quality.tracking_gap_ms:int?`, `data_quality.missing_files:int?` | Gộp khoảng thiếu mẫu đầu kính khi dự kiến thu. Tránh cộng trùng hai tay. Đếm tệp dự kiến chưa xác nhận. Thiếu danh sách thì để trống. |
| `lesson_events` · khoảng gián đoạn | `payload.stream:str`, `start_ms:int`, `end_ms:int?`, `reason:str`, `missing_samples:int?` | Ghi khoảng trống theo nguồn và lý do có bằng chứng. Chỉ ước lượng số mẫu khi rõ lịch thu. |
| Tệp chờ gửi riêng trên kính | `session_id:str`, `child_profile_id:str`, `record_id:str`, `target_path:str`, `local_path:str`, `retry_count:int`, `last_error_code:str?`, `acknowledged_at:ts?` | Ghi bền theo phiên trước khi gửi. Xác nhận rồi dọn. `local_path` chỉ ở thiết bị. Kiểm tra lại trẻ và phiên. |
| Đo kiểm hiệu năng · file riêng nếu bật | `elapsed_ms:int`, `app_fps:num?`, `command_latency_ms:num?`, `thermal_state:str?`, `temperature_c:num?`, `sensor_source:str?` | Đo cùng kịch bản bật/tắt ghi. Căn giờ khi đo trễ một chiều. Chỉ ghi nhiệt độ kèm nguồn thiết bị. Giữ trạng thái nhiệt riêng. |

**Đủ tệp vẫn có thể mất mẫu.** Thiếu 1,2 giây tracking dù đã tải đủ thì `sync_status = synced` và `data_quality.status = partial`. App tắt trước mốc đóng giữ `pending`.

<a id="thay-doi-lon"></a>

### 3.10. Những thay đổi lớn phải chốt và bằng chứng nghiệm thu

**Nghiệm thu** · Các ca sau cần kiểm chứng trên kính thật.

| Checklist | Hiện có | Điều kiện đạt |
|---|---|---|
| 1 · Cấu hình, node con và nhánh | Có metadata, log node cấp chính và cấu hình giọng nói. | **Lớn** · Chụp giá trị sau khi áp dụng mặc định và xác minh bản graph có thể phục dựng. Thử một nhánh song song có node bị hủy, vòng lặp và tiếp tục sau nghỉ. Truy được cha, cạnh và số lượt mà không đếm trùng nhiệm vụ. |
| 2 · Tracking và media | Có số tổng hợp, POV và một số tín hiệu tương tác. | **Lớn** · Thêm bộ ghi nền, đo tần số thực và căn mốc VR, Web, media. Thử thiết bị thiếu eye gaze, mất tracking và dừng ghi độc lập. Giữ được lý do thiếu mẫu. Xác minh phạm vi thu âm trước khi bật nguồn tách. |
| 3 · Lần thử và hỗ trợ | Quiz biết lựa chọn trong RAM. Graph kết thúc theo nguồn tương tác và tổng hợp theo node. | **Lớn** · Xác định ranh giới lần thử cho từng nhiệm vụ. Kiểm tra xác nhận hiển thị, phát gợi ý và nhãn hỗ trợ trực tiếp. Ghi lệnh chấp nhận nhưng chưa phát như một ca riêng. Kiểm thử câu bỏ qua, thả sớm, gửi lại, nhiều nguồn cùng kích hoạt và lỗi kỹ thuật. |
| 3 · Điều chỉnh | Lệnh, trạng thái và gợi ý. | **Lớn** · Nối đề xuất và hành động bằng ID. Giữ lý do từ chối hoặc đánh dấu thiếu. |
| 5 · Gửi bù và xuất | Graph thử lại trong bộ nhớ. API xuất tối đa 500 sự kiện. | **Lớn** · Hàng đợi bền, xác nhận tệp, chốt một lần, xuất đủ trang. Thử tắt ứng dụng, đổi trẻ, gửi trùng sau chấm. |
| 6 · An toàn và hiệu năng | Lệnh theo loại bài, biên bản ngắt. | **Lớn** · Chốt cách dừng khi tháo kính, lỗi hoặc mất mạng. Thử dừng ngay, tiếp tục, bỏ qua, âm lượng, thời gian chờ, gợi ý và kết thúc trên từng bộ chạy. Lập biên bản thiết bị thật. |

**Ưu tiên** · Tách điểm máy và chuyên gia. Giữ mã lượt khi xuất, phiên bản bài kính xác nhận và lựa chọn Quiz trước khi khóa. Đánh dấu thiếu dữ liệu khi nguồn chưa bật.

#### Các quy tắc còn cần xác nhận chuyên môn hoặc kiểm thử

| Trường | Quy tắc đề xuất | Bằng chứng cần thêm |
|---|---|---|
| `execution.status`, `review.status` | Khi cả hai có dữ liệu, trình bày cả hai nhãn trên trang chi tiết. Đề xuất dùng kết luận chuyên gia cho báo cáo đã chốt và trạng thái máy cho thống kê thực thi. | Chuyên gia xác nhận cách xử lý phiên dừng sớm, lỗi thiết bị và phiên thiếu đánh giá. |
| `assistance_level` | Đếm nhiệm vụ hoàn thành có hỗ trợ theo xác nhận hiển thị, bắt đầu phát hoặc hỗ trợ trực tiếp ở mục 3.2. Trẻ vẫn có thể trả lời đúng sau gợi ý. | Chờ chuyên gia phê duyệt thang mức độ hỗ trợ. Để trống trường này trong báo cáo cho đến lúc đó. |
| `active_seconds`, `tracking_gap_ms` | Tách giờ bài chạy khỏi khoảng mất tracking. | Chốt nguồn cần thu theo trạng thái và mốc nghỉ khi Web chốt trước kính. |

### 3.11. Ai ghi trước, ai có quyền sửa?

Backend kiểm tra quyền từng collection con và đường dẫn phiên. Xác minh lại trẻ khi đổi hồ sơ hoặc nhận dữ liệu muộn.

| Thời điểm | Bên ghi | Cách xử lý khi hai bản ghi đến khác thứ tự |
|---|---|---|
| Mở bài | Web cấp ID, kính xác nhận scene và bài. | Kiểm tra `session_id`, trẻ, người phụ trách và bài. Snapshot giọng nói chưa chứng minh trẻ đã vào bài. |
| Trong bài | Kính ghi sự kiện và mẫu. Web ghi lệnh, cảnh báo và nhãn. Agent xác nhận tín hiệu quan sát được. | Mỗi nguồn ghi khóa riêng, nối qua `command_id` và ID lượt. Gửi lại giữ ID. Bảo toàn giá trị đã xác nhận. |
| Kết thúc | Kính ghi thực thi, Web ghi đánh giá và chốt. | Giao dịch kiểm tra phiên, nguồn và mốc chốt. Giữ hai sự kiện mâu thuẫn để đối soát. |
| Đối soát | Web và máy chủ. | Chỉ tính lại nhóm ảnh hưởng. Loại trùng ID trước khi đếm lần thử, câu đúng, gợi ý và phiên. |
| Sửa sau phiên | Chuyên gia có quyền. | Sửa đánh giá và nhãn theo vai trò. Giữ cảnh báo gốc và đánh giá kỹ năng riêng. |

#### Lịch sử và báo cáo sau khi áp dụng schema mới

Lịch sử chỉ có phiên mới. Ban đầu mỗi trẻ có 0 phiên. Báo cáo nhóm theo nhiệm vụ, lượt và lần thử. Đánh dấu tạm thời khi còn gửi bù.

### 3.12. Ma trận bằng chứng để kiểm tra từng nhóm trường

**Tra cứu** · Số sau dấu hai chấm là dòng. Liên kết ở mục 5.

Tra theo hàm hoặc lớp nếu số dòng đổi.

| Mục | Điểm kiểm tra cụ thể |
|---|---|
| 3.2 · Định danh và thời gian | Unity `SessionData.cs:15–37`, `FirebaseManager.cs:62–136,154–232`, `TimeManager.cs:172–191,253–267`, `FirebaseLessonTelemetrySinkV2.cs:134–185,212–235`. Web `src/lib/lesson-runtime.ts:20–26`, `src/actions/reports.ts:85–88`. |
| 3.2 · Chốt và tính tổng | Web `src/actions/expert.ts:336–395,477–487,539–591,618–660` và `src/lib/session-reporting.ts:254–330,338–457`. Kiểm tra chốt sớm, điều kiện chấm, trùng, điểm và mẫu số. |
| 3.3 · Cấu hình | Unity `SceneMenuController.cs:117–149,219–225,235–326`, `LessonParameters.cs:137–193`, `LessonGraph.cs:18–32`, `QuizController.cs:51–55`, `AnimalLessonManager.cs:47–55`. Web `src/lib/tts-session.ts:107–122`. Đối chiếu giá trị cuối từng scene. |
| 3.4–3.5 · Vòng đời | `LessonGraphRunner.cs:365,620–629,698–761`, `StructuredFlowExecution.cs:93–95,224–302`, `QuestNodeExecutor.cs:70–115`, `QuizController.cs:201–240,293–327`, `HoldTouchQuestSourceV2.cs:32–85`, `VoiceQuestSourceV2.cs:91–104`. |
| 3.6 · Bằng chứng sự kiện | `LessonTelemetryContractsV2.cs:12–22,242–261,300–309`, `LessonTelemetryAdapterV2.cs:108–140,181–202,308–315`, `LessonTelemetryReducerV2.cs:105–140,168–185`, `QuestNodeExecutor.cs:240–279`. |
| 3.7 · Web | `src/lib/behavior-labels.ts:522–544,798–878`, `src/actions/behavior-logs.ts:148–161,373–419`, `useLiveTelemetry.ts:9–24`, `SessionSummaryModal.tsx:216–220`. |
| 3.8 · Tracking | `SensorHarvester.cs:61–74,127–131,206–248,398–507`, `ProjectSettings/TimeManager.asset:6`. Kiểm tra nhịp, điều kiện, đầu vào, khoảng thiếu và reset đệm. |
| 3.8 · Âm thanh và video | Web `src/types/index.ts:238–251`, `useSessionRecorder.ts:441–454,599–628,824–842`, `src/actions/expert.ts:526–536`. Agent `LiveKitAgent/src/agent_v2.py:902–912,1865–1868`. Kiểm tra callback transcript và gói phản hồi. |
| 3.9 · Khôi phục và xuất | `LessonTelemetryWriterV2.cs:193–231`, `LessonGraphRuntimeOwnerV2.cs:396–417`. Web `src/lib/session-recording.ts:189–321`, `src/app/api/research-export/route.ts:716–736`, `src/lib/research-export-dictionary.ts:281–286`. |
#### Lưu ý về nguồn gốc trường

- **Giữ** áp dụng cho phiên mới. Xóa phiên cũ theo mục 4.
- Ba loại bài dùng `lesson_events` thay `quest_logs[]`, `node_logs[]` và map tương ứng. Nối cấu hình qua `activity_id`, nhóm theo `activation_id` và `attempt_id` nếu có. Xuất kết quả, thời gian phản hồi và số gợi ý đã xác nhận.
- Kiểm thử thiếu tổng, nhánh lặp, dừng sớm và bài không yêu cầu phản hồi.

## 4. Áp dụng cấu trúc mới và xóa toàn bộ dữ liệu phiên cũ

<a id="xoa-phien-cu"></a>

### 4.1. Phạm vi và thứ tự thực hiện

1. **Chuẩn bị.** Thử ba loại bài. Cập nhật Unity, Web, Agent và LiveKit. Lịch sử, báo cáo, AI và xuất nghiên cứu dùng chung schema. Kiểm tra quyền, chỉ mục và phân trang theo `start_time` kiểu Firestore `Timestamp`.
2. **Khóa ghi.** Kết thúc các phiên, khóa tạo mới và dừng đồng bộ. Chốt danh sách ID, tệp và bản ghi liên quan. Triển khai trong lúc khóa.
3. **Xóa theo danh sách.** Xóa video, âm thanh, tracking trên Storage, trạng thái và mẫu RTDB, đánh giá `skill_assessments/post_{session_id}` thuộc phiên cũ. Xóa mọi collection con gồm `lesson_events` và `runtime` trước document `sessions/{session_id}`. Giữ hồ sơ trẻ, tài khoản, học liệu, danh mục kỹ năng và tài nguyên chung.
4. **Đối soát.** Kiểm tra từng ID, xử lý phần còn sót. Đặt lại `child_profiles.sessionCount` và thống kê liên quan. Xác nhận lịch sử và báo cáo trống.
5. **Mở lại.** Cấp ID mới. Xóa nháp và hàng đợi phiên cũ trên Web và kính. Chỉ nhận gửi bù cho ID cấp sau mở lại, kể cả thiết bị ngoại tuyến lâu ngày.

### 4.2. Chốt và đồng bộ phiên mới

1. **Gửi bù.** Cấp `event_id` và `sequence` tại nguồn, giữ nguyên khi gửi lại. Hàng đợi bền theo trẻ và phiên, gồm `SOURCE_SEALED` và danh sách tệp. Chỉ dọn sau xác nhận.
2. **Chốt sớm.** Web có thể tạo phiên trước kính. Mỗi bên ghi đúng trường sở hữu. Kính bổ sung mốc và log muộn. Giữ đánh giá, dùng `finalized_at` để tính một lần.
3. **Đối soát.** Áp dụng mục 3.9. Kiểm tra riêng tần số thực, mất tracking và lỗi ghi.

### 4.3. Tiêu chí kiểm tra

- [ ] Chốt Web trước và sau khi kính gửi. Gửi lại giữ điểm, số phiên, thao tác và lần thử.
- [ ] Truy được lượt, node con và lần thử khi tiếp tục, lặp hoặc rẽ nhánh. Quiz bỏ qua có lựa chọn trống. Khám phá không cần phản hồi vẫn chốt được.
- [ ] Sau xóa, lịch sử trống, bộ đếm 0, sạch document con, đánh giá sau phiên, RTDB và tệp phiên cũ. Còn hồ sơ trẻ và học liệu.
- [ ] Từ chối kính ngoại tuyến gửi lại phiên đã xóa. Phiên mới đầu tiên chốt thành công, bộ đếm tăng lên 1.
- [ ] Báo cáo, AI và gói xuất tính đúng kết quả mẫu khi thiếu `quest_logs[]` và `node_logs[]`.
- [ ] Quiz hiển thị đáp án theo thứ tự B, A, C. Chọn B thì xuất `selected_index = 0` và đúng nội dung B. Khi bỏ qua, lựa chọn trống và kết quả là `skipped`.
- [ ] Sai hai lần rồi đúng tính một nhiệm vụ, ba lần thử. Một ngoài nhánh, một xong, một chưa mở do dừng sớm cho tỷ lệ 1/2. Thiếu quyết định nhánh thì để trống.
- [ ] Lệnh gợi ý được chấp nhận nhưng chưa phát chỉ tăng số lệnh đã nhận. Hai gợi ý đã phát cho cùng một nhiệm vụ hoàn thành chỉ tăng số nhiệm vụ có hỗ trợ một lần. Kiểm tra riêng nhãn hỗ trợ trực tiếp do chuyên gia xác nhận.
- [ ] Mốc đóng 13 đến trước sự kiện 12 và tệp thì chờ đủ cả hai. Gửi lại giữ số đếm. Thử nguồn không ghi tệp và nguồn thiếu mốc đóng.
- [ ] Chỉ đầu ra có `summary` và `active_seconds`. Phiên 420 giây, nghỉ 30 giây cho 390 giây hoạt động.
- [ ] Đúng biên ngày. Xuất trên 500 sự kiện đủ ID, thứ tự, tệp và liên kết nhãn với VR và media.
- [ ] Đổi trẻ giữ đúng chủ hàng đợi cũ. Tải đủ tệp nhưng gián đoạn thu vẫn báo thiếu mẫu.

### Các điểm cần kiểm chứng khi triển khai

| Vấn đề | Đề xuất xử lý |
|---|---|
| Tần số tracking | Mục 2 đề xuất 60 Hz hoặc hạ xuống 30 Hz. Mục 5 ghi 50 Hz, ticket FEAT-14 nêu 20–50 Hz. Thử 50 Hz, lưu tần số thực đo rồi chốt ngưỡng trên kính.
| Tệp | Giữ `recording` và `sessions.telemetry_file` theo FEAT-14. Chỉ dùng `files/{file_id}` khi quản lý nhiều tệp độc lập. |
| Xuất | Dùng mục 3.2 cho Web và gói xuất. Giữ khóa nối, phân trang hết thay giới hạn 500 mỗi phiên. |
| Kiểm thử trên kính | Thử tạm dừng/tiếp tục, gợi ý, bỏ qua, dừng sớm, mất mạng, tắt app, mất tracking, tháo kính và đổi trẻ. So sánh FPS, độ trễ lệnh, nhiệt độ, tỷ lệ thiếu mẫu khi bật/tắt ghi thô cùng POV và mic. |

<a id="nguon"></a>

## 5. Nguồn đối chiếu

| Nội dung | Mã nguồn và tài liệu |
|---|---|
| Tên trường và ghi phiên | [Model Unity](../../Assets/Project/Scripts/Cloud/Models/SessionData.cs), [Bộ ghi Quiz và khám phá](../../Assets/Project/Scripts/Cloud/FirebaseManager.cs), [Bộ ghi Lesson Graph](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/FirebaseLessonTelemetrySinkV2.cs), [Model Web](../../../VRA-web/src/types/index.ts) |
| Lượt chạy và lần thử | [Runner](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/LessonGraphRunner.cs), [Tổng hợp nhiệm vụ](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Telemetry/LessonTelemetryReducerV2.cs), [Xử lý gợi ý](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/Executors/QuestNodeExecutor.cs), [Quiz](../../Assets/Project/Scripts/Gameplay/Quizzes/Controllers/QuizController.cs) |
| Web chốt phiên và báo cáo | [Chốt phiên](../../../VRA-web/src/actions/expert.ts), [Báo cáo](../../../VRA-web/src/lib/session-reporting.ts), [Lịch sử](../../../VRA-web/src/actions/history.ts), [Nhãn hành vi](../../../VRA-web/src/actions/behavior-logs.ts), [Đánh giá kỹ năng](../../../VRA-web/src/actions/skill-assessments.ts) |
| Cảm biến, media và xuất | [Bộ lấy mẫu](../../Assets/Project/Scripts/Core/Telemetry/SensorHarvester.cs), [Trình ghi trên Web](../../../VRA-web/src/hooks/useSessionRecorder.ts), [Xuất nghiên cứu](../../../VRA-web/src/app/api/research-export/route.ts), [FEAT-14](../../../VRA-web/documents/tasks/feature/todo/FEAT-14-offline-local-sync-and-high-frequency-tracking-files.md) |

Liên kết Web dùng hai repo cùng thư mục cha. Số liệu gộp đã ẩn danh.
