# CÁC NỘI DUNG CẦN BỔ SUNG CHO HỆ THỐNG VRA

> `[x]` Đã triển khai theo phạm vi của dòng. `[ ]` Còn thiếu hoặc chờ xác nhận. Ghi chú dựa trên mã nguồn và biên bản kiểm thử trong repo.

## 1. Rà soát và chuẩn hóa các bài học hiện có

- [x] Bổ sung mã bài học, mã nhiệm vụ, mã kỹ năng, mục tiêu của bài học/nhiệm vụ, độ khó (nếu có), phiên bản bài học, các hình thức phản hồi được chấp nhận và tiêu chí hoàn thành. Một bài có thể liên quan đến nhiều kỹ năng; cấu trúc cần cho phép thêm các kỹ năng và bài học mới. Các thông tin chuyên môn sẽ trao đổi thêm với chuyên gia GDĐB.
  - [x] Chuẩn hóa cấu trúc dữ liệu bài học (lessons — 8/8 bài học) & loại bỏ trường trùng lặp:
    - [x] Mã bài học: Thống nhất dùng duy nhất Document ID trên Firestore (WashingHand_2, Greet_1, Intro_2, Farm_1, Farm_Quiz_1, Grassland_1, Ocean_1, Ocean_Quiz_1) xuyên suốt Web, AI gợi ý và ứng dụng VR; đã dọn bỏ các trường thừa/gây lệch (lesson_id, level_id, min_age, scenario).
    - [x] Mã nhiệm vụ & mục tiêu nhiệm vụ: Chuẩn hóa trên từng nhiệm vụ (quests[].binding_id, quests[].title, quests[].goal), giữ nguyên 100% mã liên kết của 3 bài V2 và khắc phục toàn bộ lỗi mất dấu tiếng Việt ở mã nhiệm vụ của các bài Legacy.
    - [x] Bổ sung đầy đủ siêu dữ liệu bài học:
      - [x] Mục tiêu bài học (objective) và mô tả hợp nhất (description) bao gồm hình thức tương tác, lưu ý cảm giác/âm thanh.
      - [x] Độ khó (difficulty_level): Chuẩn hóa theo 3 mức (easy – Dễ, medium – Trung bình, hard – Khó).
      - [x] Phiên bản bài học (lesson_version): Khởi tạo 1.0.0 cho toàn bộ bài học hiện có; đồng thời đã cập nhật cả ứng dụng VR (VR-Autism) và Web (VRA-web) tự động lưu snapshot lesson_version vào từng buổi học (sessions) để đảm bảo truy vết phiên bản học liệu khi phân tích dữ liệu.
      - [x] Các hình thức phản hồi được chấp nhận (accepted_response_modes) và tiêu chí hoàn thành (completion_criteria) ở cấp độ bài học.
  - [x] Tách danh mục kỹ năng độc lập (skills) hỗ trợ nhiều kỹ năng & dễ mở rộng:
    - [x] Tạo riêng collection skills gồm 12 mã kỹ năng VRA (SKL_*) thuộc Danh mục kỹ năng VRA tham chiếu hệ thống phân loại chức năng quốc tế WHO ICF, định hướng ứng dụng trong giáo dục đặc biệt (chứa mã bất biến, tên hiển thị, mô tả ngắn và cờ is_active để ẩn thay vì xóa cứng, bảo toàn lịch sử buổi học).
    - [x] Thay trường kỹ năng dạng chữ tự do cũ (target_skills) trên bài học bằng mảng mã skill_codes[], cho phép 1 bài gắn nhiều kỹ năng và dễ dàng bổ sung kỹ năng hoặc bài học mới về sau mà không phải sửa cấu trúc hệ thống.
  - [x] Cập nhật giao diện Web & AI gợi ý:
    - [x] Màn hình kho bài học Chuyên gia (/dashboard/expert/lessons): Bổ sung bộ lọc theo một hoặc nhiều kỹ năng (logic OR qua Popover có ô tìm nhanh kỹ năng), hiển thị badge độ khó cùng tối đa 2 kỹ năng tiêu biểu (+N) trên mỗi thẻ bài học, và bổ sung Modal Xem chi tiết hiển thị trọn vẹn mã bài, phiên bản, độ khó, mục tiêu, mô tả đầy đủ, toàn bộ kỹ năng, hình thức phản hồi, tiêu chí hoàn thành, bài học tiên quyết và danh sách nhiệm vụ.
    - [x] Gợi ý bài học bằng AI: Đã cập nhật để đọc trực tiếp danh mục skills và toàn bộ siêu dữ liệu mới (objective, difficulty_level, accepted_response_modes, completion_criteria, lesson_version).
  - [ ] Bước tiếp theo với chuyên gia GDĐB: **Chờ xác nhận.** Chưa có biên bản thẩm định nội dung với chuyên gia GDĐB.
    - [x] Toàn bộ danh mục 12 kỹ năng cùng bảng mục tiêu, hình thức phản hồi và tiêu chí hoàn thành của 8 bài học đã có cấu trúc tách riêng, dễ điều chỉnh tên/mô tả hiển thị ngay sau khi trao đổi và thẩm định với chuyên gia GDĐB mà không ảnh hưởng dữ liệu phiên học. Giao diện quản trị Admin trên Web đã hoàn thiện CRUD Bài học (`/dashboard/admin/lessons` — FEAT-09) và tách riêng trang Quản lý Kỹ năng độc lập (`/dashboard/admin/skills` — ENH-21).
