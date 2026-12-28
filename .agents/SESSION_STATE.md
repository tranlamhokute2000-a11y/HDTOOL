# TRẠNG THÁI LÀM VIỆC GẦN NHẤT (SESSION STATE)

- **Thời gian cập nhật**: 2026-12-26
- **Phiên bản hiện tại**: **Version 210** (`HDTOOL_Setup_Version_210.exe`, gồm cả tab HTOOL ART)
- **Bộ cài lưu trữ**: `HDTOOL_Setup_Version_209.exe` và `HDTOOL_Setup_Version_210.exe` (0 file trên Desktop)
- **Git**: Version 112–130, skill `hdtool-cad-duct` và công cụ `.agents/tools/cad-duct-replay` đã commit và đẩy lên GitHub ngày 2026-11-28 (nhánh `main`). Dữ liệu bản vẽ `cad-duct-replay/data/` (kể cả DWG gốc) cũng đã lên GitHub theo lệnh Sếp.

## 0. XONG — Thẻ "Mặt cắt" trong Căn Chỉnh Khung Nhìn (Version 207, nút riêng Version 208, độ dài theo Far Clip Version 209, 2026-12-26, ĐÃ PUSH 2026-12-28, V209–V210 chưa thử trong Revit thật)

- Yêu cầu: co dãn đường mặt cắt như lưới trục, chỉnh ký hiệu to nhỏ như Cỡ Đầu Trục, hiện vùng Far Clip Offset trên mặt bằng.
- Mẫu: `PreviewStudio/HDTool_MatCat.html`. Sếp chọn ký hiệu tròn 2 dòng (tên / số trang) + tam giác đen chỉ hướng nhìn.
- File: `Source/SectionMarkService.cs`, `SectionMarkCalc.cs`, `Source/Web/cropsection.js`; sửa `CropAlignWebForm.cs`, `cropalign.*`, `GridHeadService.cs` (mở hàm dùng chung). Cách làm: `SKILL.md`, dòng Thẻ Mặt cắt.
- V208: Sếp tìm không ra thẻ (mở nhầm Cỡ Đầu Trục) nên thêm nút Ribbon "Căn Chỉnh Mặt Cắt" (`Source/SectionMarkCommand.cs`) cạnh Cỡ Đầu Trục, có trong Menu, icon `section`.
- V209: Sếp đã chạy trong Revit 2024 (SS-7 đến SS-11 đều xong), chê đường cắt chạy hết mặt bằng. Mặc định giờ dài bằng vùng Far Clip, kéo dài thêm riêng từng mặt cắt; lựa chọn "Khung Crop" giữ cách cũ. Ký hiệu đã vẽ bằng V207 / V208: bấm Căn mặt cắt lại (Cập nhật lại giữ nguyên cách cũ).
- V210: Sếp bỏ số trong vòng, chỉ ghi đúng tên view (SS-9) ở nửa dưới; kiểu chữ lấy từ family đầu mặt cắt của dự án (đọc bằng EditFamily, chưa thử trong Revit thật; font đọc được ghi ở `WebView2.log`).
- Khi thử trong Revit cần xem trước: ẩn được ký hiệu gốc không, tam giác có tô đen không, nét nhô có hiện ngoài khung Crop không, nét cắt có nằm đúng chỗ ký hiệu gốc không. Lỗi thì xem `%LOCALAPPDATA%\HDTOOL\Logs` file `SectionMark.log`.

## 0. XONG — Xuất CAD: phụ kiện đổi màu theo cả hệ thống (Version 206, 2026-12-25, ĐÃ PUSH 2026-12-25, chưa xuất lại từ Revit thật)

- Lỗi: vỏ block phụ kiện về đúng layer nhưng nét bên trong còn ở layer Revit không ghi tên hệ (`...DUCT-OTLN-1`), van VCD và ký hiệu ống đứng cũng vậy. Sửa `Source/CadLayerRemap.cs`, `CadExportMepService.cs` (`Owners`, `Classify`, `NearSystem`), thêm `cad-layer-replay/KiemTraPhuKien.cs`. Cách làm: `SKILL.md` mục Xuất CAD.
- Đã thử trên bản sao 2 file Sếp xuất (BASEMENT 1 HVAC GIÓ, NƯỚC NGƯNG): mọi nét ống + phụ kiện về đúng layer hệ. Ở bản thử này ID thuộc hệ nào là suy từ file, chưa phải Revit trả lời.
- Cần Sếp xuất lại trong Revit để xác nhận. Cùm treo / giá đỡ không nối vào hệ nào thì vẫn ở dòng "Undefined".

## 0. XONG — Cầu thang: ghi chú mũi tên, khung Chi tiết A, nét định hướng nổi (Version 205, 2026-12-25, ĐÃ PUSH 2026-12-25, chưa thử trong Revit thật)

- Sếp chốt mẫu `PreviewStudio/HDTool_CauThang.html`. Sửa: `Source/Web/stair.*`, `SourceArt/StairWebForm.cs`, mới `SourceArt/StairGuide.cs`, `KiemTraThang.cs`. Cách làm: `SKILL.md` mục 5.
- Kiểm tra ngoài Revit: 42 lượt web 1205 đúng, 0 sai; Build 0 lỗi.
- Cần thử trong Revit: mũi tên cam chạy theo chuột khi bấm 2 điểm, nét nằm đúng chỗ khi zoom / dời / đổi view, màn hình phóng 125% trở lên, cửa sổ tool nằm trên nét. Nhật ký lỗi: `%LOCALAPPDATA%\HDTOOL\Logs\WebView2.log`, dòng "Thang, ...".
- **Version 204 (sửa lỗi, không đổi giao diện)**: lần dựng thật 14:37 ngày 25/12 ở Revit 2024, thang dựng được nhưng lan can và mũi tên báo lỗi vì Revit đã tự thêm sẵn. Đã sửa `StairBuilder.Rail` / `Arrow`. Cần Sếp dựng lại một thang để xác nhận.

## 0. XONG — Cầu thang: vẽ 1 đường theo hướng lên, vẽ / pick line chiếu nghỉ (Version 203, 2026-12-25, ĐÃ PUSH 2026-12-25, chưa thử trong Revit thật)

- Sếp chốt mẫu `PreviewStudio/HDTool_CauThang.html`. Sửa: `Source/Web/stair.*`, `SourceArt/StairPlan.cs`, `StairWebForm.cs`, `StairBuilder.cs`, mới `SourceArt/StairPick.cs`, tooltip `App.cs`, `KiemTraThang.cs`. Cách làm: `SKILL.md` mục 5.
- Kiểm tra ngoài Revit: lượt thang48 / thang10 / thanghinh48 / thanghinh10 đúng hết, 96/96 trường hợp hình học mỗi bản .NET.
- Cần thử trong Revit: vẽ hướng lên, nắn theo tường (cả file link), Pick line trên nét CAD link, cạnh tường, tường trong file link; dựng thật; khoét sàn xiên.

## 0. XONG — Cập Nhật Tool áp cho cả tab HTOOL ART (Version 201, 2026-12-25, ĐÃ PUSH 2026-12-25, chưa thử trong Revit thật)

- Sếp báo không thấy nút Dựng Cầu Thang: Revit mở từ 22/12, Cập Nhật Tool trước đây chỉ thêm nút cho tab HDTOOL. Đã sửa `App.cs` (`EnsureArtDynamic`, `EnsureArtButton`), `UpdateToolWebForm.cs`, `HDToolHotSlotCommand.cs` (12 ô nút trống), chữ trong Menu và tooltip.
- Kiểm tra ngoài Revit: Ribbon giả 3 ca (chưa có tab, thiếu nút cầu thang, đủ nút), chạy lại không thêm trùng.
- Cần thử: bấm Cập Nhật Tool trong Revit đang mở, xem nút Dựng Cầu Thang Bộ có hiện ở HTOOL ART.

## 0. XONG — Kho ảnh theo dự án cho Ảnh Đã Chụp (Version 200, 2026-12-25, ĐÃ PUSH 2026-12-25, chưa thử trong Revit thật)

- Mẫu Sếp chốt: `PreviewStudio/HDTool_KhoAnh.html`. Code: `Source/ViewShotLib.cs` (mới), `ViewShotService.cs`, `ViewShotBar.cs`, `ViewShotWebForm.cs`, `ViewShotForm.cs`, `Source/Web/viewshot.*`. Cách làm: `SKILL.md` mục 4đ.
- Kiểm tra ngoài Revit: 42 lượt web 1135 đúng, 0 sai; viewshot-replay 0 sai; đưa file vào Thùng rác thật chạy đúng.
- Cần thử trong Revit 2025: chụp, tắt mở lại Revit xem còn ảnh, render lại ảnh cũ, file Workshared (mã `CreationGUID`, tên Central).

## 0. VỪA LÀM — Công cụ mới Dựng Cầu Thang Bộ (2026-12-24, Version 199, CHỜ SẾP THỬ TRONG REVIT 2025, ĐÃ PUSH 2026-12-24)

- Sếp đã chốt `PreviewStudio/HDTool_CauThang.html`. File mới: `SourceArt/StairCommand.cs`, `StairWebForm.cs`, `StairPlan.cs`, `StairBuilder.cs`, `Source/Web/stair.html`, `stair.js`, `webview-replay/KiemTraThang.cs`. Sửa: `App.cs`, `HDToolMenuLauncher.cs`, `HDToolIcons3D.cs`, `HDToolTheme.cs`, `icons.js`, `ChayLaiWeb.ps1`, `KiemTraWeb.cs`. Chi tiết ở `SKILL.md`.
- Kiểm tra ngoài Revit: 40 lượt web 1097 đúng 0 SAI (4 lượt mới của cầu thang, gồm 96 trường hợp hình học ở mỗi bản .NET); gridhead 25, opening 14, viewshot 26 đúng, 0 sai. `Build.ps1` 0 lỗi. Khi Revit đang tính nặng (CPU 100%), bộ web báo "het gio" giả: đợi máy rảnh rồi chạy lại.
- CHƯA THỬ TRONG REVIT: bấm 3 điểm, dựng vế và chiếu nghỉ thật, nhân bản loại thang, lan can (chọn đúng cạnh trong), khoét sàn, mũi tên, thay thang cũ, chọn thang vừa dựng. Lỗi thì xem `%LOCALAPPDATA%\HDTOOL\Logs`.
- Ngưỡng cảnh báo bậc 180 / 250 / 18 là số tự đặt, chưa đối chiếu tiêu chuẩn.

## 0. VỪA LÀM — 5 cửa sổ cuối sang WebView2 (2026-12-24, Version 198, CHỜ SẾP THỬ TRONG REVIT 2025, ĐÃ PUSH 2026-12-24)

- Sếp cho tự làm hết, không chốt từng Preview. Đã chuyển: Tổng Hợp Family 3D (`FamilyWebForm`), Cỡ Đầu Trục (`GridHeadWebForm`), Mở Lỗ Tường / Dầm (`OpeningWebForm`), Ảnh Đã Chụp (`ViewShotWebForm`), Dựng Cửa Kính Mullion (`SourceArt/GlassWallWebForm.cs`, phần Revit tách ra `GlassWallBuilder.cs`). Trang ở `Source/Web/`, khung chung `Source/HDToolRevitWebForm.cs`. Form cũ là đường lui. Hộp nhỏ chụp ảnh và khung cam giữ WinForms vì nằm đè lên bản vẽ.
- Kiểm tra ngoài Revit: 36 lượt web 1021 đúng 0 SAI; gridhead, opening, viewshot 0 sai; cad-layer đạt. Sau lượt web có sửa `CadDrainWebForm.cs:71` (`IntegerValue` sang `Value`), chỉ biên dịch lại, build 0 lỗi. Không chạy `ChayLaiWeb.ps1` cùng lúc với bộ khác: máy quá tải thì báo SAI giả.
- `KiemTra.ps1` vẫn báo KHÔNG ĐẠT vì đếm cả cảnh báo biên dịch và 5 đường dẫn cứng có sẵn trong `App.cs`, `ToolHotReloadManager.cs`.
- CHƯA THỬ TRONG REVIT: đặt family, đổi Category, áp cỡ đầu trục, quét ống và cắt lỗ (cả file link), chụp và render, dựng vách kính, chọn trên bản vẽ (cửa sổ ẩn rồi hiện lại).
- Tài liệu V198 đã cập nhật: `SKILL.md` (2 bản), `HUONG_DAN_SU_DUNG.md`, `AGENTS.md` mục 9 (chuẩn giao diện đổi sang WebView2 kiểu B).
- Chưa chạy lại `cad-duct-replay`, `cad-grid-replay`, `cad-gas-replay`, `cad-water-replay`.

## 0. VỪA LÀM — Nhóm Dựng Từ CAD sang WebView2 (2026-12-24, Version 197, Sếp báo ổn, ĐÃ PUSH 2026-12-24)

- Sếp chốt `PreviewStudio/HDTool_TuCAD.html`. File mới: `Source/CadWebForm.cs`, `CadDuctWebForm.cs`, `CadGasWebForm.cs`, `CadWaterWebForm.cs`, `CadDrainWebForm.cs`, `CadGridWebForm.cs`, `CadGridBuilder.cs`, `Source/Web/cad.html`, `cad.js`. Sửa 5 `CadTo*Command.cs`, `HDToolMenuLauncher.cs`, `CadToGridForm.cs`, `CadToDuctForm.cs`, `CadToDuctService.cs`. Form cũ là đường lui. Chi tiết: SKILL.md, Panel 2 mục 0.
- Kiểm tra ngoài Revit: 10 lượt mới 323 đúng 0 SAI (nhận diện thật trên bản vẽ mẫu, riêng ống gió dùng 6 đoạn giả); 16 lượt cũ 447 đúng 0 SAI; cad-layer, gridhead, opening, viewshot 0 sai.
- CHƯA THỬ TRONG REVIT: đọc CAD Link thật từ cửa sổ mới, Quét vùng, Chọn tuyến, Chọn trên bản vẽ (cửa sổ ẩn rồi hiện lại), Revit phóng theo, nạp family, dựng thật cả 5 công cụ.
- Chưa chạy lại `cad-duct-replay`, `cad-grid-replay`, `cad-gas-replay`, `cad-water-replay`: phần nhận diện và dựng không đổi. `cad-duct-replay/ChayLai.ps1` và `KiemTra.ps1` còn thiếu `SourceArt\*.cs` khi biên dịch.
- Tiếp theo khi Sếp báo ổn: các cửa sổ còn lại (Tổng Hợp Family 3D, Cỡ Đầu Trục, Mở Lỗ, Chụp Ảnh View, Cửa Kính...), mỗi cái làm Preview trước.

