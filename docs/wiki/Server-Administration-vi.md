> 🌐 [English](Server-Administration) | **Tiếng Việt**

# Quản trị Server (`/server`)

Cấu hình các tính năng cấp server cho **Fischl TCG Bot** (`gitcg-netcord`), bao gồm kênh tự động giải mã deck code, kênh cha được phép tạo thread nhận báo cáo/thông báo trận đấu, kênh nhận thông báo trận đấu trực tiếp và liên kết mời (invite URL) công khai của server.

> **Điều kiện & Quyền hạn:**
> - Toàn bộ lệnh `/server` **chỉ hoạt động bên trong Server Discord** (không dùng trong DM).
> - Yêu cầu quyền **Manage Server (`ManageGuild`)** hoặc **Administrator**.
> - Mọi phản hồi của nhóm lệnh `/server` đều ở chế độ **ephemeral** (chỉ quản trị viên chạy lệnh nhìn thấy).

---

## 1. Xem Tổng quan Cấu hình (`/server overview show`)

```text
/server overview show
```

Hiển thị bảng tổng hợp riêng tư (ephemeral) gồm:
- **Server Invite URL** đang cấu hình (và thời điểm cập nhật gần nhất)
- Danh sách **Card Code Channels** đã đăng ký (kèm kiểu ảnh)
- Danh sách **Daily Report Channels** đã duyệt (kèm ngày thêm)
- Danh sách **Match Tracking Channels** đã duyệt (kèm ngày thêm)
- Gợi ý nhanh các lệnh quản trị thường dùng

---

## 2. Cấu hình Link mời Công khai (`/server invite`)

Khi người chơi chạy `/card-snapshot report list` trong DM, bot có thể gợi ý **Suggested Report Servers** — các server cộng đồng vừa có kênh báo cáo được duyệt vừa có invite URL — để người chơi tham gia và đăng ký nhận báo cáo trong thread.

| Lệnh con | Tham số | Mô tả |
| :--- | :--- | :--- |
| `/server invite set` | `url:<https://discord.gg/...>` | Đặt hoặc cập nhật link mời Discord công khai của server (bắt buộc là URL `http://` hoặc `https://` hợp lệ). |
| `/server invite view` | — | Xem link mời hiện tại và thời điểm cập nhật cuối. |
| `/server invite remove` | — | Gỡ link mời đã cấu hình khỏi server. |

---

## 3. Quản lý Kênh Tự động Giải mã Deck Code (`/server cardcode`)

Đăng ký các kênh mà bot sẽ tự động nhận diện mã chia sẻ 68 ký tự **hoặc** ảnh bộ bài xuất từ game khi thành viên gửi hoặc chuyển tiếp (forward) tin nhắn, sau đó trả lời kèm ảnh bộ bài mà không cần gõ `/deck` hay `/deck-scan`.

- **Ưu tiên mã chữ trước**: Nếu tin nhắn chứa cả mã 68 ký tự hợp lệ và ảnh đính kèm, bot chỉ giải mã mã chữ.
- **Giới hạn tự quét ảnh**: Nhận ảnh `PNG`, `JPEG`, `WebP` tối đa **10 MB** (tối đa **4 ảnh** mỗi tin nhắn; tin nhắn hơn 4 ảnh mà không có mã chữ sẽ được bỏ qua).
- **Reaction**: Đổi `🔍` → `✅` khi thành công, hoặc `🔍` → `❌` nếu không nhận diện được mã/ảnh deck hợp lệ (kể cả ảnh chụp màn hình thường hoặc file không hỗ trợ).
- **Quyền bot cần có**: **View Channel**, **Send Messages**, **Attach Files**, **Read Message History**, **Add Reactions** và **Create Public Threads** (khi tạo thread cho nhiều bộ bài).

| Lệnh con | Tham số | Mô tả |
| :--- | :--- | :--- |
| `/server cardcode add` | `[channel:<#kênh>]` `[type:<kiểu_ảnh>]` | Đăng ký (hoặc cập nhật) kênh tự động giải mã code. `channel` mặc định là kênh hiện tại; `type` mặc định là `img-game-background`. |
| `/server cardcode remove` | `[channel:<#kênh>]` | Hủy đăng ký kênh khỏi tính năng giải mã code (mặc định là kênh hiện tại). |
| `/server cardcode list` | — | Liệt kê tất cả kênh nhận diện code và kiểu ảnh đang dùng trong server. |

### Các kiểu ảnh hỗ trợ (`type`)

