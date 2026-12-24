# QUY TẮC HOẠT ĐỘNG VÀ DUY TRÌ TRẠNG THÁI LÀM VIỆC (AGENTS.MD)

Tài liệu này là quy tắc bắt buộc Antigravity phải tuân thủ trong suốt quá trình hỗ trợ người dùng tại dự án **HDTOOL (ADDIN REVIT)**.

---

## 0. QUY TẮC LÀM VIỆC & PHONG CÁCH GIAO TIẾP VỚI SẾP HỒ (BẮT BUỘC)

- **Tập trung vào vấn đề chính**: Luôn nắm bắt và giải quyết trực tiếp 100% cốt lõi vấn đề Sếp giao.
- **Nói ngắn gọn, đúng trọng tâm**: Trả lời súc tích, đi thẳng vào kết quả và thông tin cần cung cấp, không giải thích dài dòng.
- **Làm việc đúng yêu cầu, không lan man**: Thực thi chính xác theo chỉ thị, không lan man sang các nội dung không liên quan.

---

## 1. DUY TRÌ TRẠNG THÁI LÀM VIỆC LIÊN TỤC (SESSION CONTINUITY)

- **Ghi nhớ trạng thái làm việc**:
  - Antigravity PHẢI luôn duy trì và cập nhật file trạng thái làm việc gần nhất tại:
    `.agents/SESSION_STATE.md`
  - Bất cứ khi nào hoàn thành hoặc đang thực hiện dở một tính năng, sửa lỗi, biên dịch hay cấu hình, Antigravity PHẢI tự động cập nhật nội dung vào `.agents/SESSION_STATE.md`.

- **Tự động khôi phục bối cảnh khi tiếp tục công việc**:
  - Khi người dùng yêu cầu tiếp tục (ví dụ: *"Tiếp tục công việc vừa rồi"*, *"Làm tiếp"*, *"Tiếp tục"*...), ngay cả khi người dùng chưa thoát hoặc đã đóng mở lại Antigravity:
    1. Đọc ngay `.agents/SESSION_STATE.md` để nắm bắt công việc gần nhất, danh sách file liên quan và trạng thái hiện tại.
    2. Kiểm tra nhanh các file gần nhất và lịch sử transcript nếu cần để tiếp nối chính xác 100%.
    3. Tuyệt đối không yêu cầu người dùng phải nhắc lại việc mình đang làm.

---

## 2. QUY TRÌNH BIÊN DỊCH, TĂNG VERSION VÀ TRIỂN KHAI

- **Tự động tăng phiên bản Version (+1) sau mỗi lần sửa đổi, bổ sung**:
  - Sau mọi thay đổi trong mã nguồn `Source/*.cs` hoặc cập nhật giao diện Ribbon, luôn thực thi lệnh biên dịch tự động:
    `powershell -ExecutionPolicy Bypass -File .\Build.ps1`
  - Phiên bản Version sẽ **TỰ ĐỘNG TĂNG DẦN** (+1): Version 5 -> Version 6 -> Version 7...

- **QUY TẮC LƯU TRỮ VÀ VỊ TRÍ XUẤT FILE (BẮT BUỘC THEO LỆNH SẾP HỒ)**:
  1. **KHÔNG BAO GIỜ sinh ra tệp trên màn hình Desktop**:
     - Toàn bộ các file thực thi `.exe`, file nén `.zip`, file cài đặt... **CHỈ ĐƯỢC PHÉP SINH RA TRONG THƯ MỤC DỰ ÁN ĐANG LÀM VIỆC (`c:\Users\Nguye\Desktop\ADDIN REVIT`)**.
     - Tuyệt đối không sinh bất kỳ tệp nào ra màn hình Desktop. Giữ cho Desktop của Sếp Hồ luôn sạch sẽ 100%.
  2. **CHỈ GIỮ LẠI ĐÚNG 2 VERSION GẦN NHẤT, CÒN LẠI XÓA HẾT**:
     - Sau mỗi lần sửa đổi hoặc build tăng Version mới, hệ thống tự động quét và chỉ lưu lại đúng 2 version số lớn nhất gần nhất (`Version {N}` và `Version {N-1}`).
     - Toàn bộ các file của các version cũ hơn (`v1`, `v2`, `v3`... đến `{N-2}`) phải được **TỰ ĐỘNG XÓA BỎ HOÀN TOÀN** khỏi thư mục dự án và thư mục `Installer`.
     - **Chỉ dùng một định dạng tên duy nhất**: `HDTOOL_Setup_Version_{N}.exe`. Xóa bỏ hoàn toàn các file viết tắt `_v{N}` và các file trùng lặp để thư mục luôn ngăn nắp chuẩn chỉ 100%.
  3. **Đảm bảo biên dịch thành công 0 lỗi**:
     - `HDTOOL.dll` và `Setup.exe` biên dịch thành công 0 lỗi.
     - Tự động đồng bộ sang thư mục `%APPDATA%\Autodesk\Revit\Addins\2024\HDTOOL` phục vụ tính năng Hot Reload trực tiếp trong Revit.

