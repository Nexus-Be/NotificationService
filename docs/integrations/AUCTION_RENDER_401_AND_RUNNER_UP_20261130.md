# Đối soát Auction → Notification ngày 30/11/2026

## Kết luận đã kiểm chứng

| Môi trường | Bằng chứng | Kết luận |
|---|---|---|
| Notification Render | JWT tạo bằng khóa Auction local gọi `POST /api/v1/notifications/auction-watchlist-bids` với body rỗng trả `400 VAL_INVALID_INPUT` | Render đã xác thực chữ ký và chuyển tới bước validation. Không đổi khóa Render chỉ dựa trên giả thuyết trong báo cáo cũ. |
| Docker local | Container `nexus-auction-service` không có `AUCTION_NOTIFICATION_SIGNING_KEY` hoặc `Notification__SigningKey`; có `InternalSecurity__ServiceKey` khác khóa Notification | Auction đang ký JWT bằng fallback key. Notification từ chối với 401 là đúng. `AuctionService/docker-compose.yml` không truyền khóa riêng dù file `.env` có giá trị. |
| Auction outbox | `NotificationDispatcher.Classify` coi 401 là lỗi vĩnh viễn; `FinishAsync` chuyển row sang `NeedsAttention`; `RunOnceAsync` chỉ lấy `Pending` và `AwaitingData` | Chỉ sửa cấu hình sẽ không tự gửi lại các row đã lỗi 401. Cần đối soát và kích hoạt gửi lại từ phía Auction, giữ nguyên event ID. |
| Người về nhì | Auction `NotifyAuctionLosers` đang gọi `BuildLoser` cho mọi người thua, cùng `status=Lost` và body nói cọc sẽ hoàn | Notification không có dữ liệu xếp hạng để tự sửa nội dung. Notification đã chấp nhận thêm `status=OnHold` nhưng Auction phải tạo event riêng cho hạng 2. |

Chưa có bằng chứng về khóa hiệu lực hoặc outbox của **Auction trên Render**. Không đánh dấu toàn bộ luồng server PASS trước khi kiểm tra đúng instance Auction gọi URL Notification Render và gửi một sự kiện thật.

## Việc Auction team cần làm

1. Trong Compose/deployment của Auction, truyền `AUCTION_NOTIFICATION_SIGNING_KEY` vào container và bắt buộc không rỗng. Dùng đúng secret đã cấp cho Notification của cùng môi trường. Không đưa giá trị khóa vào Git hoặc log; đối chiếu fingerprint bằng công cụ nội bộ. Tắt fallback sang `InternalSecurity:ServiceKey` cho luồng Auction → Notification khi cấu hình Production.
2. Đối chiếu `Notification__BaseUrl` với đích thật. Container local hiện trỏ `http://notification-service:8007`; nếu nghiệm thu Notification Render, caller phải trỏ tới `https://nexus-notification-api.onrender.com` hoặc Gateway có chuyển nguyên Authorization.
3. Tạo một event mới trên môi trường thử và kiểm tra outbox chuyển `Sent`, Notification tạo đúng thông báo, Buyer đọc được qua `GET /api/v1/notifications/me`. 2xx từ Notification chỉ xác nhận tiếp nhận; phải đối chiếu `sourceEventId`, người nhận, nội dung và trạng thái đọc.
4. Thống kê `NotificationOutbox` có `NeedsAttention` do 401, cùng `Pending`, `AwaitingData`, `Sent`. Thiết kế thao tác requeue có kiểm soát cho row 401 sau khi khóa đã sửa, giữ `EventId`/`sourceEventId`, `PayloadJson` và người nhận, ghi audit, giới hạn theo nhóm thử trước. Không chỉ sửa `NextRetryAt`: worker không quét `NeedsAttention`. Không replay thông báo có nội dung sai của hạng 2.
5. Tách người về nhì khỏi danh sách loser thường. Gửi `POST /api/v1/notifications/in-app` với `notificationType=AuctionDeposit`, payload JSON string chứa `type=AuctionDeposit`, `audience=buyer`, `status=OnHold`, `auctionId`; title/body nói rõ cọc tạm giữ 24 giờ và cơ hội mua lại nếu người thắng không thanh toán. Người hạng 3+ tiếp tục `Lost`. Mỗi người nhận có `sourceEventId` ổn định và khác event cũ. Nếu trạng thái cọc thực tế khác, sửa nghiệp vụ nguồn trước khi gửi.

## Việc Notification đã xử lý

- Giữ xác thực Auction JWT theo `iss`, `aud`, `sub`, `scope` và HS256; không chấp nhận generic internal key thay khóa Auction.
- Mở policy in-app cho cặp `AuctionDeposit/buyer/OnHold`; các cặp khác và các route ngoài phạm vi Auction vẫn bị giới hạn như trước.
- Giữ title, body và payload do caller gửi; khử trùng lặp theo `sourceEventId` và `userId`. Không thể suy ra thứ hạng từ payload `Lost` cũ.
- Không cần migration DB cho thay đổi policy này.

## Kiểm chứng cần đạt sau khi hai phía cập nhật

1. JWT đúng → request hợp lệ trả 200 (hoặc 204 khi kênh bị tắt); JWT sai khóa/scope → 401; body sai combo → 400.
2. Một event hạng 2 lưu `OnHold` và nội dung tạm giữ; hạng 3+ lưu `Lost` và nội dung hoàn theo quy định. Gửi lại cùng event không thêm bản ghi.
3. Khi Notification tạm ngừng, Auction outbox giữ yêu cầu; sau phục hồi gửi lại với cùng ID. Row 401 cũ được xử lý theo quy trình requeue của Auction và đối soát từng nhóm.
4. Buyer thấy thông báo đúng ở FE, mất kết nối rồi tải lại vẫn thấy; thời gian nhận realtime cần kiểm tra riêng với kết nối WebSocket/Gateway/FE.

Không gửi secret, JWT, OTP hoặc dữ liệu người dùng thật trong bằng chứng test.
