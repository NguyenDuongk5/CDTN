# CDTN database deployment

Thư mục này là bộ SQL bàn giao chính thức của CDTN. Nguồn schema duy nhất là 9 EF Core migrations và `AppDbContextModelSnapshot` trong `CDTN_BE/CDTN.DAL`.

## Phiên bản và trạng thái đã xác minh

- MySQL mục tiêu: **8.0.41**.
- EF Core / dotnet-ef: **8.0.32**.
- Pomelo.EntityFrameworkCore.MySql: **8.0.3**.
- Charset database: `utf8mb4`.
- Collation database mặc định: `utf8mb4_0900_ai_ci`.
- Một số cột nhận diện dùng `utf8mb4_0900_as_ci` theo EF Model.

Đối chiếu trên `cdtn_faculty_test_20261101155931` cho kết quả EF Model, migration snapshot và MySQL khớp: 20 bảng nghiệp vụ, 206 cột, 20 PK, 45 FK, 73 index không tính PK, 24 unique index, 8 CHECK và 7 generated column.

73 thuộc tính được báo `UNKNOWN`, không phải lỗi: 20 table engine, 45 FK `ON UPDATE` và 8 trạng thái CHECK enforcement không có metadata EF portable tương ứng. Dùng `verification/mysql-specific.sql` để xem trực tiếp các thuộc tính này.

## Cấu trúc artifact

```text
CDTN_DB/
  README.md
  fresh-install/
    create-database.sql
    migrate-latest.sql
  upgrade/
    from-20261105175837-to-latest.sql
  verification/
    migration-status.sql
    schema-verification.sql
    mysql-specific.sql
  seed/
    README.md
  legacy/
    README.md
    001_InitialCreate.sql ... 005_AddTopicDetails.sql
```

`fresh-install/migrate-latest.sql` được sinh bằng:

```powershell
dotnet ef migrations script 0 20261116083055_AddReservationReminderMarker `
  --project .\CDTN.DAL\CDTN.DAL.csproj `
  --startup-project .\CDTN.API\CDTN.API.csproj `
  --output ..\CDTN_DB\fresh-install\migrate-latest.sql
```

`upgrade/from-20261105175837-to-latest.sql` được sinh bằng:

```powershell
dotnet ef migrations script `
  20261105175837_AddTopicDetails `
  20261116083055_AddReservationReminderMarker `
  --project .\CDTN.DAL\CDTN.DAL.csproj `
  --startup-project .\CDTN.API\CDTN.API.csproj `
  --output ..\CDTN_DB\upgrade\from-20261105175837-to-latest.sql
```

Không sửa tay nội dung hai file migration được sinh bởi EF.

## Cảnh báo bắt buộc

> Không chạy cả `dotnet ef database update` và SQL script cho cùng một lần nâng cấp.

Chỉ chọn **một** phương thức triển khai migration cho mỗi database và mỗi lần cập nhật. Không đánh dấu migration thủ công trong `__EFMigrationsHistory`.

Không dùng bộ SQL này để:

- reset hoặc drop database;
- chạy lại migration đã áp dụng;
- sửa một database không có migration history đáng tin cậy;
- thay thế backup;
- xóa `topic_periods`, `period_members` hoặc dữ liệu legacy.

## A. Cài đặt database mới

Chỉ dùng khi database `cdtn` chưa tồn tại. `create-database.sql` cố ý không dùng `IF NOT EXISTS`: nếu tên đã tồn tại, script dừng thay vì vô tình ghi vào database cũ.

1. Mở `fresh-install/create-database.sql` bằng MySQL Workbench hoặc MySQL client và chạy một lần.
2. Xác nhận kết quả trả về `selected_database=cdtn`, charset `utf8mb4`, collation `utf8mb4_0900_ai_ci`.
3. Kết nối rõ ràng vào database `cdtn`.
4. Chạy toàn bộ `fresh-install/migrate-latest.sql`.
5. Chạy `verification/migration-status.sql` và `verification/schema-verification.sql`.
6. Chỉ khởi động backend khi cả 9 migration đều là `APPLIED` và các tổng số là `MATCH`.