## 0. VỪA LÀM — Nhóm khối lượng sang WebView2 (2026-12-24, Version 196, Sếp báo ổn, ĐÃ PUSH 2026-12-24)

- Thống Kê Ống Nước + Khối Lượng Ống Gió: `Source/QuantityWebForm.cs`, `Source/QuantityData.cs`, `Source/Web/quantity.*` (chi tiết ở SKILL.md). Ribbon và Menu mở cửa sổ mới, form cũ là đường lui.
- Lỗi cũ đã sửa kèm: ghi đè giá trị đối tượng đầu nhóm cho cả nhóm; số không đổi đơn vị; ống gió xuất / đặt Sheet bỏ qua bộ lọc; tắt sáng xóa mất màu nét riêng của đối tượng (cả ở View khác); Sheet có 2 khung nhìn thấy cùng ống thì đếm đôi; Từng đoạn cộng thiếu mét ở dòng tổng; Schedule cho ống tạo nhầm loại Pipe Fitting; Schedule vùng sau làm sai Schedule vùng trước; bảng nhiều dòng soi từ Sheet bấm dòng đầu / cuối ra cả bảng; Sheet có nhiều bảng chỉ soi được bảng đặt sau; cập nhật bảng làm bảng nhảy về góc.
- Đã kiểm tra ngoài Revit: `webview-replay` 16 lượt 447 đúng 0 SAI; `cad-layer-replay` 42 đúng; gridhead, opening, viewshot 0 sai. **Chưa chạy trong Revit**: phần đọc, ghi, làm sáng, đặt Sheet, Schedule, Soi từ Sheet, SelectionChanged.
- Tiếp theo khi Sếp báo ổn: Preview nhóm cửa sổ CAD (CadToDuct, CadToGas, CadToWater, CadToDrain, CadToGrid).

## 0. VỪA LÀM — Cập Nhật Tool sang WebView2 (2026-12-24, Version 195, Sếp báo ổn, ĐÃ PUSH 2026-12-24)

- Sếp chốt `PreviewStudio/HDTool_CapNhatTool.html`. File mới: `Source/UpdateToolWebForm.cs`, `Source/Web/updatetool.html`, `updatetool.js`. Sửa `ToolHotReloadManager.cs` (`CopyDll`), `Build.ps1` (ghi số Version vào DLL). Chi tiết: SKILL.md, mục Hệ Thống & Menu.
- Kiểm tra ngoài Revit đúng hết: `webview-replay` (14 lượt, có nạp nóng thật), `cad-layer-replay`, `gridhead-replay`, `opening-replay`, `viewshot-replay`.
- CHƯA THỬ TRONG REVIT: nạp bản mới rồi tự mở lại cửa sổ, danh sách cửa sổ bản cũ.
- Sau nhóm khối lượng: các cửa sổ CAD. Mỗi nhóm làm Preview trước.

## 0. VỪA LÀM — Nhóm xuất file sang WebView2 (2026-12-24, Version 194, Sếp báo ổn, ĐÃ PUSH 2026-12-24)

- Sếp chốt `PreviewStudio/HDTool_XuatFile.html` và `HDTool_XuatFile_2.html`. File mới: `Source/CadLayerWebForm.cs`, `CadLayerRemap.cs`, `Source/Web/layers.html`, `layers.js`. Ngăn Xuất PDF / CAD nằm trong `SheetListWebForm.cs` + `sheetlist.*`. Sửa `CadExportMepService.cs`, `CadLayerMappingModels.cs`, `SheetExportCadPdfService.cs`. Chi tiết: SKILL.md, mục Xuất CAD Quy Đổi Layer.
- Kiểm tra ngoài Revit đúng hết: `webview-replay` (12 lượt), `cad-layer-replay` (đổi layer trên DWG mẫu 2010 và 2018), `gridhead-replay`, `opening-replay`, `viewshot-replay`.
- CHƯA THỬ TRONG REVIT: dò hệ thống từ cửa sổ mới, xuất DWG rồi đổi layer trên bản vẽ có nhiều hệ thống (chưa biết chắc tên layer Revit sinh ra khi nối tên hệ thống; hệ thống không nhận ra xem `%LOCALAPPDATA%\HDTOOL\Logs\WebView2.log`), xuất PDF / CAD từ ngăn mới, gộp 1 file CAD.

## 0. VỪA LÀM — Căn Chỉnh Khung Nhìn sang WebView2 (2026-12-24, Version 193, Sếp báo ổn, ĐÃ PUSH 2026-12-24)

- Sếp chốt `PreviewStudio/HDTool_CanChinh.html`: gộp 4 cửa sổ thành một. File mới `Source/CropAlignWebForm.cs`, `Source/Web/cropalign.html`, `cropalign.js`; 5 lệnh Ribbon và Menu gọi `CropAlignWebForm.Open`. 4 form cũ giữ làm đường lui. Chi tiết: SKILL.md, mục Căn Chỉnh Grids.
- Kiểm tra ngoài Revit đúng hết (`webview-replay`, thêm `KiemTraCanChinh.cs`, nay chia 2 đợt 5 lượt).
- CHƯA THỬ TRONG REVIT (toàn bộ phần đọc / ghi Revit trong `CropAlignWebForm`): đọc danh sách trên trang in, ôm khít, căn trục, căn level, chọn trên bản vẽ (cửa sổ ẩn rồi hiện lại), hủy chọn bằng ESC, tự đọc lại khi đổi khung nhìn.

## 0. VỪA LÀM — Xuất Danh Mục Bản Vẽ sang WebView2 (2026-12-24, Version 192, Sếp báo ổn, ĐÃ PUSH 2026-12-24)

- Sếp chốt `PreviewStudio/HDTool_XuatDanhMuc.html`. File mới: `Source/SheetListWebForm.cs`, `SheetListDraft.cs`, `Source/Web/sheetlist.html`, `sheetlist.js`. `ExportSheetListForm` giữ làm đường lui. Chi tiết: SKILL.md, mục Xuất Danh Mục Bản Vẽ.
- Kiểm tra ngoài Revit đúng hết (`webview-replay`, thêm `KiemTraDanhMuc.cs` với Revit giả, `LapMo.ps1` mở lặp 56 lần).
- CHƯA THỬ TRONG REVIT: Lưu thật (đổi chéo số hiệu, bản vẽ người khác giữ), Xuất Excel / PDF / CAD, gộp 1 file CAD, Nhập tên từ Excel mở từ cửa sổ này, kéo thả bằng chuột trong WebView2.
- Hộp lỗi "HDTOOL - Chụp Ảnh ... RevitAPIUI.dll" Sếp gặp là do bộ kiểm tra. Đã sửa: bộ kiểm tra có cửa sổ chạy trên màn hình ẩn (`.agents/tools/ChayAn.ps1`), lỗi ghi ra file. `cad-grid-replay` cũng đã đổi nhưng chưa chạy lại; `cad-water-replay`, `cad-duct-replay`, `ui-snap` gọi exe trực tiếp nên vẫn mở cửa sổ trên màn hình thật.
- Tiếp theo: Sếp thử ổn thì chuyển cửa sổ kế tiếp, mỗi cửa sổ làm Preview trước.

## 0. VỪA LÀM — Menu HDTOOL sang WebView2 (2026-12-24, Version 191, ĐÃ PUSH 2026-12-24)

- Sếp báo Cập Nhật Danh Mục (V190) ổn, bảo chuyển Menu. File mới: `Source/HDToolMenuWebForm.cs`, `HDToolMenuLauncher.cs` (danh sách + lệnh mở tách khỏi `HDToolMainForm`, hai Menu dùng chung), `Source/Web/menu.html`, `menu.js`, `icons.js`. `HDToolMainForm` giữ làm đường lui.
- Kiểm tra ngoài Revit đúng hết (`webview-replay`, thêm `KiemTraMenu.cs`): tìm, phím 1–9, Enter, Ctrl+F, ESC, Sáng / Tối, 760 đến 1180 px.
- Sếp báo ổn ngày 2026-12-24 (không nói rõ đã mở những công cụ nào). Mục cần để ý: bấm từng công cụ trong 20 công cụ có mở đúng cửa sổ không, nhất là Thống Kê Ống Nước, Khối Lượng Ống Gió, Chụp Ảnh Khung Nhìn, Cập Nhật Danh Mục.
- Tiếp theo: Sếp thử ổn thì chuyển lần lượt các cửa sổ còn lại; sửa mục 9 của AGENTS.md theo kiểu B.

## 0. VỪA LÀM — Giao diện WebView2: khung chung + thí điểm Cập Nhật Danh Mục (2026-12-24, Version 190, ĐÃ PUSH 2026-12-24)

- Sếp chốt **kiểu B "Liền khối"** (Preview `HDTool_GiaoDienWebView2.html`). File mới: `Source/HDToolWeb.cs`, `HDToolWebForm.cs`, `SheetSyncWebForm.cs`, `Source/Web/` (hdtool.css, hdtool.js, sheetsync.html, sheetsync.js). Cách dùng khung: SKILL.md, mục Cập Nhật Danh Mục Từ Excel.
- Kiểm tra ngoài Revit (`.agents/tools/webview-replay`) đúng hết trên net48 + DLL 2024 và net10 + DLL 2025, thiếu Runtime và thiếu DLL đều mở được giao diện cũ.
- Sếp báo ổn ngày 2026-12-24 (không nói rõ đã thử mục nào). Các mục em chưa tự kiểm được: ghi thật vào Sheet, ESC và gõ phím khi Revit đang mở, kéo / đổi cỡ / phóng to cửa sổ, màn hình 125 đến 150%, mở từ Xuất Danh Mục. Lỗi xem `%LOCALAPPDATA%\HDTOOL\Logs\WebView2.log`.
- Việc phụ phát hiện: `KiemTra.ps1` và `cad-duct-replay/ChayLai.ps1` chưa biên dịch `SourceArt` nên báo lỗi GlassWallForm từ V184.

## 0. VỪA LÀM — Công cụ mới: Chụp Ảnh Khung Nhìn + Render (2026-12-24, Version 189, ĐÃ PUSH 2026-12-24)

- Mẫu V189 đã thay bằng `HDTool_KhoAnh.html`. File mới: `Source/ViewRayTracer.cs`, `ViewShotService.cs`, `ViewShotBar.cs`, `ViewShotForm.cs`, `ViewShotCommand.cs`; nút ở Panel Trình Bày Bản Vẽ, thẻ Menu, icon `viewshot`.
- Build 0 lỗi; kiểm tra ngoài Revit (`.agents/tools/viewshot-replay`) đúng hết.
- CHƯA THỬ TRONG REVIT: ảnh chụp có khớp khung cam không, quét vùng, view có template, khung cam trên nhiều màn hình / DPI, góc render khớp ảnh chụp (song song và phối cảnh), màu theo filter / hệ thống, hộp cắt, file link, thời gian lấy mô hình lớn. Lỗi xem `%LOCALAPPDATA%\HDTOOL\Logs\ViewShot.log`.

## 0. VỪA LÀM — Công cụ mới: Cỡ Đầu Trục Theo View (2026-12-23, Version 188, đã commit)

- Sếp chốt Preview `HDTool_CoDauTruc.html`. File mới: `Source/GridHeadService.cs`, `GridHeadCanvas.cs`, `GridHeadForm.cs`, `GridHeadCommand.cs`; nút ở Panel Trình Bày Bản Vẽ, thẻ Menu, icon `gridhead`.
- Build 0 lỗi; kiểm tra ngoài Revit (`.agents/tools/gridhead-replay`) đúng hết.
- CHƯA THỬ TRONG REVIT: tạo family vòng tròn, vị trí vòng so với đầu trục, chữ giữa vòng, view có Crop, Trả Về Gốc. Lỗi xem `%LOCALAPPDATA%\HDTOOL\Logs\GridHead.log`.
- Mở Lỗ Tường / Dầm (V186) vẫn chờ Sếp thử trong Revit.

## 0. VỪA LÀM — Công cụ mới: Mở Lỗ Tường / Dầm (2026-12-22, Version 186-187, đã commit)

- Sếp chốt Preview `HDTool_MoLoXuyen.html`. File mới: `Source/MepOpeningService.cs`, `MepOpeningBuilder.cs`, `MepOpeningForm.cs`, `MepOpeningCommand.cs`; nút ở Panel Cơ Điện, thẻ Menu, icon `mepopening`.
- Build 0 lỗi; kiểm tra ngoài Revit (`.agents/tools/opening-replay`) đúng 14/14.
- V187: khung xem trước vẽ lại giống vật thật (`Source/MepOpeningCanvas.cs`).
- CHƯA THỬ TRONG REVIT: tự tạo family có tham số, cắt tường / dầm, vị trí trong link bị xoay, cắt thật vào file link + nạp lại (thử trên bản sao trước). Lỗi xem `%LOCALAPPDATA%\HDTOOL\Logs\MepOpening_build.log`.

## 000000000000000000000000000000000000000000. VỪA LÀM — Cửa kính: thêm / bớt / dời đố bằng chuột (2026-12-21, Version 185, đã commit)

- Kéo đố để dời; bấm phải vào đố: xóa / thêm; bấm phải vào ô: thêm đố tại chuột, chia đôi, xóa đố quanh ô. Cửa tự dời chỉ số (RemapDoors).
- Build Version 185: 0 lỗi. Chưa thử trong Revit.

