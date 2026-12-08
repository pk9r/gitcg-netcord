> 🌐 [English](Card-Stats-and-Reports) | **Tiếng Việt**

# Thống kê Thẻ & Báo cáo hằng ngày

Phân tích hiệu suất thẻ nhân vật và thẻ hành động theo từng phiên bản game hoặc khoảng mốc snapshot, tự động lưu tiến độ hằng ngày và đăng ký nhận báo cáo định kỳ.

> **Điều kiện tiên quyết:** Toàn bộ lệnh trên trang này yêu cầu bạn đã liên kết và chọn một tài khoản HoYoLAB active. Xem [Quản lý Tài khoản HoYoLAB](HoYoLAB-Account-Management-vi).

---

## 1. Phân tích Thống kê Thẻ bài (`/card`)

Tính toán tổng số trận, tỉ lệ thắng chung, nhân vật tỉ lệ thắng cao/thấp nhất, cùng nhóm thẻ nhân vật và thẻ hành động được dùng nhiều nhất cho tài khoản HoYoLAB đang active.

### Cú pháp

```text
/card [version:<phiên_bản>] [from:<mốc_đầu>] [to:<mốc_cuối>] [min_use_count:<ngưỡng>] [top_win_rate_count:<số_lượng>] [top_use_count:<số_lượng>] [format:<img-dashboard | img-charts | embed>]
```

### Tham số

| Tham số | Bắt buộc | Mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `version` | Không | *(trống)* | Thống kê trong một phiên bản game cụ thể (ví dụ `4.7`, có autocomplete). So sánh từ mốc phiên bản đó tới mốc phiên bản kế tiếp (hoặc `Present` nếu là bản mới nhất). |
| `from` | Không | *(trống)* | Mốc snapshot bắt đầu (phiên bản game, snapshot tùy chỉnh hoặc snapshot hằng ngày qua autocomplete). Bỏ qua nếu đã chọn `version`. |
| `to` | Không | `Present` | Mốc snapshot kết thúc. Mặc định lấy dữ liệu trực tiếp hiện tại (`Present`; cũng nhận `current`, `live`, `present`). |
| `min_use_count` | Không | `1%` | Ngưỡng lượt dùng tối thiểu để xét bảng xếp hạng tỉ lệ thắng (`Best win rate` / `Lowest win rate`). Nhận phần trăm (ví dụ `1%`, `5%`) hoặc số trận nguyên (ví dụ `10`). |
| `top_win_rate_count` | Không | `5` | Số lượng nhân vật hiển thị ở mục tỉ lệ thắng cao nhất và thấp nhất (giới hạn `1–15` ở chế độ ảnh). |
| `top_use_count` | Không | `10` | Số lượng thẻ hiển thị ở mục nhân vật dùng nhiều nhất và thẻ hành động dùng nhiều nhất (giới hạn `1–20` ở chế độ ảnh). |
| `format` | Không | `img-dashboard` | Định dạng trả về: `img-dashboard` (ảnh PNG tổng hợp kèm biểu đồ donut, icon thẻ bài và thanh bar xếp hạng), `img-charts` (ảnh PNG phân tích gồm biểu đồ phân tán Meta Matrix và biểu đồ đường xu hướng theo snapshot), hoặc `embed` (3 embed văn bản truyền thống). |

- Nếu bỏ trống cả `version`, `from` và `to`, `/card` sẽ hiển thị thống kê **All-time** (toàn thời gian).

---

## 2. Quản lý Snapshot Thẻ bài (`/card-snapshot`)

Snapshot lưu lại bản chụp tổng số trận, số trận thắng và chỉ số từng lá bài tại một thời điểm để bạn so sánh chênh lệch giữa các ngày, các bản cập nhật hoặc các giải đấu.

### Lưu mốc tùy chỉnh (`/card-snapshot save`)

```text
/card-snapshot save name:<tên_mốc>
```

- `name` có độ dài **từ 1 đến 50 ký tự** (ví dụ: `pre-tournament`, `season-start`).
- Chụp ngay chỉ số HoYoLAB hiện tại dưới nhãn `[Custom]`.

### Xem danh sách Snapshot (`/card-snapshot list`)

```text
/card-snapshot list
```

- Hiển thị riêng tư (ephemeral) tối đa 25 snapshot `[Version]` và `[Custom]` kèm thời gian chụp, tổng số trận và số trận thắng.
- Dòng footer hiển thị tổng số snapshot bao gồm cả số lượng `[Daily]` snapshot hiện có.