- [ ] Với Lesson Graph, lưu từng lần thực hiện của mỗi node/nhiệm vụ, kể cả khi trẻ thực hiện lại hoặc chuyển nhánh. Lưu cấu hình thực tế của bài học trong từng phiên. **Một phần.** Đã lưu lần chạy node cấp chính. Còn thiếu log node con, từng lần chuyển nhánh và snapshot đầy đủ cấu hình thực tế.

## 2. Bổ sung thu và lưu dữ liệu từ kính VR

- [ ] Ngoài dữ liệu tổng hợp gửi về Dashboard mỗi 2 giây, kiểm tra xem dữ liệu chi tiết trước khi tổng hợp đã được lưu chưa; nếu chưa thì bổ sung luồng ghi dữ liệu riêng, vẫn giữ luồng giám sát hiện tại. **Một phần.** Đang gửi dữ liệu tổng hợp mỗi 2 giây. Chưa có luồng lưu riêng dữ liệu thô.

- [ ] Lưu vị trí 3D và hướng quay của đầu, hai tay/controller; các khớp bàn tay nếu SDK hỗ trợ. Lưu trạng thái tracking và thời điểm đo của từng mẫu. Tần số ghi nhận chốt **20–50 Hz** (mặc định **50 Hz**, cho phép chọn **20 Hz** tùy khả năng thiết bị, SDK, nhiệt độ và khối lượng khớp tay). *Lý do chọn 20–50 Hz thay vì 30–60 Hz:* (1) khớp trực tiếp bộ lấy mẫu danh định 50 Hz (`FixedUpdate = 0,02s` của Unity) đang chạy sẵn trong RAM trên `VR-Autism`; (2) tránh lệch nhịp khung hình của 60 Hz trên kính VR 72/90 Hz trong khi 50 Hz (20 ms) và 60 Hz (16,7 ms) chỉ chênh 3,3 ms; (3) chuyển động đầu/tay trong bài học VR thường `< 5–10 Hz` nên 20 Hz đã vượt chuẩn Nyquist còn 50 Hz dư sức phân tích động học tinh, đồng thời hạ xuống 20 Hz giảm ~60% dung lượng và tải CPU/ghi đĩa. Lưu tần số thực tế và đánh dấu các mẫu hoặc khoảng thời gian mất tracking. **Chưa triển khai ghi mẫu thô.** Bộ lấy mẫu hiện chạy danh định 50 Hz trong RAM để tổng hợp.
- [ ] Lưu hướng ray từ đầu/kính, đối tượng giao cắt và đối tượng mục tiêu. Kiểm tra focus_ratio được tính từ hướng đầu hay eye-tracking thực sự. Nếu kính hỗ trợ eye-tracking thì lưu thêm dữ liệu hướng nhìn của mắt, timestamp và trạng thái hợp lệ của tín hiệu. Phân biệt rõ dữ liệu head ray và eye gaze. **Một phần.** `focus_ratio` lấy từ hướng đầu kính. Chưa lưu ray và đối tượng giao cắt theo từng mẫu, hoặc thu eye gaze.
- [ ] Lưu thao tác của trẻ (chọn, chạm, nắm, thả, di chuyển...) và ngữ cảnh tương ứng: bối cảnh, nhiệm vụ, node, đối tượng, vị trí/trạng thái đối tượng liên quan, hướng dẫn và gợi ý đang xuất hiện. Thống nhất và lưu thông tin về hệ tọa độ, đơn vị đo và các thay đổi điểm gốc tọa độ (nếu có). **Một phần.** Đã nhận diện một số thao tác để hoàn thành nhiệm vụ. Chưa lưu từng thao tác kèm ngữ cảnh và thông tin hệ tọa độ.
- [ ] Với bài có tương tác giọng nói: lưu nội dung lời thoại của nhân vật, lời nói của trẻ (audio gốc và transcript), thời điểm bắt đầu/kết thúc phát ngôn, lỗi nhận dạng và độ tin cậy nếu có. Nếu có thể, lưu riêng luồng audio của trẻ và lời thoại của nhân vật/chuyên gia. Việc ghi âm thực hiện theo phạm vi được phép thu thập dữ liệu. **Một phần.** Video có thể kèm âm thanh trộn. Chưa thấy audio tách luồng hoặc nhật ký từng phát ngôn có transcript, timestamp, lỗi và độ tin cậy.
- [x] Bổ sung lưu video POV từ kính. Đã có ghi trên Web với cấu hình tối đa 30 FPS. Ảnh hưởng hiệu năng chờ xác nhận ở mục 6.
- [ ] Có thể sử dụng thêm camera ngoài để quan sát hành vi của trẻ và các hỗ trợ trực tiếp của chuyên gia. Không nhất thiết tích hợp camera ngoài vào phần mềm, nhưng cần có cách đồng bộ với dữ liệu VR.