## 00000000000000000000000000000000000000000. VỪA LÀM — Gộp HTOOL ART lại vào HDTOOL.dll, 2 tab (2026-12-21, Version 184, CHƯA COMMIT)

- Sếp: bấm Cập Nhật Tool không lên bản HTOOL ART → muốn 1 add-in nhưng 2 phần (kiểu Dsons). Đã gộp: tab HDTOOL + tab HTOOL ART cùng HDTOOL.dll, 1 bộ cài, Hot Reload chạy cả cửa kính. Mã HTOOL ART vẫn để ở `SourceArt/`.
- Đã xóa `SourceArt/ArtApp.cs`, `HTOOLART.addin`; Build.ps1 + bộ cài tự gỡ bản HTOOLART riêng cũ.
- Build Version 184: 0 lỗi. Chưa commit.

## 0000000000000000000000000000000000000000. VỪA LÀM — Cửa kính: chọn cửa có sẵn + bấm dim để nhập (2026-12-21, Version 183, CHƯA COMMIT)

- Sếp: dự án đã có cửa (Dbl Glass, Door_-_..., Spider Panel) mà danh sách trống → giờ lấy mọi family Curtain Panel thuộc Doors / Curtain Panels / Windows.
- Dim trên mặt đứng bấm vào nhập số được (tổng dài, tổng cao mới thêm, từng ô, từng hàng; ô kế bên bù giữ tổng).
- Build Version 183: 0 lỗi. Chưa thử trong Revit.

## 000000000000000000000000000000000000000. VỪA LÀM — HTOOL ART thành add-in riêng (2026-12-21, Version 182, CHƯA COMMIT)

- Sếp chốt: "Add-in riêng HTOOL ART" (DLL + bộ cài riêng).
- `SourceArt/` chứa `ArtApp.cs`, `GlassWallCommand.cs`, `GlassWallForm.cs` (chuyển bằng `git mv`). `HTOOLART.dll` gồm `SourceArt` cộng 6 file giao diện dùng chung của `Source`.
- Có thêm `HTOOLART.addin`. `Installer/Setup.cs` có lớp `Prod`, biên dịch với `/define:HTOOLART` thì ra bộ cài HTOOL ART.
- `Build.ps1` có bước 4b: build DLL và bộ cài `HTOOLART_Setup_Version_{N}.exe`, cài vào Addins 2024 / 2025 / 2027. Chế độ chỉ giữ 2 bản gần nhất áp dụng cho cả bộ cài HTOOL ART.
- HDTOOL đã bỏ nút, thẻ Menu và `_actions["glasswall"]`.
- Build Version 182: 0 lỗi. Chưa thử trong Revit, chưa commit.

## 00000000000000000000000000000000000000. VỪA LÀM — Tab Ribbon riêng HTOOL ART (2026-12-21, Version 181)

- Sếp: tạo ribbon mới tên "HTOOL ART", nút tên "Dựng Cửa Kính Mullion". Nút vách kính đã chuyển từ Panel Xây Dựng (tab HDTOOL) sang tab HTOOL ART, Panel "Cửa & Vách Kính". Menu HDTOOL có nhóm HTOOL ART; tiêu đề form đổi thành "Dựng Cửa Kính Mullion".
- Build Version 181: 0 lỗi. Tab mới chỉ hiện sau khi mở lại Revit.

## 0000000000000000000000000000000000000. VỪA LÀM — Vách kính: cửa 2 cánh (2026-12-21, Version 180, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp: thêm trường hợp cửa 2 cánh. Cửa có thể nằm trong 1 ô hoặc gộp 2 ô; thiếu family thì tự nạp. Preview Studio đã được Sếp chốt.
- Đã làm:
  - Ô chọn "Bấm trái vào ô để đặt" (1 cánh / 2 cánh trong 1 ô / 2 cánh gộp 2 ô), 2 ô chọn loại cửa mặc định (1 cánh, 2 cánh).
  - Lưu thông tin gộp ô (`_span`), hàm `OwnerOf` / `TargetOf`. Bấm phải: gộp, tách, đổi loại.
  - Khi dựng: `RemoveSegment` bỏ đố và đoạn lưới giữa 2 ô; khớp Panel với cửa theo tâm vùng cửa.
  - `LoadDoorFamilies` tự tìm .rfa trong thư viện Revit, không thấy thì mở hộp chọn file.
  - Build Version 180: 0 lỗi.
- Chưa làm:
  - Chưa thử trong Revit (`RemoveSegment`, nạp family).
  - Thư viện RVT 2025 trên máy không có cửa Curtain Wall.
  - Chưa commit.

## 000000000000000000000000000000000000. VỪA LÀM — Công cụ mới: Dựng Vách Kính & Cửa Đi (2026-12-21, Version 178, CHỜ SẾP THỬ TRONG REVIT 2025)

- **Sếp yêu cầu**: nút dựng cửa đi bằng kính; nhập dài, cao, khoảng chia đố; rê chuột trên bảng xem trước để chọn ô đặt cửa. Ảnh mẫu là mặt đứng CAD: đố đứng đều, 1 đố ngang, kính hatch chéo, 1 ô cửa.
- **Sếp chốt**:
  - Đặt bằng cả 2 cách (Pick 2 điểm / chọn tường, khoét vào tường).
  - Dựng bằng Curtain Wall.
  - Chia đố 3 kiểu (khoảng cách / số ô / danh sách).
  - Loại cửa chọn riêng từng ô (bấm phải).
  - Giữ đố chân.
  - Preview Studio `PreviewStudio/HDTool_VachKinhCuaDi.html` đã được Sếp chốt.
- **File mới**: `Source/GlassWallCommand.cs`, `Source/GlassWallForm.cs` (gồm `GlassWallLayout`, `GlassWallCanvas`).
- **File sửa**:
  - `App.cs`: nút `cmdHDToolGlassWall` ở Panel Xây Dựng, hằng `GlassWallTooltip`.
  - `HDToolMainForm.cs`: thẻ và action `glasswall`.
  - `HDToolExternalEvent.cs`: thanh đường dẫn nhận "VÁCH KÍNH" thuộc Xây Dựng.
  - `HDToolIcons3D.cs`: icon `glasswall`.
  - `HDToolTheme.cs`: màu cho `glasswall`.
- Build Version 178: 0 lỗi.
- **Chưa làm**:
  - Chưa thử trong Revit: cờ U/V của gridline, `AddMullions`, đổi Panel sang cửa, khoét vào tường qua API.
  - Chưa commit.
## 00000000000000000000000000000000000. VỪA LÀM — Ribbon theo đầu mục (2026-12-18, Version 177, SẾP ĐÃ CHỐT, CHỜ MỞ LẠI REVIT THỬ)

- Sếp: sắp xếp nút theo Xây Dựng / Cơ Điện / Trình Bày Bản Vẽ. Đã làm Preview Studio `PreviewStudio/HDTool_SapXepRibbon.html` (kéo thả, đổi tên Panel, CHỐT & XUẤT CẤU HÌNH -> `hdtool_ribbon_layout.json`).
- Đề xuất: Xây Dựng (Lưới Trục Từ CAD, Tổng Hợp Family 3D) | Cơ Điện (Ống Gió, Gas, Cấp Nước, Thoát Nước từ CAD ¦ Thống Kê Ống Nước, KL Ống Gió) | Trình Bày Bản Vẽ (Căn Chỉnh Grids/Level, Crop View ¦ Xuất / Cập Nhật Danh Mục ¦ Xuất CAD) | Hệ Thống (Menu, Cập Nhật Tool).
- Đã áp: `App.cs` dựng 4 Panel + `AddSeparator`, helper `AddBtn`, `IsNewLayout` chặn bơm nút kiểu cũ; Menu HDTOOL 4 nhóm cùng tên; đường dẫn thanh trên form theo đầu mục; `PostRibbonCommand` thử Panel mới rồi Panel cũ. Build Version 177 OK. Ribbon mới chỉ hiện sau khi mở lại Revit. Chưa commit.
## 00000000000000000000000000000000000. VỪA LÀM — Lưới trục: chỉ nhận chữ TRONG VÒNG TRÒN + nét dài, tự bật Symbols (2026-12-18, Version 176, CHỜ SẾP THỬ)

- Sếp: tool nhận nhầm ô chữ nhật "5M2" (tag diện tích) ở đầu nét đứt thành trục. Sếp chốt: trục = chữ nằm trong vòng tròn + nét line kéo dài.
- `CadGridService`: bỏ bubble đa giác 4–7 đỉnh (vuông / chữ nhật / lục giác), chỉ giữ đa giác 8–64 đỉnh xấp xỉ tròn (≥ 0.9); bỏ hẳn "chữ trần" (`AttachBare`); trục phải dài ≥ 12R (trước 6R).
- `CadToGridForm.EnableGridSymbols`: trước khi dựng, bật Symbol đầu trục (nếu None) + Plan View Symbols End 1 / End 2 của Grid Type dùng.
- Thử ngoài Revit: mẫu 2 thêm bẫy ô "5M2" -> không nhận; B vuông + X/Y chữ trần -> bỏ (ghi "nét dài trên layer lưới không có tên"); mẫu 1 giữ nguyên 20 + 5 trục. Build Version 176 OK. Chưa thử trong Revit, chưa commit.
## 00000000000000000000000000000000000. VỪA LÀM — Lưới trục từ CAD: chạy được MỌI bản vẽ (2026-12-18, Version 175, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp: "Ảnh chỉ là mẫu, phải làm được cho tất cả bản vẽ". Viết lại `CadGridService.cs`: LISP thêm ARC, POLYLINE nặng, bulge LWPOLYLINE; xref (chép DWG cùng thư mục + con 1 cấp vào thư mục chạy, `RunLispExtraction(..., extraFiles)`); layer "0" trong block lấy layer block; bubble cung ghép / polyline bulge / vuông / lục giác; mọi ngưỡng theo R (mm hay mét đều chạy); nét hở / xuyên bubble; trục Revit chỉ vẽ 2 đầu (+ đầu không bubble: `ExtendStub`); bubble gấp khúc (`AttachElbow`); trục cong (`Grid.Create` Arc) + hướng tâm; chữ trần; dấu mặt cắt bỏ; hệ đơn lẻ bỏ + ghi chú; không có DWG gốc -> đọc hình CAD trong Revit, tên tự đặt.
- Form: dựng Grid cong, vẽ cung trên khung xem trước, cột "Cách trục trước (mm / độ)", trùng tên kiểm tra cả cung.
- Thử ngoài Revit: mẫu 1 (mm) giữ nguyên kết quả cũ (A1 khung tên nay bị bỏ); mẫu 2 (`TaoMau2.ps1`, mét) 4 hệ đúng hết: Revit 2 đầu / 1 đầu bubble, bulge / vuông / 2 cung, nét hở, gấp khúc, cong R10/16/22 + 5 hướng tâm 30°, xref P1–PB, chữ trần X1–Y2; `-KhongChu` tự đặt tên đúng. 10 DWG thật trong repo (kể cả THÔNG GIÓ 1, 33k nét, 98 ms): 0 hệ lưới (tag 1B / IAQ / S5 chạm ống bị bỏ). Chụp form từng hệ: chữ không cắt.
- Chưa: thử trong Revit (Grid cong, bubble End0/End1, đọc hình khi mất DWG); bản vẽ thật có lưới trục của Sếp; Preview Studio chưa thêm nút. CHƯA COMMIT.

## 0000000000000000000000000000000000. VỪA LÀM — Công cụ mới: Dựng Lưới Trục Từ CAD (2026-12-18, Version 174, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp (ảnh mặt bằng CAD có bubble trục 4 phía, DIM, trục xiên bên phải): quét CAD tự nhận hệ lưới trục, dựng Grid Revit 1 lần bấm.
- File mới: `CadGridService.cs` (LISP đọc DWG gồm block / attribute / DIM, trải phẳng block, nhận bubble + nét trục, nối nét cắt đoạn, hệ lưới, phương, DIM, cần xác nhận), `CadToGridForm.cs` (+ `CadGridCanvas`), `CadToGridCommand.cs`. `CadGasService.RunLispExtraction` tách từ `RunGasExtraction` để dùng chung. Nút Ribbon Panel 1 + hot-reload `EnsureCadToGridButtonDynamic`, Menu `cad2grid`, icon 3D `cad2grid`.
- Thử ngoài Revit (`.agents/tools/cad-grid-replay`): DWG tổng hợp `TaoMauLuoi.lsp` -> Hệ 1: 20 trục (Đứng 13, Ngang 5, Xiên 101.3° 2), trục 3 cắt 2 đoạn nối đúng, bubble block attribute nhận đúng, DIM ghi sai 4-5 báo cần xác nhận, trục 8 / 8' báo 2 đầu khác tên, tag cửa D1 / 2 bỏ, Hệ 2 (mặt bằng thứ 2) 5 trục, Hệ 3 khung tên A1 = trục đơn lẻ cần xác nhận. 9 DWG mẫu trong repo không có lưới trục (vòng S2–S6 ở gas 02 là ký hiệu thiết bị, bị bỏ đúng). Chụp form 1280 / 1100 px: chữ không bị cắt.
- Chưa: thử trong Revit (Grid.Create, bubble End0/End1 ở các mặt bằng, zoom dòng); bản vẽ thật của Sếp; Preview Studio chưa thêm nút mới. CHƯA COMMIT.