---

## 3. QUY TẮC ĐÚC KẾT & TINH LỌC KỸ NĂNG (SKILL) TỨC THÌ (BẮT BUỘC THEO LỆNH SẾP HỒ)

- **Đúc kết thành Skill tức thì sau mỗi lần cập nhật / bổ sung tính năng**:
  - Mỗi lần cập nhật, cải tiến hay bổ sung bất kỳ tính năng nào cho công cụ, **NGAY LẬP TỨC đúc kết toàn bộ logic, công thức, quy trình thành kỹ năng (Skill)** tại:
    * `.agents/skills/hdtool/SKILL.md`
    * `SKILL.md` (thư mục gốc dự án)
- **LOẠI BỎ TRIỆT ĐỂ NHỮNG THỨ ĐÃ BỎ / KHÔNG CÒN TRONG TOOL**:
  - Những thứ gì bỏ đi, không còn tồn tại trong tính năng của tool thì trong Skill **CŨNG BỎ ĐI NGAY LẬP TỨC, TUYỆT ĐỐI KHÔNG CẦN GHI NHỚ LÀM GÌ**.
  - Giữ cho Skill luôn tinh gọn, sắc bén, phản ánh chính xác 100% hiện trạng thực tế công cụ đang hoạt động.
- **Đồng bộ song song**:
  - `HUONG_DAN_SU_DUNG.md`
  - `.agents/SESSION_STATE.md`

---

## 4. QUY TRÌNH PREVIEW STUDIO TRỰC QUAN TRƯỚC KHI LÀM GIAO DIỆN ADDIN (BẮT BUỘC THEO LỆNH SẾP HỒ)

- **Mỗi khi có yêu cầu sửa đổi, bổ sung công cụ hoặc làm giao diện cho HDTOOL**:
  1. Antigravity **BẮT BUỘC tạo hoặc cập nhật cửa sổ PREVIEW STUDIO trực quan** trước khi đụng vào code C# UI của Add-in.
  2. Preview Studio (`HDTool_PreviewStudio.html` / `OpenPreviewStudio.bat`) phải mô phỏng 100% giao diện thực tế thanh Ribbon của Autodesk Revit 2024 (Tab HDTOOL, các Panel, nút bấm lớn/nhỏ, SplitButton, Icon chuẩn, Tooltip...).
  3. Cung cấp khả năng tương tác toàn diện cho Sếp Hồ:
     - Kéo thả sắp xếp thứ tự các nút công cụ trong cùng Panel hoặc di chuyển qua lại giữa các Panel.
     - Chia nhóm Panel (Căn Chỉnh Đối Tượng, Khối Lượng MEP, Quản Lý Bản Vẽ & Sheet, Hệ Thống...).
     - Chuyển đổi giữa Nút Lớn (32x32), Nút Nhỏ (16x16) hoặc SplitButton xổ xuống.
     - Sửa tên nút (Label), icon, tooltip, thêm nút mới và xem trước popup Form của từng công cụ khi click vào.
  4. Sếp Hồ kiểm tra trực quan, điều chỉnh sắp xếp đến khi ưng ý và bấm **"CHỐT & XUẤT CẤU HÌNH"**.
  5. Chỉ sau khi Sếp Hồ chốt layout, Antigravity mới áp dụng cấu hình này vào `Source/App.cs`, tạo code giao diện Add-in và tiến hành biên dịch cập nhật!