## 3. Bổ sung nhật ký tương tác và kết quả từng nhiệm vụ

- [ ] Ghi timestamp cho từng sự kiện: bắt đầu/kết thúc phiên, bài học, nhiệm vụ, lần thử, vào/ra node, chuyển nhánh, xuất hiện kích thích, bắt đầu/kết thúc hướng dẫn, trẻ phản hồi, nhận trợ giúp, tạm dừng/tiếp tục và kết thúc. **Một phần.** V2 ghi mốc phiên, node, tạm dừng, tiếp tục và lệnh điều khiển. Còn thiếu mốc chuyển nhánh, kích thích, hướng dẫn và từng phản hồi.
- [ ] Lưu kết quả từng lần thử: hành động/câu trả lời thực tế, đúng/sai (nếu áp dụng), thời gian phản hồi, thời gian hoàn thành, lỗi, số lần thử và mức hỗ trợ. Phân biệt hoàn thành độc lập, hoàn thành có trợ giúp, chưa phản hồi, từ chối, bỏ qua và lỗi kỹ thuật. **Một phần.** V2 ghi trạng thái, thời lượng và kênh hoàn thành. Quiz ghi đúng/sai/bỏ qua và thời gian phản hồi. Còn thiếu câu trả lời thực tế và phân loại kết quả đầy đủ theo từng lần thử.
- [ ] Lưu đầy đủ các hỗ trợ của hệ thống và chuyên gia: loại, thời điểm thực sự cung cấp, nội dung, nguồn, nhiệm vụ liên quan. Bổ sung cách ghi nhanh các hỗ trợ trực tiếp bên ngoài VR. (Thống nhất mức hỗ trợ với chuyên gia.) **Một phần.** Có audit lệnh gợi ý và nút ghi nhanh của chuyên gia. Còn thiếu nội dung, nguồn và thời điểm hỗ trợ thực sự được cung cấp theo từng nhiệm vụ.
- [ ] Khi hệ thống hoặc chuyên gia thay đổi bài học, độ khó, nhánh kịch bản hoặc mức hỗ trợ, lưu trạng thái/kết quả thực hiện của trẻ trước khi điều chỉnh, phương án đề xuất, phương án thực sự thực hiện, thời điểm thực hiện, nguồn quyết định, lý do (nếu có) và kết quả tiếp theo. **Chưa có nhật ký điều chỉnh xuyên suốt.** Hiện các bản ghi lệnh, chọn nhánh và gợi ý AI nằm riêng.
- [ ] Các nguồn dữ liệu phải liên kết được bằng mã trẻ, mã phiên, mã bài, mã nhiệm vụ và mã lần thử. Đồng bộ timestamp giữa VR, Web, audio/video; ghi thời điểm đo/phát sinh sự kiện, không chỉ thời điểm server nhận dữ liệu. **Một phần.** Đã liên kết dữ liệu theo trẻ, phiên, bài và node khi có dữ liệu V2. Còn thiếu khóa lần thử dùng chung và căn mốc thời gian giữa VR, Web và media.