## 000000000000000000000000000000000. Ống gió từ CAD: mọi Y gió = ống thẳng + côn + chân rẽ (2026-12-08, Version 172, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp (ảnh Y cong 650 -> 400 + nhánh 400 trái bị bỏ trống trong Revit): mọi Y chuyển về ống thẳng - côn - chân rẽ, ghi nhớ áp mọi trường hợp.
- Nguyên nhân (nhật ký dựng Revit 16:44): thân Y bị đọc thành 2 ống giả 800x250 dài 400 + 450x250 dài 203, chân rẽ lỗi "opposite direction". Sửa `CadToDuctService.cs`: `RemoveJunctionGapFakes` / `IsJunctionGapFake` (trước `BuildGeometricTopology`), `ExtendMainDuctsForTaps` cho kéo ống chính qua chân rẽ khi nhánh nằm ngoài đầu ống phía côn. `MoPhong.cs`: gọi `RemoveJunctionGapFakes`, biến `HDT_DWG=1` (đọc thẳng DWG), `HDT_NOY=1` (tắt luật thân Y), `HDT_DAU=x,y,r` (in đầu ống sau căn đầu ống dựng Revit). Dữ liệu ongio01: thay nhật ký quét bằng bản Revit 16:43.
- Thử: tes / tes2 / tang1 KHỚP CHUẨN; ongio01 bỏ đúng 2 ống giả, Y = 650 thẳng tới 9019 qua chân rẽ 400 (8659), côn 9019 -> 9219, ống 400.
- V173: cặp côn kẹp quạt (8490; 7000) — Revit gộp ống 650 + côn dưới thành 1 hình 6 đỉnh -> `SplitDuctTaperPolygons` tách lại, thân quạt ra lại; `IsJunctionGapFake` không tính nét ngang vắt qua đoạn (trước đó bỏ nhầm ống 650 dài 547 ở chế độ DWG). `MoPhong.cs` gọi `SplitDuctTaperPolygons` (TACH-ONG-CON). Thử: 3 bản mẫu KHỚP CHUẨN, ongio01 57 ống 36 liên kết, 4 thân thiết bị. CHƯA COMMIT.

## 00000000000000000000000000000000. Ống gió từ CAD: chỉ nhận WxH, khung tên quạt / ô cảm biến T không thành ống (2026-12-08, Version 171, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp (ảnh EAF-B1-Z2-1 / 510 L/S-150PA, ô T, 2xEAG-350x350): khung tên quạt, ô cảm biến nhiệt T bị dựng thành ống; chữ miệng gió bị hiểu là kích thước ống. Sếp chốt: kích thước ống chỉ WxH; nhìn hình trước, layer sau.
- Sửa `CadDwgExtractor.cs`: `TryParseDuctSizeNote` (chỉ WxH, bỏ 2xEAG / FAL / EAL / L/S / Pa), `ClassifyBlockExclusion` khung chữ nhật + chữ -> `AnnotationBox`. `MoPhong.cs` lọc NOTE như tool + bổ sung khung chú thích từ DWG.
- Thử: tes / tes2 / tang1 KHỚP CHUẨN; ongio01 99 -> 57 ống (bỏ 42 ống giả trong 10 KHUNG V + 2 KHUNG I + 11 CBND), 37 liên kết, 20 cần xác nhận; 11 chữ cửa gió bị bỏ. CHƯA COMMIT.

## 0000000000000000000000000000000. Ống gió từ CAD: côn / cút đúng bản vẽ (2026-12-08, Version 170, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp: "Làm tiếp côn / cút". `CadToDuctService.cs`: `LinkDrawnTransitions` (côn vẽ nối 2 ống; 2 côn quay đầu nhỏ = thân thiết bị -> đoạn ống cỡ cổ `IsEquipmentBridge`), `TryUseDrawnTransitionFaces` (đầu ống theo mặt côn vẽ), `TrySetFittingLength` (chiều dài côn Revit = bản vẽ), nhật ký `VI-TRI CÔN/CÚT` lệch bản vẽ. Form: nhãn "Thân thiết bị giữa 2 côn".
- Thử ngoài Revit: tes / tes2 / tang1 KHỚP CHUẨN; ongio01 99 ống, 42 liên kết, 7 côn vẽ dùng được, 56/99 cần xác nhận.
- Chưa: thử trong Revit (zoom, dựng van, chiều dài côn); cút không thử được ngoài Revit; còn vài côn chưa nối (xem skill hdtool-cad-duct); CHƯA COMMIT.

## 000000000000000000000000000000. Ống gió từ CAD: van gió đúng vị trí bản vẽ (2026-12-08, Version 169, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp (ảnh 650x250 / 400x400 / 400x200 / NRD): kích thước theo ghi chú + lan truyền; côn, cút, van đặt đúng như bản vẽ thiết kế.
- Phát hiện: tool không đọc chữ NRD/MFD/FD (chỉ block) và không hề dựng van; hộp MFD 481x1098 bị nhận là ống "Chưa có H". Sửa: `DamperLabelRegex` + `LocateDampersOnDucts` (hộp van bỏ khỏi ống; vạch cắt ngang ống = vị trí van), dựng van pha cuối `BuildDuctsInRevit` (ô Family Van Gió, tự chọn theo ký hiệu), form nhớ Hệ thống / Loại ống / Family van.
- Thử ngoài Revit: tes / tes2 / tang1 KHỚP CHUẨN (tang1 lưu chuẩn mới: hộp VCD thành van); ongio01 6/13 van đặt trên ống, NRD nằm đúng giữa ký hiệu. Côn / cút: chưa đổi (vẫn theo hình phụ kiện vẽ sẵn). Build 169 0 lỗi. Chưa thử đặt van trong Revit (NewFamilyInstance có host ống). Chưa commit.

## 00000000000000000000000000000. ĐÃ LÀM — Ống gió từ CAD: bấm dòng zoom Revit + CẦN XÁC NHẬN (2026-12-08, Version 168, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp (form ống gió, `mau ban ve ong gio_01.dwg`): bấm dòng chưa xác định -> view Revit tới vùng đó; chỗ không phải ống gió thì không vẽ, highlight hỏi lại.
- `CadToDuctForm`: bấm dòng / mũi tên / chọn ở 3D -> `ZoomRevitToSelectedRows` (ExternalEvent, `ZoomAndCenterRectangle`, dấu tạm `TemporaryGraphicsManager`); thanh trên bảng Dựng / Bỏ đoạn đang chọn / Cần xác nhận kế tiếp, chuột phải cùng lệnh. `CadToDuctService.AssessDuctConfidence` chấm điểm, < 50 = CẦN XÁC NHẬN (dòng hồng, không dựng, không chặn Dựng vì thiếu H).
- Thử ngoài Revit: `ChayLai.ps1` tes / tes2 / tang1 KHỚP CHUẨN; thêm `data\ongio01` (chưa lưu chuẩn) — 63/103 đoạn cần xác nhận, gồm đủ 11 đoạn thiếu H Sếp thấy (650 / 1098mm). `ChupForm` có dòng hồng mẫu, không cắt chữ. Build 168 0 lỗi. Chưa thử zoom trong Revit. Chưa commit.

## 0000000000000000000000000000. VỪA LÀM — Tự xử lý lỗi Revit lúc lưu + ống bù đo thật (2026-12-08, Version 167)

- Log 14:49 (V166): 13 Y đặt trực tiếp OK, 2 Y tại 2.34;0.14 / 2.34;0.05 lỗi ống quá ngắn (2 điểm nối cách ~90mm), ống bù đo 57–86mm; Revit hiện 2 hộp thoại lỗi lúc lưu. Sửa: DrainFailures tự Resolve + log, chặn côn khi ống ngắn, TakeSumMm đo phụ kiện thật. Build 167 0 lỗi, chưa thử trong Revit, chưa commit.

## 000000000000000000000000000. ĐÃ LÀM — VP nối trục thông hơi bằng Y + chếch 45° hướng lên (2026-12-08, Version 166)

- Thay tê 90°: ống VP ngang dừng cách trục h, chếch 45° lên + ống bù 100mm + Y 45° trên trục (J cao hơn VP ngang h). Thử ngoài Revit: TRUCVP / VPS đúng. Build 166 0 lỗi, chưa thử trong Revit, chưa commit.

## 00000000000000000000000000. ĐÃ LÀM — Ống bù Y - chếch 45° = 100mm (2026-12-08, Version 165)

- `WyeSpacerMm = 100` cho trục đứng / ống đứng thông tắc / VP nối Y; log `BU|` ghi ống bù thực tế sau khi Revit đặt phụ kiện. Build 165 0 lỗi, chưa thử trong Revit, chưa commit.

## 0000000000000000000000000. ĐÃ LÀM — Y đặt trực tiếp + trục đứng thông hơi (2026-12-08, Version 164, CHỜ SẾP THỬ TRONG REVIT 2025)

- Log V163 (Sếp dựng 14:02): mọi Tê / Y + Y trục đứng vẫn lỗi góc với family uPVC_Tee+Y_TienPhong : Standard (góc nhánh 135° / 45°) dù đặt qua luật Routing tạm. Thêm `PlaceDirect` (đặt thẳng family, chỉnh size / tham số góc, xoay khớp 3 ống, nối) làm bước cuối của `Wye`. Chưa thử được trong Revit: nếu vẫn lỗi, log ghi "đặt trực tiếp: <lý do>".
- Trục đứng thông hơi: đầu VP có ký hiệu trục CAD tự thành trục (Level dưới -> Level trên, nối T); bật / tắt ở chế độ Trục đứng / chuột phải. Thử ngoài Revit: TRUCVP|tu do 1|bat tay -> 2|mo lai 2. Build 164 0 lỗi. Chưa commit.

## 000000000000000000000000. ĐÃ LÀM — Tự mở lại tuyến ống lần trước + nút Làm Mới (2026-12-08, Version 163, CHỜ SẾP THỬ TRONG REVIT 2025)

- Tuyến ống (điểm cao nhất / cuối, đảo, dốc, size tay, bật / tắt, loại đầu, thông tắc, trục đứng, điểm giao, vùng quét) tự lưu sau mỗi thay đổi theo dự án + CAD; mở tool tự mở lại. Nút Làm Mới quét lại từ đầu. Thử ngoài Revit (dòng LUU| của KiemTraThoat): khớp đủ. Build 163 0 lỗi. Chưa commit.

## 00000000000000000000000. ĐÃ LÀM — Ô chọn family Y 45° (2026-12-08, Version 162, CHỜ SẾP THỬ TRONG REVIT 2025)

- Log dựng 13:32 (V157): 9 nút Tê / Y + 4 Y trục đứng lỗi góc dù đã thử 2 thứ tự -> Junction đầu tiên của Pipe Type không phải Y 45°. Thêm ô Y 45° nối nhánh, tool tự đặt family đó (luật Routing tạm). Lỗi còn lại ghi tên Junction + góc để xem tiếp. Build 162 0 lỗi. Chưa thử trong Revit. Chưa commit.

## 0000000000000000000000. ĐÃ LÀM — Nút Lưu Cấu Hình (2026-12-08, Version 161, CHỜ SẾP THỬ TRONG REVIT 2025)

- Nút Lưu Cấu Hình ở chân form Dựng Ống Thoát Nước: lưu mọi cài đặt + layer → hệ / tick; lần sau mở tự áp dụng. Layer tự nhớ khi đổi. `ChupThoat` ghi nhớ vào thư mục tạm (`HDTOOL_MEM_DIR`); đã khôi phục 4 hệ Revit thật trong `%APPDATA%\HDTOOL\caddrain_systems.txt` bị lần chạy thử đè. Ảnh chân form không cắt chữ. Build 161 0 lỗi. Chưa commit.

## 000000000000000000000. ĐÃ LÀM — Lăn chuột không đổi ô chọn + sửa ô VP hiện tên hệ (2026-12-08, Version 160, CHỜ SẾP THỬ TRONG REVIT 2025)

- Lăn chuột trên ô chọn / ô số (mọi form, `HDToolTheme.WheelToParent`) chỉ cuộn khung, không đổi giá trị. Ô Đáy VP hiện "P_VENT PIPE" do khoá nhớ "VP" trùng hệ thông hơi -> đổi khoá VPZ. Tê VP không đoán bừa (trước chọn nhầm Victaulic coupling). Build 160 0 lỗi. Chưa commit.

## 00000000000000000000. ĐÃ LÀM — Cao độ đáy VP bắt buộc người dùng nhập (2026-12-08, Version 158, CHỜ SẾP THỬ TRONG REVIT 2025)

- Bỏ mặc định 2800: ô Đáy ống thông hơi VP trống (chỉ nạp lại số Sếp đã gõ), có ống VP mà trống -> lỗi chặn Dựng. `DrainModel.VpMm` = NaN mặc định. Thử ngoài Revit OK, build 158 0 lỗi. Chưa commit.

## 0000000000000000000. ĐÃ LÀM — VP nối T 90° + nắp bịt đầu chờ (2026-12-08, Version 157, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp: thông hơi phải nối T; đầu chờ không thấy nắp bịt. Thêm 2 ô chọn family (Tê nối VP, Nắp bịt đầu chờ), tê đặt bằng luật Routing Preferences tạm; nắp cho mọi đỉnh ống đứng. Build 157 0 lỗi. Chưa thử trong Revit. Chưa commit.

## 000000000000000000. ĐÃ LÀM — Sửa không sinh Y 45° (2026-12-08, Version 156, CHỜ SẾP THỬ TRONG REVIT 2025)

- Lỗi Sếp dựng thử (`CadDrain_build.log`): 9 nút "Tê / Y ... angle too small or too large", Tê/Y: 0; VP nối T cũng lỗi cùng câu (nhánh đứng 90° không đặt được Y).
- Sửa `CadDrainBuilder`: hàm `Wye` (thứ tự đầu chính theo góc nhọn + thử đổi); VP nối = Y 45° xoay lên + chếch 45° + ống đứng (không còn tê 90°). Chưa thử trong Revit. Chưa commit.

## 00000000000000000. ĐÃ LÀM — Form Dựng Ống Thoát Nước nhớ mọi lựa chọn (2026-12-08, Version 155, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp nhắc quy luật: lựa chọn đã chọn phải tự nhớ cho lần sau. Trước chỉ nhớ 4 hệ Revit. Nay nhớ thêm Pipe Type, xi phông, nắp thông tắc, độ dốc, đỉnh đầu chờ, đáy VP, Level ống ngang (số Level dưới), cao độ điểm cao nhất lần trước — ghi ngay khi đổi vào `caddrain_systems.txt`. Build 155 0 lỗi. Chưa commit.