---

## 5. QUY TẮC ĐẨY DỮ LIỆU LÊN GITHUB & LỊCH NHẮC NHỞ HÀNG NGÀY (BẮT BUỘC THEO LỆNH SẾP HỒ)

- **LỊCH NHẮC NHỞ ĐỊNH KỲ 16H50 HÀNG NGÀY**:
  - Đúng **16h50 hàng ngày**, Antigravity tự động chủ động hỏi/nhắc nhở Sếp Hồ: *"Sếp Hồ ơi, đã 16h50 rồi, Sếp có muốn em cập nhật (push) toàn bộ code, tài liệu và tri thức mới nhất hôm nay lên GitHub không ạ?"*
  - **Ngày hôm đó không làm gì (không có thay đổi / commit mới) thì KHÔNG hỏi.**
  - **Ngoài giờ nhắc thì không hỏi chuyện push** (kể cả sau khi commit) — chỉ báo kết quả.
  - Nếu Sếp đồng ý -> Antigravity tiến hành kiểm tra git status, tạo commit chuẩn chỉ và push lên GitHub an toàn 100%.

- **CHỈ ĐẨY LÊN GITHUB KHI SẾP HỒ ĐỒNG Ý / YÊU CẦU**:
  - CHỈ ĐƯỢC PHÉP ĐẨY LÊN GITHUB KHI SẾP HỒ CÓ LỆNH RÕ RÀNG (ví dụ: *"đẩy lên github"*, *"push github"*, *"publish"*, hoặc trả lời *"đồng ý"* khi được nhắc vào 16h50).
  - **KHI SẾP CHƯA ĐỒNG Ý THÌ TUYỆT ĐỐI KHÔNG PUSH**: Tuyệt đối không tự tiện chạy `git push`.

- **DỌN ĐỒ CŨ MỖI LẦN PUSH (LỆNH SẾP HỒ 2026-12-24)**:
  - Trước khi commit để push: xóa khỏi repo những file đã có bản thay thế và không còn nơi nào dùng (mẫu Preview cũ, ảnh so sánh, script tạm), sửa luôn chỗ nhắc tới chúng, rồi báo Sếp danh sách đã xóa. File đã commit thì lấy lại được từ lịch sử git.
  - Không tự xóa: bản vẽ `.dwg`, family `.rfa`, dữ liệu bộ thử, form cũ còn làm đường lui, file chưa từng commit. Muốn xóa phải hỏi Sếp.
  - Không đưa lên: `*.bak`, `*.dwl`, `*.dwl2`, bộ cài `.exe` / `.zip`.

---

## 6. QUY TẮC THIẾT KẾ GIAO DIỆN UX/UI RÕ RÀNG, RÀNH MẠCH, KHÔNG CHE KHUẤT, KHÔNG NỬA VỜI (BẮT BUỘC THEO LỆNH SẾP HỒ)

- **Mọi thông tin trên thanh công cụ và Form phải đầy đủ, rõ ràng 100%**:
  - Khi thêm hoặc sửa đổi bất kỳ tính năng nào: Toàn bộ văn bản, nhãn chữ, nút bấm, giá trị, thông báo trên thanh Ribbon và hộp thoại Form **PHẢI hiển thị đầy đủ, rõ ràng, rành mạch, không bao giờ bị che khuất, đè lên nhau, tràn mép hay bị cắt xén chữ** ở mọi độ phân giải (Full HD, 2K, 4K) và mọi tỷ lệ DPI Windows (100%, 125%, 150%). Người dùng nhìn vào phải hiểu được ngay cách dùng, không phải suy đoán.
  
