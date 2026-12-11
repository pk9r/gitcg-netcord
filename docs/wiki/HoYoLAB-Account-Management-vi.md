> 🌐 [English](HoYoLAB-Account-Management) | **Tiếng Việt**

# Quản lý Tài khoản HoYoLAB

Liên kết một hoặc nhiều tài khoản HoYoLAB / Genshin Impact để sử dụng `/tcg` (không cần gõ UID), `/deck sharing_code:account-decks`, `/card`, `/card-snapshot` và `/tcg-track`.

---

## 1. Liên kết tài khoản HoYoLAB (`/hoyolab add`)

Chạy `/hoyolab add` (hoặc bấm nút **Add account** trong `/hoyolab list`). Tùy theo cấu hình server của bot, bạn có thể liên kết theo một trong hai cách:

### Cách A: Đăng nhập bằng Mật khẩu qua Web *(Khuyên dùng cho điện thoại)*

Nếu bot đã bật trang đăng nhập web, `/hoyolab add` sẽ hiển thị nút **Login with Password (Web)**:

1. Bấm **Login with Password (Web)** để nhận một đường link dùng 1 lần (hết hạn sau 5 phút).
2. Mở link trên trình duyệt điện thoại hoặc máy tính và đăng nhập bằng tài khoản/email và mật khẩu HoYoLAB.
3. Kéo xác minh GeeTest và nhập mã xác minh gửi về email nếu HoYoLAB yêu cầu xác thực thiết bị mới.
4. Nếu tài khoản có nhân vật Genshin Impact ở nhiều server, chọn đúng UID/server ngay trên trang web.
5. Khi hoàn tất, quay lại Discord — bot sẽ cập nhật lại thông báo (hoặc gửi DM) kèm nút **Enable Daily Snapshot**.

> **Tài khoản Google / Apple / Mạng xã hội:** Nếu bạn đăng nhập HoYoLAB bằng Google, Apple, X hoặc Facebook (chưa đặt mật khẩu HoYoverse), hãy chọn **Enter Token Manually**.

### Cách B: Nhập Token thủ công (`ltuid_v2` & `ltoken_v2`)

Bấm **Enter Token Manually** (hoặc điền thẳng vào modal nếu server chưa bật đăng nhập web) với 2 ô:

1. **`Hoyolab user ID (ltuid_v2)`** *(tối đa 10 ký tự)*
2. **`Hoyolab token (ltoken_v2)`** *(thường bắt đầu bằng `v2_...`, tối đa 255 ký tự)*

#### Cách lấy `ltuid_v2` và `ltoken_v2`