- **`img-game-background`** *(mặc định)*: Nền phong cách trong game với ảnh nhân vật và danh sách thẻ hành động.
- **`img-simplest`**: Bố cục lưới tối giản, gọn nhẹ, dễ nhìn nhanh.
- **`img-genshincards`**: Bố cục phong cách genshincards hiển thị chi phí xúc xắc và danh sách thẻ chi tiết.

*(Lưu ý: Hãy chọn một trong 3 kiểu ảnh trên khi cấu hình `/server cardcode add`.)*

---

## 4. Quản lý Kênh Cha cho Thread Báo cáo & Theo dõi Trận (`/server report-channel`)

Để giữ các kênh báo cáo gọn gàng, việc đăng ký `/card-snapshot report` và đăng ký theo Thread của `/tcg-track` sử dụng **Discord Thread** tạo bên dưới các **kênh cha (parent channels)** do quản trị viên duyệt.

| Lệnh con | Tham số | Mô tả |
| :--- | :--- | :--- |
| `/server report-channel add` | `[channel:<#kênh>]` | Duyệt một kênh cha cho phép đăng ký Thread của `/card-snapshot report` và `/tcg-track` (mặc định là kênh hiện tại). |
| `/server report-channel remove` | `[channel:<#kênh>]` | Gỡ quyền kênh cha đã duyệt (mặc định là kênh hiện tại). |
| `/server report-channel list` | — | Liệt kê tất cả kênh cha đang được duyệt nhận báo cáo trong server. |

> **Mẹo:** Hãy đảm bảo bot có quyền **View Channel**, **Send Messages in Threads** và **Embed Links** tại các kênh cha đã duyệt để báo cáo hằng ngày và thông báo trận đấu gửi thành công.

---

## 5. Quản lý Kênh Nhận Thông báo Trận Trực tiếp (`/server match-channel`)

Nếu bạn muốn thành viên nhận thông báo trận `/tcg-track` trực tiếp vào một kênh chung trong server (ví dụ `#match-feed`) mà không cần tạo Thread, hãy duyệt một hoặc nhiều kênh văn bản / thông báo chuẩn:

| Lệnh con | Tham số | Mô tả |
| :--- | :--- | :--- |
| `/server match-channel add` | `[channel:<#kênh>]` | Duyệt một kênh text hoặc announcement chuẩn để thành viên dùng trực tiếp với `/tcg-track subscribe` (mặc định là kênh hiện tại; không nhận thread, forum, voice hoặc category). |
| `/server match-channel remove` | `[channel:<#kênh>]` | Hủy duyệt kênh theo dõi trận trực tiếp (mặc định là kênh hiện tại) và tự động vô hiệu hóa các đăng ký đang trỏ tới kênh đó. |
| `/server match-channel list` | — | Liệt kê tất cả kênh nhận thông báo trận trực tiếp đang được duyệt trong server. |

> **Mẹo:** Đảm bảo bot có quyền **View Channel**, **Send Messages** và **Embed Links** tại kênh đã duyệt. Thành viên vẫn có thể đăng ký từ kênh khác bằng `/tcg-track subscribe channel:<#match-feed>` ngay cả khi kênh feed tắt quyền gửi tin nhắn của thành viên.

---

## Trang liên quan

- [Tra cứu Bộ bài & Lá bài](Deck-and-Card-Lookup-vi) — Cách tính năng tự nhận diện deck code hoạt động với thành viên
- [Thống kê Thẻ & Báo cáo hằng ngày](Card-Stats-and-Reports-vi) — Cách thành viên đăng ký báo cáo hằng ngày trong Thread với `/card-snapshot report subscribe`
- [Theo dõi Trận đấu TCG](TCG-Match-Tracking-vi) — Cách thành viên đăng ký nhận thông báo trận đấu trong kênh được duyệt hoặc Thread với `/tcg-track subscribe`

---

## Ngôn ngữ mặc định của bot (`/server language`)

Quản trị viên server (`ManageGuild` hoặc `Administrator`) có thể cấu hình ngôn ngữ giao diện mặc định cho bot trong server (`Auto`, `en-US` hoặc `vi-VN`):

- `/server language set locale:<auto|en-US|vi-VN>` — Đặt ngôn ngữ mặc định cho server (từng người dùng vẫn có thể tự ghi đè trong `/dashboard`).
- `/server language view` — Xem ngôn ngữ mặc định hiện tại.
- `/server language reset` — Đặt lại ngôn ngữ mặc định về `Auto`.

Tên lệnh tiếng Việt trên Discord theo quy tắc hybrid ASCII không dấu (ví dụ: `/server ngon-ngu dat`, `xem`, `dat-lai`).
