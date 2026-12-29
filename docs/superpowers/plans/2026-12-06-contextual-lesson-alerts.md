# Kế hoạch sửa cảnh báo theo ngữ cảnh bài học

> **Thực thi:** Dùng superpowers:executing-plans hoặc superpowers:subagent-driven-development. Các mục chưa đánh dấu là công việc triển khai.

**Mục tiêu.** Dừng cảnh báo sai ở Timeline, hội thoại và lượt nói có nút XR. Giữ cảnh báo có căn cứ ở bước tương tác vật lý và giữ tín hiệu theo dõi cho chuyên viên.

**Kiến trúc.** Vá Web trước bằng trạng thái thực của bài học. Sau đó Unity xác nhận hai phép đo hợp lệ và gửi chúng cùng revision trong snapshot RTDB. Web giữ các luật và ngưỡng hiện có, đồng thời kiểm tra lượt và thứ tự mẫu trước khi tính thời gian.

**Căn cứ.** Review trong chat ngày 06/12/2026. Firebase loại trường mảng rỗng, Unity đang dùng Transform của nguồn thoại làm mục tiêu giả, và hook hiện tính 40 giây xao nhãng từ hai mẫu cách nhau 40 giây. Đọc [bridge Unity](../../../Assets/Project/Scripts/Gameplay/LessonGraphV2/Integration/LessonGraphSensorBridgeV2.cs) và [hook Web](../../../../VRA-web/src/app/dashboard/expert/_hooks/useLiveTelemetry.ts) trước khi triển khai.

## Phạm vi và quyết định

- Unity phát telemetry qua `behavior_snapshots/{sessionId}`. Cập nhật đồng bộ producer C# và consumer TypeScript. Giữ nguyên LiveKit DataPacket, Agent nhắc khi bé im lặng, cấu hình ngưỡng và cách lưu báo cáo hiện hành.
- Với Web mới và Unity cũ, dùng bản vá Task 1 để giữ cảnh báo vật thể đang có. Nguồn thoại có binding và tên mục tiêu giả hoặc timestamp hint còn từ lượt trước vẫn có thể báo sai cho đến khi kính dùng producer mới.
- Mẫu Unity mới có ba trường bổ sung `state_revision: number`, `gaze_valid: boolean` và `hand_distance_valid: boolean`. C# dùng `int` cho revision, cùng kiểu với `LessonStateV2.state_revision`. Hai cờ true khi bước cần phép đo tương ứng **và** cửa sổ có mẫu đo hợp lệ. Giá trị zero hợp lệ vẫn là zero. Các trường trong TypeScript là optional để đọc bản cũ.
- `idle` dùng mốc `last_visual_hint_time` đúng lượt và binding. Giữ điều kiện hiện hành là auto-hint tắt, chu kỳ nhắc dương và đã đủ thời gian từ gợi ý được chấp nhận. Giữ dữ liệu hint trong lúc pause nếu cần hiển thị, nhưng reset mốc trước khi lấy mẫu cho lượt tiếp theo.
- Chỉ detector mới cần khớp revision. Raw telemetry giữ quy tắc nhận hiện có. Mẫu đến trước state có thể bị bỏ qua cho mục đích cảnh báo, ưu tiên giảm báo sai và chấp nhận bắt đầu tính muộn. Không đệm chờ đồng bộ trong đợt này.
- Mốc đã đọc và lịch sử cảnh báo có phạm vi tab đang theo dõi. Giữ hành vi dựng lại từ lịch sử khi mở hoặc reload tab, chỉ đối với mẫu khớp lượt đang chạy. Đăng ký lại trong cùng tab bỏ các mẫu đã đọc. Lưu độ bao phủ và đồng bộ cảnh báo giữa nhiều tab là phạm vi riêng.
- Trước khi sửa symbol, chạy GitNexus `impact` ở repo tương ứng và báo direct callers, flows và risk. Báo trước nếu HIGH hoặc CRITICAL. Trước khi bàn giao kiểm tra diff, chạy `git diff --check` trên phạm vi sửa và `detect_changes` ở hai repo. Người dùng chạy Unity EditMode và kiểm tra trên kính.

## Các ca cần khóa bằng kiểm thử