## 4. Bổ sung dữ liệu chuyên gia và hồ sơ người học

- [x] Bổ sung hồ sơ nghiên cứu theo mã trẻ: tuổi, khả năng giao tiếp, sử dụng VR, nhu cầu hỗ trợ và các thông tin chuyên môn cần thiết do chuyên gia cung cấp. (Có thể trao đổi sau với bên GDĐB)
- [x] Có chỗ lưu đánh giá ban đầu về các kỹ năng liên quan tới bài học, nhận xét sau mỗi phiên và đánh giá tiếp theo. Lưu theo mã kỹ năng, thời điểm, tiêu chí và người đánh giá.
- [ ] Tận dụng behavior_logs hiện có, bổ sung nút/biểu mẫu để chuyên gia đánh dấu hành vi, thời điểm hoặc khoảng thời gian, nhiệm vụ, người gán nhãn và ghi chú. Cho phép bổ sung hoặc chỉnh sửa nhãn sau phiên học. Thống nhất một số nhãn dùng chung (chủ động thực hiện, cần trợ giúp, chưa phản hồi, từ chối, nghỉ, không xác định được...) và nhãn riêng cho từng loại bài. **Một phần.** Xem phần liên kết nhiệm vụ ở mục 4.3.
- [x] Tách đánh giá của chuyên gia khỏi cảnh báo tự động của VRA. Giao diện, luồng chốt phiên (`finalizeSession`), trang `/reports/alerts` (4 cột chỉ đọc) và gói xuất nghiên cứu (`auto_alerts.csv`) đã tách bạch hoàn toàn và khóa bất biến `auto_alerts[]` (không còn ghi chú chuyên gia trong `auto_alerts`).

### 4.1. Hồ sơ nghiên cứu theo mã trẻ (FEAT-10, SEC-23):