## 0000000000000000. ĐÃ LÀM — Ống thông hơi VP theo Level ống ngang (2026-12-08, Version 154, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp: VP cũng theo cao độ Level 1 như ống thoát. `CadDrainModel.Solve`: VP `Zc` = `VpMm` + OD/2 (bỏ `FixMm`); nhãn ô VP "mm so với Level ống ngang". Chỉ đầu chờ còn theo tầng thiết bị. Thử ngoài Revit: lỗi 15 -> 15, Zc dời đúng. Chưa commit.

## 000000000000000. ĐÃ LÀM — Sửa lỗi báo size không có trong Routing Preferences (2026-12-08, Version 153, CHỜ SẾP THỬ TRONG REVIT 2025)

- Lỗi: Pipe Type uPVC Tiền Phong đặt size theo Ø ngoài (60, 76, 90, 110...) nên DN50 / DN65 / DN80 / DN100 không khớp danh định -> 4 dòng đỏ, nút Dựng khoá.
- Sửa: `CadDrainService.MatchSize` (CadDrainModel.cs) dùng cho `OdFor` (form) và `ResolveDiameter` (builder): DN -> danh định, không có thì Ø ngoài chuẩn DN. Dòng đỏ ghi kèm size Type đang có.
- Thử ngoài Revit: Type kiểu Tiền Phong DN50→Ø60, DN65→Ø76, DN80→Ø90, DN100→Ø110, DN150→Ø160; Type danh định DN vẫn khớp DN. Chưa commit.

## 00000000000000. ĐÃ LÀM — Cao độ ống theo Level dưới, đầu chờ theo tầng thiết bị (2026-12-08, Version 152, CHỜ SẾP THỬ TRONG REVIT 2025)

- Yêu cầu: vẽ tầng 2 thì cao độ ống tính theo Level 1, đầu chờ thiết bị vẫn theo tầng 2.
- File: `CadDrainModel.cs` (`FixMm`, `TopRaw` / `TopOf`, VP + `FixMm`), `CadToDrainForm.cs` (ô `cmbRef` Cao độ ống ngang theo Level, `RefIndex` / `RefName`, `o.LevelId` = Level ống). `CadDrainBuilder.cs` không đổi (z0 = Level ống, đỉnh đầu chờ đã cộng `FixMm`).
- Thử ngoài Revit (`KiemTraThoat` dòng `LEVEL|`): dời Level ống 3500 -> lỗi 15 -> 15, mọi Zc dời đúng 3500, đỉnh đầu chờ vẫn 500 so với tầng thiết bị (4000 so với Level ống). Chưa commit.

## 0000000000000. ĐÃ LÀM — Điểm giao hỏi lại + VP nối T + bấm cảnh báo xem vị trí (2026-12-08, Version 151, CHỜ SẾP THỬ TRONG REVIT 2025)

- File: `CadDrainModel.cs` (DrainJoinAsk, DrainVpJoin, FindJoins, ApplyJoins, WarnAt/WarnPiece), `CadDrainCanvas.cs` (? = ≠, ô T tím, FocusPoint, JoinClicked), `CadToDrainForm.cs` (_joins, Recognize(fit), OnJoinClicked, FocusWarnRow), `CadDrainBuilder.cs` (VpTee + BreakCurve).
- Thử ngoài Revit: mẫu có 2 điểm hỏi (1 chéo cùng hệ, 1 nhánh vuông góc), 8 giao khác hệ tự tách; áp trả lời: cắt / tách đúng; 6 VP nối T; bấm dòng lỗi phóng đúng điểm. **Chưa thử dựng trong Revit.**

## 000000000000. ĐÃ LÀM — Trục đứng cho Dựng Ống Thoát Nước (2026-12-08, Version 150, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp chốt: tự dò ký hiệu trục + bấm tay; trục Level dưới -> Level trên; Y 45° + 1 chếch 45°; size theo ống cuối.
- File: `CadWaterService.cs` (đọc CIRCLE, `WaterRawCircle`), `CadDrainModel.cs` (StackSet/StackP/Stack, StackMarks, StackDropMm), `CadDrainCanvas.cs` (mode 6, ký hiệu TĐ, `PointClicked`), `CadToDrainForm.cs` (OnPointClicked, Level dưới/trên, nhãn chế độ co giãn), `CadDrainBuilder.cs` (StackJoin, BuildStack).
- Thử ngoài Revit: bản vẽ mẫu không có CIRCLE, ký hiệu trục là block `ONG 114` -> 2 cụm tự nối trục. **Chưa thử dựng trong Revit.**

## 00000000000. ĐÃ LÀM — Thông tắc cho Dựng Ống Thoát Nước (2026-12-08, Version 149, CHỜ SẾP THỬ TRONG REVIT 2025)

- Sếp chốt: thông tắc tự đặt ở đầu tuyến chính thoát xí / thoát sàn (nhiều nhánh gom 1 tuyến = cuối tuyến đó) + block TT; ống kéo dài 200mm, Y 45° + 1 chếch 45° nối ống đứng, chếch 45° lên + ống 50mm + nắp; chế độ [Điểm thông tắc] + cột Thông tắc để chỉ định tay.
- File: `CadDrainModel.cs` (CleanSet, AutoClean, HeadOf, CleanBlockNear), `CadDrainCanvas.cs` (mode 5, dấu TT), `CadToDrainForm.cs` (cmbClean, cột 8, chế độ 6), `CadDrainBuilder.cs` (CleanRiser, Cleanout, PlaceCap).
- Thử ngoài Revit: cụm 9 đầu gán Xí -> 1 thông tắc đầu tuyến; cụm 5 đầu gán Sàn -> 1. **Chưa thử dựng trong Revit** (Y 45° / nắp phụ thuộc Routing Preferences và family).

## 0000000000. ĐÃ LÀM — Nút mới "Dựng Ống Thoát Nước Từ CAD" (2026-12-08, Version 148, CHỜ SẾP THỬ TRONG REVIT 2025)
- Bản vẽ mẫu: `mau ban ve thoat nuoc_01.dwg` (ghi chú `SP-DN100`, `WP-DN50/80`; layer 003-NB = SP, 009-NS / 010-NK = WP, 012-NV = VP, 008-NM = RWP; block P-TRAP-DN40/50, 200x200, 900x300 = thiết bị; CO 90, THÔNG HƠI, U-Support / ONG 114 bỏ qua).
- Sếp đã chốt preview `PreviewStudio/HDTool_CadThoatNuoc.html` ("Chốt, code C#"): đáy ống so với Level; mỗi cụm chỉ ▲ điểm cao nhất (nhập đáy) + ▼ điểm cuối; hướng chảy tự suy, đảo cục bộ; dốc chung % + sửa từng đoạn; VP phẳng; Y 45° theo Routing; điểm cuối dừng ống ngang; loại đầu thoát gán tay (block -> "Thiết bị (block)"), Thoát sàn = xi phông, còn lại 2 chếch 45° + bù 50mm, ống đứng tim đúng đầu CAD, đỉnh chung Level + 500.
- Đã code: `CadDrainModel.cs` (model + giải hướng / cao độ + cảnh báo + đoán hệ layer + block thiết bị), `CadDrainCanvas.cs`, `CadToDrainForm.cs`, `CadDrainBuilder.cs`, `CadToDrainCommand.cs`; nút Ribbon + hot reload (`App.cs`), icon 3D `cad2drain`, Menu HDTOOL; `CadWaterService.SizeRx` nhận `WP-DN50`.
- Đã thử ngoài Revit (`KiemTraThoat.cs`, `ChupThoat.cs`): 48 đoạn, 6 cụm đủ điểm, đáy giảm đúng chiều chảy 46/46, gán Thoát sàn / đảo hướng / bảng không cắt chữ. **Chưa thử dựng trong Revit** (ống dốc, Y 45°, 2 chếch 45°, xi phông phụ thuộc Routing Preferences / family của dự án).## 000000000. ĐÃ LÀM — Bấm điểm cút trên mặt bằng + bảng chọn nhiều ô kiểu Excel cho mọi bảng (2026-12-07, Version 147, CHỜ THỬ TRONG REVIT 2025)
- Sếp yêu cầu: (1) bấm vào điểm sinh cút trên mặt bằng Cấp nước để bỏ hoặc thêm cút; (2) mọi bảng giữ Shift / Ctrl chọn hàng loạt rồi tích / bỏ tích như Excel — áp cho TẤT CẢ bảng hiện có và MỌI bảng phát triển sau này.
- Đã làm: `Source/HDToolGridMulti.cs` (mới; tự gắn cho mọi DataGridView trong `HDToolTheme.Skin`; Shift/Ctrl chọn, bấm ô tích trong vùng = cả vùng, phím cách, menu chuột phải Tích/Bỏ tích/Đặt giá trị ComboBox, `Defer` gộp làm mới bảng); `CadToWaterForm`/`CadToGasForm` đổi `BeginInvoke(FillTables)` -> `HDToolGridMulti.Defer`; `UpdateSheetListPreviewForm` thêm đồng bộ `CellValueChanged`; `CadWaterCanvas` (bấm đầu trục đứng = bật/tắt cút, chuột phải = menu hướng cút / thêm-bỏ trục đứng, quầng rê chuột + tooltip, `TakeLastEnd` để form chọn dòng). Không làm Preview Studio vì không đổi bố cục, chỉ thêm thao tác.
- Kiểm tra ngoài Revit: `.agents/tools/ui-snap/ThuBang.cs` 12/12 đạt; `ChupNuoc.cs` (thêm bước V147): bấm đầu trục -> Elbow False, bấm lại -> True; bảng Đầu ống chọn 3 dòng bấm ô Cút -> bỏ 3/3, vẫn chọn 3 dòng (grid_multi.png). Shift/Ctrl + bấm chưa giả lập được (cần phím thật) — xem trên Revit. Build V147 0 lỗi. CHƯA commit.
## 00000000. ĐÃ LÀM — Giao diện Web Portal + icon 3D kiểu Revit cho toàn bộ HDTOOL (2026-12-07, Version 144–145, SẾP ĐÃ CHỐT PREVIEW + "chốt code", CHỜ THỬ TRONG REVIT 2025)
- Sếp yêu cầu làm lại giao diện toàn bộ form theo phong cách Web Portal; icon kiểu 3D Revit (chê ô màu "hoạt hình" và nét phẳng). Mẫu chốt: `PreviewStudio/HDTool_WebPortal.html`. Các phát triển về sau theo phong cách này.
- Đã làm: `HDToolIcons3D.cs` (mới, icon 3D); `HDToolTheme.cs` (token `W(sáng, tối, ...)` bảng màu Portal + `TopBar/TopText/TopSub/TopHover`, bỏ `MD`, thêm `HDToolComboBorder` viền ComboBox Flat ở chế độ Sáng); `HDToolExternalEvent.cs` (thanh trên xanh đen 46px: logo HD, đường dẫn HDTOOL / Nhóm / Công cụ, chip ESC, Sáng|Tối, nút cửa sổ phẳng); `HDToolControls.cs` (`HDDraw.IconTile`, Header trắng phẳng + icon 3D, StepBar viên thuốc, Segmented chọn chữ Accent, ToolCard/KpiCard/EmptyState/Sidebar icon 3D); `HDToolIcons.Ribbon` ưu tiên 3D; `App.cs` sửa tooltip Nước (trục đứng chọn tay + cút chân).
- Kiểm tra ngoài Revit (`ChupNuoc.cs`, cả Sáng và Tối, đã trả lại theme.txt của Sếp = dark): thanh trên, đầu trang, bước, KPI, bảng hiện đủ chữ. Build V144 rồi V145 (thêm viền ComboBox) 0 lỗi. CHƯA thử trong Revit, CHƯA commit.
- V146 (Sếp: "Làm Menu luôn"): `HDToolMainForm` dựng lại thành trang Portal — ô tìm trên thanh trên (`HDToolBaseForm.TitleSlotWidth/TitleSlotRect` + `HDToolSearchBox.OnTopBar`, `PlaceSearch`), cột trái Điều hướng / Nhóm Panel / Gần đây + khung phiên bản, 4 ô số liệu, lưới thẻ 3/2/1 cột (`HDToolToolCard.OpenButton` + `Badge`: nhãn nhóm + nút "Mở công cụ"), bỏ chân trang, tắt cuộn ngang. Công cụ chụp mới `.agents/tools/ui-snap/ChupMenu.cs` (Sáng, tìm "ong", 1 nhóm, cửa sổ hẹp 800px, Tối): đủ chữ, không cắt. Build V146 0 lỗi. CHƯA thử trong Revit, CHƯA commit. Lưu ý: ảnh chụp DrawToBitmap không hiện chữ gợi ý "Tìm công cụ..." khi ô trống (lỗi thứ tự vẽ của DrawToBitmap) — cần nhìn trên Revit thật.

## 0000000. VỪA LÀM — Trục đứng chọn tay + cút chân trục (2026-12-07, Version 142–143, SẾP ĐÃ CHỐT PREVIEW, CHỜ THỬ TRONG REVIT 2025)
- Sếp yêu cầu: bỏ tự nhận diện trục đứng; tích / quét chọn điểm nút trục đứng đi lên hoặc xuống rồi nhập cao độ; nút sinh cút ở chân trục (như hình ống đứng có cút quay ngang). Chốt: chỉ đầu ống cụt, hướng cút chọn tay từng điểm (Đông/Tây/Bắc/Nam), chọn trên mặt bằng trong form.
- Đã làm: `CadWaterRecognize` (bỏ tự tick leader / khung bình NL, thêm `WEnd.Elbow/ElbowDir`, `SnapDir/DirVec/DirName`); `CadWaterCanvas` (PickMode: bấm / kéo khung / Shift, chuột phải pan, vẽ ▲▼ cao độ + cút, hướng dẫn và chú thích tự xuống dòng); `CadToWaterForm` (seg "Xem | Chọn trục đứng", bỏ ô "Cao độ đầu ống đứng mặc định", bảng Đầu ống 7 cột, `pickBar` + `ApplyPick`, KPI "Trục đứng"); `CadWaterBuilder` (`FootElbow`: ống mồi ngang -> `NewElbowFitting` -> xoá ống mồi, đếm `FootElbows`). Preview: `PreviewStudio/HDTool_CadNuoc_GiaoDienMoi.html`.
- Kiểm tra ngoài Revit (`ChupNuoc.cs` -> pick1.png, pick3d.png): 0 đầu tự tick; quét khung chọn 4 điểm, cao độ 1200 ▼ Xuống, sinh 4 cút, đổi hướng 1 điểm sang Bắc; 3D thấy trục + cút; tiêu đề cột / hướng dẫn / chú thích không bị cắt. V142 build xong, sửa chữ bị cắt -> build V143 0 lỗi. CHƯA thử trong Revit, CHƯA commit.
- Rủi ro khi thử Revit: cút chân cần Routing Preferences có cút cho size đó; ống mồi xoá xong cút còn 1 đầu hở (đúng ý đồ).

