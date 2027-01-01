> 🌐 [English](Deck-and-Card-Lookup) | **Tiếng Việt**

# Tra cứu Bộ bài & Lá bài

Trang này hướng dẫn cách vẽ ảnh bộ bài từ mã chia sẻ (sharing code), quét ảnh bộ bài xuất từ game để lấy lại mã chia sẻ, tra cứu lá bài hành động Thất Thánh Triệu Hồi và sử dụng tính năng tự động nhận diện mã deck / ảnh deck trong kênh.

---

## 1. Vẽ ảnh Bộ bài (`/deck`)

Giải mã sharing code của Thất Thánh Triệu Hồi và xuất ra ảnh PNG hiển thị 3 thẻ nhân vật cùng 30 thẻ hành động.

### Cú pháp

```text
/deck sharing_code:<mã_code | phím_tắt> [type:<kiểu_ảnh>] [validation_rule:<quy_tắc>] [lang:<ngôn_ngữ>]
```

### Tham số

| Tham số | Bắt buộc | Mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `sharing_code` | Có | — | Mã chia sẻ 68 ký tự lấy từ game hoặc HoYoLAB, **hoặc** phím tắt đặc biệt (`account-decks` / `hoyolab-accounts`). Có hỗ trợ gợi ý autocomplete. |
| `type` | Không | `img-game-background` | Giao diện ảnh PNG đầu ra (xem các kiểu bên dưới). |
| `validation_rule` | Không | `Playable` | `Playable` (kiểm tra đủ bộ bài hợp lệ) hoặc `Decodable` (chỉ cần giải mã được, dùng cho bộ bài chưa xếp đủ). |
| `lang` | Không | `en-us` | Ngôn ngữ tên và nội dung thẻ bài qua autocomplete (15 ngôn ngữ HoYoLAB, gồm `vi-vn`, `en-us`, `zh-cn`, `ja-jp`, `ko-kr`, v.v.). |

### Các kiểu giao diện ảnh (`type`)

- **`img-game-background`** *(mặc định)*: Nền phong cách trong game với ảnh nhân vật và danh sách thẻ hành động.
- **`img-simplest`**: Bố cục lưới tối giản, gọn nhẹ, dễ nhìn nhanh.
- **`img-genshincards`**: Bố cục phong cách genshincards hiển thị chi phí xúc xắc và danh sách thẻ rõ ràng.

### Phím tắt cho tài khoản đã liên kết

- **`/deck sharing_code:account-decks`**: Lấy danh sách bộ bài từ tài khoản HoYoLAB đang active và mở menu chọn nhanh (tối đa **5 bộ bài** cùng lúc) chỉ hiển thị riêng cho bạn.
- **`/deck sharing_code:hoyolab-accounts`**: Mở trực tiếp bảng quản lý `/hoyolab list`.

### Nút Copy mã nhanh

Mỗi kết quả `/deck` đều đi kèm nút **Copy sharing code** bên dưới ảnh, giúp bạn lấy mã thô trong một tin nhắn riêng tư (rất tiện khi dùng Discord trên điện thoại).

---

## 2. Quét Ảnh Bộ bài xuất từ Game (`/deck-scan` & Context Menu)

Chuyển ảnh bộ bài xuất từ game (*Hộp Thánh Triệu Hồi → Xem trước Bộ bài → Chia sẻ → Lưu*) thành 3 thẻ nhân vật, 30 thẻ hành động, mã chia sẻ 68 ký tự và ảnh preview. Hỗ trợ mọi ngôn ngữ trong game (VI, EN, JP, CN, KR) cũng như viền thường, viền vàng Skin Động và viền xanh lá Bí Truyền (Arcane Legend).

### Cú pháp lệnh Slash

```text
/deck-scan image:<ảnh_đính_kèm> [type:<kiểu_ảnh>] [validation_rule:<quy_tắc>] [lang:<ngôn_ngữ>]
```

### Tham số

| Tham số | Bắt buộc | Mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `image` | Có | — | Ảnh bộ bài xuất từ game (`PNG`, `JPEG` hoặc `WebP`, tối đa **10 MB**, tối đa `4096×4096` / `16 MP`). Hỗ trợ ảnh bị resize hoặc nén nhưng vẫn giữ tỉ lệ `1200:1630`. |
| `type` | Không | `img-game-background` | Giao diện ảnh đầu ra (`img-game-background`, `img-simplest` hoặc `img-genshincards`). |
| `validation_rule` | Không | `Playable` | `Playable` hoặc `Decodable`. |
| `lang` | Không | `en-us` | Ngôn ngữ tên thẻ bài hiển thị (15 ngôn ngữ HoYoLAB qua autocomplete). |