| Trường hợp | Kết quả |
|---|---|
| Timeline trên 6 giây, RTDB bỏ `active_binding_ids` | Telemetry vẫn tới, cả ba luật không phát alert. |
| V2 đang đợi state nhưng nhận mẫu hình dạng legacy | Không chạy detector legacy. Runtime legacy đã xác định chạy luật đang có. |
| Voice và nút XR, bước đứng vị trí, bước chạm vật | Hai trường hợp đầu không được tính khoảng cách tay. Bước chạm thật có thể dùng cả hai phép đo. Bước đứng vị trí chỉ có gaze nếu đã gắn đích nhìn có chủ đích. |
| Mất camera/tay, buffer rỗng, mẫu trùng hoặc mẫu cách nhau quá 3 giây | Không tạo chuỗi đủ ngưỡng từ phần thiếu. Dữ liệu hợp lệ kế tiếp mở chuỗi mới. |
| Pause/resume, quest con lặp dưới cùng activation cha, hoặc hint đến muộn | Revision cũ không cập nhật detector. Hint lượt trước không mở idle ở lượt mới. Alert hợp lệ đã ghi giữ trong tóm tắt. |

## Task 1. Vá Web cho phiên V2 chưa nhận diện được bước tương tác

**Tệp Web.** `src/lib/live-telemetry-v2.ts`, `src/lib/live-telemetry-v2.test.ts`, `src/app/dashboard/expert/_hooks/useLiveTelemetry.ts`, `src/app/dashboard/expert/session/[id]/page.tsx`.

**Giao diện.** Thêm tham số cuối `expectedRuntime: LessonRuntime | null` vào `useLiveTelemetry` từ trang phiên. Thêm `canEvaluateBehaviorAlerts(snapshot: Record<string, unknown>, state: LessonStateV2 | null, expectedRuntime: LessonRuntime | null): boolean` trong `live-telemetry-v2.ts`. Dấu V2 từ state, payload hoặc trang phiên được ưu tiên. Khi trang và payload đều chưa xác định runtime, giữ hiển thị và chờ state/runtime trước khi phát alert. Giữ riêng điều kiện nhận mẫu hiển thị và điều kiện tạo alert.

- [ ] Thêm ca fail trước khi sửa. Mẫu V2 đang chạy với binding chuẩn hóa rỗng thì bỏ qua detector dù field RTDB bị thiếu. Mẫu rỗng/kiểu sai hoặc `expected_target: "None"` cũng không đủ điều kiện. Mẫu đang chờ state với runtime V2, kể cả khi payload giống legacy, không tạo cảnh báo. Mẫu touch hợp lệ và phiên legacy đã xác nhận đi qua điều kiện cũ. Tạo ít nhất một ca Loop có binding con để khóa việc áp dụng theo binding.
- [ ] Chạy `npm run test:app -- src/lib/live-telemetry-v2.test.ts` tại VRA-web để kiểm tra ca mới thất bại đúng lý do.
- [ ] Đưa điều kiện Web vào trước các luật, sau phần cập nhật hiển thị. Với V2 dùng `state.bindings` đã chuẩn hóa, không suy dựa vào loại node. Khi bước không đủ điều kiện, xóa bộ đếm và ID đang theo dõi, giữ lịch sử tóm tắt.
- [ ] Chạy lại lệnh trên và tái hiện Timeline offline bằng snapshot bỏ mảng rỗng. Bản vá này có thể phát hành độc lập.

## Task 2. Chốt luật đọc snapshot mới và thời gian liên tục trên Web

**Tệp Web.** Các tệp Task 1, `src/types/lesson-graph-v2.ts`, và ca tích hợp mới `src/app/dashboard/expert/_hooks/useLiveTelemetry.test.ts`. Listener RTDB hiện đã chuyển key mẫu vào callback, dùng giao diện đó.

**Giao diện.** Thêm các field optional nêu ở phần phạm vi vào `LessonSensorSnapshotV2`. Chỉ xét ba field sau khi xác định phiên V2. Khi khớp session/run/node/activation/revision và trạng thái `running` có binding đang hoạt động, dùng ba field hợp lệ kể cả khi `expected_target` trống. Vắng cả ba thì áp dụng tương thích Task 1. Payload chỉ có một phần các trường hoặc sai kiểu vẫn hiển thị khi hợp lệ theo luồng hiện tại và bỏ qua detector.

