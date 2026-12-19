# CDTN — Acceptance Report 5M6

Ngày nghiệm thu: 2026-12-10

## 1. Tổng quan

Bộ bàn giao dùng EF Core migrations làm nguồn schema duy nhất. Database mục tiêu là MySQL 8.0.41, EF Core/dotnet-ef 8.0.32 và Pomelo 8.0.3. Không sử dụng `EnsureCreated()`.

Hai database nghiệm thu được giữ nguyên sau kiểm thử:

- `cdtn_5m6_fresh_test`
- `cdtn_5m6_upgrade_test`

Database bảo vệ `cdtn_faculty_test_20261101155931` chỉ được đọc để pre-flight và đối soát request ID 5; không chạy migration hoặc SQL bàn giao trên database này.

## 2. Chín migration chính thức

1. `20261021143402_InitialCreate`
2. `20261101154649_AddFaculties`
3. `20261101161241_AddTopicPeriods`
4. `20261103102831_AddTopicClassFaculty`
5. `20261105175837_AddTopicDetails`
6. `20261106070554_AllowTopicRequestWithoutGroup`
7. `20261106072831_AddProposalObjective`
8. `20261112150304_AddReservationDeadlines`
9. `20261116083055_AddReservationReminderMarker`

Các migration cũ không được chỉnh sửa. `topic_periods` và `period_members` vẫn được giữ trong schema.

## 3. Kiến trúc quản lý schema

- Fresh install: `fresh-install/create-database.sql`, sau đó `fresh-install/migrate-latest.sql`.
- Upgrade từ migration 5: `upgrade/from-20261105175837-to-latest.sql`.
- Kiểm tra: `verification/migration-status.sql`, `schema-verification.sql`, `mysql-specific.sql`.
- Đối chiếu chi tiết: `CDTN_BE/tools/DatabaseSchemaAudit`.

Không chạy `dotnet ef database update` và SQL script cho cùng một lần nâng cấp.

## 4. Cài đặt mới

1. Kiểm tra database đích chưa tồn tại.
2. Chạy `fresh-install/create-database.sql`; file này cố ý dùng tên `cdtn` và không có `IF NOT EXISTS`.
3. Kết nối lại đúng database, xác nhận `SELECT DATABASE()`.
4. Chạy `fresh-install/migrate-latest.sql`.
5. Chạy ba script verification và DatabaseSchemaAudit.

Ví dụ không chứa mật khẩu:

```powershell
mysql --user=<deployment-user> --password --execute="SOURCE C:/path/CDTN_DB/fresh-install/create-database.sql"
mysql --user=<deployment-user> --password --database=cdtn --execute="SOURCE C:/path/CDTN_DB/fresh-install/migrate-latest.sql"
```

## 5. Nâng cấp database hiện có

Artifact upgrade chỉ áp dụng khi `__EFMigrationsHistory` xác nhận migration cuối là `20261105175837_AddTopicDetails`, năm migration đầu đã áp dụng, migration 6–9 còn thiếu và không có migration ngoài dự kiến.

Trước khi chạy:

```powershell
mysqldump --user=<backup-user> --password --single-transaction --routines --triggers --databases <database-name> > cdtn-before-upgrade.sql
```

Sau khi backup và xác minh `SELECT DATABASE()`:

```powershell
mysql --user=<deployment-user> --password --database=<database-name> --execute="SOURCE C:/path/CDTN_DB/upgrade/from-20261105175837-to-latest.sql"
```

Nếu thất bại, dừng writer/backend, lưu câu lệnh lỗi, không chạy tiếp phần còn lại và không sửa thủ công `__EFMigrationsHistory`. Khôi phục backup theo quy trình vận hành đã phê duyệt.

## 6. Kiểm tra database

`migration-status.sql` kiểm tra history, missing và extra migration. `schema-verification.sql` kiểm tra charset, collation, số lượng object, engine và generated columns. `mysql-specific.sql` kiểm tra trực tiếp các thuộc tính MySQL. Counts không thay thế DatabaseSchemaAudit.