- [x] Bổ sung mã trẻ (child_code — cho phép nhập tay hoặc bấm tạo ngẫu nhiên, khóa bất biến sau khi cấp) và nâng cấp trường năm sinh sang ngày tháng năm sinh đầy đủ theo định dạng Việt Nam dd/mm/yyyy (tính tuổi chính xác; đã backfill 13/13 hồ sơ sang `birthDate` và chủ động xóa trường `birthYear` cũ trên DB để tránh lưu trùng, đồng thời giữ fallback đọc ngược an toàn trong `getChildAge()` cho dữ liệu cũ).
- [x] Mở rộng nhóm trường research_profile trên child_profiles gồm 4 cụm: Khả năng giao tiếp (mức độ, hình thức giao tiếp, ghi chú), Sử dụng VR (mức độ quen kính, thời lượng đeo phù hợp, ghi chú), Nhu cầu hỗ trợ (mức độ hỗ trợ, kiểu gợi ý hiệu quả, ghi chú) và Thông tin chuyên môn mở rộng (kèm dấu vết người và thời điểm cập nhật).
- [x] Bổ sung giao diện chỉnh sửa đầy đủ hồ sơ trẻ dùng chung cho cả Chuyên gia được phân công và Quản lý trung tâm (cập nhật luôn modal thêm trẻ mới). Giữ chế độ chỉ đọc cho Phụ huynh.
- [x] Ẩn ghi chú chuyên môn nội bộ với Phụ huynh. Đã lọc bỏ hoàn toàn `diagnosis_notes` và `research_profile` ở cả tầng Server Action (`getParentChildren`, `getChildProfileDetail`) lẫn giao diện `/dashboard/parent/children/[id]`, giữ nguyên quyền xem/sửa của Chuyên gia và Quản lý trung tâm.

### 4.2. Đánh giá kỹ năng ban đầu, sau mỗi phiên và đánh giá tiếp theo (FEAT-11, ENH-22):

- [x] Tạo collection riêng skill_assessments lưu thống nhất theo 4 trục: mã kỹ năng (skill_code), thời điểm & mốc đánh giá (Ban đầu, Sau phiên, Tiếp theo), tiêu chí & thang đánh giá mức độ đạt chuẩn kỹ năng 4 bậc theo tiêu chí từ 1 đến 4 (`vra-rubric-v2`: `1 · Chưa đạt`, `2 · Cần cải thiện`, `3 · Đạt`, `4 · Tốt`, bỏ hẳn `Chưa quan sát được`, đã chuẩn hóa toàn bộ dữ liệu Firestore sang `v2`, kết hợp nhận xét nhập tay của chuyên gia) và người đánh giá.
- [x] Bổ sung tab Đánh giá kỹ năng trong Hồ sơ trẻ với bảng tổng quan 7 cột cho toàn bộ danh mục kỹ năng (tách riêng Mã kỹ năng và Kỹ năng, xem lịch sử chi tiết từng kỹ năng, có nút icon ? mở bảng hướng dẫn thang chấm & tiêu chí).
- [x] Cho phép chấm nhanh các kỹ năng thuộc bài học ở cuối mỗi buổi học hoặc chấm bổ sung trên trang Báo cáo chi tiết buổi học; dữ liệu tự động đồng bộ về bảng kỹ năng trong Hồ sơ trẻ.
- [x] Lưu số kỹ năng đã chấm (`skill_assessment_count`) trên phiên học; chủ động lược bỏ badge số kỹ năng trên UI danh sách trang Lịch sử học theo quyết định nghiệm thu để giao diện danh sách gọn sạch.

### 4.3. Nâng cấp behavior_logs gán nhãn hành vi trong và sau phiên (FEAT-12, ENH-23):

