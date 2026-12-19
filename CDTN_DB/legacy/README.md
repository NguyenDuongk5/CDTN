# SQL legacy 001–005

Các file trong thư mục này được giữ nguyên làm lịch sử. Chúng từng là bộ SQL rời tương ứng với năm migration đầu nhưng không còn là bộ cài đặt chính thức.

Không chạy các file này cho cài đặt hoặc nâng cấp mới. Chúng đã được thay thế bởi:

- `../fresh-install/migrate-latest.sql` cho database mới.
- `../upgrade/from-20261105175837-to-latest.sql` cho database được EF theo dõi và đang chính xác ở migration `20261105175837_AddTopicDetails`.

Việc giữ lại thư mục này không có nghĩa là cần chạy lại 001–005. Luôn kiểm tra `__EFMigrationsHistory` trước khi nâng cấp.