Audit hiện báo 73 `UNKNOWN`: 20 table engine, 45 FK `ON UPDATE` và 8 trạng thái CHECK enforcement; đây là giới hạn metadata portable của EF, không phải chênh lệch schema.

## 7. Bảng legacy

Giữ nguyên `topic_periods`, `period_members` và dữ liệu liên quan. Các file `legacy/001_InitialCreate.sql` đến `legacy/005_AddTopicDetails.sql` chỉ lưu lịch sử; không chạy cùng fresh-install hoặc upgrade chính thức.

## 8. Thuộc tính MySQL-specific

Schema dùng `utf8mb4`, collation mặc định `utf8mb4_0900_ai_ci`, một số cột `utf8mb4_0900_as_ci`, InnoDB, generated columns, CHECK constraints và các unique index phục vụ invariant nghiệp vụ. Kiểm tra chi tiết bằng `mysql-specific.sql` và audit JSON.

## 9. Kết quả Fresh Install

Database: `cdtn_5m6_fresh_test`.

- History: 9/9, đúng thứ tự.
- Schema Audit: MATCH.
- 20 bảng, 206 cột, 20 PK, 45 FK, 73 index, 24 unique index, 8 CHECK, 7 generated columns.
- Charset/collation: `utf8mb4` / `utf8mb4_0900_ai_ci`.

## 10. Kết quả Upgrade

Database: `cdtn_5m6_upgrade_test`.

- Baseline migration 5 sinh bằng EF tooling, static check đúng 5 history insert và không có DROP/TRUNCATE.
- Upgrade 6–9 chạy thành công, history 9/9.
- Fixture tiền tố `5m6_upgrade_` được bảo toàn: class 5301, topic 5501, group 5601, request 5701 `APPROVED`, assignment 5801 `NOT_STARTED`.
- Các cột mới đều `NULL` trên dữ liệu cũ.
- Schema Audit: MATCH.

## 11. Regression

- Release build solution: PASS, 0 warning/0 error.
- Backend regression: 229/229 PASS.
- SchemaComparer: 11/11 PASS.

## 12. Bảng nghiệm thu

| Tiêu chí | Kết quả | Bằng chứng |
|---|---|---|
| Fresh Install | PASS | Audit `cdtn_5m6_fresh_test`, history 9/9 |
| Upgrade | PASS | Baseline 5 + SQL 6–9, history 9/9 |
| Data Preservation | PASS | Fixture 5m6_upgrade_ đối chiếu trước/sau |
| Schema Audit | PASS | `.tmp/5m6-audit-fresh` và `.tmp/5m6-audit-upgrade` |
| Migration History | PASS | `SELECT` history trên hai DB test |
| Release Build | PASS | `dotnet build .\CDTN.sln -c Release` |
| Backend Regression | PASS | 229/229 tests |
| SchemaComparer | PASS | 11/11 tests |
| Handover Documentation | PASS | Bộ README và artifact trong `CDTN_DB` |
| Protected DB pre/post snapshot | NEEDS EVIDENCE | Lượt này không có snapshot trước; chỉ có đọc post-run request ID 5 |

## 13. Giới hạn và rủi ro

- Không có snapshot dữ liệu protected database trước khi nghiệm thu, nên không tuyên bố chứng minh bất biến từng dòng của database đó.
- Script idempotent của Pomelo không được chọn làm artifact chính thức do phụ thuộc routine/DELIMITER và quyền MySQL.
- DDL MySQL có implicit commit; transaction trong script không đảm bảo rollback toàn bộ khi lỗi.
- Không tự động xóa database test khi kiểm thử thất bại.

## 14. Quy trình bàn giao

1. Xác định điểm bắt đầu bằng `migration-status.sql`.
2. Backup đầy đủ.
3. Chọn đúng một phương thức: SQL artifact hoặc EF tooling.
4. Chạy migration.
5. Chạy verification và DatabaseSchemaAudit.
6. Chỉ khởi động backend khi history và schema đạt yêu cầu.

Về mặt kỹ thuật, fresh install, upgrade, schema và regression đã đạt. Việc đóng nghiệm thu tuyệt đối cho protected database cần bổ sung snapshot pre-run nếu yêu cầu này là tiêu chí bắt buộc.
