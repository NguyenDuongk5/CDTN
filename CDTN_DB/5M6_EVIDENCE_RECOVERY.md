# CDTN — 5M6-E Evidence Recovery

Ngày kiểm tra: 2026-12-10 (Asia/Saigon)

## Phạm vi và an toàn

Đợt kiểm tra này chỉ đọc artifact, lịch sử thực thi và trạng thái hiện tại. Không chạy migration, không chạy SQL ghi dữ liệu, không tạo database, không restore backup, không bật binary/general/audit log và không thay đổi cấu hình MySQL. Database được bảo vệ là `cdtn_faculty_test_20261101155931`.

## Nguồn bằng chứng đã kiểm tra

| Nguồn | Kết quả |
|---|---|
| Báo cáo thực thi | `.tmp/5m6-d-execution-report.md` (tạo 2026-12-10 06:34:29Z, cập nhật lần cuối 06:34:29Z) |
| Báo cáo nghiệm thu | `CDTN_DB/ACCEPTANCE_REPORT_5M6.md` (tạo 06:37:22Z) |
| Artifact SQL | `CDTN_DB/fresh-install/*`, `CDTN_DB/upgrade/*`, `.tmp/cdtn-5m6-baseline-v5.sql` |
| Codex execution log | `C:\Users\thain\.codex\sessions\2026\12\10\rollout-2026-12-10T13-18-40-01a25e9a-9994-7e22-993a-b36121cf0eb6.jsonl` |
| PowerShell history | `C:\Users\thain\AppData\Roaming\Microsoft\Windows\PowerShell\PSReadLine\ConsoleHost_history.txt`; không có lệnh 5M6-D đầy đủ, chỉ thấy các lệnh chọn `FacultyIntegrationTest` |
| MySQL log/binlog trên filesystem | Không tìm thấy file `.err`, general log hoặc binlog trong các thư mục MySQL mặc định đã kiểm tra |
| Backup/snapshot | Không tìm thấy dump/snapshot CDTN có timestamp trước 5M6-D; các file dump khác không được coi là snapshot của database bảo vệ |

## Khoảng thời gian quan sát được

Codex log ghi nhận:

- Pre-flight runner được tạo lúc khoảng `2026-12-10T06:18:47Z`; các kiểm tra đầu tiên là đọc cấu hình/quyền và `SELECT`.
- Phê duyệt thực thi tạo fresh database và schema test xuất hiện lúc `06:25:49Z`; output thao tác fresh xuất hiện trong khoảng `06:26:29Z`.
- Baseline migration 5 được sinh offline khoảng `06:26:31Z`; upgrade fixture và migration 6–9 hoàn tất trong khoảng `06:28:47Z–06:29:24Z`.
- Các schema audit là đọc-only, trong khoảng `06:30:03Z–06:32:23Z`.
- Đọc Proposal ID 5 trên database bảo vệ là read-only, output lúc khoảng `06:33:53Z`.
- Báo cáo nghiệm thu được tạo lúc `06:37:22Z`.

Vì log không ghi timestamp commit ở MySQL cho từng câu lệnh, đây là khoảng thời gian quan sát được của quy trình, không phải bằng chứng server-side cho từng transaction. Có thể xác định hoạt động 5M6-D nằm trong khoảng xấp xỉ `06:18:47Z–06:37:22Z`; phần ghi dữ liệu được ghi nhận chỉ nhắm tới hai database test.

## Phân tích thao tác database

Execution log cho thấy các thao tác tạo schema/fixture/migration được định tuyến tới `cdtn_5m6_fresh_test` và `cdtn_5m6_upgrade_test`. Log cũng ghi `SELECT_DATABASE=cdtn_faculty_test_20261101155931` khi pre-flight và khi đọc Proposal ID 5. Không có lệnh migration hoặc SQL artifact nào trong hồ sơ nhắm tới database bảo vệ.