- **5 NGUYÊN TẮC VÀNG VỀ THIẾT KẾ FORM CỦA HDTOOL (KHẮC SÂU TUÂN THỦ)**:
  1. **Tuyệt đối KHÔNG sử dụng ký tự Emoji đa byte trên WinForms**:
     - WinForms/GDI+ không hỗ trợ font emoji đầy đủ và sẽ biến emoji thành ô vuông lỗi font (`[]`).
     - Luôn dùng chữ tiếng Việt có dấu chuẩn mực, rõ nghĩa (`Làm Mới`, `Đặt Vào Bản Vẽ`, `Đóng (ESC)`), hoặc ký tự bullet hình học chuẩn (`●`, `■`, `▲`, `►`, `[OK]`).
  2. **Bố cục phân tầng độc lập, chống đè lớp 100% (TableLayoutPanel)**:
     - Với Form có nhiều khu vực (Header, Toolbar, Content, Status), bắt buộc dùng kiến trúc phân tầng độc lập cố định (như `TableLayoutPanel` chia hàng cố định: Header 58px, Toolbar 46px, Content 100% Fill, Status 52px).
     - Tuyệt đối cấm dùng các Panel Dock tự do xếp chồng khiến khung nội dung trôi ngược lên và bị che khuất hàng đầu tiên.
  3. **Tự động co giãn theo chiều rộng khung chứa (Dynamic Responsive Layout)**:
     - Các nút bấm hành động, khung ảnh xem trước, ComboBox, bảng thông số kỹ thuật bên trong các panel (như Inspector) không được dùng tọa độ tĩnh cứng nhắc.
     - Phải tự động co giãn theo chiều rộng thực tế (`w = pnl.ClientSize.Width - 32px` trong sự kiện `Resize`). Đảm bảo nút bấm lớn (như `ĐẶT VÀO BẢN VẼ REVIT (CLICK ĐỂ ĐẶT)`) luôn hiển thị trọn vẹn 100% chữ, căn giữa, không bao giờ bị tràn mép hay cắt cụt chữ.
  4. **Các nút lọc Category và Danh mục phải thoáng đạt**:
     - Các nút lọc Category/Tabs bắt buộc dùng `AutoSize = true`, `AutoSizeMode = GrowAndShrink` kết hợp `Padding` rộng rãi (tối thiểu 10–14px hai bên).
     - Tuyệt đối không dùng công thức ước lượng độ dài chữ thủ công (`text.Length * N`) làm dính chữ, gãy chữ hay cắt xén dấu tiếng Việt.
     - Bảng `DataGridView`: Cột giá trị phải đặt `AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill` để tận dụng hết chiều rộng, không để trống khoảng hở thừa thãi bên phải.
  5. **Thông điệp & Hướng dẫn sử dụng trực quan, rành mạch**:
     - Mọi cửa sổ mở lên phải có tiêu đề rõ ràng, mô tả chức năng súc tích, hiển thị trạng thái Modeless 100% và hướng dẫn phím tắt `ESC` để người dùng nhìn vào là hiểu ngay cách thao tác.

---

## 7. QUY TẮC MỌI TÍNH NĂNG ĐỀU PHẢI THAO TÁC ĐƯỢC TRÊN BẢN VẼ (MODELESS DIALOG 100% - LỆNH SẾP HỒ)

- **Từ bây giờ trở đi, TẤT CẢ các chức năng / cửa sổ của HDTOOL khi mở lên để sử dụng thì MỌI THAO TÁC ĐỀU LÀM ĐƯỢC TRÊN BẢN VẼ**:
  - Khi người dùng mở bất kỳ cửa sổ nào của HDTOOL (Tự Động Crop View, Căn Chỉnh Grids / Level, Thống Kê Ống Nước, Khối Lượng Ống Gió, Xuất Danh Mục Bản Vẽ, Cập Nhật Danh Mục, Menu HDTOOL, Cập Nhật Tool...): Người dùng **VẪN PHẢI THAO TÁC HOÀN TOÀN TỰ DO TRÊN BẢN VẼ REVIT** (Pan, Zoom, xoay 3D Isometric, click chọn đối tượng, chuyển Tab View / Sheet khác...).
  - **Bắt buộc 100% kiến trúc Modeless Dialog**: Mở cửa sổ bằng `form.Show(new RevitWindowWrapper(revitHwnd))` kết hợp `HDToolModelessHost.Run` / `ExternalEvent`.
  - **TUYỆT ĐỐI CẤM SỬ DỤNG `ShowDialog()`** cho các cửa sổ chức năng của HDTOOL vì `ShowDialog()` sẽ khóa cứng màn hình Revit, không cho kỹ sư thao tác trên bản vẽ.

---