- [ ] Viết test qua callback subscription của hook. Dùng mẫu mock React trong `src/hooks/useLessonGraphRemoteV2.test.ts` và stub RTDB, giữ detector chạy thật. Assert state đến trước mẫu thì chạy đúng luật, mẫu đến trước state bị bỏ qua, revision cũ cùng parent không sinh alert, `false` khác thiếu field, và zero hợp lệ vẫn là kết quả đo. Mẫu legacy có ba field mặc định vẫn đi đường legacy.
- [ ] Khóa biên thời gian. Chuỗi xấu tại 2/4/6/8 giây phát lần đầu ở t = 8 với `time_offset = 2` và `duration_sec = 6`. Hai mẫu tại 2/42 giây không phát. Chuỗi chần chừ chỉ giữ qua một đoạn gián đoạn đã quan sát tối đa 2 giây. Kiểm tra trở lại đúng biên 2 giây và sau hơn 2 giây. Kiểm tra mẫu sai thứ tự, đọc lịch sử ở lần mở tab và phát lại cùng chuỗi trong tab.
- [ ] Viết thêm ca quay lại từ pause, gợi ý thứ hai cùng lượt, thay đổi cấu hình hint giữa phiên và tóm tắt chứa alert hợp lệ đã phát trước khi đổi bước. Dùng test sẵn có cho merge tóm tắt.
- [ ] Chạy `npm run test:app -- src/lib/live-telemetry-v2.test.ts src/app/dashboard/expert/_hooks/useLiveTelemetry.test.ts src/lib/live-session-summary.test.ts` và xác nhận các ca mới bắt lỗi hiện tại.
- [ ] Giữ một đăng ký RTDB theo session và vòng đời theo dõi. Đọc state, muted groups và lesson parameters mới nhất qua ref, chuyển reset scope ra khỏi logic đăng ký lại. Tách đối chiếu revision khỏi render telemetry. Giữ watermark của khóa RTDB dạng mili-giây trong tab, reset khi đổi session. Bỏ mẫu trùng hoặc đến lùi theo khóa; trong cùng scope bỏ mẫu có `time_offset` không tăng. Mẫu thiếu offset hợp lệ không dùng giờ trình duyệt để tính alert.
- [ ] Với mẫu mới, `distraction` cần `gaze_valid === true` và tỷ lệ hữu hạn trong [0, 1]. `hesitation` cần `hand_distance_valid === true`, tỷ lệ hữu hạn trong [0, 1] và khoảng cách hữu hạn không âm. Khi loại phép đo mất hiệu lực, reset bộ đếm tương ứng. Với V2 cũ và mới, reset chuỗi xao nhãng/chần chừ khi khoảng cách giữa hai mẫu vượt 3 giây. Đây là ngưỡng dữ liệu cho chu kỳ 2 giây với 1 giây dung sai. Giữ các ngưỡng hành vi hiện có, gồm 6 giây và grace 2 giây cho chần chừ. Giữ cách xét thời lượng của legacy đã xác nhận.
- [ ] Xét `idle` từ hint đúng scope ở snapshot mới. Chốt alert đang mở khi có hint mới, cấu hình idle đổi hoặc mất mẫu. Giữ thời lượng cuối đã quan sát. Sau khoảng mất mẫu, mở chuỗi từ `max(last_visual_hint_time, time_offset của mẫu hợp lệ đầu tiên sau khoảng trống)` và đợi đủ chu kỳ nhắc. Ví dụ hint t = 2, chu kỳ 6 giây, nhận lại mẫu tại 40/42/44/46 thì phát sớm nhất ở t = 46 với thời lượng 6 giây. Áp dụng ràng buộc mất mẫu cho V2 cũ và mới.
- [ ] Chạy lại ba test và `npx tsc --noEmit`. Xác nhận trang V2 pending vẫn hiển thị đúng trạng thái, và sample cũ vẫn hoạt động theo Task 1.

## Task 3. Phát phép đo và gợi ý theo đúng binding từ Unity

**Tệp Unity.** `Assets/Project/Scripts/Core/Models/AggregatedSnapshot.cs`, `Assets/Project/Scripts/Core/Telemetry/SensorHarvester.cs`, `Assets/Project/Scripts/Gameplay/LessonGraphV2/Integration/LessonGraphSensorBridgeV2.cs`, `Assets/Project/Scripts/Gameplay/LessonGraphV2/Questing/Sources/QuestSourceV2.cs`, `Assets/Project/Scenes/Bathroom-V2.unity` và test hiện có `Assets/Project/Scripts/Gameplay/LessonGraphV2/Tests/Editor/LessonGraphSensorLifecycleV2Tests.cs`.

**Giao diện.** Trên nguồn quest thêm reference Inspector tùy chọn `Transform TelemetryGazeTarget` và `Collider TelemetryHandTarget` qua thuộc tính chỉ đọc. Bridge chuyển `int stateRevision`, `Transform[] gazeTargets` và `Collider[] handTargets` xuống `SetLessonGraphScope`, bên cạnh danh sách binding và target hiện có cho nhãn. `AggregatedSnapshot` xuất ba field theo giao diện Task 2.

