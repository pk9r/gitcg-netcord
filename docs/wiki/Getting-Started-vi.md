> 🌐 [English](Getting-Started) | **Tiếng Việt**

# Bắt đầu sử dụng

Hướng dẫn này giúp bạn làm quen với **Fischl TCG Bot** (`gitcg-netcord`) trong server Discord hoặc tin nhắn riêng (DM).

> **Lưu ý về ngôn ngữ trên Discord:** Toàn bộ tên lệnh slash, mô tả tham số và embed phản hồi của bot đều hiển thị bằng tiếng Anh. Tuy nhiên, bạn vẫn có thể chọn ngôn ngữ lá bài/bộ bài (bao gồm Tiếng Việt `vi-vn`) thông qua tham số `lang` trong `/deck` và `/tcg-card`.

---

## 1. Bot hoạt động ở đâu?

Tất cả lệnh dành cho người chơi đều dùng được trong **cả Server Discord lẫn Tin nhắn riêng (DM)** với bot:

| Ngữ cảnh | Lệnh hỗ trợ | Ghi chú |
| :--- | :--- | :--- |
| **Kênh Server Discord** | `/ping`, `/deck`, `/tcg-card`, `/tcg`, `/card`, `/hoyolab *`, `/card-snapshot save\|list\|daily\|delete`, `/tcg-track enable\|disable\|destinations\|stats\|history` | Kênh được admin bật nhận diện code sẽ tự động giải mã deck code khi bạn gửi tin nhắn (`/server *` yêu cầu quyền `ManageGuild`) |
| **Thread trong Server** | Toàn bộ lệnh trên + `/card-snapshot report subscribe\|unsubscribe\|list`, `/tcg-track subscribe\|unsubscribe` | Đăng ký báo cáo và thông báo trận theo Thread yêu cầu kênh cha đã được admin server duyệt |
| **Tin nhắn riêng (DM)** | Toàn bộ lệnh người chơi + `/card-snapshot report subscribe\|unsubscribe\|list`, `/tcg-track subscribe\|unsubscribe` | Hãy bật **"Allow direct messages from server members"** trong cài đặt riêng tư Discord để nhận báo cáo và thông báo trận qua DM |

---

## 2. Kiểm tra nhanh (`/ping`)

Dùng `/ping` bất cứ lúc nào để kiểm tra bot có đang trực tuyến và phản hồi bình thường hay không. Bot sẽ trả lời `Pong!`.

---

## 3. Phân biệt lệnh dùng ngay và lệnh cần liên kết HoYoLAB

### Dùng ngay (Không cần tài khoản HoYoLAB)

| Lệnh | Công dụng | Chi tiết |
| :--- | :--- | :--- |
| `/deck` | Vẽ ảnh bộ bài từ mã chia sẻ (sharing code) | [Tra cứu Bộ bài & Lá bài](Deck-and-Card-Lookup-vi) |
| `/tcg-card` | Tra cứu chi phí xúc xắc và mô tả lá bài hành động | [Tra cứu Bộ bài & Lá bài](Deck-and-Card-Lookup-vi) |
| `/tcg uid:<UID>` | Xem lịch sử trận đấu TCG gần đây theo UID công khai | [Quản lý Tài khoản HoYoLAB](HoYoLAB-Account-Management-vi) |
| `/ping` | Kiểm tra độ phản hồi của bot | — |

### Cần liên kết tài khoản HoYoLAB (`/hoyolab add`)

Sau khi liên kết tài khoản HoYoLAB, bạn mở khóa thêm các tính năng cá nhân hóa:

| Lệnh | Công dụng | Chi tiết |
| :--- | :--- | :--- |
| `/hoyolab list\|add\|switch\|remove` | Quản lý một hoặc nhiều tài khoản Genshin Impact / HoYoLAB đã liên kết | [Quản lý Tài khoản HoYoLAB](HoYoLAB-Account-Management-vi) |
| `/deck sharing_code:account-decks` | Chọn và vẽ ảnh các bộ bài đang lưu trên tài khoản HoYoLAB active | [Tra cứu Bộ bài & Lá bài](Deck-and-Card-Lookup-vi) |
| `/tcg` *(không nhập `uid`)* | Tự động lấy lịch sử đấu từ tài khoản đang active | [Quản lý Tài khoản HoYoLAB](HoYoLAB-Account-Management-vi) |
| `/card` | Phân tích tỉ lệ thắng và lượt dùng thẻ bài theo phiên bản hoặc mốc snapshot | [Thống kê Thẻ & Báo cáo hằng ngày](Card-Stats-and-Reports-vi) |
| `/card-snapshot ...` | Lưu mốc thống kê, bật chụp tự động 04:00 sáng và đăng ký báo cáo hằng ngày | [Thống kê Thẻ & Báo cáo hằng ngày](Card-Stats-and-Reports-vi) |
| `/tcg-track ...` | Bật theo dõi trận đấu mỗi 5 phút, nhận thông báo trận mới và xem thống kê/lịch sử trận | [Theo dõi Trận đấu TCG](TCG-Match-Tracking-vi) |

---

## Bước tiếp theo

- Muốn vẽ ảnh bộ bài ngay? Xem [Tra cứu Bộ bài & Lá bài](Deck-and-Card-Lookup-vi).
- Muốn theo dõi tỉ lệ thắng và nhận báo cáo hằng ngày? Xem [Quản lý Tài khoản HoYoLAB](HoYoLAB-Account-Management-vi) để liên kết tài khoản.
- Muốn nhận thông báo tự động sau mỗi trận TCG mới? Xem [Theo dõi Trận đấu TCG](TCG-Match-Tracking-vi).
- Bạn là quản trị viên server? Xem [Quản trị Server](Server-Administration-vi).
