# D? li?u chu?n b? cho Manual Testing CDTN
# D? li?u chu?n b? cho Manual Testing CDTN

## Nguyên t?c an toàn

- Ch? dùng database test ???c c?p cho môi tr??ng QA; không dùng `ConnectionStrings:Default` tr? production.
- Không ghi password th?t vào Git, ?nh ch?p ho?c ticket.
- Các tài kho?n d??i ?ây là d? li?u m?u c?n t?o b?ng seed/fixture c?a môi tr??ng test; m?t kh?u ch? ghi trong password manager ho?c trao ??i tr?c ti?p v?i ng??i th?c thi.
- Sau m?i ??t test, ghi l?i ID d? li?u ?ã t?o ?? d?n d?p theo quy trình c?a môi tr??ng QA.

## Tài kho?n c?n chu?n b?

| Mã | Role | Tr?ng thái | M?c ?ích |
|---|---|---|---|
| U-ADMIN-01 | ADMIN | Active | CRUD khoa, tài kho?n, l?p, phân quy?n |
| U-ADMIN-02 | ADMIN | Active | Ki?m tra hai phiên qu?n tr? và thao tác c?nh tranh |
| U-LECT-01 | LECTURER | Active | Gi?ng viên chính c?a l?p QA-CLASS-01 |
| U-LECT-02 | LECTURER | Active | Gi?ng viên không ???c phân công l?p QA-CLASS-01 |
| U-STU-01 | STUDENT | Active | Tr??ng nhóm QA-GROUP-01 |
| U-STU-02 | STUDENT | Active | Thành viên QA-GROUP-01 |
| U-STU-03 | STUDENT | Active | Sinh viên ch?a thu?c nhóm |
| U-STU-04 | STUDENT | Active | Sinh viên thu?c nhóm khác |
| U-LOCKED-01 | STUDENT ho?c LECTURER | Inactive | Ki?m tra tài kho?n b? khóa |
| U-FIRST-01 | STUDENT | Active + must-change-password | Ki?m tra ??i m?t kh?u l?n ??u |

Tên ??ng nh?p, email, mã sinh viên và mã gi?ng viên ph?i duy nh?t trong database test.

## D? li?u t? ch?c

| Mã | Lo?i | D? li?u |
|---|---|---|
| QA-FAC-01 | Faculty | Khoa ki?m th? có mã duy nh?t |
| QA-FAC-02 | Faculty | Khoa th? hai ?? ki?m tra l?c và phân quy?n |
| QA-CLASS-01 | Class | L?p m?, phân công U-LECT-01 |
| QA-CLASS-02 | Class | L?p khóa/?óng ?? ki?m tra transition |
| QA-GROUP-01 | Group | Tr??ng U-STU-01, thành viên U-STU-02 |
| QA-GROUP-02 | Group | Nhóm ?ã ?? gi?i h?n thành viên |

## D? li?u ch? ?? và yêu c?u

Chu?n b? theo các tr?ng thái th?c t? mà backend tr? v?:

- Topic còn ch? và ?ang trong th?i gian ??ng ký.
- Topic ?ã h?t ch?.
- Topic ngoài th?i gian ??ng ký.
- Topic có request `PENDING`.
- Topic có request `APPROVED` và `REJECTED`.
- Request trùng cho cùng student/topic.
- Assignment có ti?n ?? `NOT_STARTED`, `IN_PROGRESS`, `COMPLETED`.
- L?ch s? ti?n ?? r?ng và có nhi?u trang.

## D? li?u biên

- Chu?i r?ng và chu?i ch? có kho?ng tr?ng.
- Giá tr? ?úng ?? dài t?i ?a và v??t t?i ?a m?t ký t?.
- ID b?ng `0`, s? âm, ID r?t l?n và ID không t?n t?i.
- Danh sách r?ng, m?t ph?n t?, ph?n t? trùng.
- Hai trình duy?t ??ng th?i thao tác v? trí/thành viên cu?i cùng.
- Username/email/mã ?ã t?n t?i.
- Request l?p l?i tr??c khi request ??u hoàn t?t.

## B?ng ch?ng c?n thu th?p

M?i test case nên l?u:

1. ?nh màn hình tr??c và sau thao tác quan tr?ng.
2. URL và role ?ang ??ng nh?p.
3. Request/response trong Network khi ki?m tra API.
4. ID b?n ghi tr??c/sau ??i v?i CRUD ho?c liên k?t nhóm.
5. Th?i ?i?m và timezone khi ki?m tra deadline/token.
6. Console error n?u có.

Không ch?p ho?c l?u access token, refresh token, password th?t hay d? li?u cá nhân production.

## D? li?u báo cáo CDTN

| Mã | D? li?u | M?c ?ích |
|---|---|---|
| REPORT-PDF-01 | PDF th?t, có `%PDF-` signature, d??i gi?i h?n | Upload thành công và preview inline |
| REPORT-DOCX-01 | DOCX th?t, có `[Content_Types].xml` và `word/document.xml` | Upload Word và download |
| REPORT-DOC-01 | DOC th?t có OLE signature | Ki?m tra ??nh d?ng `.doc` |
| REPORT-EMPTY-01 | File 0 byte | T? ch?i file r?ng |
| REPORT-FAKE-01 | File text ??i tên `.pdf` | T? ch?i magic bytes không kh?p |
| REPORT-LARGE-01 | File l?n h?n `Reports:MaxFileSizeBytes` | T? ch?i quá dung l??ng |
| REPORT-PASS-01 | Version có review PASS | Khóa upload ti?p theo |
| REPORT-NOTPASS-01 | Version có review NOT_PASS | Cho phép n?p version ti?p theo |
| REPORT-CONCURRENT-01/02 | Hai file h?p l? khác nhau | Ki?m tra upload ??ng th?i |

Report fixture ph?i g?n v?i `QA-CLASS-01`, nhóm sinh viên active và assignment có lecturer ???c phân công. Không ??t file fixture trong web root ho?c commit binary ch?a d? li?u th?t.
