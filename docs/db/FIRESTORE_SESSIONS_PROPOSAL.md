# Đề xuất schema Firestore cho phiên học VR

**Bản rút gọn** · [Xem đặc tả đầy đủ từng trường, ví dụ và căn cứ](FIRESTORE_SESSIONS_PROPOSAL.full.md).

**Trạng thái** · Đề xuất sau rà soát ngày 24/12/2026. Chưa áp dụng vào Firestore, Unity hoặc Web.

Một trẻ, một bài, một phiên. Đổi bài tạo phiên mới. Đổi nhánh, độ khó hoặc hỗ trợ thì ghi sự kiện. Sau khi áp dụng schema mới, [xóa toàn bộ dữ liệu phiên cũ](#xoa-phien-cu).

<a id="pham-vi-gon"></a>
## 1. Dữ liệu lưu cho mỗi phiên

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

<a id="phien"></a>
<a id="document-goc"></a>
### Thông tin phiên và quyền ghi

| Nhóm | Quy tắc ghi |
|---|---|
| Định danh | Lấy `session_id` từ đường dẫn. Web xác minh `child_profile_id` và `hosted_by`. Kính bổ sung `device_id`. Kiểm tra lại trẻ và phiên khi gửi bù. |
| Bài đã chạy | Giữ `lesson_id`, `lesson_name`, `level_index`, `level_name`. Chỉ ghi `lesson_version` khi kính xác nhận. Cố định các giá trị đã xác nhận trong phiên. |
| Loại bài | `type` và `runtime` lần lượt là `theoretical` → `exploration`, `quiz` → `quiz`, `practical` → `lesson_graph`. Chỉ Lesson Graph có `graph_id` và `run_id`. |
| Thời gian | `start_time`, `finish_time` dùng Firestore `Timestamp`. Kính đo `elapsed_seconds` liên tục, kể cả nghỉ. Thiếu xác nhận kết thúc từ kính thì để trống `finish_time`. |
| Kết quả kính | `execution.status` nhận `running`, `paused`, `completed`, `cancelled`, `failed` hoặc `unknown`. Chỉ ghi `execution.stop_reason` khi xác nhận được nguyên nhân. |
| Đánh giá | Chỉ chuyên gia phụ trách (`hosted_by`) chốt `review.status` (`success` hoặc `failed`), `review.score` (0–10), `review.evaluation` và `review.notes`. Điểm chuyên gia độc lập với số câu Quiz đúng. |
| Chốt phiên | Trong một giao dịch, Web đặt `finalized_at` và tăng `child_profiles.sessionCount` đúng một lần. Sửa đánh giá hoặc nhận log muộn vẫn giữ mốc chốt. |
| Đánh giá kỹ năng | Khi đọc hoặc xuất, đếm các mục đã chấm trong `items[]` của `skill_assessments/post_{session_id}`. |

Web có thể chốt trước khi kính gửi kết quả. Mỗi bên chỉ ghi phần mình phụ trách. Trang chi tiết hiển thị cả kết quả kính và kết luận chuyên gia. Báo cáo đã chốt dùng kết luận chuyên gia, thống kê thực thi dùng trạng thái kính.

<a id="doi-chieu-con"></a>
<a id="cau-hinh"></a>
### Cấu hình bài

Kính ghi `runtime/lesson_snapshot` trước bước đầu sau khi áp dụng mặc định. Đọc mã bài, phiên bản và mã graph từ phiên cha. Giữ nguyên cấu hình đầu bài, ghi thay đổi giữa bài vào `lesson_events`.

- **Quiz** lấy `planned_items[]` từ `QuizConfig`. Mỗi câu chỉ lưu `question:str` và `answers:str[]` đúng thứ tự trên kính.
- **Lesson Graph và khám phá** lưu `activity_id:str`, `kind:str`, `index:int`, `task_id:str?` và `criterion_ref:str?` khi áp dụng. Giữ tiêu chí chấm, cạnh, điều kiện và cấu hình thực tế. Nếu chỉ biết giá trị lúc vào node, ghi vào sự kiện.
- Ghi nguồn thu đã bật và được phép trong `capture_sources[]`. Loại token và thông tin ghép kính khỏi cấu hình và gói xuất.

<a id="su-kien"></a>
## 2. Nhật ký và lần thử

Ghi cả ba loại bài vào `lesson_events` thay `quest_logs[]`, `node_logs[]` và các map tương ứng. Web dựng lượt chạy và lần thử từ nhật ký.

| Khóa | Ý nghĩa |
|---|---|
| `activity_id` | Bước trong cấu hình. Quiz dùng vị trí câu từ 0 dạng chuỗi. |
| `activation_id` | Một lượt chạy bước. Ghi `parent_activation_id` cho node con và cạnh thực đi mỗi lần rẽ nhánh. |
| `attempt_id` | Một cơ hội phản hồi. Thuộc lượt mở, giữ qua các thao tác trong cùng cơ hội. |
| `event_id` | Mỗi sự kiện có ID riêng. Gửi bù giữ ID, `source` và `sequence`. |

Mỗi sự kiện có `event_type`, `session_id`, `lesson_id`, `occurred_at` tại nguồn và `received_at` khi máy chủ nhận lần đầu. Thêm `elapsed_ms` từ đầu phiên khi biết gốc giờ. Gắn mã node, lệnh, lượt và lần thử khi xác định được.

<a id="quy-tac-lan-thu"></a>
<a id="luot-chay"></a>
### Cách đếm lần thử

Ghi `ATTEMPT_STARTED` khi bài sẵn sàng nhận phản hồi, `RESPONSE_OBSERVED` khi quan sát được phản hồi và `ATTEMPT_ENDED` khi có kết quả. Ghép theo `attempt_id`. Thiếu mốc mở hoặc đóng thì chỉ ghi thao tác. Chỉ đếm lần thử ở bước yêu cầu phản hồi.

- **Quiz** ghi `response.selected_index` từ 0 theo thứ tự hiển thị và kết quả kính chấm. Khi bỏ qua, ghi `response = null` và `outcome = skipped`. Mỗi câu chốt một lần.
- **Chạm, giữ** chỉ mở lần thử mới khi bài cho thử lại. Thả sớm rồi chạm lại trong cùng cơ hội vẫn là một lần thử.
- **Giọng nói** nối phát ngôn với lần thử. Tách lỗi nhận dạng, gửi lại và lỗi thiết bị khỏi câu trả lời sai. Chỉ chuyên gia xác nhận trẻ từ chối.

<a id="nhan"></a>
### Hỗ trợ và nhãn

Gắn cùng `hint_id` cho `HINT_REQUESTED`, `HINT_STARTED` và `HINT_ENDED`. Chỉ ghi `HINT_STARTED` khi giao diện xác nhận đã hiện gợi ý hoặc trình phát bắt đầu phát âm thanh. Ghi riêng lệnh gửi, tiếp nhận và thực thi.

Giữ cảnh báo gốc trong `auto_alerts[]`. Chuyên gia chỉ sửa nhãn trong `behavior_logs[]`. Ghi `label_code`, `start_offset_sec`, `end_offset_sec`, người gán, giờ gán và ghi chú. Nối nhiệm vụ, lần thử và cảnh báo khi xác định được.

Đề xuất dùng nhãn `direct_help_given` để xác nhận trợ giúp trực tiếp theo thời điểm hành vi, kể cả khi gán sau phiên. `needs_prompt` chỉ ghi nhu cầu. Để trống `assistance_level` tới khi chuyên gia duyệt thang.

## 3. Báo cáo trên Web

Tính `summary.*`, `attempt_index`, `response_ms`, `completion_ms` và `active_seconds` từ cấu hình và sự kiện khi xem hoặc xuất. Trả `null` khi thiếu bằng chứng hoặc mẫu số bằng 0. Chỉ ghi 0 khi xác nhận được. Đánh dấu tạm thời khi đang gửi bù.

- **Thời gian hoạt động.** `active_seconds` bằng `elapsed_seconds` trừ hợp các khoảng nghỉ đã xác nhận. Kết quả từ 0 đến `elapsed_seconds`. Thiếu cặp nghỉ và tiếp tục thì để trống.
- **Quiz** đếm riêng đúng, sai, bỏ qua, chưa mở. Độ chính xác bằng số đúng chia tổng số đúng và sai.
- **Khám phá** đếm bước đã trình chiếu. Hướng camera chưa xác nhận trẻ đã xem.
- **Thực hành** tính mỗi `task_id` một lần. Tỷ lệ hoàn thành bằng số đã xong chia số dự kiến trên nhánh đã chọn, gồm cả bước chưa tới do dừng sớm. Tách ngoài nhánh, bỏ qua và thất bại. Thiếu quyết định nhánh thì để trống tỷ lệ.
- **Hỗ trợ** · Mỗi nhiệm vụ hoàn thành có hỗ trợ chỉ tăng `tasks.assisted_count` một lần. Cần xác nhận gợi ý đã hiển thị, đã bắt đầu phát hoặc chuyên gia đã giúp trực tiếp trước khi xong. Đếm riêng lệnh đã nhận và gợi ý đã phát.

<a id="tep"></a>
## 4. Video, tracking và đồng bộ

RTDB gửi bản tổng hợp mỗi 2 giây. Storage lưu tệp. Firestore giữ metadata video ở `recording` và tracking ở `telemetry_file`. Căn giờ VR–Web theo từng đoạn video, kể cả khi ghi hình nghỉ độc lập.

Tệp `tracking_raw.jsonl.gz` chứa mốc giờ, hệ tọa độ, vị trí, góc xoay, trạng thái tracking của kính và tay cầm, hướng đầu và mục tiêu. Chỉ thu khớp tay hoặc ánh nhìn khi thiết bị, SDK và quyền cho phép. Thử 50 Hz trên kính, lưu tần số thực đo. Kiểm tra quyền trước khi thu âm riêng hoặc xuất lời trẻ.

<a id="dong-bo"></a>
### Khi nào máy chủ xác nhận đã nhận đủ dữ liệu?

1. Kính khai báo `SESSION_STARTED.payload.required_sources` khi mở phiên. Luôn có `vr`, thêm `web` khi ghi lệnh hoặc video, `agent` khi cần Agent xác nhận.
2. Mỗi nguồn đánh số từ 1 theo phiên. Lưu hàng đợi trên đĩa theo trẻ và phiên. Khi khởi động lại, khôi phục số thứ tự. Gửi lại giữ ID cũ, chỉ dọn sau khi máy chủ xác nhận.
3. Mỗi nguồn gửi `SOURCE_SEALED` một lần khi đóng luồng. Số thứ tự của mốc đóng là số cuối. `payload.expected_file_ids[]` liệt kê cả tệp chờ tải. Nguồn không ghi tệp gửi mảng rỗng.
4. Máy chủ chỉ đặt `sync_status` thành `synced` khi mọi nguồn bắt buộc đã đóng, đủ chuỗi từ 1 đến số cuối và đủ tệp đã xác minh. Thiếu mốc đóng thì giữ `pending`. Loại trùng và đối soát lại khi gửi bù.

Kiểm tra `data_quality` riêng sau phiên và khi có dữ liệu muộn. Tệp tải đủ vẫn có thể thiếu mẫu. Ghi khoảng gián đoạn, nguồn và lý do đã xác nhận.

<a id="xoa-phien-cu"></a>
## 5. Triển khai và xóa dữ liệu phiên cũ

1. Kiểm thử cả ba loại bài bằng dữ liệu mẫu. Đồng bộ Unity, Web, Agent và LiveKit. Kiểm tra quyền, chỉ mục và phân trang theo `start_time` kiểu Firestore `Timestamp`.
2. **Khóa ghi.** Kết thúc các phiên, khóa tạo mới và dừng đồng bộ. Chốt danh sách ID, tệp và bản ghi liên quan. Triển khai trong lúc khóa.

3. **Xóa theo danh sách.** Xóa video, âm thanh, tracking trên Storage, trạng thái và mẫu RTDB, đánh giá `skill_assessments/post_{session_id}` thuộc phiên cũ. Xóa mọi collection con gồm `lesson_events` và `runtime` trước document `sessions/{session_id}`. Giữ hồ sơ trẻ, tài khoản, học liệu, danh mục kỹ năng và tài nguyên chung.
4. **Đối soát.** Kiểm tra từng ID, xử lý phần còn sót. Đặt lại `child_profiles.sessionCount` và thống kê liên quan. Xác nhận lịch sử và báo cáo trống.
5. Dọn nháp và hàng đợi cũ trên Web và kính. Mở lại bằng ID phiên mới. Máy chủ chỉ nhận gửi bù cho ID cấp sau khi mở lại.

<a id="thay-doi-lon"></a>
### Kiểm tra trước khi mở lại

- [ ] Web chốt trước hoặc sau khi kính gửi kết quả. Gửi bù nhiều lần vẫn giữ điểm và chỉ tăng bộ đếm phiên một lần.
- [ ] Quiz bỏ qua có lựa chọn trống. Sai hai lần rồi đúng trong cùng nhiệm vụ thực hành tính một nhiệm vụ hoàn thành và ba lần thử.
- [ ] Mốc đóng đến trước thì chờ đủ sự kiện và tệp. Thử mất mạng, tắt ứng dụng, đổi trẻ, đổi nhánh, tháo kính và mất tracking trên thiết bị thật.
- [ ] Báo cáo và gói xuất khớp ở biên ngày. Phiên trên 500 sự kiện xuất đủ trang, đúng thứ tự, nối được nhãn, video và dữ liệu VR.

<a id="nguon"></a>
**Đối chiếu** · [checklist gốc](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md) · [thiết kế cơ sở dữ liệu](DATABASE_SCHEMA_DESIGN.md) · [Runner](../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Runtime/LessonGraphRunner.cs) · [Báo cáo](../../../VRA-web/src/lib/session-reporting.ts) · [Xuất nghiên cứu](../../../VRA-web/src/app/api/research-export/route.ts)
