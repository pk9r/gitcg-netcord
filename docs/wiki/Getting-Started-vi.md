> 🌐 [English](Getting-Started) | **Tiếng Việt**

# Bắt đầu sử dụng

Hướng dẫn này giúp bạn làm quen với **Fischl TCG Bot** (`gitcg-netcord`) trong server Discord hoặc tin nhắn riêng (DM).

> **Lưu ý về ngôn ngữ trên Discord:** Toàn bộ tên lệnh slash, mô tả tham số và embed phản hồi của bot đều hiển thị bằng tiếng Anh. Tuy nhiên, bạn vẫn có thể chọn ngôn ngữ lá bài/bộ bài (bao gồm Tiếng Việt `vi-vn`) thông qua tham số `lang` trong `/deck` và `/tcg-card`.

---

## 1. Bot hoạt động ở đâu?

Tất cả lệnh dành cho người chơi đều dùng được trong **cả Server Discord lẫn Tin nhắn riêng (DM)** với bot:

| Ngữ cảnh | Lệnh hỗ trợ | Ghi chú |
| :--- | :--- | :--- |
| **Kênh Server Discord** | `/dashboard`, `/ping`, `/deck`, `/tcg-card`, `/tcg`, `/card`, `/hoyolab *`, `/card-snapshot save\|list\|daily\|delete`, `/tcg-track enable\|disable\|subscribe\|unsubscribe\|destinations\|stats\|history` | Tự động giải mã deck code và đăng ký trực tiếp `/tcg-track subscribe` yêu cầu kênh đã được admin server cấu hình (`/server *` cần quyền `ManageGuild`) |
| **Thread trong Server** | Toàn bộ lệnh trên + `/card-snapshot report subscribe\|unsubscribe\|list`, `/tcg-track subscribe\|unsubscribe` | Đăng ký báo cáo và thông báo trận theo Thread yêu cầu kênh cha đã được admin server duyệt |
| **Tin nhắn riêng (DM)** | Toàn bộ lệnh người chơi + `/card-snapshot report subscribe\|unsubscribe\|list`, `/tcg-track subscribe\|unsubscribe` | Hãy bật **"Allow direct messages from server members"** trong cài đặt riêng tư Discord để nhận báo cáo và thông báo trận qua DM |

---

## 2. Bắt đầu nhanh với `/dashboard` (Khuyên dùng)

Chạy `/dashboard` ở bất kỳ đâu (kênh server, thread hoặc DM) để mở **bảng điều khiển tương tác riêng tư (ephemeral)** tổng hợp toàn bộ trạng thái và điều hướng nhanh các tính năng tại một chỗ:

- **Overview**: Hiển thị UID HoYoLAB đang active, trạng thái daily snapshot & báo cáo, trạng thái theo dõi trận đấu và các nút mở nhanh Card Stats, Match Stats, Recent Replays.
- **Accounts**: Chuyển tài khoản active bằng menu chọn, liên kết tài khoản mới, cập nhật UID/token hoặc xóa tài khoản.
- **Snapshots & Reports**: Bật/tắt chụp snapshot tự động lúc 04:00 sáng, lưu hoặc xóa mốc custom, và cấu hình nhận báo cáo qua DM hoặc thread server.
- **Match Tracking**: Bật/tắt theo dõi trận đấu, đăng ký/hủy kênh nhận thông báo, và xem thống kê hoặc lịch sử trận đã track.
- **Lookup & Play**: Mở modal giải mã nhanh deck code và danh sách phím tắt bấm trực tiếp tới `/deck`, `/tcg-card`, `/duel`, `/tcg`.

> Các kết quả mở từ `/dashboard` (`Card Stats`, `Match Stats`, `Match History`, `Recent Replays`, `Quick Decode Deck`) sẽ gửi dưới dạng tin nhắn riêng tư bên dưới, kèm nút **Share to Channel** khi dùng trong server nếu bạn muốn chia sẻ công khai.

---

## 3. Kiểm tra nhanh (`/ping`)

Dùng `/ping` bất cứ lúc nào để kiểm tra bot có đang trực tuyến và phản hồi bình thường hay không. Bot sẽ trả lời `Pong!`.

---

## 4. Phân biệt lệnh dùng ngay và lệnh cần liên kết HoYoLAB

### Dùng ngay (Không cần tài khoản HoYoLAB)

| Lệnh | Công dụng | Chi tiết |
| :--- | :--- | :--- |
| `/dashboard` | Mở bảng điều khiển tổng hợp trạng thái và điều hướng tính năng | — |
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