### Menu ngữ cảnh tin nhắn (`Scan Deck Image`)

Nhấn chuột phải (hoặc nhấn giữ trên điện thoại) vào tin nhắn chứa ảnh bộ bài (kể cả tin nhắn forward) rồi chọn **Apps → Scan Deck Image**:
- Hoạt động trong **Server**, **Bot DM** và **DM**.
- Luôn trả lời ở chế độ **ephemeral** (chỉ mình bạn thấy).
- Quét tối đa **4 ảnh hỗ trợ** mỗi tin nhắn.

### Cảnh báo ô bài độ tin cậy thấp

Nếu có ô bài nào đạt điểm tương đồng thấp hoặc sát điểm với một lá bài khác, bot sẽ tô viền cam và liệt kê rõ vị trí ô (đánh số từ 1) kèm các ID lá bài ứng viên để bạn kiểm tra lại trước khi khóa deck giải đấu hoặc chia sẻ mã.

---

## 3. Tra cứu Lá bài Hành động (`/tcg-card`)

Hiển thị chi phí xúc xắc, hình ảnh lá bài và mô tả hiệu ứng của bất kỳ lá bài hành động nào.

### Cú pháp

```text
/tcg-card card_id:<lá_bài> [lang:<ngôn_ngữ>]
```

### Tham số

| Tham số | Bắt buộc | Mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `card_id` | Có | — | ID lá bài hành động. Gõ tên lá bài để chọn từ gợi ý autocomplete của Discord. |
| `lang` | Không | `en-us` | Ngôn ngữ hiển thị tên và mô tả thẻ bài (15 ngôn ngữ HoYoLAB qua autocomplete, có `vi-vn`). |

---

## 4. Tự động nhận diện Deck Code & Ảnh Deck trong Kênh

Nếu quản trị viên server đã đăng ký kênh nhận diện code (`/server cardcode add` — xem [Quản trị Server](Server-Administration-vi)), bạn chỉ cần gửi tin nhắn mà không cần gõ `/deck` hay `/deck-scan`:

1. Gửi hoặc chuyển tiếp (forward) tin nhắn chứa một hoặc nhiều mã chia sẻ 68 ký tự **hoặc** ảnh bộ bài xuất từ game vào kênh đó (hoặc thread bên trong kênh đó).
   - **Ưu tiên mã chữ trước**: Nếu tin nhắn có cả mã 68 ký tự hợp lệ và ảnh đính kèm, bot chỉ giải mã phần mã chữ để tránh reply trùng.
   - Tin nhắn không có mã chữ nhưng đính kèm **hơn 4 ảnh** sẽ được bỏ qua để tránh spam.
2. Bot sẽ thả reaction `🔍` trong lúc giải mã/quét:
   - **Không tìm thấy mã hoặc ảnh deck hợp lệ** (hoặc ảnh vượt 10 MB / sai định dạng / sai tỉ lệ khung hình): bot thả reaction `❌`.
   - **Tìm thấy 1 bộ bài hợp lệ**: bot reply trực tiếp tin nhắn của bạn kèm ảnh bộ bài, nút **Copy sharing code** và cảnh báo ô độ tin cậy thấp (nếu có), rồi đổi `🔍` thành `✅`.
   - **Tìm thấy nhiều bộ bài hợp lệ** *(tối đa 20 mã chữ, hoặc tối đa 4 ảnh quét)*: bot gửi tin nhắn tóm tắt và tạo một thread (`Sharing code list #...` hoặc `Scanned deck list #...`) chứa từng ảnh bộ bài (hoặc gửi thẳng vào thread hiện tại nếu bạn nhắn trong thread), rồi đổi `🔍` thành `✅`.

---

## Trang liên quan

- [Quản lý Tài khoản HoYoLAB](HoYoLAB-Account-Management-vi) — Liên kết tài khoản để dùng phím tắt `account-decks`
- [Thống kê Thẻ & Báo cáo hằng ngày](Card-Stats-and-Reports-vi) — Phân tích tỉ lệ thắng và lượt sử dụng thẻ bài
- [Quản trị Server](Server-Administration-vi) — Cấu hình kênh tự nhận diện deck code (`/server cardcode`)