## 8. QUY TẮC ẤN PHÍM `ESC` ĐỂ THOÁT LỆNH NGAY LẬP TỨC CHO MỌI CÔNG CỤ (LỆNH SẾP HỒ)

- **Bắt buộc tuyệt đối cho TẤT CẢ công cụ hiện tại VÀ MỌI CÔNG CỤ PHÁT TRIỂN MỚI SAU NÀY**:
  - Khi người dùng không dùng nữa chỉ cần **ấn phím `ESC` là thoát/đóng ngay cửa sổ công cụ lập tức** mà không cần di chuột bấm nút `Đóng` hay `X`.
  - Mọi `Form` trong HDTOOL (cả Form chính lẫn các hộp thoại con) **BẮT BUỘC kế thừa `HDToolBaseForm`** (trong `Source/HDToolExternalEvent.cs`).
  - **Kiến trúc 3 tầng đảm bảo 100% không thể bị chặn/nuốt phím ESC**:
    1. **Tầng 1 - Windows Message Filter toàn cục (`HDToolEscapeMessageFilter`)**: Đón đầu thông điệp `WM_KEYDOWN (VK_ESCAPE = 0x1B)` ở cấp Windows Message Loop trước khi bất kỳ Control con nào (TextBox, DataGridView, TreeView, ComboBox...) kịp can thiệp hay nuốt phím.
    2. **Tầng 2 - `ProcessCmdKey` & `OnKeyDown`**: Bắt `(keyData & Keys.KeyCode) == Keys.Escape`, lập tức dọn dẹp và gọi `this.Close()` / `DialogResult = DialogResult.Cancel`.
    3. **Tầng 3 - Tự động Focus (`OnShown` & `ShowModeless`)**: Tự động gọi `this.Activate()` và `this.Focus()` để Form luôn nhận Keyboard Focus sẵn sàng bắt phím ESC.
  - **TUYỆT ĐỐI CẤM VIẾT LOGIC CHẶN ĐÓNG FORM KHI ẤN ESC**: Kể cả khi ô DataGridView đang ở chế độ gõ chữ (Editing Mode) hay đang có highlight, ấn phím ESC là hủy chỉnh sửa và THOÁT/ĐÓNG FORM NGAY LẬP TỨC!

---

## 9. GIAO DIỆN WEBVIEW2 KIỂU B "LIỀN KHỐI" (CHUẨN HIỆN HÀNH TỪ VERSION 190 — SẾP HỒ CHỐT)

- Cửa sổ mới làm bằng WebView2: trang ở `Source/Web/`, dùng chung `hdtool.css` + `hdtool.js`, form kế thừa `HDToolRevitWebForm`. Mẫu chốt: `PreviewStudio/HDTool_GiaoDienWebView2.html`. Cách làm và bộ kiểm tra: `SKILL.md`, phần Cập Nhật Danh Mục. Form WinForms cũ chỉ còn là đường lui khi máy thiếu WebView2.
- Kiểu B: nền trắng liền khối, thanh trên trắng có đường dẫn HDTOOL / Nhóm / Công cụ, ngăn phụ nền xám nhạt, màu chính chàm #4F46E5, chân cửa sổ có câu trạng thái và một nút chính. Có chế độ tối.
- Icon vẫn là 3D kiểu Revit (dòng Icon bên dưới).
- Các dòng dưới là chuẩn Web Portal cũ (V144), chỉ còn áp cho form WinForms và icon.
- Mẫu cũ: `PreviewStudio/HDTool_WebPortal.html`. Không quay lại kiểu Mac Sáng 3 nút tròn hay khung Windows + header gradient.
- Thanh trên xanh đen (logo HD, đường dẫn HDTOOL / Nhóm / Công cụ, chip ESC, Sáng | Tối, nút cửa sổ phẳng), đầu trang trắng có icon + bước dạng viên thuốc, nền xám nhạt chia thẻ trắng bo 10px, màu chính chàm #4F46E5, tab gạch chân, bảng tiêu đề xám.
- Icon: **3D kiểu Revit** (`Source/HDToolIcons3D.cs`: khối isometric 3 mặt sáng / vừa / tối, ống tròn đổ bóng, viền xám đậm). Không dùng ô màu gradient "hoạt hình" hay nét phẳng.
- Ô chọn dài xếp 2 tầng (nhãn trên, ô dưới) để không cắt chữ.