### Bật/Tắt chụp tự động hằng ngày (`/card-snapshot daily`)

```text
/card-snapshot daily enabled:<True | False> [account:<UID>]
```

- Khi bật, bot sẽ tự động chụp snapshot cho tài khoản đã liên kết đó mỗi ngày vào lúc **04:00 sáng (giờ reset server game)**, kể cả khi tài khoản không phải là tài khoản đang active.
- Dùng tham số tùy chọn `account` (hỗ trợ autocomplete theo UID) để bật/tắt trực tiếp cho tài khoản bất kỳ mà không cần chuyển active account; nếu bỏ trống sẽ áp dụng cho tài khoản đang active.
- Dữ liệu snapshot hệ thống (`Daily` và `Game Version`) thuộc về UID game (`GameUid`), còn các snapshot `[Custom]` thuộc riêng về tài khoản Discord tạo ra nó trên UID đó.
- Bạn bắt buộc phải **bật Daily Snapshot** trước khi đăng ký nhận báo cáo hằng ngày.

### Xóa Snapshot tùy chỉnh (`/card-snapshot delete`)

```text
/card-snapshot delete name:<tên_mốc>
```

- Xóa một snapshot `[Custom]` (hỗ trợ autocomplete).
- Các snapshot hệ thống (`[Daily]` và `[Game Version]`) không thể bị xóa.

---

## 3. Đăng ký Báo cáo hằng ngày (`/card-snapshot report`)

Nhận bảng tóm tắt tự động về số trận đã đấu, tỉ lệ thắng nhân vật và thẻ dùng nhiều nhất mỗi khi dữ liệu ngày mới có thay đổi vào **04:00 sáng (giờ reset server)**.

> **Bước bắt buộc trước:** Bật Daily Snapshot cho tài khoản HoYoLAB mục tiêu bằng lệnh `/card-snapshot daily enabled:True`.

### Hai nơi có thể nhận Báo cáo hằng ngày

1. **Tin nhắn riêng (DM) — Riêng tư:**
   - Gõ `/card-snapshot report subscribe` trực tiếp trong khung chat riêng (DM) với bot.
   - Đảm bảo bạn đã bật **"Allow direct messages from server members"** trong Cài đặt quyền riêng tư (Privacy Settings) của Discord để bot gửi được tin nhắn.
2. **Thread trong Server — Chia sẻ / Cộng đồng:**
   - Gõ `/card-snapshot report subscribe` bên trong một **Discord Thread** nằm dưới kênh cha đã được quản trị viên server duyệt (`/server report-channel add` — xem [Quản trị Server](Server-Administration-vi)).
   - Chỉ người tạo/chủ thread hoặc người đã đăng ký trong thread đó mới có quyền thêm/gỡ đăng ký tại thread này.
   - *(Nếu chạy ở kênh server thông thường không phải Thread, bot sẽ nhắc bạn chạy trong Thread hợp lệ hoặc trong DM.)*

### Các lệnh con

| Lệnh | Tham số | Mô tả |
| :--- | :--- | :--- |
| `/card-snapshot report subscribe` | `[account:<UID>]` *(mặc định lấy tài khoản active)* | Đăng ký nhận báo cáo hằng ngày cho tài khoản vào Thread hiện tại hoặc DM của bạn. |
| `/card-snapshot report unsubscribe` | `[account:<UID>]` *(mặc định lấy tài khoản active)* | Hủy đăng ký báo cáo hằng ngày của tài khoản khỏi Thread hiện tại hoặc DM. |
| `/card-snapshot report list` | — | Trong Thread: liệt kê các tài khoản đang đăng ký tại thread đó. Trong DM: liệt kê toàn bộ đăng ký DM và Server Thread của bạn. Đồng thời gợi ý **Suggested Report Servers** (kèm nút tham gia) nếu có server cộng đồng hỗ trợ kênh báo cáo. |

---

## Trang liên quan

- [Quản lý Tài khoản HoYoLAB](HoYoLAB-Account-Management-vi) — Liên kết hoặc chuyển tài khoản HoYoLAB active
- [Theo dõi Trận đấu TCG](TCG-Match-Tracking-vi) — Nhận thông báo từng trận mới và xem `/tcg-track stats|history`
- [Quản trị Server](Server-Administration-vi) — Duyệt kênh cha nhận báo cáo (`/server report-channel`)
- [Bắt đầu sử dụng](Getting-Started-vi) — Tổng quan phạm vi lệnh trên Server và DM