## 000000. ĐÃ LÀM — Nhớ hệ Revit đã chọn cho từng layer (2026-12-07, Version 141, CHỜ THỬ TRONG REVIT 2025)
- Form Nước: đổi ô hệ của layer -> ghi `%APPDATA%\HDTOOL\cadwater_systems.txt` (theo layer + theo loại Lạnh/Nóng); lần sau tự chọn lại (`RememberedSysIndex`/`RememberSys` trong `CadToWaterForm.cs`). Chạy thử ngoài Revit: ghi file đúng (đã sao lưu/trả lại file nhớ thật). Build V141 0 lỗi. CHƯA commit.

## 00000. ĐÃ LÀM — Chọn dòng soi ống + công tắc Sáng | Tối (2026-12-07, Version 140, SẾP ĐÃ CHỐT PREVIEW + CODE, CHỜ THỬ TRONG REVIT 2025)
- Sếp yêu cầu: bấm dòng chưa có size để sửa thì mặt bằng zoom tới ống đó và ống sáng lên (làm cả cho form Gas); thêm nút bật/tắt giao diện Sáng / Tối.
- Đã làm: `CadWaterCanvas` / `CadGasCanvas` thêm `Flash()` + `DrawFocus` (viền vàng nhấp nháy, vòng cam lan tỏa, nhãn "Đoạn #n"). `CadToWaterForm` (gridRuns, gridEnds) và `CadToGasForm` (gridRuns): `CellMouseDown` bấm ô nào cũng zoom + nhấp nháy, phím mũi tên qua `SelectionChanged` + `ContainsFocus`. `HDToolTheme.StrongRowSelect` (viền Accent + vạch cam dòng chọn).
- Sáng | Tối: `HDToolTheme.MacDark` + `SetDark` (lưu `%APPDATA%\HDTOOL\theme.txt`, đổi màu ngay mọi cửa sổ đang mở bằng `Recolor`), `HDToolNative.LightTheme`; công tắc vẽ trên thanh tiêu đề Mac trong `HDToolBaseForm` (`HDToolExternalEvent.cs`). Canvas Nước theo `IsDark`.
- Preview Studio `HDTool_CadNuoc_GiaoDienMoi.html`: thêm công tắc trên thanh tiêu đề, hiệu ứng nhấp nháy, bấm ô Size cũng zoom.
- Kiểm tra ngoài Revit: `ChupNuoc.cs` (đã thêm chụp focus.png, dark0/dark1.png, light0.png) -> zoom đúng đoạn #29 thiếu size, tối/sáng đổi qua lại đúng. Build V140 0 lỗi. CHƯA thử trong Revit, CHƯA commit.
- Còn lưu ý: ô combo Size trong bảng ở chế độ Tối vẽ nút xổ xuống màu sáng (giới hạn WinForms). Form Gas chưa chụp kiểm tra ngoài Revit (chỉ biên dịch).
## 0000. ĐÃ LÀM — Nút mới "Dựng Ống Cấp Nước Từ CAD" (2026-12-07, Version 139, CHỜ SẾP THỬ TRONG REVIT 2025)
- Đã code C# theo Preview Studio Mac Sáng Sếp chốt (`PreviewStudio/HDTool_CadNuoc_GiaoDienMoi.html`). Build V139 0 lỗi, đã đồng bộ Addins 2024/2025/2027. CHƯA thử trong Revit, CHƯA commit.
- File mới: `Source/CadToWaterCommand.cs`, `CadToWaterForm.cs`, `CadWaterCanvas.cs`, `CadWaterService.cs`, `CadWaterRecognize.cs`, `CadWaterBuilder.cs`. Sửa: `App.cs` (nút `cmdHDToolCadToWater` panel 2 + `EnsureCadToWaterButtonDynamic`), `HDToolIcons.cs` (icon `cad2water`), `HDToolTheme.cs` (màu), `HDToolMainForm.cs` (mục Menu).
- Yêu cầu Sếp đã chốt + thuật toán: xem SKILL.md mục Panel 2 số 5 (đầy đủ). Tóm tắt: nét đơn = tim ống, layer -> System Type; `D··` = PPR (đường kính ngoài), `DN··` = thép (danh định); ghi chú ưu tiên mũi tên > chữ trên thân > chữ cạnh đầu; lan truyền thẳng/cút rồi nhánh T (vàng), dừng ở côn; côn chỉ tại block; nhóm nét không ghi chú/côn/van -> xám; đầu ống có leader thiết bị / trong khung bình NL -> tick ống đứng; van tại block van (BreakCurve + nối 2 đầu); đoạn cụt ngắn kéo dài.
- Chạy thử ngoài Revit khớp preview: `.agents/tools/cad-water-replay/ChayLaiNuoc.ps1 -Dwg "mau ban ve cap nuoc_01.dwg"` -> 55 đoạn, 17 cút, 14 tê, 7 côn, 4 van, 4 giao vượt, 7/20 đầu tick, 1 đoạn thiếu size. `ChupNuoc.cs` chụp form 4 tab: đủ chữ, KPI trải ngang vùng phải.
- Phát hiện mới: chữ CAD mẫu là **TCVN3** -> `DecodeCad` giải mã sang Unicode (đọc cache Latin1).
- Rủi ro cần xem khi Sếp thử: phụ kiện trên đoạn ngắn giữa côn và tê; van family khác nhau (tham số size, trục đầu nối); tê giảm size trên ống chính; Routing Preferences không có size PPR (báo trong tab Ghi chú / log).
- Việc tiếp: Sếp thử Revit 2025 -> sửa theo `%LOCALAPPDATA%\HDTOOL\Logs\CadWater_build.log`.

## 000. Dọn dự án (2026-12-05)
- Đã gỡ hẳn ứng dụng Văn phòng 3D `office-3d/` (Sếp: không liên quan tool): xoá thư mục `office-3d`, `MoVanPhongAgent3D.bat`, quy tắc `.agents/rules/01-event-log.md` và nhật ký `work/*/events.jsonl`. Không đụng mã HDTOOL, không cần build lại. Chưa commit.
- Dọn rác (Thùng rác Windows, khôi phục được): `scratch/`, `ErrorReports/`, `.agents/scratch/`, `work/` (dump phân tích CAD tháng 11, đã git rm), `Setup.exe` + `HDTOOL.zip` ở thư mục gốc. `Build.ps1` nay biên dịch Setup.exe vào `Build/` và không tạo `HDTOOL.zip` gốc nữa (đã build lại V136 kiểm tra OK). Giữ `GEMINI.md` (Antigravity đọc).