Kiểm tra tĩnh bốn artifact SQL không tìm thấy chuỗi tên database bảo vệ, `DROP DATABASE`, `DROP TABLE`, `TRUNCATE` hoặc câu lệnh reset. Đây chỉ là bằng chứng về nội dung artifact/lệnh được lưu, không thay thế binary log hoặc audit log của máy chủ.

## Binary log, audit log và backup

Không tìm thấy binary/general/audit log hiện có trong các đường dẫn filesystem mặc định. Không được phép và cũng không thực hiện việc bật thêm logging. Vì vậy không thể truy vấn lịch sử INSERT/UPDATE/DELETE/DDL ở cấp máy chủ cho khoảng thời gian 5M6-D.

Không tìm thấy backup/snapshot CDTN có timestamp trước 5M6-D để so sánh. Không thực hiện restore hoặc tạo snapshot mới.

## Proposal ID 5 — trạng thái hiện tại

Đọc-only sau đợt chạy trên `cdtn_faculty_test_20261101155931` cho kết quả:

```text
id=5
class_id=39
student_group_id=6
lecturer_group_id=30
type=PROPOSAL
topic_id=NULL
status=PENDING
submitted_by_id=128
reviewed_by_id=NULL
created_at=2026-11-05T20:01:55.8007610
updated_at=2026-11-05T20:01:55.8007610
```

Không có snapshot pre-run của dòng này. Trạng thái hiện tại không được dùng một mình để suy ra dữ liệu trước/sau hoặc để kết luận database bảo vệ bất biến.

Kiểm tra read-only lặp lại lúc `2026-12-10T06:43:55Z` qua `5m6-preflight -- protected-proposal` xác nhận `SELECT DATABASE()` vẫn là `cdtn_faculty_test_20261101155931` và trả đúng các giá trị trên. Lệnh này không chứa thao tác ghi.

## Đánh giá bằng chứng

| Mệnh đề | Đánh giá | Lý do |
|---|---|---|
| Fresh/upgrade và fixture đã chạy trên hai database test | CONFIRMED | Execution report, artifact và migration history của hai DB test |
| Artifact không chứa thao tác reset hoặc tên database bảo vệ | CONFIRMED | Kiểm tra tĩnh các artifact |
| Có bằng chứng log ứng dụng rằng protected DB chỉ được đọc | CONFIRMED | Codex log ghi các lệnh pre-flight/audit/Proposal 5 là read-only |
| Không có ghi dữ liệu vào protected DB ở cấp MySQL server | UNKNOWN | Không có binary/general/audit log hoặc snapshot pre-run |
| Proposal ID 5 không thay đổi trong 5M6-D | NOT PROVEN | Chỉ có trạng thái post-run, không có pre-run snapshot |

## Kết luận

**Phân loại tổng thể: PARTIALLY PROVEN.** Hồ sơ và execution log chứng minh được các thao tác được thiết kế và ghi nhận đã hướng tới hai database test, còn các lần chạm vào database bảo vệ là đọc-only trong log ứng dụng. Tuy nhiên, không có bằng chứng lịch sử ở cấp MySQL (binlog/audit/general log) và không có snapshot trước đợt chạy, nên không thể chứng minh tuyệt đối rằng protected database không nhận bất kỳ ghi nào trong toàn bộ khoảng thời gian. Không được nâng phân loại lên `PROVEN` chỉ dựa trên Proposal ID 5 hiện đang `PENDING`.

## Việc cần bổ sung nếu muốn đạt PROVEN

1. Cung cấp binary log hoặc audit log đã tồn tại và cho phép đọc-only trong khoảng thời gian trên.
2. Hoặc cung cấp snapshot/backup có timestamp trước `06:18:47Z` để đối chiếu với snapshot hiện tại, không restore lên database đang chạy.
3. Đối chiếu event log server với danh sách database đích và Proposal ID 5.

Không có thay đổi database, source code hoặc cấu hình được thực hiện trong đợt evidence recovery này; chỉ tạo tài liệu này.
