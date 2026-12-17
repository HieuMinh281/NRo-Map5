# NRo · Màn 5 — Điện ngai vàng

Gói màn 5 dành cho dự án NRo hiện tại trên Unity 6000.6.2f1. Gói này cần các hệ thống dùng chung của dự án gốc để chạy.

![Bản đồ](Assets/Map/Map5_Full.png)

## Cách tích hợp

1. Tạo nhánh trong dự án NRo và đóng Unity trước khi chép tệp.
2. So sánh và hợp nhất hai tệp dùng chung trong Assets/Scripts gồm MapProfile.cs và MapColliderFromCsv.cs. Giữ các trường groundSurface và floatingPlatforms để mặt sàn, cầu thang và hai bục bay đúng vị trí.
3. Chép các tệp còn lại trong Assets vào đúng đường dẫn, giữ nguyên tệp .meta để Unity nhận diện các tham chiếu.
4. Mở Assets/Scenes/Map5_Throne.unity và nhấn Play.

Dự án gốc cung cấp nhân vật, quái thường, camera, HUD, cổng dịch chuyển, âm thanh, hiệu ứng chiến đấu, hệ thống sát thương, lưu tiến độ và các tài nguyên dùng chung. Không mở riêng thư mục này như một dự án Unity độc lập.

## Boss

Zarbon có hai dạng và chiêu Mưa Sao Băng. Frieza biến hình ở 75%, 50% và 25% HP, kết thúc ở Golden Frieza. Từ dạng 3, Frieza có thể gọi cột năng lượng.

![Aura](Map5-Aura-Preview.png)

Sprite nhân vật được chuyển thể từ bộ ảnh SNES do chủ dự án cung cấp, trích xuất bởi Omega.
