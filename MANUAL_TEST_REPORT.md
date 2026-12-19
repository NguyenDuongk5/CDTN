# Manual Test Execution Report — CDTN
# Manual Test Execution Report — CDTN

## 1. Thông tin đợt kiểm thử

| Trường | Giá trị |
|---|---|
| Môi trường | ______________________________ |
| URL Frontend | ______________________________ |
| URL Backend/API | ______________________________ |
| Database | Tên database QA: ______________________________ |
| Người thực hiện | ______________________________ |
| Ngày bắt đầu | ____/____/________ |	
| Ngày kết thúc | ____/____/________ |
| Browser/OS | ______________________________ |
| Build/commit | ______________________________ |

## 2. Quy tắc trạng thái

- `PASS`: đã thao tác thực tế và kết quả đúng toàn bộ expected result.
- `FAIL`: đã thao tác thực tế nhưng có ít nhất một expected result không đạt; phải có bằng chứng và defect ID.
- `BLOCKED`: không thể thực hiện do môi trường, thiếu dữ liệu hoặc lỗi nghiêm trọng trước đó.
- Không điền PASS theo suy đoán hoặc theo kết quả của automated test.

## 3. Tổng hợp kết quả

| Module | Tổng | P0 | P1 | P2 | PASS | FAIL | BLOCKED | Chưa chạy |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Authentication/Authorization | 9 | 8 | 1 | 0 |  |  |  |  |
| ADMIN | 10 | 4 | 6 | 0 |  |  |  |  |
| LECTURER | 5 | 1 | 4 | 0 |  |  |  |  |
| STUDENT | 8 | 4 | 4 | 0 |  |  |  |  |
| Topic period | 2 | 0 | 2 | 0 |  |  |  |  |
| Common/UI/Error | 6 | 1 | 3 | 2 |  |  |  |  |
| Report | 18 | 12 | 6 | 0 |  |  |  |  |
| **Tổng** | **58** | **30** | **26** | **2** |  |  |  |  |

**Tỷ lệ PASS:** `PASS / (Tổng - BLOCKED) × 100%` = __________

## 4. Execution log

| Test Case ID | Người chạy | Thời gian | Kết quả thực tế | PASS/FAIL/BLOCKED | Evidence | Defect ID |
|---|---|---|---|---|---|---|
| AUTH-MAN-001 |  |  |  |  |  |  |
| AUTH-MAN-002 |  |  |  |  |  |  |
| AUTH-MAN-003 |  |  |  |  |  |  |
| AUTH-MAN-004 |  |  |  |  |  |  |
| AUTH-MAN-005 |  |  |  |  |  |  |
| AUTH-MAN-006 |  |  |  |  |  |  |
| AUTH-MAN-007 |  |  |  |  |  |  |
| AUTH-MAN-008 |  |  |  |  |  |  |
| AUTH-MAN-009 |  |  |  |  |  |  |
| ADMIN-MAN-001 đến ADMIN-MAN-010 |  |  |  |  |  |  |
| LECTURER-MAN-001 đến LECTURER-MAN-005 |  |  |  |  |  |  |
| STUDENT-MAN-001 đến STUDENT-MAN-008 |  |  |  |  |  |  |
| COMMON-MAN-001 đến COMMON-MAN-005 |  |  |  |  |  |  |
| REPORT-MAN-001 đến REPORT-MAN-018 |  |  |  |  |  |  |

## 5. Defect log

| Defect ID | Test Case | Severity | Mô tả | Bước tái hiện | Expected | Actual | Evidence | Trạng thái |
|---|---|---|---|---|---|---|---|---|
| BUG-____ |  | Critical/High/Medium/Low |  |  |  |  |  | Open |

## 6. Checklist kết thúc

- [ ] Đã chạy toàn bộ P0.
- [ ] Đã chạy toàn bộ P1.
- [ ] Đã chạy P2 theo phạm vi release.
- [ ] Mọi FAIL có evidence và defect ID.
- [ ] Mọi BLOCKED có lý do cụ thể.
- [ ] Đã kiểm tra dữ liệu sau CRUD trên giao diện và API/database QA.
- [ ] Không sử dụng production database.
- [ ] Không có test case nào được đánh dấu PASS trước khi thực thi.
- [ ] Đã xác nhận không còn token/password trong evidence.

## 7. Kết luận

Kết luận đợt kiểm thử: ______________________________

Các chức năng chưa thể kiểm thử và lý do: ______________________________

Người xác nhận: ______________________________
