# CDTN Test Cases

## Backend unit tests

| ID | M?c tiêu | D? li?u ??u vào | K?t qu? mong ??i |
|---|---|---|---|
| AUTH-001 | ??ng nh?p thành công | Username/password h?p l? | T?o session và access token |
| AUTH-002 | T? ch?i thông tin sai | Username/password không h?p l? | Tr? l?i xác th?c, không t?o session |
| AUTH-003 | Token h?t h?n | JWT quá h?n | Request ???c t? ch?i |
| AUTH-004 | Session không còn h?p l? | Password version c? ho?c user b? khóa | Request ???c t? ch?i |
| AUTHZ-001 | Ki?m tra quy?n Admin | Request t?i `api/admin` v?i role `ADMIN` | Cho phép qua metadata authorization |
| AUTHZ-002 | Ng?n truy c?p trái quy?n | Request t?i `api/admin` không có role `ADMIN` | Không ???c phép truy c?p |
| ACCOUNT-001 | Qu?n lý tài kho?n | DTO t?o sinh viên/gi?ng viên h?p l? | T?o tài kho?n thành công |
| ACCOUNT-002 | D? li?u trùng l?p | Username ho?c mã ?ã t?n t?i | Tr? l?i nghi?p v? |
| CLASS-001 | Qu?n lý l?p | DTO l?p h?p l? | T?o/c?p nh?t l?p thành công |
| CLASS-002 | Thêm sinh viên vào l?p | Student IDs h?p l? và không h?p l? | K?t qu? ph?n ánh ?úng t?ng ID |
| TOPIC-001 | Qu?n lý ch? ?? | Topic DTO h?p l? | T?o/c?p nh?t ch? ?? thành công |
| GROUP-001 | Qu?n lý nhóm | Thành viên và vai trò tr??ng nhóm h?p l? | Giao d?ch thành công |
| PROGRESS-001 | C?p nh?t ti?n ?? | Tr?ng thái h?p l? theo transition | C?p nh?t thành công ho?c t? ch?i transition |

## Frontend component and API tests

| ID | M?c tiêu | D? li?u ??u vào | K?t qu? mong ??i |
|---|---|---|---|
| AUTH-FE-001 | ??ng nh?p thành công | Username có kho?ng tr?ng, password h?p l? | Username ???c trim và ?i?u h??ng dashboard |
| AUTH-FE-002 | Validation form ??ng nh?p | Hai tr??ng r?ng | Không g?i API |
| AUTH-FE-003 | Hi?n th? l?i ??ng nh?p | API tr? `INVALID_CREDENTIALS` | Hi?n th? thông báo và xóa password |
| HTTP-FE-001 | Refresh token ??ng th?i | Nhi?u request 401 | Ch? refresh m?t l?n |
| HTTP-FE-002 | Refresh th?t b?i | Refresh tr? 401 | Xóa access token và báo h?t phiên |
| GROUP-FE-001 | Quy trình nhóm sinh viên | Backend tr? conflict | Reload tr?ng thái nhóm |

## Integration and E2E coverage

Integration tests yêu c?u MySQL test database ???c c?u hình riêng; không s? d?ng production. E2E yêu c?u backend và frontend ch?y ??ng th?i. Các nhóm này ???c ghi nh?n trong `TEST_REPORT.md` n?u môi tr??ng ch?y không cung c?p database/server phù h?p.