## 00. VỪA LÀM — Nút mới "Dựng Ống Gas Từ CAD" (2026-12-04, Version 131, CHỜ SẾP THỬ TRONG REVIT 2025)
- Đã code + build V131 (deploy Addins 2024/2025). Chưa commit.
- V132: sửa lỗi "Wrong Full Class Name" khi bấm nút gas sau Cập nhật Tool (Revit còn chạy DLL cũ không có lớp `CadToGasCommand`). Thêm ô lệnh dự phòng `HDToolHotSlot1..5Command` (`Source/HDToolHotSlotCommand.cs`), có tác dụng từ lần mở Revit sau.
- V133 (Sếp báo refnet xoay sai, ống chéo nhau, tim ống lệch nét CAD): (1) `AssignRoles` đảo nhánh thẳng/rẽ ở 4/11 chỗ chia mẫu (#3,#4,#6,#11) vì 2 đầu ra song song -> nay nhánh thẳng = nét đồng trục ống vào, rẽ = nét lệch ngang; (2) `IdentifyRefnet` cùng lỗi với family 2 đầu ra song song -> sửa tương tự; (3) `AdjustEnd` bẻ 2 cút 45° đưa ống nhánh về đúng tim nét CAD (trước dời song song lệch ~90mm); (4) form ưu tiên family `ThangTam`. Đã chạy lại ngoài Revit: vai trò 11/11 đúng. CHƯA thử dựng trong Revit.
- V134: Revit báo 11 lỗi 'duct/pipe modified to be in the opposite direction' + 3 cút 135° hỏng: đoạn bẻ 45° chỉ dài ~44mm (CAD lệch 131mm, family ThangTam lệch 99.4mm) nên 2 cút chồng nhau đảo chiều ống. Sửa: chọn góc chuẩn 45/30/22.5/11.25° sao cho đoạn chéo >= 150mm. CHƯA thử lại trong Revit.
- V135: Sếp chốt bỏ bẻ cút về nét CAD — ống nhánh nắn thẳng hàng, nối thẳng vào đầu ra refnet (dời song song đoạn đầu). CHƯA thử lại trong Revit.
- V136: làm lại giao diện form gas theo mẫu Sếp chốt `PreviewStudio/HDTool_CadGas_GiaoDienMoi.html` (header, thanh 4 bước, 5 KPI, thẻ bo góc, công tắc, bảng 2 tab, pill trạng thái). Chỉ sửa `CadToGasForm.cs` (BuildUi + KPI/bước/tab) và `HDToolHeader` (ô icon tô màu nhấn khi nền sáng). Đã chụp form ngoài Revit (harness reflection) — vừa khung 1280x880, không tràn chữ. CHƯA thử trong Revit, chưa commit.
- V137: bản vẽ `mau ban ve gas 02.dwg` (layer `GAS-6.35-12.7`) 2 tuyến không nhận size: ghi chú MTEXT 3 dòng `Ø 6.35/9.58 \P BOP=FFL+3300 \P (3cx2.5mm2...)` bị gộp 1 dòng -> tâm chữ lệch ~4m. Sửa `CadGasService` (Lines, tâm theo dòng chứa size, trục AxisA/B) + `CadGasRecognize` (fallback `DistTextToRun` khi tâm chữ xa mọi ống > 1200mm). Chạy lại: bản 02 27/27 có size, bản mẫu 1 không đổi. Công cụ chạy lại in thêm dòng `TEXT|`. CHƯA thử trong Revit, chưa commit.
- V138 (Sếp chốt): góc bo cong/vát trong CAD không bám đường cong nữa — `SquareCorners` trong `CadGasRecognize` bỏ chuỗi đoạn ngắn (<= 450mm) giữa 2 ống thẳng, kéo tới giao điểm tiếp tuyến, mỗi góc 1 cút theo Routing Preferences. Chạy lại: bản 02 cút 60 -> 31, 27/27 có size; bản mẫu 1 không đổi. CHƯA thử trong Revit, chưa commit.
- File: `Source/CadGasService.cs` (trích DWG, parse, khớp type), `CadGasRecognize.cs` (nhận diện), `CadGasBuilder.cs` (dựng ống/cút/refnet), `CadGasCanvas.cs` (xem trước 2D/3D), `CadToGasForm.cs`, `CadToGasCommand.cs`; nút trong `App.cs` (`EnsureCadToGasButtonDynamic`), menu `HDToolMainForm.cs` (`cad2gas`), icon + màu.
- Thử ngoài Revit: `.agents\tools\cad-gas-replay\ChayLaiGas.ps1 -Dwg "mau ban ve gas.dwg"` -> 26 tuyến, 11 chỗ chia (đều khớp block), 1 tuyến không ghi chú (đúng thực tế).
- CHƯA KIỂM TRA trong Revit: hướng/lật refnet, nối connector refnet, cút, nắn nhánh, dời refnet khi nhánh ngắn. Lỗi xem `%LOCALAPPDATA%\HDTOOL\Logs\CadGas_build.log`.
- Preview Studio đã duyệt: `PreviewStudio/HDTool_CadGas_XemTruoc.html`.
- Bản vẽ mẫu: `mau ban ve gas.dwg` (gốc dự án). Family: `FAMILY\DAIKIN Refnet.rfa` (Pipe Accessories, 1 type `GAS 41.3/34.9/28.6`, Always vertical = Yes).
- Bản vẽ mẫu: ống là polyline 1 nét trên layer `NDC_M_PIPE_GAS PIPE` (góc vuông + chếch ~70°). Ghi chú size là MULTILEADER có mũi tên (`Ø9.5x15.9`, `D9.5/15.9`, `Ø19.1x41.3`) và vài TEXT không mũi tên (`Ø19.1/34.9`). Refnet CAD là block `*U9`/`*U10` (~360mm, nhánh lệch ~130mm). Dàn lạnh là `*U6`, đầu ống là `INSERT1`.
- ĐÃ CHỐT với Sếp:
  - 1 nét = 1 ống Revit. Đường kính LUÔN 41.3, type chọn trong list type gas có sẵn (`D6.35/9.52`, `D9.52/15.9`, ... `D22.2/41.28`).
  - Form có bảng "Ghi chú CAD -> Type", tool tự ghép gần đúng (9.5->9.52, 19.1->19.05, 28.6->28.58...), người dùng sửa được.
  - Ưu tiên ghi chú có mũi tên. Text không mũi tên gán cho ống gần nhất. Lan truyền size qua cút, dừng ở refnet. Đoạn trống tô đỏ để chọn tay.
  - Cút chếch theo Routing Preferences của type ống.
  - Refnet: có block CAD thì đặt đúng vị trí/hướng block, chữ T không có block thì tự đặt (ống lớn đi thẳng). Nằm ngang theo block. Giữ 1 type, không chỉnh size. Nắn đoạn nhánh đầu tiên thẳng hàng với đầu ra refnet.
  - Cao độ: ô nhập, so với sàn (level) đang vẽ. Không dựng ống đứng xuống dàn.
  - Nút ở Panel 2 cạnh "Dựng Ống Gió Từ CAD". Form giống tool ống gió (CAD link + layer, cao độ, hệ thống ống, bảng ghi chú->type, xem trước 2D/3D, danh sách ống, dựng). Làm Preview Studio cho Sếp duyệt TRƯỚC khi code UI.

## 0. Làm tiếp ở máy khác (máy nhà) — 2026-11-28
- Đã đẩy toàn bộ lên GitHub `main` (`3ce3280`). `Build.ps1` lấy thư mục dự án theo vị trí file (không còn cố định `c:\Users\Nguye\...`); `Installer/Setup.cs`, `app.ico`, `hadomee_logo.png` đã có trong git. Đã thử tải lại từ GitHub và biên dịch DLL + Setup: 0 lỗi.
- Máy mới cần: Revit 2024 tại `C:\Program Files\Autodesk\Revit 2024` (thư viện để biên dịch), .NET Framework 4.8; AutoCAD 2021+ (accoreconsole) để đọc chữ DWG khi quét và cho `TaoDuLieu.ps1`.
- `.agents/tools/cad-duct-replay/data/` ĐÃ có trên GitHub (Sếp cho phép đưa công khai; kho đang Public): DWG gốc 3 bản vẽ mẫu + nét + nhật ký quét + chuẩn liên kết -> máy mới chạy `ChayLai.ps1` được ngay.
- Bộ nhớ riêng của trợ lý (thư mục `.claude` trên máy công ty) không theo sang; trạng thái việc nằm ở file này + `AGENTS.md` + 2 skill.

## 0a. Vừa làm — Đúc kết thành Skill (Version 130, không đổi mã)
- Sếp: "tất cả những thành quả đã làm được đúc kết hết lại thành skills".
- `SKILL.md` + `.agents/skills/hdtool/SKILL.md`: viết lại mục `CadToDuct` theo đúng thứ tự pipeline, chỉ hiện trạng (bỏ lịch sử version); sửa bản đồ mã nguồn (bộ cài, file CAD -> ống gió).
- Skill mới `.agents/skills/hdtool-cad-duct/SKILL.md`: ý muốn đã chốt của Sếp, môi trường Revit 2025 + journal, quy trình chẩn đoán, cách chạy lại ngoài Revit, bộ 3 bản vẽ hồi quy + kết quả hiện tại, các bẫy đã gặp.
- Chương trình mô phỏng đã chép vào dự án: `.agents/tools/cad-duct-replay/` (`ChayLai.ps1` chạy + so chuẩn 3 bản vẽ: tes 23, tes2 61, tang1 40 — KHOP CHUAN; `TaoDuLieu.ps1` thêm bản vẽ). `data/` bị .gitignore (dữ liệu dự án thật, chỉ ở máy này).

## 0s. Vừa sửa — 2 đường dẫn ghi chú bị nhận thành ống (Version 130)
- Sếp gửi ảnh: 2 đường dẫn từ "OAD 300x350 / OAD 350x300" xuống 2 trục đứng thành ống 975x350. Thêm `CadLeaderFilter.cs` (`FindLeaderLineIndices`).
- Mô phỏng bằng nét quét thật tes 2 (16:23): bỏ 975x350, 575x300, 2550 (thiếu H) + 2 khúc ngắn chồng; 1 đoạn 350x350 thành 350x300; 2 đoạn đổi sang lấy cỡ theo ghi chú có mũi tên. 61 ống (cả 16 trục). Liên kết tes / tầng 1 / tes 2 (DWG): không đổi. Build 130 0 lỗi. CHƯA thử trong Revit.

## 0t. Chữ Y = ống thẳng + chân rẽ; bảng danh sách ống to hơn (Version 128)
- Sếp quét tes 2 trong Revit 15:43 (65 ống). Mô phỏng phải nạp cả NOTE/ZONE từ `CadDuct_scan.log` (bản vẽ trong Revit lệch DWG dx 45294, dy -2579; độ lệch offline bị nhân 100 nên không dùng được) -> khớp Revit gần như 100%. Lưu ý: nhật ký quét không ghi cung (ARC); Revit cũng không nhận phụ kiện nào ở 2 chỗ Y.
- Sửa: tách ống chính ở chỗ Y (BuildGeometricTopology), nới `ConnectSplitBranchesToTrunk`, thêm `AbsorbJunctionBoxes` (hộp 1300x500 trên ống 800x400). Kết quả: 2200x450 chân rẽ 1400x450 + 950x400; 800x400 kéo tới hết hộp, chân rẽ 2 ống 500x350 (cả dữ liệu Revit lẫn DWG). tes và tầng 1: liên kết không đổi.
- Form `CadToDuctForm`: OnLoad phóng to (+240x200 theo DPI, kẹp theo màn hình), bảng kéo sát khung 4, cột tối thiểu bằng tiêu đề, cột Kết Nối rộng hơn. Chụp form ngoài Revit (scratchpad `formshot`): bảng 1068x328, 10 dòng. Làm thẳng theo lệnh Sếp, không qua Preview Studio.
- ĐÃ THỬ trong Revit 2025 (28/11 15:56 quét, 15:57-16:01 dựng): 48 ống ngang + 16 trục đứng, 10 côn, 13 cút, 36 chân rẽ (16 vào trục), "Chưa dựng được: 0".
- Sếp bấm dựng 4 lần (15:57:55, 15:58:00, 15:58:16, 16:00:57), không xoá giữa các lần -> nhiều khả năng ống chồng 4 lớp. ĐÃ SỬA ở Version 129 (khoá nút khi đang dựng + hỏi trước khi dựng chồng). Thử 28/11 16:20-16:22: Sếp xoá ống cũ, Cập nhật Tool, quét, dựng -> journal chỉ 1 lần dựng (16:21:42), đủ 48 ống + 16 trục, 0 lỗi. Chưa thấy lần bấm dựng thứ hai nên hộp hỏi "dựng chồng" CHƯA được thử.
- Còn lại trên tes 2: 2 đoạn 800x400 cạnh tiêu âm chưa nối; khung chú thích 2550 rộng (thiếu H) và đoạn 975x350 bị nhận nhầm là ống.

## 0u. Vừa sửa — `Downloads\tes 2.dwg` (cấp gió tươi OAD EI60), Version 127
- Sếp: "Sửa đi" (lỗi mất 13 đoạn ống vẽ xuyên vào khung trục đứng).
- Sửa: `TrimDuctsAtRiserSymbols` (cắt đầu ống về mặt khung trước bước lọc), `RemoveLinksThroughRisers` (bỏ cút/chân rẽ nối 2 ống qua trục), bỏ hình nằm gọn trong ống không nối gì khỏi phụ kiện.
- Mô phỏng từ DWG (chưa quét trong Revit): 44 ống ngang + 16 trục đứng, cả 16 trục có ống đấu vào; chỉ còn 2 đoạn 800x400 cạnh tiêu âm chưa nối. tes (nét quét thật) và tầng 1: liên kết không đổi so với 126. Build 127 0 lỗi.
- CHƯA làm: 2 chỗ chia chữ Y (800x400 vào 500x350; 2200x450 vào 1400x450) vẫn thành chân rẽ -> chờ Sếp quyết (vướng quy tắc "không chạc 3").
- Cần Sếp xác nhận: khung chéo cuối nhánh là trục cao 1 tầng hay đoạn xuống miệng gió; đoạn cuối tuyến 400x400 (cỡ H lan truyền) và trục 400x400 ở cuối; cỡ 350x350 lan truyền (2 đoạn).
- File mô phỏng: scratchpad `tes2\run` (t2.png, t2_3d.png, run_127.log).

## 0v. Ống trục đứng + tuyến TEAD:200x150 (Version 126)
- Sếp: trục đứng cao bằng 1 tầng; text kích thước là ký hiệu ống gần đó, lan truyền để vẽ đúng cỡ.
- Mô phỏng bằng nét Revit quét 14:33 (tes.dwg): 3 trục đứng (450x1000 và 300x500 theo ghi chú KT; đầu tuyến TEAD 200x150 lan truyền); tuyến TEAD đủ chuỗi trục - khúc cụt - cút - 200x150 dài 1427 - côn 200/150 - 150x150. Tầng 1: không mất liên kết nào, thêm 4 trục đứng (đều có ghi chú trùng khung) và 2 đoạn ống. Build 126 0 lỗi.
- ĐÃ THỬ trong Revit 28/11 15:28 (tes.dwg): quét 3 ký hiệu -> 3 trục đứng, dựng 23 ống, cao tầng 4200mm, "Chưa dựng được: 0". Sếp nhận xét "vẽ hiện tại làm tốt lắm". Mới đạt trên tes.dwg; HVAC TẦNG 1 chỉ mới mô phỏng. Chưa hỗ trợ ống tròn, chưa đọc ghi chú cao độ.
- Giả định cần Sếp xác nhận: (1) ống đứng đi từ tầng đang chọn LÊN tầng trên; (2) khung đầu tuyến TEAD (250x200) dùng 200x150 dù đường dẫn trỏ tới nó ghi `KT: 500x300 MM`.
- Phụ: block `Air terminal` (tên ẩn *U3/*U16) đang bị xếp nhầm là tiêu âm trong `ClassifyBlockExclusion` (chưa sửa).

## 0w. Mất đoạn SAD:400x250 trong Revit (Version 125)
- Nguyên nhân gốc (từ `CadDuct_scan.log` 13:32): Revit 2025.5 gộp đoạn 400x250 + cổ loe sát đầu thành 1 PolyLine 9 điểm đi qua 2 đỉnh 2 lần -> không phân loại được. DWG là 2 hình rời nên trước đó không tái hiện được.
- Sửa: `SplitPinchedPolyline` + `AddPolylinePart`; cổ loe chọn ống chính lệch vách ít nhất (trước lấy ống xét sau cùng -> khúc 200mm bị gắn chân rẽ, không thành côn thu).
- Kiểm tra: nạp đúng nét từ nhật ký quét, không sửa ra đúng 17 ống như Revit; có sửa ra 18 ống, 400x250 dài 7359 + côn 400x250->400x150 + 2 chân rẽ ở hộp VCD/FD. Tầng 1: kết quả không đổi (34 ống). Build 125 0 lỗi.
- ĐÃ THỬ trong Revit 2025.5 (28/11 14:33, tes.dwg): `CadDuct_build.log` 18 ống, chưa dựng được 0; journal: 18 ống, 1 côn thu, 0 cút, 14 chân rẽ (14 transaction Tap thành công, kể cả chân rẽ rộng bằng ống chính). Chưa xem bằng mắt hướng vát chân rẽ trên mô hình.
- (Ghi chú cũ SAI đã bỏ: đoạn 1427mm y=7536 bị loại do nét van VCD, không phải block tiêu âm; đã sửa ở 126.)

## 0x. Mọi tay nhánh dựng bằng chân rẽ (Version 123)
- Sếp: "các vị trí tay nhánh quy về vẽ bằng chân rẽ, không cần chạc 3". Thêm `NormalizeBranchesToTaps` / `ConnectSplitBranchesToTrunk`.
- Ngoài Revit: tes.dwg hộp VCD/FD -> ống đứng 400x250 là chính, 2 chân rẽ (400x250 và 200x150); nhánh cuối tuyến cút -> chân rẽ; tầng 1 đổi 1 cút -> chân rẽ, còn lại giữ nguyên. Build 123 0 lỗi.
- CHƯA thử trong Revit. Rủi ro: chân rẽ rộng 400 / cao 250 trên ống chính 400x250 (nhánh bằng ống chính) Revit có thể từ chối -> xem `%LOCALAPPDATA%\HDTOOL\Logs\CadDuct_build.log`.

## 0y. 2 đoạn ống khác cỡ không dựng được (Version 122)
- Sếp gửi ảnh `SAD:400x150` | `SAD:400x250`. Bản vẽ thử: `C:\Users\Nguye\Downloads\tes.dwg` (xref HVAC 7~16F).
- Tìm được ngoài Revit: khúc chuyển 200mm bị coi là ống 400x150; ống 400x250 bị kéo dài 18mm đè lên khúc đó để đón chân rẽ. CHƯA tái hiện được chính xác vì sao Revit không có đoạn 400x250 (không chạy được Revit) -> đã thêm nhật ký dựng.
- Sửa: `ConvertInlineReducers`; không kéo đầu ống đã nối côn; mỗi côn/cút 1 Transaction; ghi `CadDuct_build.log`; siết khớp ghi chú / lan truyền 25mm (3 ống nhánh 150 bị gán 200x150 đã đúng); chặn vùng loại trừ > 8000mm (HVAC tầng 1 từng bị lọc sạch 42 -> 0, nay 34 ống); sửa đơn vị `keeper.Length` (feet -> mm).
- Kiểm tra: KiemTra ĐẠT, build 122 0 lỗi; chạy ngoài Revit 2 bản vẽ (tes: 18 ống + 1 côn đúng chỗ). CHƯA thử trong Revit.
- Còn lại: chạc 3 ngả ở hộp VCD/FD (400x250 -> rẽ xuống 400x250 + đi tiếp 200x150) chưa nối ống 200x150; tuyến TEAD phía dưới chưa nhận đoạn 200x150; tầng 1 còn các khối W1200-3040 xa tuyến.

## 0z. Chuột kiểu Revit trong 2 khung 3D (Version 121)
- `CadDuctPreviewCanvas`, `FamilyMeshViewer`: giữ chuột giữa kéo view (con trỏ 4 mũi tên ở khung ống gió), Shift + giữa xoay; sửa dòng hướng dẫn. Giả lập chuột trên cửa sổ ống gió ngoài Revit: đúng. CHƯA thử trong Revit.

## 0a004. Cửa sổ xem trước 3D cho CAD -> Ống gió (Version 120)
- Sếp chốt bản mẫu. File mới `Source/CadDuctPreviewCanvas.cs`, `Source/CadDuctPreviewForm.cs`; sửa `CadToDuctForm` (tự mở sau quét, nút Xem 3D, bỏ đoạn trước khi dựng), `CadDuctModels.IsExcluded`, `CadToDuctService.LastCadLinework`.
- Kiểm tra: KiemTra ĐẠT, build 120 0 lỗi; mở cửa sổ thật ngoài Revit với dữ liệu HVAC tầng 1 (3 ảnh đúng, cả cỡ 900x600). CHƯA thử trong Revit: tự mở sau quét, ESC chỉ đóng cửa sổ 3D, dựng khi có đoạn bị bỏ, DPI 125/150%.

## 0a003. Sửa nhận diện ống gió vẽ lung tung (Version 119)
- Bản vẽ thử: `M:\2026. Dự án Xuân La\ADD_REVIT\HVAC TẦNG 1.dwg`. Nguyên nhân: đọc mọi layer -> hơn 1.100 đối tượng, chỉ khoảng 40 trên layer ống (còn lại kiến trúc, nội thất, bãi xe, điện).
- Sửa: tự chọn layer ống gió + bỏ ký hiệu miệng gió. Chạy thử ngoài Revit (mô phỏng hình học Revit bằng dữ liệu accoreconsole, CHƯA gồm khớp Text WxH): 43 ống thẳng + 24 phụ kiện, tuyến chính khớp; còn 14 chỗ chưa nối (có vài khối lớn W1200–3040 nằm xa tuyến, trên layer ống).
- CHƯA thử trong Revit.

## 0a002. Tăng tốc Đổi Category (Version 118)
- Sếp báo chuyển đổi hơi nặng. Bỏ phần thừa của HDTOOL sau khi đổi: quét lại dự án + dựng lại hình 3D (có thể phải đặt tạm + Regenerate). Giờ chỉ sửa đúng dòng.
- Thanh trạng thái hiện thời gian: tổng / mở ngầm / Revit nạp vào dự án. CHỜ Sếp thử trong Revit và gửi số đo. CHƯA đo thật.

## 0a001. Đổi Category trực tiếp trong Tổng Hợp Family (Version 117)
- Sếp chốt bản xem trước `PreviewStudio/HDTool_FamilyDoiCategory.html`.
- `Source/FamilyCategoryService.cs` (mới) + khung "Đổi Category" trong `FamilyPaletteForm` (khung 3D còn 200px, bảng thông số 112px). Sửa kèm: thanh cuộn ngang thừa ở cột phải; Làm Mới khi đang lọc không còn làm mất Family khỏi danh sách.
- Kiểm tra: KiemTra ĐẠT, build 117 0 lỗi, chụp form ngoài Revit đúng. CHƯA thử đổi Category trong Revit thật (đối tượng đã vẽ, Workshared, cặp Category bị từ chối).

## 0a000. Mọi Family đã load đều xem 3D xoay được (Version 116)
- Lỗi: Type chưa kích hoạt / chưa đặt -> `symbol.get_Geometry` rỗng -> chỉ hiện ảnh tĩnh ("Family không có hình khối 3D").
- `FamilyPaletteService.GetSymbolGeometry`: thêm giao dịch tạm (Activate / đặt thử theo `FamilyPlacementType`, tường tạm cho Family gắn tường/mặt) rồi RollBack; gom thêm đường nét (Curve/PolyLine).
- `FamilyMeshViewer.SetGeometry(tri, lines)`: vẽ đường nét; Family 2D (Tag) -> ảnh xem trước xoay như tấm phẳng.
- Kiểm tra: KiemTra ĐẠT; chụp viewer ngoài Revit (ảnh 2D + khung nét) đúng. CHƯA thử trong Revit (đặc biệt: giao dịch tạm trên dự án Workshared, Family gắn trần/sàn, Tag).

## 0a00. Tổng Hợp Family theo giao diện Mac Sáng (Version 115)
- Sếp chê form Tổng Hợp Family xấu, chữ không nổi, ô tìm đen không rõ công dụng.
- `FamilyPaletteForm`: bỏ toàn bộ màu tối cứng -> token `HDToolTheme`; ô tìm thay bằng `HDToolSearchBox` (nhãn "Lọc Family:", gợi ý, Ctrl+F); ComboBox nền sáng; chữ bảng đậm/rõ (Text/Text2), dòng 36px; nút "Đặt Vào Bản Vẽ" tự vẽ bo góc đều mọi dòng; tiêu đề khung phải bỏ dấu `&` bị nuốt; thêm phím `F5` làm mới (trước chỉ ghi nhãn).
- Kiểm tra: KiemTra ĐẠT; chụp form thật ngoài Revit bằng thư viện giả `RevitAPIUI` (scratchpad `stubui`) — đúng. CHƯA thử trong Revit.

## 0z. Menu HDTOOL cột trái kiểu Mac (Version 114)
- `HDToolMainForm` dựng lại: cột trái (ô tìm + `HDToolSidebar`: Tất cả / nhóm kèm số lượng / Gần đây) + khung phải (tiêu đề nhóm, dòng View đang mở, danh sách hàng trong khung trắng bo góc). Cửa sổ 860x640, đổi kích thước được.
- Thêm trong `HDToolControls.cs`: `HDToolSidebar` + `HDToolSidebarEventArgs`, `HDToolToolCard.RowStyle/FirstRow`, `HDToolCardGrid.ListStyle`.
- Kiểm tra: KiemTra ĐẠT, build Version 114 0 lỗi; chụp bản dựng lại bằng control thật khớp bản xem trước (Menu thật cần RevitAPIUI nên không mở được ngoài Revit). CHƯA thử trong Revit.

## 0a0. Giao diện MAC SÁNG cho toàn bộ HDTOOL (Version 113)
- Sếp chọn "Mac Sáng" từ `PreviewStudio/HDTool_GiaoDienMac.html`.
- `HDToolTheme`: thêm `HDToolThemeMode.Mac` (mặc định), token Mac qua `Pm(...)`, `IsMac`.
- `HDToolBaseForm.ApplyMacChrome()`: cửa sổ không viền + thanh tiêu đề tự vẽ 3 nút tròn, kéo/phóng to/đổi kích thước, bo góc Win11.
- `.agents/tools/KiemTra.ps1`: bỏ báo nhầm "Form không kế thừa HDToolBaseForm" ở chính lớp HDToolBaseForm.
- Kiểm tra: build 0 lỗi; chụp PrintWindow (Ống Gió, Menu, hộp thoại nhỏ) đúng. CHƯA thử trong Revit thật (kéo cửa sổ, đổi kích thước, các form tự vẽ màu tối cứng như Tổng Hợp Family).


## 0a. Tổng Hợp Family đã load + xem trước 3D xoay được (Version 112)
- Sếp duyệt bản xem trước `PreviewStudio/HDTool_FamilyPalette_v2.html`.
- Bảng: mỗi dòng = 1 Family; cột `Số Type`; bỏ hẳn đếm số lượng trên bản vẽ (cột Đã Vẽ, ô lọc, vòng đếm FamilyInstance). Chọn Type ở `cboTypes` khung phải.
- `Source/FamilyMeshViewer.cs` (mới): khung 3D tự vẽ, xoay/phóng/dời bằng chuột; lưới lấy bằng `FamilyPaletteService.GetSymbolMesh` trong ExternalEvent; Family không có hình khối -> ảnh `GetPreviewImage`.
- Kiểm tra: biên dịch 0 lỗi; dựng thử khối hộp ngoài Revit đúng hướng Z lên. CHƯA thử trong Revit thật (hình khối Family thật, tốc độ với Family nặng).


## 0b. Đợt 2: cửa sổ Khối Lượng Ống Gió (Version 111)
- `Source/DuctQuantityView.cs` (mới): toàn bộ giao diện v2, không phụ thuộc Revit; `DuctQuantityForm.InitializeComponent` viết lại chỉ để gắn sự kiện vào control của View
  (logic quét / lọc / làm sáng / đặt Sheet giữ nguyên; 3 RadioButton phạm vi giữ ẩn, đồng bộ với nút phân đoạn qua `SyncScopeView`).
- Số liệu 4 ô cập nhật trong `FilterAndDisplayItems` (`_view.SetTotals`), dòng thông tin `UpdateInfoBar()`.
- Control mới trong `HDToolControls.cs`: `HDToolStepBar`, `HDToolSegmented`, `HDToolChipToggle`, `HDToolSwitch`, `HDToolKpiCard`, `HDToolCardPanel`, `HDToolEmptyState`; icon nhỏ trong `HDToolIcons`.
- `HDToolTheme`: `SafeSkin` (lỗi 1 control không dừng cả Form, ghi `SkinErrors`); ComboBox nền tối dùng `FlatStyle.Standard` + `DarkMode_CFD`.
- Kiểm tra: build 0 lỗi 0 cảnh báo; chụp `PrintWindow` cửa sổ Ống Gió (có dữ liệu mẫu + chưa có dữ liệu) dựng bằng đúng `DuctQuantityView`.
  Chưa thử trong Revit thật (quét vùng, chuyển phạm vi, đặt Sheet).

## 1. Công việc vừa hoàn thành — Giao diện TỐI CAO CẤP, đợt 1 (Version 110)
- Bản xem trước đã duyệt: `PreviewStudio/HDTool_GiaoDienMoi.html` (3 phong cách; Sếp Hồ chốt **Tối Cao Cấp**).
1. **`Source/HDToolTheme.cs` viết lại**: chế độ `Premium` (Tối Cao Cấp) mặc định + giữ `Drafting` / `Blueprint`; màu nhận diện từng công cụ `ToolColor`;
   chuyển nền tối tự động cho mọi Form cũ (ô nhập, danh sách, bảng, tab, menu chuột phải, dải đầu chuyển màu); xử lý màu đổi lúc chạy
   (`ForeColorChanged`, `BackColorChanged` của nút, `CellFormatting` của bảng); thanh tiêu đề & thanh cuộn tối (`HDToolNative`).
2. **`Source/HDToolControls.cs` (mới)**: `HDToolHeader` v2, `HDToolSectionLabel` v2, `HDToolButton` (bo góc), `HDToolToolCard`, `HDToolCardGrid`,
   `HDToolSearchBox`, `HDToolInfoBar`, `HDToolPill`, `HDToolRecent`. Đã bỏ `HDToolToolRow`, `HDToolTickPanel`, `HDToolStatusText` (v109).
3. **Menu HDTOOL v2** (`HDToolMainForm`): thẻ 2 cột theo nhóm, ô tìm (bỏ dấu), dùng gần đây, phím 1–9, Ctrl+F, Enter mở kết quả đầu.
4. **Icon Ribbon**: điểm nhấn mang màu riêng của từng công cụ (`HDToolIcons.Ribbon`).
5. **Kiểm tra**: build 0 lỗi 0 cảnh báo; chụp bằng `PrintWindow` ngoài Revit: Menu v2 (dựng lại bằng control thật), 5 Form cũ ở nền tối, bảng icon.
   Thanh tiêu đề tối hoạt động. Form cần RevitAPIUI (Menu thật, Ống gió...) chưa xem được ngoài Revit.

## 1a. ĐỢT TIẾP THEO (chưa làm)
- ~~Đợt 2 — Khối Lượng Ống Gió~~: ĐÃ XONG (Version 111, xem mục 0).
- **Đợt 3 — Căn Chỉnh Grids / Level** (`CropAlignOptionForm` / `GridCropForm`): stepper − / +, mức có sẵn, la bàn hướng, công tắc, sơ đồ kích thước sống.
- Sau đó lần lượt các Form còn lại (Xuất Danh Mục, Xuất CAD, Family Palette, Thống Kê Ống Nước...).

## 1b. Công cụ kiểm tra nhanh
- `.agents/tools/KiemTra.ps1`: biên dịch thử ra TEMP (không tăng Version, không deploy) + quét lỗi cấm (IntegerValue, emoji, mojibake,
  đường dẫn cứng, Form không kế thừa `HDToolBaseForm`...) trên file .cs thay đổi so với `main`; thêm `-All` để quét toàn bộ.

## 2. Việc còn tồn
- Chưa thử trong Revit thật: Menu v2 (đặc biệt mục Ống gió qua PostCommand), các Form lớn ở nền tối và DPI 125/150%;
  Form có vẽ tay màu sáng trong `Paint` riêng (vd. Family Palette, MepQuantityInspector) có thể còn mảng sáng.
- Form Sửa Số Hiệu Hàng Loạt (`BatchEditSheetNumberForm`) bị tràn mép phải — lỗi có từ trước, chưa sửa.
- Từ báo cáo rà soát (mức trung bình): gộp 3 kiểu ExternalEvent handler; bỏ đường dẫn cứng `c:\Users\Nguye\...`; `OnViewActivated` tự mở Transaction;
  362 `catch {}` rỗng; đóng Form khi `DocumentClosing`; dọn `HDTOOL_old_*.dll`; xóa code chết CHECK VAR PLUMBING; bản build .NET 8 cho Revit 2025+.
- Tài liệu: `HUONG_DAN_SU_DUNG.md` (còn ghi Version 84/85), `README.md` (Version 37), gộp `GEMINI.md`/`AGENTS.md`.

## 3. File liên quan
- `Source/HDToolTheme.cs`, `Source/HDToolControls.cs`, `Source/HDToolIcons.cs`, `Source/HDToolExternalEvent.cs`, `Source/HDToolMainForm.cs`, `Source/App.cs`
- `PreviewStudio/HDTool_GiaoDienMoi.html`, `PreviewStudio/HDTool_PreviewStudio.html`
- `SKILL.md`, `.agents/skills/hdtool/SKILL.md`, `VERSION.txt`