- [ ] Tận dụng nguyên mảng sessions.behavior_logs[] hiện có, bổ sung mốc thời điểm hoặc khoảng thời gian (start_offset_sec → end_offset_sec), nhiệm vụ đang diễn ra, tên người gán nhãn và ghi chú. **Một phần.** Đã lưu mốc thời gian, người gán và ghi chú. Cả Live và Nhật ký hành vi vẫn gửi mã nhiệm vụ bằng `null`.
- [x] Chuẩn hóa bộ nhãn hành vi 2 tầng thuần **`vra-behavior-labels-v2`** (15 mã có khung lý thuyết, bỏ sạch mã `v1` và `legacy`): **8 nhãn dùng chung** (`Tự thực hiện`, `Nhắc nhở bằng lời nói`, `Hỗ trợ cầm tay`, `Không phản ứng`, `Quá tải giác quan`, `Từ chối nhiệm vụ`, `Hành vi rập khuôn`, `Nghỉ ngơi`), **6 nhãn riêng cân đối 2 / 2 / 2 theo 3 loại bài** (Thực hành: `Sai hoặc nhảy bước`, `Tự giao tiếp thêm`; Khám phá: `Tự gọi tên hoặc chia sẻ`, `Khó chuyển chú ý`; Trắc nghiệm: `Chọn vội đoán bừa`, `Cân nhắc kỹ trước khi chọn`) và **1 nhãn mở rộng `Khác`** (`label_code: "custom"`, kèm tên tự nhập tùy chọn và gợi ý ghi chú theo khung A–B–C), tách rõ tác nhân (*Trẻ* / *Chuyên gia* / *Phiên* / *Linh hoạt*), dùng đồng nhất từ phòng Live, Studio hậu kỳ, Báo cáo, Prompt AI đến gói xuất nghiên cứu (`manifest.json` ghi `behavior_label_catalog_version: "vra-behavior-labels-v2"`), kèm nút icon `?` mở hướng dẫn định nghĩa vận hành.
- [x] Trong phòng Live: bố cục 6 nút chính gọn + popover 5 nút bổ sung chống vỡ khung, không cần gạt chế độ (nút thường bấm 1 chạm; 5 trạng thái kéo dài `Quá tải giác quan`, `Từ chối nhiệm vụ`, `Hành vi rập khuôn`, `Nghỉ ngơi`, `Khó chuyển chú ý` bấm lần 1 bắt đầu đếm giờ và lần 2 kết thúc, có badge đếm trên nút mở popover khi trạng thái kéo dài đang chạy bên trong), kèm nút `×` xóa nhanh và ghi chú nhanh gắn nhãn `Khác`. Sau phiên: nâng cấp trang Nhật ký hành vi (`/dashboard/expert/reports/behavior`) thành bố cục Studio 2 cột kiểu CapCut (chọn nhãn + video ghi hình VR kèm cụm phát/tua 5s + dòng thời gian quan sát thu phóng `25%–800%`, phân biệt ghim mốc thời điểm và thanh khoảng thời gian tỷ lệ thật, nháp tức thì 0 ms + nút `Lưu thay đổi` `action: "sync"` và cảnh báo khi rời/tải lại trang).

### 4.4. Tách bạch đánh giá chuyên gia khỏi cảnh báo tự động của VRA (FEAT-12, ENH-25):

- [x] Tách thành 2 khu vực độc lập có nhãn nguồn rõ ràng trên cả phòng Live (cột Tín hiệu tự động VRA chỉ đọc và cột Gán nhãn hành vi — Chuyên gia), Modal Tổng kết, trang Báo cáo tổng quan, trang Cảnh báo tự động và trong prompt gợi ý AI.
- [x] Bảo đảm dữ liệu cảm biến tự động của VRA bất biến và tách khỏi nhận định chuyên môn của chuyên gia. Đã gỡ hoàn toàn ô nhập ghi chú trên từng cảnh báo ở Modal Tổng kết, lọc bỏ trường `note` và khóa lạ theo allowlist 17 trường cảm biến trong `finalizeSession`, bỏ cột "Ghi chú lâm sàng" trên `/dashboard/expert/reports/alerts` và bỏ qua `note` lịch sử trong `auto_alerts.csv`.

## 5. Bổ sung lưu trữ và xuất dữ liệu

