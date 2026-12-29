# Đề xuất schema Firestore cho phiên học VR

**Bản rút gọn · Chưa triển khai** · [Bản đầy đủ và căn cứ mã nguồn](FIRESTORE_SESSIONS_PROPOSAL.full.md) · [Checklist](../CAC_NOI_DUNG_CAN_BO_SUNG_HE_THONG_VRA.md)

<a id="pham-vi-gon"></a>
<a id="phien"></a>
<a id="document-goc"></a>

## 1. Thay đổi chính

Một trẻ, một bài, một phiên. Giữ cách Unity chạy bài, Agent xử lý giọng nói và Web chốt đánh giá. **Bỏ `quest_logs[]`, `node_logs[]`, `v2_quest_logs_by_id` và `v2_node_logs_by_id` trên phiên.** Web dựng lại lượt chạy, kết quả và báo cáo từ cấu hình đã áp dụng và nhật ký.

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

[Quyền ghi từng trường](FIRESTORE_SESSIONS_PROPOSAL.full.md#phien) · Web cấp ID phiên, xác minh trẻ và người phụ trách. Kính xác nhận bài đã chạy, trạng thái và giờ kết thúc. `start_time`, `finish_time` dùng Timestamp. Giữ `duration` theo đồng hồ của từng bộ chạy. Chuyên gia chốt `review` độc lập với kết quả kính. Web đặt `finalized_at` và tăng `sessionCount` một lần trong cùng giao dịch.

<a id="doi-chieu-con"></a>
<a id="cau-hinh"></a>
<a id="su-kien"></a>
<a id="luot-chay"></a>
<a id="quy-tac-lan-thu"></a>

## 2. Cấu hình và nhật ký

Kính chụp [cấu hình](FIRESTORE_SESSIONS_PROPOSAL.full.md#cau-hinh) trước bước đầu, sau khi áp dụng mặc định. Trong [nhật ký](FIRESTORE_SESSIONS_PROPOSAL.full.md#su-kien), `activity_id` chỉ bước, `activation_id` chỉ lượt, `attempt_id` chỉ cơ hội phản hồi khi xác định được. Mỗi sự kiện có `event_id` riêng. Gửi lại giữ ID, thứ tự và mốc phát sinh.

| Bài | Dữ liệu cần giữ | Web tính được |
|---|---|---|
| Khám phá | Bước theo thứ tự và mốc trình chiếu. | Số bước đã trình chiếu, trạng thái phiên. |
| Quiz | Câu và đáp án theo thứ tự hiển thị. Mốc mở, lựa chọn nếu có và kết quả kính chấm. | Đúng, sai, bỏ qua, chưa mở. Độ chính xác bằng đúng / (đúng + sai). Bỏ qua để trống lựa chọn. |
| Thực hành | Graph ghi vào, ra, hủy node, kênh hoàn thành và lệnh. Nếu chạy HelloFriend cũ, ghi mốc mở và kết quả từ controller. | Từng lượt thực hiện và kết quả theo nhiệm vụ khi đã xác định được liên kết. Không đếm node điều khiển như nhiệm vụ riêng. |

<a id="nhan"></a>

## 3. Báo cáo và xuất

Dùng [chung quy tắc đọc](FIRESTORE_SESSIONS_PROPOSAL.full.md#nhan) cho lịch sử, thống kê, AI và xuất. Tính `summary` khi đọc. Giữ điểm chuyên gia 0–10 riêng với số câu đúng. Lệnh gợi ý đã nhận chưa chứng minh đã phát. Thiếu bằng chứng hoặc mẫu số bằng 0 thì trả `null`. Xuất đủ trang, giữ khóa nối và lọc định danh cả trong dữ liệu lồng.

<a id="tep"></a>
<a id="dong-bo"></a>
<a id="thay-doi-lon"></a>

## 4. Bổ sung dần theo checklist

[Phần bổ sung](FIRESTORE_SESSIONS_PROPOSAL.full.md#checklist) gồm node con, đường rẽ nhánh, lần thử ngoài Quiz, hỗ trợ thực tế, điều chỉnh và liên kết nhãn. Giữ video ở `recording`. FEAT-14 bổ sung tệp tracking qua `telemetry_file`, lưu bền và gửi bù. Đợt đổi schema chưa yêu cầu Agent ghi Firestore, đóng luồng từng nguồn hoặc tính chất lượng dữ liệu.

<a id="xoa-phien-cu"></a>
<a id="nguon"></a>

[Ví dụ và nghiệm thu](FIRESTORE_SESSIONS_PROPOSAL.full.md#vi-du) · [Kế hoạch chuyển hệ thống và xử lý phiên cũ sau kiểm thử](FIRESTORE_SESSIONS_PROPOSAL.full.md#xoa-phien-cu)
