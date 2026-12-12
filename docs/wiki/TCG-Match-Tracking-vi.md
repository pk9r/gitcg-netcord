> 🌐 [English](TCG-Match-Tracking) | **Tiếng Việt**

# Theo dõi Trận đấu TCG (`/tcg-track`)

Tự động theo dõi danh sách trận đấu Thất Thánh Triệu Hồi trên HoYoLAB, gửi thông báo Discord theo thời gian thực khi có trận mới, lọc các chế độ thi đấu hợp lệ vào thống kê, cho phép loại trừ từng trận riêng lẻ và tra cứu lịch sử/tỉ lệ thắng chi tiết.

> **Điều kiện tiên quyết:** Toàn bộ lệnh `/tcg-track` yêu cầu bạn đã liên kết tài khoản HoYoLAB (`/hoyolab add`). Xem [Quản lý Tài khoản HoYoLAB](HoYoLAB-Account-Management-vi).
>
> **Khác biệt với `/card-snapshot`:** `/card` và `/card-snapshot` tính chênh lệch tổng hợp ở mốc **04:00 sáng (giờ reset server)**, còn `/tcg-track` kiểm tra danh sách trận gần đây mỗi **5 phút** *(mặc định)* để ghi nhận từng trận đấu, đội hình và chế độ chơi riêng lẻ.

---

## 1. Bật hoặc Tắt Theo dõi Trận đấu (`/tcg-track enable`, `/tcg-track disable`)

### Bật theo dõi (`/tcg-track enable`)

```text
/tcg-track enable [account:<UID>]
```

- `account` *(tùy chọn)*: UID HoYoLAB đã liên kết (có gợi ý autocomplete). Mặc định dùng tài khoản đang active.
- **Khởi tạo mốc ban đầu (silent baseline):** Khi kích hoạt, bot lấy danh sách trận gần đây hiện có làm mốc nền trong im lặng để tránh gửi thông báo lặp cho các trận cũ.
- **Tự động đăng ký DM mặc định:** Nếu tài khoản chưa có nơi nhận thông báo nào đang hoạt động, bot tự động đăng ký nhận qua **Tin nhắn riêng (DM)**. Nếu DM của bạn đang bị chặn, bot sẽ nhắc bạn bật **"Allow direct messages from server members"** hoặc đăng ký vào một kênh/thread đã được duyệt trong server.

### Tắt theo dõi (`/tcg-track disable`)

```text
/tcg-track disable [account:<UID>]
```

- Ngừng kiểm tra trận mới định kỳ cho UID HoYoLAB đó.
- **Dữ liệu các trận đã theo dõi trước đó vẫn được giữ nguyên**, nên `/tcg-track stats` và `/tcg-track history` vẫn hoạt động bình thường.

---

## 2. Quản lý Nơi nhận Thông báo (`/tcg-track subscribe`, `/tcg-track unsubscribe`, `/tcg-track destinations`)

Thông báo trận mới có thể được gửi tới **Tin nhắn riêng (DM)**, **Kênh Server được duyệt trực tiếp**, và/hoặc **Discord Server Thread đã được duyệt**.

> **Bước bắt buộc trước:** Hãy chạy `/tcg-track enable` cho tài khoản HoYoLAB mục tiêu trước khi đăng ký nơi nhận.

