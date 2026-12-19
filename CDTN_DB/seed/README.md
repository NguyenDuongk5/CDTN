# Seed dữ liệu

Bộ SQL bàn giao không chứa mật khẩu và không tự seed dữ liệu nghiệp vụ.

Admin đầu tiên được tạo bởi `AdminSeeder` của backend khi:

1. Database đã áp dụng đầy đủ migration.
2. Chưa có tài khoản vai trò Admin.
3. `Seed:AdminUsername` và `Seed:AdminPassword` được cấu hình bằng User Secrets hoặc biến môi trường.

Seeder băm mật khẩu theo cơ chế của ứng dụng, đặt `MustChangePassword=true` và không ghi đè Admin đã tồn tại. Không lưu mật khẩu plaintext trong repository hoặc SQL.

`DemoSeedHarness` chỉ dành cho database test; không phải quy trình seed production.