- [x] Tổ chức dữ liệu theo mã trẻ, mã phiên và loại dữ liệu; bảo đảm có thể đọc, liên kết và phân tích dữ liệu bằng Python mà không cần truy cập trực tiếp hệ thống VRA. Tách thông tin định danh cá nhân khỏi dữ liệu nghiên cứu và phân quyền truy cập phù hợp. Áp dụng cho các bảng dữ liệu xuất FEAT-13. Biên bản ghi nhận đã đọc và nối bảng bằng Python.
- [ ] Có cơ chế ghi cục bộ và đồng bộ khi mất mạng. Dữ liệu tracking tần số cao, audio/video nên lưu theo file. **Một phần.** Video có lưu đệm cục bộ trên Web. Cơ chế ghi bền vững và tự đồng bộ bù cho dữ liệu phiên thuộc FEAT-14.
- [x] Xuất được dữ liệu theo trẻ hoặc phiên dưới dạng CSV/JSON/JSONL và các file media nếu có. Gói xuất kèm phiên bản hệ thống/học liệu, mô tả trường dữ liệu, đơn vị và tần số lấy mẫu đã khai báo (FEAT-13).
- [ ] Lưu kèm đầy đủ cấu hình bài tập thực tế của từng phiên. **Một phần.** Đã có cấu hình TTS V2 trong metadata phiên. Còn thiếu snapshot đầy đủ tham số bài tập.

### Đợt 1 — Ưu tiên triển khai trước trên VRA Web (Gạch đầu dòng 1 & 3 — FEAT-13):

- [x] Tổ chức dữ liệu & đọc trực tiếp bằng Python: Dữ liệu xuất được phân cấp theo mã trẻ (`child_code`) → mã phiên (`session_id`) → từng nhóm dữ liệu (hồ sơ nghiên cứu, tổng hợp phiên, chi tiết nhiệm vụ/câu hỏi, log luồng bài học, nhãn hành vi chuyên gia, cảnh báo tự động, đánh giá kỹ năng và video media). Đã kiểm thử đọc và nối bảng bằng Python (`pandas`/`json`/`csv`) mà không cần kết nối VRA.
- [ ] Có khóa liên kết thống nhất tới phiên và lần thử ở mọi bảng phát sinh trong phiên. **Một phần.** Các bảng theo phiên có `child_code` và `session_id`. Dòng node trong gói xuất chưa có `activation_id` để nối với lần thử lặp.
- [x] Tách thông tin định danh cá nhân (Zero-PII) & phân quyền: Khóa cứng chế độ ẩn danh nghiên cứu cho các bảng xuất, loại khỏi các trường dữ liệu tên thật trẻ, ngày sinh gốc, SĐT, email, thông tin phụ huynh và danh tính thật của chuyên gia; thay bằng child_code, tuổi (năm/tháng) và mã giả danh chuyên gia tất định (EXP_XXXXXXXX), đồng thời lọc PII trong ghi chú tự do và chống lỗi công thức CSV. Chặn hoàn toàn quyền xuất đối với Phụ huynh; chỉ Chuyên gia được phân công (xuất theo 1 phiên hoặc 1 trẻ), Quản lý trung tâm (xuất theo 1 trẻ hoặc toàn trung tâm thuộc quyền quản lý) và Quản trị viên được phép xuất, có giới hạn tần suất và ghi nhật ký kiểm toán truy cập. Đã kiểm thử việc lọc định danh trên các gói dữ liệu mẫu. Video tùy chọn là bản ghi gốc.
- [x] Định dạng xuất, media, tài liệu mô tả & chia đợt: Hỗ trợ xuất theo 1 phiên, 1 trẻ và toàn trung tâm dưới dạng gói `.zip` đầy đủ (đóng gói trên trình duyệt, chứa trọn bộ các tệp CSV/JSON/JSONL cùng tùy chọn video qua liên kết có thời hạn; chốt chỉ tải gói `.zip`, không tải lẻ từng tệp). Gói ZIP có `manifest.json` (`rubric_version: "vra-rubric-v2"`), `data_dictionary.json` (`score_numeric` thang `ordinal_1_4`), bộ lọc ngày và tên lô `part X/N`.
- [ ] Xuất đầy đủ nhật ký của các phiên dài. **Một phần.** API hiện giới hạn 500 `lesson_events` mỗi phiên. Phần cấu hình bài tập thực tế còn thiếu như ghi ở trên.

### Đợt 2 — Triển khai bổ sung sau trên kính VR và Web (Gạch đầu dòng 2 — FEAT-14):