- [ ] Thêm EditMode assertions. Voice/UI và vị trí không khai báo target cho tay. Nguồn touch có collider tay và điểm nhìn có thể báo cả hai cờ. Buffer trống, camera/tay mất, target không hoạt động hoặc chỉ một frame đo được cho cờ false. Khóa biên quan sát ở 1,5 giây của cửa sổ danh nghĩa 2 giây. Gaze hợp lệ nhưng không nhìn mục tiêu cho cờ true với tỷ lệ 0. Kiểm tra JSON có cả field false lẫn revision.
- [ ] Thêm ca đổi lượt trong Loop cùng parent, hai lần lặp cùng binding set và pause/resume. Kiểm tra buffer không gộp qua scope và hint cũ/cùng binding nhưng sai revision không vào scope mới. Chỉ chấp nhận `VISUAL_HINT` đã accepted, có binding còn trong scope và result state khớp danh tính/revision hiện tại.
- [ ] Xác minh tĩnh đường gọi và giữ kiểm tra serialization hiện có. Bàn giao `LessonGraphSensorLifecycleV2Tests` làm filter EditMode để người dùng chạy trên Unity. Ghi rõ kết quả tĩnh và kết quả Unity đã có khi bàn giao.
- [ ] Phân tách mục tiêu trong bridge từ binding đang chạy. Tính tỷ lệ riêng trên mẫu có quan sát hợp lệ cho từng phép đo. Cộng thời gian fixed step của các mẫu hợp lệ, với mức tối thiểu 1,5 giây cho cửa sổ 2 giây để một frame không đại diện cả cửa sổ. Loại collider/transform bị mất hoặc vô hiệu. Kiểm tra trạng thái tracking nếu rig có tín hiệu này. Giữ telemetry chuyển động khác và nhãn mục tiêu hiện có. Khi đổi lượt/revision, reset buffer và mốc hint trước cửa sổ lấy mẫu mới.
- [ ] Gắn các target có chủ đích ở Bathroom. Kiểm tra 6 binding `washing-hand.*` hiện có và dùng collider thao tác của từng nguồn cho tay. Gắn điểm nhìn trên vật được đưa ra làm đích như vòi, bình xà phòng và máy sấy. Với vùng rửa/xoa tay, chỉ gắn gaze nếu scene có đích nhìn trực quan. Giữ reference rỗng cho Timeline, giáo viên, HelloFriend voice/UI và `learntoask.move-position.hold`.
- [ ] Kiểm tra diff scene và fileID reference; yêu cầu rerun filter EditMode sau khi triển khai. Phạm vi sensor V2 nằm trong RTDB. LiveKit/Python không nhận các field này.

## Task 4. Kiểm thử kết hợp và phát hành

- [ ] Chạy Web mới với fixture Unity cũ. Timeline dài không báo sai, touch giữ cảnh báo có sẵn, và V2 pending không chạy đường legacy.
- [ ] Chạy Web mới với Unity mới. Trên HelloFriend, qua Timeline và bốn lượt voice/nút; trên LearnToAsk, qua đoạn cô nói và bước đứng vị trí; trên Bathroom, thao tác vòi và lặp wet-hands. Kiểm tra một đoạn bỏ nhìn đủ ngưỡng vẫn tạo xao nhãng ở bước có đích nhìn, và một đoạn tới gần nhưng chưa chạm đủ ngưỡng vẫn tạo chần chừ ở bước đo tay.
- [ ] Trong Bathroom, dùng lời gợi ý trực quan được chấp nhận khi auto-hint tắt, kiểm tra idle sau đúng chu kỳ. Chuyển bước, pause/resume và mô phỏng mất mẫu trên 3 giây. Xác nhận gợi ý cũ và khoảng thiếu dữ liệu không sinh alert. Xác nhận các alert hợp lệ ở bước trước vẫn có trong tóm tắt.
- [ ] Phát hành Web trước, sau đó nâng Unity ở ranh giới phiên. Làm mới dashboard/đóng tab cũ trước phiên dùng producer mới, vì tab cũ vẫn dùng luật cũ. Chỉ khi cần tắt rộng trên một nhóm kính cũ mới mở một hạng mục báo cáo để biểu diễn «chưa đánh giá» và xử lý so sánh radar giữa các phiên bản.