| Lệnh con | Tham số | Nơi sử dụng | Ghi chú |
| :--- | :--- | :--- | :--- |
| `/tcg-track subscribe` | `[account:<UID>]` `[channel:<#kênh\|#thread>]` | DM, Kênh Server được duyệt, hoặc Server Thread hợp lệ | Đăng ký nhận thông báo trận vào DM hiện tại, hoặc kênh/thread được chọn (mặc định là kênh hiện tại). Kênh thường phải được admin duyệt qua `/server match-channel add` (bạn có thể chọn `channel` từ kênh khác trong cùng server nếu kênh feed khóa chat). Với Server Thread, kênh cha phải được duyệt qua `/server report-channel add`, và chỉ **chủ Thread** hoặc **người đã đăng ký trong Thread đó** (bao gồm người đang nhận báo cáo hằng ngày trong Thread do bot tạo) mới có quyền thao tác. |
| `/tcg-track unsubscribe` | `[account:<UID>]` `[channel:<#kênh\|#thread>]` | DM, Kênh Server, hoặc Server Thread | Hủy nhận thông báo cho UID của bạn tại DM hiện tại hoặc kênh/thread mục tiêu (với Thread vẫn áp dụng quy tắc quyền hạn). |
| `/tcg-track destinations` | — | Server, Thread, hoặc DM | Hiển thị riêng tư (ephemeral) tất cả các điểm nhận theo nhóm Direct Messages, Server Channels và Server Threads đang hoạt động của bạn. |

> **Tự động dọn dẹp:** Nếu DM, kênh hoặc Thread không còn truy cập được (`Forbidden` hoặc `NotFound`), khi admin gỡ kênh qua `/server match-channel remove`, hoặc khi bạn gỡ tài khoản qua `/hoyolab remove`, bot tự động vô hiệu hóa nơi nhận tương ứng nhưng vẫn giữ nguyên lịch sử trận đã lưu. Vì dữ liệu trận đấu được lưu theo UID game (độc lập với tài khoản Discord), việc liên kết lại cùng UID đó (kể cả trên một tài khoản Discord khác) vẫn giữ nguyên toàn bộ lịch sử và thống kê trước đây.

---

## 3. Whitelist Chế độ đấu & Nút Loại trừ/Khôi phục Từng trận

Không phải chế độ nào cũng phù hợp để tính vào tỉ lệ thắng cạnh tranh (ví dụ trận `Duel` giao hữu). Mỗi trận mới phát hiện sẽ được đối chiếu với danh sách `MatchType` whitelist của bot:

- **Các chế độ mặc định nằm trong whitelist:**
  - `Matching Mode`
  - `Arena of Champions`
  - `Teammate Invitation`
- **Với chế độ thuộc whitelist:**
  - Gửi ảnh **Match Card** (`Victory` / `Defeat`, chế độ đấu, tên người chơi, avatar và tên 3 nhân vật mỗi bên) kèm embed gọn hiển thị **Current Streak**, **Today's W-L** (reset lúc `04:00 AM` giờ server), trạng thái thống kê, thời gian server và UID (tự động fallback về text embed nếu render ảnh lỗi).
  - Mặc định được tính vào `/tcg-track stats` (`Included in tracked statistics`).
  - Các chế độ ghép ngẫu nhiên (`Matching Mode`, `Arena of Champions`) luôn được tính vào thống kê và không hiện nút loại trừ.
  - Các trận giao hữu đồng đội thuộc cấu hình cho phép (`Teammate Invitation` theo mặc định) có nút **Exclude from Stats** bên dưới thông báo để người dùng Discord đang liên kết với UID đó loại trừ nhanh trận test bài; sau khi bấm, nút chuyển thành **Restore to Stats** và tự động cập nhật lại Today's W-L / Current Streak tại chỗ.
- **Với chế độ không nằm trong whitelist:**
  - Vẫn gửi thông báo (`Excluded from statistics (mode not tracked)`) để bạn theo dõi đủ các trận mới, nhưng không tính vào `/tcg-track stats` (và không kèm nút bật/tắt).

---

## 4. Xem Thống kê & Lịch sử Đã theo dõi (`/tcg-track stats`, `/tcg-track history`)

### Tỉ lệ thắng, Đội hình & Đối đầu (`/tcg-track stats`)

```text
/tcg-track stats [match_type:<chế_độ>] [days:<số_ngày>] [character:<tên_nhân_vật>] [min_games:<n|p%>] [account:<UID>]
```