Ví dụ với MySQL command-line client, không đặt mật khẩu trong câu lệnh:

```text
mysql --user=<deployment-user> --password --execute="SOURCE C:/path/CDTN_DB/fresh-install/create-database.sql"
mysql --user=<deployment-user> --password --database=cdtn --execute="SOURCE C:/path/CDTN_DB/fresh-install/migrate-latest.sql"
mysql --user=<deployment-user> --password --database=cdtn --execute="SOURCE C:/path/CDTN_DB/verification/migration-status.sql"
mysql --user=<deployment-user> --password --database=cdtn --execute="SOURCE C:/path/CDTN_DB/verification/schema-verification.sql"
```

Fresh install chứa đủ chín migration theo thứ tự:

1. `20261021143402_InitialCreate`
2. `20261101154649_AddFaculties`
3. `20261101161241_AddTopicPeriods`
4. `20261103102831_AddTopicClassFaculty`
5. `20261105175837_AddTopicDetails`
6. `20261106070554_AllowTopicRequestWithoutGroup`
7. `20261106072831_AddProposalObjective`
8. `20261112150304_AddReservationDeadlines`
9. `20261116083055_AddReservationReminderMarker`

Không dùng `EnsureCreated()` thay cho migration.

## B. Nâng cấp database hiện có

Artifact upgrade được cung cấp cho điểm bắt đầu cụ thể `20261105175837_AddTopicDetails`, tương ứng bộ SQL lịch sử 001–005.

### Trước khi nâng cấp

1. Dừng các tiến trình ghi vào database.
2. Backup đầy đủ schema và dữ liệu.
3. Chạy `verification/migration-status.sql`.
4. Chỉ tiếp tục nếu:
   - năm migration đầu đều `APPLIED`;
   - migration cuối đã áp dụng chính xác là `20261105175837_AddTopicDetails`;
   - bốn migration 6–9 đều `MISSING`;
   - không có migration `EXTRA`.
5. Xác nhận `SELECT DATABASE()` là database cần nâng cấp.

Ví dụ backup, để client hỏi mật khẩu thay vì ghi mật khẩu vào command hoặc file:

```text
mysqldump --user=<backup-user> --password --single-transaction --routines --triggers --databases <database-name> > cdtn-before-upgrade.sql
```

### Thực hiện

Chạy duy nhất:

```text
mysql --user=<deployment-user> --password --database=<database-name> --execute="SOURCE C:/path/CDTN_DB/upgrade/from-20261105175837-to-latest.sql"
```

File upgrade chỉ chứa bốn migration:

1. `20261106070554_AllowTopicRequestWithoutGroup`
2. `20261106072831_AddProposalObjective`
3. `20261112150304_AddReservationDeadlines`
4. `20261116083055_AddReservationReminderMarker`

Sau đó chạy lại cả ba script trong `verification/`.

Nếu migration cuối hiện tại khác `AddTopicDetails`, **không chạy** file upgrade có sẵn. Sinh một script duy nhất cho đúng cặp migration bắt đầu/kết thúc bằng `dotnet ef migrations script <FROM> <TO>`, review và backup trước khi chạy.

### Khi nâng cấp thất bại

MySQL DDL có implicit commit; `START TRANSACTION` trong script EF không đảm bảo mọi DDL có thể rollback nguyên tử. Không tiếp tục chạy phần còn lại và không tự chèn migration history.

1. Lưu lỗi và câu lệnh cuối đã thực thi.
2. Dừng backend và mọi writer.
3. Khôi phục backup vào database phục hồi riêng hoặc theo quy trình vận hành đã phê duyệt.
4. Chạy verification để xác nhận trạng thái.
5. Chỉ thử lại sau khi xác định nguyên nhân và có một điểm bắt đầu nhất quán.

## Khả năng idempotent của Pomelo

Pomelo 8.0.3 sinh được `dotnet ef migrations script --idempotent`. Kết quả thử nghiệm có đủ 9 history insert và điều kiện kiểm tra migration. Tuy nhiên script dùng:

- `DROP PROCEDURE IF EXISTS MigrationsScript`;
- `CREATE PROCEDURE MigrationsScript`;
- `DELIMITER`, `CALL` và `DROP PROCEDURE`;
- quyền `CREATE ROUTINE`/`ALTER ROUTINE`;
- tên procedure tạm cố định;
- migration history làm nguồn quyết định duy nhất.

Vì chưa chạy xác minh cú pháp trên database mới riêng và có rủi ro quyền/tool xử lý `DELIMITER` hoặc trùng tên routine, script idempotent **không được chọn làm artifact upgrade chính thức**. Bộ bàn giao dùng script theo điểm bắt đầu xác định, không duy trì hai cơ chế upgrade chồng lấn.

## Xác minh schema

- `migration-status.sql`: liệt kê history, trạng thái 9 migration, migration thiếu và migration ngoài danh sách.
- `schema-verification.sql`: kiểm tra database, charset/collation và tổng số object; đồng thời liệt kê engine/collation.
- `mysql-specific.sql`: xem engine, generated expression/STORED, FK actions và CHECK enforcement.
- `CDTN_BE/tools/DatabaseSchemaAudit`: đối chiếu chính xác tên, kiểu, nullable, độ dài, thứ tự index/FK, generated expression và CHECK logic giữa EF Model, snapshot và MySQL.

Không kết luận schema đúng chỉ từ tổng số. Để chạy harness read-only:

```powershell
cd "C:\path\CDTN_BE"
dotnet run --project .\tools\DatabaseSchemaAudit\DatabaseSchemaAudit.csproj -c Release -- `
  --connection FacultyIntegrationTest `
  --database <allowlisted-database> `
  --output .\tools\DatabaseSchemaAudit\artifacts
```

Harness chỉ cho phép database bảo vệ `cdtn_faculty_test_20261101155931` và hai database nghiệm thu tạm thời `cdtn_5m6_fresh_test`, `cdtn_5m6_upgrade_test`; dùng `--database` để chọn đúng đích. Harness chỉ đọc và không tự thay đổi production.

## Cấu hình và khởi động backend

Backend không tự chạy migration. Khi còn pending migration, backend cảnh báo và bỏ qua seed Admin.

Cấu hình bằng User Secrets trong môi trường phát triển:

```powershell
cd "C:\path\CDTN_BE\CDTN.API"
dotnet user-secrets set "ConnectionStrings:Default" "Server=<server>;Port=3306;Database=cdtn;User=<user>;Password=<secret>"
dotnet user-secrets set "Jwt:SigningKey" "<secret-at-least-32-bytes>"
dotnet user-secrets set "Seed:AdminUsername" "<initial-admin-username>"
dotnet user-secrets set "Seed:AdminPassword" "<strong-initial-password>"
dotnet user-secrets set "Seed:AdminFullName" "Quản trị hệ thống"
```

Hoặc dùng biến môi trường dạng .NET configuration, ví dụ `ConnectionStrings__Default`, `Jwt__SigningKey`, `Seed__AdminUsername`, `Seed__AdminPassword`. Không commit giá trị thật.

Sau khi migration và verification hoàn tất:

```powershell
cd "C:\path\CDTN_BE"
dotnet run --project .\CDTN.API\CDTN.API.csproj --launch-profile http
```

AdminSeeder chỉ tạo Admin đầu tiên khi chưa có Admin, cấu hình seed hợp lệ và database đã cập nhật đầy đủ. Seeder không ghi đè tài khoản đã tồn tại; xem thêm `seed/README.md`.

## Dữ liệu và bảng legacy

Phải giữ nguyên `topic_periods`, `period_members`, migration liên quan và dữ liệu hiện có. Endpoint TopicPeriod đã bị vô hiệu hóa ở tầng ứng dụng nhưng schema vẫn là một phần của chín migration chính thức.

Năm file 001–005 cũ được chuyển nguyên vẹn vào `legacy/` để lưu lịch sử. Không chạy chúng cùng bộ fresh-install hoặc upgrade mới.
