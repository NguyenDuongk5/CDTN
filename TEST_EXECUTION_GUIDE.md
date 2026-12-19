# H??ng d?n th?c hi?n Manual Test CDTN
# H??ng d?n th?c hi?n Manual Test CDTN

Tài li?u dành cho ng??i không chuyên. Ch? th?c hi?n trên môi tr??ng QA do nhóm phát tri?n cung c?p.

## 1. Chu?n b?

1. Nh?n URL Frontend, URL API, tài kho?n QA và thông tin database QA t? ng??i qu?n tr? môi tr??ng.
2. Ki?m tra URL có ?úng môi tr??ng test; không dùng URL production.
3. M? Chrome/Edge phiên b?n ???c nhóm h? tr?.
4. M? DevTools b?ng `F12`, dùng tab `Console` và `Network` khi test API/error.
5. T?o b?n sao `MANUAL_TEST_REPORT.md` cho ??t ch?y; không s?a danh sách test g?c.
6. Chu?n b? d? li?u theo `TEST_DATA.md`.

## 2. Cách ch?y m?t test case

1. M? `MANUAL_TEST_CASES.md` và ch?n ID ch?a ch?y.
2. ??c k? ti?n ?i?u ki?n và ki?m tra ?úng role.
3. ??ng nh?p b?ng tài kho?n t??ng ?ng; không ghi password vào ?nh.
4. Th?c hi?n ?úng t?ng b??c, không b? qua b??c xác nh?n.
5. Sau thao tác t?o/s?a/xóa, refresh ho?c m? màn hình liên quan ?? ki?m tra d? li?u ?ã l?u.
6. V?i test phân quy?n, ki?m tra c? giao di?n l?n request trong `Network`; UI ?n nút không thay th? cho ki?m tra backend.
7. Ghi k?t qu? th?c t?, tr?ng thái và ???ng d?n ?nh vào `MANUAL_TEST_REPORT.md`.
8. N?u không ?úng expected, ghi FAIL và t?o m?t dòng defect; không t? s?a d? li?u ?? làm PASS.
9. N?u không th?c hi?n ???c, ghi BLOCKED và nêu chính xác nguyên nhân.

## 3. ??ng nh?p và chuy?n vai trò

- ??ng xu?t hoàn toàn tr??c khi chuy?n role.
- Không dùng nhi?u tab v?i các role khác nhau n?u ch?a xác nh?n h? th?ng h? tr?.
- Sau khi ??ng nh?p, ki?m tra tên, role và URL dashboard.
- V?i test token, dùng môi tr??ng QA; không sao chép token vào báo cáo.

## 4. Ki?m tra CRUD và d? li?u

1. Ghi mã b?n ghi test tr??c khi s?a.
2. T?o d? li?u có ti?n t? `QA_` ?? d? nh?n bi?t.
3. Sau khi l?u, ki?m tra thông báo, b?ng danh sách, màn hình chi ti?t và refresh.
4. V?i duplicate, gi? l?i d? li?u g?c r?i g?i request trùng; không xóa d? li?u g?c tr??c khi ch?p evidence.
5. V?i xóa thành viên/tài kho?n, ki?m tra tr??c các d? li?u liên quan và ghi nh?n h? th?ng cho phép ho?c t? ch?i theo nghi?p v?.
6. Không ch?y l?nh SQL s?a/xóa n?u ch?a ???c ng??i qu?n tr? QA cho phép.

## 5. Ki?m tra l?i API

1. M? `Network`, b?t Preserve log.
2. Th?c hi?n hành ??ng trên UI.
3. Ki?m tra method, URL, status code và response code/message.
4. V?i 401: ki?m tra phiên b? x? lý và chuy?n login.
5. V?i 403: ki?m tra thông báo không có quy?n và d? li?u không thay ??i.
6. V?i 409: ki?m tra giao di?n reload d? li?u m?i, không hi?n th? tr?ng thái c?.
7. V?i 429/500: ki?m tra thông báo thân thi?n, không l? stack trace.
8. Che token, cookie, password và d? li?u cá nhân tr??c khi l?u ?nh.

## 6. Ki?m tra responsive

Dùng DevTools Device Toolbar v?i:

- Desktop: 1440×900.
- Tablet: 1024×768.
- Mobile: 390×844.

? m?i viewport, m? trang c?n ki?m tra, thao tác form/nút, cu?n b?ng và ghi nh?n l?i tràn, nút b? che, ch? không ??c ???c ho?c menu không m?.

## 7. Quy t?c ?ánh giá

- **PASS:** m?i expected result ??t.
- **FAIL:** m?t expected result không ??t; c?n actual result và evidence.
- **BLOCKED:** không th? ch?y do server, database, tài kho?n, d? li?u ho?c defect ch?n tr??c.
- Không ?ánh d?u PASS ch? vì API tr? 200; ph?i xác minh d? li?u và UI.
- Không ?ánh d?u PASS cho Playwright/E2E ho?c b?t k? test t? ??ng nào trong tài li?u manual này.

## 8. K?t thúc ??t ch?y

1. Hoàn thành b?ng t?ng h?p.
2. Tính t? l? PASS theo công th?c trong report.
3. ?ính kèm defect log.
4. Li?t kê test ch?a ch?y và lý do.
5. Xác nh?n d? li?u QA ???c d?n d?p theo quy trình.
6. G?i report cho ng??i ph? trách tr??c khi k?t lu?n release.