| Tham số | Bắt buộc | Mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `match_type` | Không | *(tất cả mode hợp lệ)* | Lọc thống kê theo chế độ đấu cụ thể với gợi ý autocomplete (ví dụ `Matching Mode`, `Arena of Champions`). |
| `days` | Không | *(toàn thời gian)* | Chỉ tính các trận trong `N` ngày gần nhất (phải lớn hơn `0`). |
| `character` | Không | *(tất cả)* | Lọc thống kê chỉ tính các trận mà đội hình của bạn có sử dụng nhân vật này (autocomplete). |
| `min_games` | Không | `3` | Ngưỡng số trận tối thiểu để xét bảng Best/Lowest win rate (`3` hoặc theo phần trăm như `10%`). |
| `account` | Không | Tài khoản active | UID HoYoLAB đã liên kết qua autocomplete. |

Trả về **1 báo cáo tương tác duy nhất** (người gọi lệnh chuyển đổi qua các tab **Overview**, **Lineups**, **Characters**, **Matchups** và nút mốc thời gian **7d**, **30d**, **All**), tính toán chỉ từ những trận đang đưa vào thống kê:
1. **Overview (kèm ảnh tổng quan):** Tổng số trận, thắng/thua, biểu đồ tỉ lệ thắng, chuỗi hiện tại/tốt nhất/tệ nhất, phong độ 10 trận gần nhất, phân tách theo chế độ đấu (khi không lọc `match_type`) và top đội hình hay dùng.
2. **Lineups:** Các đội hình 3 nhân vật dùng nhiều nhất (gom nhóm không phân biệt thứ tự slot) cùng bảng đội hình có tỉ lệ thắng cao nhất / thấp nhất đạt ngưỡng `min_games` kèm đầy đủ tên nhân vật.
3. **Characters:** Top 10 nhân vật dùng nhiều nhất cùng bảng nhân vật có tỉ lệ thắng cao nhất / thấp nhất đạt ngưỡng `min_games`.
4. **Matchups:** Nhân vật đối thủ gặp nhiều nhất và khó thắng nhất, đội hình đối thủ gặp nhiều nhất kèm tỉ lệ thắng của bạn khi đối đầu, và danh sách đối thủ quen hay gặp (từ 2 trận trở lên).

### Lịch sử trận gần đây (`/tcg-track history`)

```text
/tcg-track history [limit:<1-25>] [match_type:<chế_độ>] [included_only:<True | False>] [account:<UID>]
```

| Tham số | Bắt buộc | Mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `limit` | Không | `10` | Số trận gần nhất muốn xem (giới hạn từ `1` đến `25`). |
| `match_type` | Không | *(tất cả)* | Lọc theo chế độ đấu (ví dụ `Matching Mode`, `Duel`). |
| `included_only` | Không | `False` | Khi đặt `True`, chỉ hiển thị các trận đang được tính vào thống kê. |
| `account` | Không | Tài khoản active | UID HoYoLAB đã liên kết qua autocomplete. |

Mỗi dòng hiển thị chế độ đấu, nhãn trạng thái (`[Included]`, `[Skipped]`, hoặc `[Excluded Mode]`), kết quả thắng/thua, tên đối thủ, emoji đội hình của bạn và thời gian theo giờ server.

---

## Trang liên quan

- [Quản lý Tài khoản HoYoLAB](HoYoLAB-Account-Management-vi) — Liên kết, chuyển đổi hoặc gỡ tài khoản HoYoLAB an toàn
- [Thống kê Thẻ & Báo cáo hằng ngày](Card-Stats-and-Reports-vi) — Thống kê tổng hợp theo phiên bản hoặc mốc snapshot qua `/card` và `/card-snapshot`
- [Quản trị Server](Server-Administration-vi) — Cách admin duyệt kênh nhận trực tiếp (`/server match-channel add`) và kênh cha Thread (`/server report-channel add`)
