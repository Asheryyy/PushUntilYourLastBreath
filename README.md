# Push Until Your Last Breath

Game chiến thuật công thành 2D làm bằng Unity. Người chơi triệu hồi quân ở trại bên trái sông, đưa quân qua cầu hoặc cổng phía bắc, phá ụ pháo và quân phòng thủ, rồi hạ **thành chính** trước khi hết 10 phút.

![Screenshot](Assets/Screenshots/screenshot-20261204-200859.png)

## Cách chơi

1. Chọn thẻ tướng ở thanh dưới màn hình. Mỗi thẻ tốn vàng.
2. Bấm vào vùng sáng bên trái sông để thả quân. Con trỏ xanh là chỗ thả được, đỏ là không được.
3. Kéo chuột trái để chọn quân, rồi bấm chuột phải để ra lệnh đi tới hoặc đánh một mục tiêu.
4. Thả **Thợ Vàng** ở trại để kiếm vàng. Hạ lính địch và phá ụ pháo cũng được thêm vàng.
5. Phá thành chính trước khi hết giờ để thắng.

**Thua** khi hết giờ, hoặc khi hết quân mà không còn đủ vàng để triệu hồi thêm.

### Điều khiển

| Phím / chuột | Tác dụng |
|---|---|
| Chuột trái vào thẻ tướng, rồi vào bản đồ | Thả quân |
| Kéo chuột trái | Chọn quân trong khung |
| `Q` | Chọn toàn bộ quân |
| Chuột phải vào mặt đất | Di chuyển, xếp đội hình hàng 4 (tank đi đầu, đánh xa đi sau) |
| Chuột phải vào kẻ địch | Tập trung đánh mục tiêu đó |
| Nút cờ (cạnh các thẻ) | Toàn quân tiến tới điểm bấm |
| Nút `×1` (cạnh ô vàng) | Tăng tốc độ game |
| `Esc` / bánh răng | Tạm dừng, cài đặt âm thanh |

## Quân của người chơi

| Tướng | Vàng | Hệ | HP | Sát thương | Tầm đánh | Kỹ năng |
|---|---|---|---|---|---|---|
| Thợ Vàng | 25 | – | 200 | – | – | Không đánh. Đứng chặt cây, cứ 10 giây +5 vàng. Tối đa 4 con trên sân |
| Archer | 15 | Lửa | 350 | 50 | 6 | **Flame Arrow**: phát bắn kế tiếp gây x1.5 sát thương và lan ra xung quanh |
| Chiến binh Đất | 15 | Đất | 1000 | 25 | cận chiến | **Shield Wall**: giảm 60% sát thương cho đồng minh quanh mình trong 4 giây (tank) |
| Pháp Sư Nước | 20 | Nước | 300 | 15 | 5 | **Healing Wave**: hồi 80 HP cho đồng minh đang mất máu |
| Sát Thủ Gió | 30 | Gió | 250 | 170 | cận chiến | **Wind Dash**: lao tới kẻ địch gần, +50% tốc độ trong 2 giây |
| Võ Sư Sét | 40 | Sét | 500 | 200 | 4 | **Thunder Lock**: khoá ụ pháo gần nhất trong 2 giây |

Kỹ năng tự kích hoạt khi đủ mana, hết hồi chiêu và gặp đúng tình huống.

## Phe phòng thủ

- **Lính địch**: Kiếm, Khiên, Cung, Súng, Tướng. Doanh trại gửi từng đợt lính ra các chốt canh trong thành và trước cổng. Mỗi đợt sau mạnh hơn đợt trước, tối đa +50%. Phá doanh trại thì không còn đợt mới.
- **Ụ pháo**:
  - Pháo Nhiệt (Lửa) ưu tiên bắn quân hệ Nước và chặn hồi máu mục tiêu.
  - Pháo Băng (Nước) ưu tiên bắn quân hệ Lửa và làm chậm mục tiêu.
- **Thành chính**: khi máu xuống thấp, thành gọi một đợt **quân tiếp viện cuối cùng** mạnh gấp đôi.

## Mở dự án

- Unity **6000.2.7f2** (Unity 6), dùng URP 2D.
- Clone repo, mở thư mục bằng Unity Hub, rồi chạy scene `Assets/Scenes/MainMenu.unity`. Khi bấm Play trong Editor, game luôn bắt đầu từ Main Menu (xem `Assets/Editor/StartFromMainMenu.cs`).
- Màn chơi nằm ở `Assets/Scenes/Map1.unity`.

## Cấu trúc thư mục

```
Assets/
├── Scenes/      MainMenu (menu + bản đồ thế giới), Map1 (màn chơi)
├── Scripts/     Code game
├── Prefabs/     Quân người chơi + Enemies/
├── Sprites/, Animations/, UI/, Resources/, Shaders/, Materials/
└── Data/        Dữ liệu đạn
```

| Script | Vai trò |
|---|---|
| `GameManager` | Thẻ tướng, thả quân, chọn và ra lệnh, vàng, đồng hồ, thắng/thua, giao diện |
| `UnitController` | AI của từng lính: đi đường, tìm mục tiêu, đánh, giữ đội hình |
| `UnitSkill` | Kỹ năng chủ động và mana |
| `Health` | Máu, hệ (Element), phe (Team) |
| `WaveSpawner` | Doanh trại địch: các đợt lính, chốt canh, đợt cuối |
| `Cannon`, `Projectile` | Ụ pháo phòng thủ và đạn |
| `GoldProducer` | Thợ Vàng |
| `MainMenu`, `PauseMenu`, `GameSettings` | Menu, tạm dừng, âm thanh |
| `Vfx`, `HealthBars`, `MusicPlayer`, ... | Hiệu ứng, thanh máu, nhạc |