- [ ] Bổ sung cơ chế ghi cục bộ bền vững trên kính VR (Application.persistentDataPath) và lưu nháp cục bộ trên Web để tự động đồng bộ bù khi mất kết nối mạng. **Chưa triển khai.**
- [ ] Ghi luồng dữ liệu tracking cảm biến tần số cao **20–50 Hz** (mặc định **50 Hz**, cho phép chọn **20 Hz** theo cấu hình thiết bị/phiên) theo tệp nén (`.jsonl.gz`) lưu trên Storage; phần `manifest.json` ở Đợt 1 đã thiết kế sẵn trường `telemetry_files` và `sampling_rates_hz.tracking_raw_hz` để tích hợp liền mạch về sau mà không làm thay đổi cấu trúc gói dữ liệu. **Chưa triển khai ghi tệp.** Hai trường trong manifest đã có, lần lượt là `[]` và `null`.

## 6. Kiểm tra chất lượng dữ liệu và hoàn thiện hệ thống

- [ ] Sau mỗi phiên kiểm tra dữ liệu đã lưu đủ chưa, các mã có khớp nhau không, tần số thực tế, timestamp, các đoạn mất tracking và lỗi đồng bộ. **Chưa thấy kiểm tra tự động sau mỗi phiên.**
- [ ] Rà soát chức năng tạm dừng, tiếp tục, bỏ qua nhiệm vụ, điều chỉnh âm lượng, thời gian chờ, gợi ý và kết thúc phiên. Chuyên gia phải có quyền dừng ngay; xử lý an toàn khi mất kết nối, mất tracking, tháo kính hoặc ứng dụng lỗi. **Một phần.** Đã có các điều khiển theo loại bài và biên bản kiểm thử dừng sớm, rớt mạng hoặc kính tắt đột ngột. Chưa xác nhận xử lý mất tracking hoặc tháo kính.
- [ ] Kiểm tra việc bổ sung ghi dữ liệu có làm giảm FPS, tăng độ trễ, nóng kính hoặc mất ổn định hệ thống không. Kiểm tra cả trường hợp dừng giữa chừng, mất mạng và đổi trẻ trên cùng thiết bị. **Một phần.** Có biên bản thử dừng giữa chừng và mất mạng. Chưa thấy kết quả đo đầy đủ về FPS, độ trễ, nhiệt độ, độ ổn định hoặc đổi trẻ trên cùng thiết bị.

## 7. Chuẩn bị cho buổi thử nghiệm tại trung tâm

- [ ] Chạy thử nội bộ toàn bộ quy trình với các dạng bài dự kiến sử dụng: chọn hồ sơ, ghép nối kính, thực hiện nhiệm vụ, trợ giúp, kết thúc phiên, xuất và đọc dữ liệu. **Một phần.** Có biên bản thử từng luồng trên kính, dừng sớm và xuất/đọc dữ liệu. Chưa thấy biên bản chạy toàn bộ quy trình tại trung tâm.
- [ ] Chuẩn bị biểu mẫu đánh giá ban đầu, ghi nhận trong phiên và sau phiên cùng chuyên gia. Phân biệt phiên làm quen với phiên thu dữ liệu; ghi cả các trường hợp không hoàn thành, không chấp nhận kính hoặc phải dừng. **Một phần.** Đã có biểu mẫu đánh giá, gán nhãn trong/sau phiên và trạng thái dừng sớm. Chưa xác nhận biểu mẫu đã thống nhất với GDĐB hoặc có cách ghi riêng phiên làm quen và ca từ chối kính.
- [ ] Nếu điều kiện cho phép và chuyên gia đồng ý, bố trí nhiều phiên trên cùng một trẻ để có dữ liệu theo thời gian. **Chờ xác nhận.** Hệ thống hỗ trợ xếp lịch và theo dõi nhiều phiên theo trẻ. Chưa thấy biên bản tổ chức thực tế.