## 10. MỌI BẢNG BIỂU CHỌN NHIỀU Ô KIỂU EXCEL (VERSION 147 — LỆNH SẾP HỒ, ÁP CẢ CHO BẢNG LÀM SAU NÀY)

- Mọi `DataGridView`: **Shift + bấm** chọn dải, **Ctrl + bấm** thêm / bớt dòng, **Ctrl + A** chọn tất cả; bấm ô tích nằm trong vùng đang chọn = tích / bỏ tích **cả vùng** (giữ vùng chọn); phím cách = tích / bỏ tích các dòng đang chọn; chuột phải = Tích / Bỏ tích / Đặt giá trị cột chọn sẵn cho các dòng đang chọn.
- Đã có sẵn `HDToolGridMulti` (`Source/HDToolGridMulti.cs`) tự gắn cho mọi bảng qua `HDToolTheme`. Bảng mới: KHÔNG tắt `MultiSelect`, không tự chặn chuột trái ở ô tích; làm mới bảng trong `CellValueChanged` phải dùng `HDToolGridMulti.Defer(this, ...)` thay `BeginInvoke`; đọc trạng thái tích qua `CellValueChanged` (không chỉ `CellContentClick`); gán `Row.Tag` để vùng chọn được giữ lại sau khi dựng lại bảng.

## 11. SẾP THỬ TRÊN REVIT 2025

- Sếp thử tool trong **Revit 2025** (`%APPDATA%\Autodesk\Revit\Addins\2025\HDTOOL`), DLL vẫn build theo API Revit 2024 (`Build.ps1` cần Revit 2024 cài ở `C:\Program Files\Autodesk\Revit 2024`).
- Chẩn đoán lỗi: xem `Revit.exe` đang mở và journal ở `%LOCALAPPDATA%\Autodesk\Revit\Autodesk Revit 2025\Journals` (dòng `Execute external command:...HDTool.*`), nhật ký tool ở `%LOCALAPPDATA%\HDTOOL\Logs`.
- Sau **Cập nhật Tool**, cửa sổ công cụ mở từ trước vẫn chạy mã cũ: phải đóng rồi mở lại từ Ribbon.
- Mô phỏng ngoài Revit trên .NET của 2025 cần runtimeconfig `net10.0-windows`.

## 12. TIẾT KIỆM TOKEN (LỆNH SẾP HỒ)

- Bắt đầu từ `.agents/SESSION_STATE.md` và `SKILL.md`, không đọc lại cả dự án. Tìm bằng Grep trước, chỉ đọc đúng đoạn cần; không đọc lại file đã có trong ngữ cảnh.
- Lệnh build / biên dịch / chụp: luôn lọc output (`Select-String "error|warning"`, `tail`), không in log dài.
- Ảnh chụp chỉ khi cần kiểm tra giao diện, tối đa 1–2 ảnh; ưu tiên kiểm tra bằng chữ.
- Sửa code bằng thay đổi nhỏ, không viết lại cả file. Trả lời ngắn, không nhắc lại việc đã làm. Phiên đã dài thì khuyên Sếp mở phiên mới hoặc /compact.
- Nhắc push: chỉ hỏi lúc 16h50 và chỉ ngày có thay đổi (xem mục 5); sau commit chỉ báo mã commit.

## 13. LÀM VIỆC TRÊN NHIỀU MÁY (CÔNG TY / NHÀ)

- Repo: `https://github.com/tranlamhokute2000-a11y/HDTOOL` (nhánh `main`). Máy mới: clone về rồi đọc `AGENTS.md`, `SKILL.md`, `.agents/SESSION_STATE.md` là đủ bối cảnh.
- **Đầu buổi**: `git pull` lấy bản mới nhất TRƯỚC khi sửa / build (Build.ps1 tự tăng `VERSION.txt` — hai máy build lệch nhau sẽ trùng số Version).
- **Cuối buổi**: khi Sếp bảo "push", commit + push để máy kia lấy về.
- Bộ cài `.exe` / `.zip` không có trên GitHub (`.gitignore`): máy mới chạy `Build.ps1` để tạo lại.