1. Mở [HoYoLAB](https://www.hoyolab.com/) trên trình duyệt máy tính và đăng nhập tài khoản của bạn.
2. Mở Công cụ cho nhà phát triển (`F12` hoặc `Ctrl+Shift+I` / `Cmd+Option+I`).
3. Chọn thẻ **Application** *(Chrome/Edge)* hoặc **Storage** *(Firefox)* → **Cookies** → `https://www.hoyolab.com`.
4. Sao chép giá trị của **`ltuid_v2`** và **`ltoken_v2`** rồi dán vào hộp thoại Discord.

> **Bảo mật & Riêng tư:** Tuyệt đối không gửi `ltoken_v2` hay mật khẩu ra kênh chat công khai. Ở chế độ đăng nhập web, mật khẩu chỉ được xử lý tạm thời trong RAM để đổi lấy token phiên và không bao giờ được lưu vào cơ sở dữ liệu hay gửi qua Discord. Mọi phản hồi từ nhóm lệnh `/hoyolab` đều ở chế độ ephemeral (chỉ mình bạn thấy).

Nếu tài khoản HoYoLAB của bạn có nhân vật Genshin Impact ở nhiều server khác nhau, bạn có thể chọn đúng UID/server muốn liên kết.

---

## 2. Xem danh sách & Chuyển tài khoản (`/hoyolab list`, `/hoyolab switch`)

### `/hoyolab list`

Hiển thị danh sách các tài khoản Genshin Impact đã liên kết (tên nhân vật, trạng thái `[Active]`, cấp mạo hiểm, server và UID) kèm 3 nút thao tác:
- **Add account** — Mở luồng liên kết tài khoản mới (chọn đăng nhập web hoặc nhập token thủ công).
- **Update active account** — Đổi tài khoản mặc định đang sử dụng.
- **Remove account** — Mở quy trình gỡ tài khoản.

### `/hoyolab switch`

```text
/hoyolab switch account:<UID>
```

Đặt UID Genshin Impact đã chọn làm tài khoản active (hỗ trợ autocomplete). Tài khoản active được dùng mặc định cho `/tcg`, `/card`, `/card-snapshot *`, `/tcg-track *` và `/deck sharing_code:account-decks`.

---

## 3. Gỡ tài khoản an toàn (`/hoyolab remove`)

```text
/hoyolab remove account:<UID>
```

Bạn cũng có thể bấm nút **Remove account** trong `/hoyolab list`.

- Bot sẽ hiện bảng xác nhận với hai nút **Confirm Remove** và **Cancel**.
- Khi xác nhận gỡ, tài khoản bị hủy liên kết khỏi Discord của bạn, ngừng chụp snapshot/gửi báo cáo hằng ngày, đồng thời tắt theo dõi trận đấu định kỳ (`/tcg-track`) và vô hiệu hóa các điểm nhận thông báo trận của tài khoản đó.
- **Dữ liệu snapshot và lịch sử trận đấu đã theo dõi vẫn được giữ lại** (soft delete), không làm mất lịch sử thống kê trước đó.
- Nếu bạn gỡ tài khoản đang active trong khi vẫn còn tài khoản khác, bot cho phép chọn tài khoản thay thế làm active.

---

## 4. Xem lịch sử đấu TCG gần đây (`/tcg`)

Hiển thị các trận đấu Thất Thánh Triệu Hồi gần đây (`Victory` / `Defeat`, chế độ chơi, đội hình nhân vật hai bên và thời gian trận đấu).

```text
/tcg [uid:<UID>] [server:<khu_vực>]
```

| Tham số | Bắt buộc | Mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `uid` | Không | UID tài khoản active | UID Genshin Impact. Bắt buộc nếu bạn chưa liên kết tài khoản HoYoLAB. |
| `server` | Không | Tự nhận diện | Khu vực server (`Asia Server`, `Europe Server`, `America Server`, hoặc `Auto`). |

### Tự nhận diện Server từ UID

Khi bỏ trống `server` và nhập `uid` trực tiếp, bot tự suy luận khu vực:
- Bắt đầu bằng `6` *(9 chữ số)* hoặc chữ số thứ hai là `6` *(10 chữ số)* → **America** (`os_usa`)
- Bắt đầu bằng `7` *(9 chữ số)* hoặc chữ số thứ hai là `7` *(10 chữ số)* → **Europe** (`os_euro`)
- Bắt đầu bằng `8` *(9 chữ số)* hoặc chữ số thứ hai là `8` *(10 chữ số)* → **Asia** (`os_asia`)

> **Mẹo:** Nếu người chơi đặt Chiến Tích trên HoYoLAB ở chế độ riêng tư, việc tra cứu chỉ bằng UID có thể bị từ chối. Liên kết tài khoản của bạn qua `/hoyolab add` giúp bạn xem dữ liệu của chính mình mọi lúc.

---

## Trang liên quan

- [Thống kê Thẻ & Báo cáo hằng ngày](Card-Stats-and-Reports-vi) — Dùng tài khoản đã liên kết cho `/card` và `/card-snapshot`
- [Theo dõi Trận đấu TCG](TCG-Match-Tracking-vi) — Tự động theo dõi trận mới và xem `/tcg-track stats|history`
- [Tra cứu Bộ bài & Lá bài](Deck-and-Card-Lookup-vi) — Vẽ nhanh bộ bài trong game qua `/deck sharing_code:account-decks`
