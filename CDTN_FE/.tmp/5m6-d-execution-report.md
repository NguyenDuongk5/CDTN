# 5M6-D — Fresh install và upgrade thực tế

Ngày chạy: 2026-12-10. MySQL 8.0.41, EF Core 8.0.32, Pomelo 8.0.3.

## An toàn kết nối

- Kết nối lấy từ `ConnectionStrings:FacultyIntegrationTest`; không ghi mật khẩu/connection string vào artifact.
- `SELECT DATABASE()` trước các thao tác ghi trả `cdtn_faculty_test_20261101155931`.
- Hai database đích ban đầu chưa tồn tại; không truy cập ghi protected database.
- Tài khoản có quyền `CREATE`, `ALTER`, `INDEX`, `REFERENCES`, `CREATE ROUTINE`, `TRIGGER` và các quyền DDL cần thiết. Không cấp thêm quyền và không dùng `DROP DATABASE`/`TRUNCATE`.
- Không khởi động backend/worker trỏ vào hai database test; không sửa User Secrets.

## Fresh install

Database: `cdtn_5m6_fresh_test`.

- Tạo với `utf8mb4`/`utf8mb4_0900_ai_ci`.
- Chạy bộ `CDTN_DB/fresh-install/migrate-latest.sql` (9 migration), history count = 9.
- History đúng thứ tự từ `20261021143402_InitialCreate` đến `20261116083055_AddReservationReminderMarker`.
- Audit: EF model/snapshot/MySQL đều `MATCH`: 20 tables, 206 columns, 20 PK, 45 FK, 73 indexes (không tính PK), 24 unique indexes, 8 CHECK, 7 generated columns.

## Upgrade

Database: `cdtn_5m6_upgrade_test`.

- Baseline sinh bằng `dotnet-ef migrations script 0 20261105175837_AddTopicDetails`; static check có đúng 5 history insert, không có migration 6–9, `DROP DATABASE`, `DROP TABLE` hoặc `TRUNCATE`.
- Dựng baseline history = 5, seed fixture tiền tố `5m6_upgrade_`, sau đó chạy đúng `CDTN_DB/upgrade/from-20261105175837-to-latest.sql`.
- History sau upgrade = 9; bốn migration 6–9 đều có.
- Fixture sau upgrade: user 5101, class 5301, topic 5501/code 5M6-T001, group 5601, request 5701 `APPROVED`, assignment 5801 `NOT_STARTED`; active generated keys vẫn là topic 5501/group 5601.
- Các cột mới (`proposed_objective`, `reservation_duration_hours`, `reservation_expires_at`, `reservation_reminded_for_expires_at`) đều `NULL` với dữ liệu cũ.
- Audit schema: `MATCH` với cùng các tổng 20/206/45/73/8/7/9.

## Kiểm thử

- `dotnet build .\CDTN.sln -c Release --no-restore`: PASS, 0 warning/0 error.
- `dotnet test .\CDTN.Tests\CDTN.Tests.csproj -c Release --no-build`: 229/229 PASS.
- `dotnet test .\tools\DatabaseSchemaAudit.Tests\DatabaseSchemaAudit.Tests.csproj -c Release`: 11/11 PASS.
- Audit JSON/Markdown: `.tmp/5m6-audit-fresh/` và `.tmp/5m6-audit-upgrade/`.

## Proposal ID 5

Đã đọc-only post-run trên `cdtn_faculty_test_20261101155931`: request 5 vẫn `PROPOSAL`, `PENDING`, `topic_id=NULL`, `student_group_id=6`. Lượt chạy này không có snapshot hàng dữ liệu trước khi bắt đầu D1, nên không tuyên bố được phép so sánh delta pre/post của từng trường; không có câu lệnh ghi nào nhắm vào database này.

## Lệnh chính

```powershell
dotnet tool run dotnet-ef migrations script 0 20261105175837_AddTopicDetails `
  --project .\CDTN.DAL\CDTN.DAL.csproj `
  --startup-project .\CDTN.API\CDTN.API.csproj `
  --output <artifact>\cdtn-5m6-baseline-v5.sql

dotnet run --project .\tools\DatabaseSchemaAudit\DatabaseSchemaAudit.csproj -- `
  --connection FacultyIntegrationTest --database cdtn_5m6_fresh_test --fail-on-difference

dotnet run --project .\tools\DatabaseSchemaAudit\DatabaseSchemaAudit.csproj -- `
  --connection FacultyIntegrationTest --database cdtn_5m6_upgrade_test --fail-on-difference
```

Không chạy `dotnet ef database update` trên hai database test sau khi đã chạy SQL artifact; mỗi database chỉ dùng một cơ chế migration.
