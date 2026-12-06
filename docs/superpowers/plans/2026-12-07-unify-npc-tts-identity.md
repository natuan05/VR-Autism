# Kế hoạch gộp ID NPC và giọng TTS

> **Thực thi** dùng superpowers:subagent-driven-development. Các thay đổi Unity, Web và Agent có thể thực hiện riêng sau khi chốt fixture dùng chung.

**Mục tiêu.** Dùng `npc_binding_id` làm định danh duy nhất khi cấu hình giọng và khi chọn giọng nghe thử trên cấu hình mới. Giữ nguyên dữ liệu các phiên cũ và tái sử dụng cache hiện có.

**Hợp đồng cấu hình mới.** `tts_configuration/shared` nhận `schema_version: 2`, `remote_cache_wait_ms` và `profiles`. Mỗi phần tử trong `profiles` gồm `npc_binding_id` cùng các thiết lập voice, rate và định dạng audio của profile hiện hành. Dạng này bỏ `profile_id` trong phần tử và bỏ `npc_profiles`. Đọc chặt chẽ theo phiên bản và báo lỗi nếu trộn trường của hai phiên bản.

## Tương thích và triển khai

- Cấu hình V1 còn nguyên ánh xạ, kể cả khi ID NPC khác ID profile. Cấu hình V2 suy ra ID profile tương thích trực tiếp từ `npc_binding_id`. Response API, LiveKit DataPacket và định dạng cache v1 tiếp tục hoạt động trong giai đoạn nâng cấp.
- Khóa cache và đường dẫn artifact tiếp tục dùng danh tính cũ. Khi hai ID hiện có trùng nhau, cùng văn bản và thông số giọng phải ra đúng khóa cũ.
- Web chỉ tạo cấu hình V2 mặc định khi tài liệu shared chưa có. Shared V2 được chụp nguyên dạng khi tạo phiên mới. Các API cho kính và Agent cũ vẫn nhận bản chiếu V1. Phiên và shared V1 đã tồn tại được giữ nguyên.
- Chỉ chuyển tài liệu shared hiện có sau khi tất cả bản Web đang phục vụ đã đọc được cả hai phiên bản. Trong đợt phát hành có đồng thời Web cũ và Web mới, xác nhận shared V1 đã tồn tại để tránh Web mới khởi tạo V2 trong lúc Web cũ còn xử lý yêu cầu. Lưu bản V1 chính xác và chuyển có điều kiện dựa trên bản đã kiểm tra. Hàm chuyển từ V1 sang V2 chỉ chấp nhận ánh xạ 1–1, cùng giá trị ID và bao phủ toàn bộ profile. Ánh xạ khác danh tính tiếp tục dùng V1 để giữ giọng và namespace cache.
- Nếu cần quay lại cấu hình shared V1, khôi phục từ bản đã lưu, giữ Web đọc hai phiên bản để các phiên mới đã chụp V2 vẫn hoạt động. Không viết lại snapshot phiên, không di chuyển cache. Triển khai và cập nhật Firestore thực hiện riêng sau khi kiểm thử trên môi trường đích.

## Công việc và kiểm chứng

- [x] **Web.** Cập nhật contract trong `D:/Lab/VRA-web/src/lib/tts-cache-contract.ts`, dữ liệu kiểu, trình đọc preview và transaction tạo snapshot. Kiểm chứng việc tạo mới lưu V2, retry trả đúng bản giữ lại, xác thực và API phiên vẫn xuất V1. Kiểm tra preview trước và sau thay đổi shared. Bao phủ việc từ chối chuyển ánh xạ V1 không thể giữ nguyên khóa.
- [x] **Unity.** Bổ sung nhánh đọc V2 trong `TtsCacheContractsV1.ParseTtsConfig` và kiểm thử parser snapshot bằng harness độc lập. Xác nhận ID teacher và peer được ánh xạ đúng, và V1 vẫn giữ alias cũ.
- [x] **Agent.** Bổ sung nhánh đọc V2 trong `LiveKitAgent/src/tts_cache_contract_v1.py`. Kiểm thử cache client và key golden. Giữ nguyên xử lý LiveKit.
- [x] **Đối chiếu.** Dùng cùng vector `npc_config_v2` trong ba fixture, kiểm tra ID lặp, trường trộn hai phiên bản và key bằng kết quả golden V1. Chạy kiểm thử tập trung, kiểm tra GitNexus và diff trước khi bàn giao.
- [ ] **Kiểm tra trên Unity và môi trường đích.** Chạy `TtsCacheContractV1Tests` và `TtsCacheKeyV1Tests` trong Unity EditMode. Trên kính, phát lời cô mời lên bảng với phiên V1 rồi phiên V2, kiểm tra cùng giọng và cùng khóa cache trong log. Chỉ chuyển cấu hình shared sau khi hoàn tất kiểm tra phát hành.
