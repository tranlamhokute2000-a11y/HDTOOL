---
name: hdtool-cad-duct
description: Quy trình chẩn đoán, sửa lỗi và kiểm tra hồi quy công cụ Dựng Ống Gió Từ CAD của HDTOOL (CadToDuct) — đọc nhật ký quét / dựng, chạy lại đúng dữ liệu Revit ngoài Revit, bộ bản vẽ mẫu và các bẫy đã gặp.
---

# Skill: Dựng Ống Gió Từ CAD (CadToDuct) — Chẩn Đoán & Kiểm Tra Hồi Quy

Quy tắc nhận diện / dựng (hiện trạng) nằm trong `SKILL.md` gốc, mục Panel 2 -> `CadToDuct`. Skill này là **cách làm việc** khi Sếp báo "tool vẽ sai / thiếu / thừa ống".

## 1. Ý muốn của Sếp (đã chốt, không hỏi lại)
- Mọi tay nhánh dựng bằng **chân rẽ (TakeoffTap)**, kể cả chỗ chia chữ Y: ống lớn đi thẳng, nhánh gắn vào sườn. Không chạc 3, không chạc Y.
- Ghi chú kích thước (`OAD 500x350: EI60`, `SAD:400x250`...) là ký hiệu của ống gần nó; đoạn không có ghi chú thì **lan truyền** từ tuyến nối với nó.
- Khung có gạch chéo = **ống trục đứng**, cao bằng **1 tầng** (tầng đang chọn -> tầng kế trên).
- Đường dẫn ghi chú, ký hiệu van, miệng gió, khung chú thích **không phải ống**.
- Kích thước ống: theo ghi chú WxH gần ống, đoạn không ghi chú **lan truyền** từ tuyến nối (Sếp chốt 2026-12-08). **Côn, cút, van đặt đúng vị trí trên bản vẽ thiết kế**: van từ chữ NRD / MFD / FD / VCD + hình van (vạch cắt ngang ống, hộp van), hộp van không phải ống (V169 `LocateDampersOnDucts`).
- **Chữ kích thước ống CHỈ dạng WxH** (Sếp chốt 2026-12-08, V171 `CadDwgExtractor.TryParseDuctSizeNote`): trước số chỉ được mã hệ ống tận cùng D (SAD / OAD / TEAD...) hoặc KT; sau số được cao độ / EI / T/A. Tên miệng gió `2xEAG-350x350`, cửa gió `FAL-800x250` / `EAL-...`, chữ có L/S, CMH, Pa, W/ -> KHÔNG phải kích thước ống. **Nhìn hình trước, layer sau**: block khung chữ nhật chứa chữ / thuộc tính (khung tên quạt `KHUNG V` / `KHUNG I` ghi EAF-.. + L/S-Pa, ô cảm biến nhiệt `CBND` chữ "T") = `AnnotationBox` bất kể layer -> nét bên trong không thành ống.
- **MỌI Y gió = ống thẳng + côn + chân rẽ** (Sếp chốt 2026-12-08, áp mọi trường hợp, V172): thân Y bị đọc thành ống ngắn mập -> `RemoveJunctionGapFakes` bỏ; ống chính kéo thẳng qua chân rẽ rồi mới tới côn (`ExtendMainDuctsForTaps`). Kiểm tra vị trí đầu ống sau căn: `HDT_DAU=x,y,r` (mm) trước `ChayLai.ps1 -Case <tên>` -> dòng `DAU-ONG` trong `ket-qua\run.log`. `HDT_DWG=1`: đọc thẳng DWG (có cung tròn) thay nhật ký quét. `HDT_NOY=1`: tắt luật thân Y để so. Revit gộp ống + côn vẽ liền thành 1 hình 6 đỉnh, DWG thì tách -> kết quả 2 chế độ có thể khác; `SplitDuctTaperPolygons` (V173, dòng `TACH-ONG-CON`) tách lại.
- Chỗ không chắc là ống gió thì **không dựng**, tô hồng "CẦN XÁC NHẬN" để Sếp hỏi lại; bấm dòng là view Revit nhảy tới chỗ đó (V168, `AssessDuctConfidence` + `ZoomRevitToSelectedRows`).

## 2. Môi trường thử thật
- Sếp thử trên **Revit 2025.5** (`%APPDATA%\Autodesk\Revit\Addins\2025\HDTOOL\HDTOOL.dll`), dù mã build theo API 2024. Máy thường mở cả Revit 2024 lẫn 2025: xem tiến trình `Revit.exe` trước khi kết luận.
- Journal: `%LOCALAPPDATA%\Autodesk\Revit\Autodesk Revit 2025\Journals\journal.NNNN.txt`.
  - `Execute external command:...HDTool.<Lệnh>` = giờ chạy lệnh (UpdateToolCommand, CadToDuctCommand...).
  - `"Transaction Successful" , "HDTOOL - Tạo Ống Gió Thẳng"` = **mỗi dòng là 1 lần bấm dựng**; đếm để phát hiện dựng chồng.
  - `TaskDialog "..."` = nội dung báo cáo sau dựng. `ID_BUTTON_DELETE` = Sếp xoá.
  - Journal ghi trễ: vừa thao tác xong có thể chưa thấy, đọc lại sau vài giây.
- **Sau "Cập nhật Tool", cửa sổ công cụ mở từ trước vẫn chạy mã cũ.** Phải đóng (ESC) và mở lại từ Ribbon; không chắc thì đóng hẳn Revit. Dấu hiệu chạy bản mới: thời gian `CadDuct_scan.log` mới hơn giờ build, hoặc có dòng mới của nhật ký (`TRUC-DUNG`, `CAT-TAI-TRUC`...).

## 3. Chẩn đoán — luôn theo thứ tự này
1. Đọc `%LOCALAPPDATA%\HDTOOL\Logs\CadDuct_scan.log` (dòng đầu = giờ quét + tên DWG trong `DIAG`). So `STAGE|truoc-loc` -> `sau-loc` -> `cuoi` để biết **bước nào** làm mất / sinh ra đoạn đó.
2. Lấy nét quanh chỗ lỗi bằng toạ độ trong ảnh Sếp gửi: lọc `POLY|`, `LINE|`, `NOTE|`, `ZONE|` theo khung x/y (mm). Nhìn nét thật trước khi đoán (ví dụ: 2 đường dẫn song song cách 975mm = "ống 975").
3. Đọc `CadDuct_build.log`: "Chưa dựng được" + lý do từng chỗ Revit từ chối.
4. `TaoDuLieu.ps1 -KemNhatKyQuet` cho bản vẽ đó, tái hiện bằng `ChayLai.ps1` (mục 4), sửa, rồi chạy hồi quy cả bộ (mục 5). Chưa tái hiện được thì thêm nhật ký và nhờ Sếp quét lại, không đoán.

## 4. Chạy lại ngoài Revit (không cần mở Revit) — `.agents\tools\cad-duct-replay\`
- **Một lệnh**: `powershell -ExecutionPolicy Bypass -File .\.agents\tools\cad-duct-replay\ChayLai.ps1` (thêm `-Case tes2` để chạy 1 bản vẽ). Tự biên dịch HDTOOL từ `Source` vào `%TEMP%\HDTOOL_Replay` (không tăng Version, không deploy), tự tạo bản trích chữ offline từ `CadDwgExtractor.cs` hiện tại, chạy từng bản vẽ trong `data\`, so `ket-qua\lienket.txt` với `chuan_lienket.txt` -> in `KHOP CHUAN` hoặc từng dòng khác. Có dòng khác thì thoát mã 1.
- Kết quả mỗi bản vẽ: `data\<ten>\ket-qua\run.log` (danh sách ống theo bước `truoc loc` / `sau loc` / `cuoi`, `DUONG-DAN`, `KHOI-PHUC`, `CAT-TAI-TRUC`, `ONG-DUNG`), `lienket.txt`, `mat-bang.png` (nét CAD + ống + phụ kiện + ghi chú), `xem-truoc-3d.png` (đúng cửa sổ xem trước của tool).
- **Thay đổi kết quả là cố ý** (đã xem hình, giải thích được từng dòng khác): chạy lại với `-LuuChuan` để lưu làm chuẩn mới.
- **Thêm bản vẽ mới**: `TaoDuLieu.ps1 -Dwg "<đường dẫn.dwg>" -Ten <tên ngắn> [-KemNhatKyQuet]` -> chép DWG ra thư mục tạm, `accoreconsole` + `dump.lsp` -> `lines.txt`, `CadDwgExtractor.RunAcCoreExtraction` -> `cache.txt`; `-KemNhatKyQuet` chép `CadDuct_scan.log` mới nhất (Sếp vừa quét đúng bản vẽ đó). Kiểm tra `mat-bang.png` rồi `ChayLai.ps1 -Case <tên> -LuuChuan`.
- Có `CadDuct_scan.log` trong `data\<ten>` -> chạy bằng **đúng nét + ghi chú + vùng loại trừ Revit đã đọc** (POLY/LINE qua `SplitPinchedPolyline` + `AddPolylinePart`, bỏ các vòng dựng lại từ LINE ở cuối danh sách POLY; NOTE tách W/H bằng regex, `LDR=` -> `LeaderArrowPoint`; ZONE). Không có -> dùng `lines.txt` / `cache.txt` từ DWG.
- File: `MoPhong.cs` (pipeline — **thêm / đổi bước trong `AnalyzeCadDuctNetwork` thì phải sửa theo ở đây**, gọi hàm `private static` qua reflection), `DocNet.cs` (đọc `lines.txt`, đi block lồng nhau, dựng nét như `CollectGeometryRecursive`), `dump.lsp`, `ChupForm.cs` (`%TEMP%\HDTOOL_Replay\ChupForm.exe <ảnh.png>`: dựng `CadToDuctForm` không cần UIDocument bằng `GetUninitializedObject` + constructor `HDToolBaseForm` + `InitializeComponent`, đo bảng và chụp).
- `data\<ten>\` có trên GitHub (Sếp cho phép đưa công khai 2026-11-28): `banve.dwg` (bản gốc), `lines.txt`, `cache.txt`, `CadDuct_scan.log`, `chuan_lienket.txt`; chỉ `ket-qua\` bị bỏ qua. Máy mới: `git pull` là chạy `ChayLai.ps1` được ngay.
- Revit 2025 API cần .NET 10 (`dotnet exec --runtimeconfig`, `net10.0-windows` + `Microsoft.WindowsDesktop.App 10.0.0`); công cụ mặc định dùng API 2024 trên .NET 4.8 là đủ cho nhận diện.

## 5. Bộ bản vẽ hồi quy (`ChayLai.ps1` chạy cả 3 sau mỗi lần sửa)
| Tên trong `data\` | Bản vẽ gốc | Nguồn chạy lại | Chuẩn hiện tại (Version 130) |
|---|---|---|---|
| `tes` | `C:\Users\Nguye\Downloads\tes.dwg` (SAD 400x250/400x150, hộp VCD/FD, TEAD 200x150) | nhật ký quét Revit 14:33 | 23 ống = 20 ngang + 3 trục, 20 liên kết |
| `tes2` | `C:\Users\Nguye\Downloads\tes 2.dwg` (OAD EI60, 2 chỗ chia Y, 16 trục) | nhật ký quét Revit 16:23 | 61 ống = 45 ngang + 16 trục, 58 liên kết |
| `tang1` | `M:\2026. Dự án Xuân La\ADD_REVIT\HVAC TẦNG 1.dwg` | DWG | 39 ống = 35 ngang + 4 trục, 30 liên kết (V169: hộp VCD 150x150 thành van) |
| `ongio01` | `mau ban ve ong gio_01.dwg` (thư mục dự án; M-EAD/M-OAD) | nhật ký quét Revit 15:06 (2026-12-08) | **chưa có chuẩn** (V171: 57 ống, 37 liên kết, 20 cần xác nhận — bỏ 42 ống giả từ khung tên quạt / ô cảm biến T, bỏ 11 chữ tên cửa gió; 7 côn vẽ dùng được; chưa soát từng ống) |

- `ket-qua\van.txt`: van đọc được, vị trí, ống chứa, cách tìm (vạch / hộp / điểm chiếu); `mat-bang.png` vẽ van bằng vòng tròn hồng. V169: tes 11/11, tang1 12/13, ongio01 6/13 (7 không có ống đôi quanh: hộp MFD trên nét đơn, FD lẻ). tes2 0/16 chỉ ở chạy lại (nhật ký quét lệch toạ độ DWG), trong Revit không lệch.
- `ket-qua\phukien.txt`: côn / cút vẽ sẵn, `NOI` (đã gắn vào liên kết) / `CHUA-NOI`; dòng `CON-VE:` khi chạy = côn nối mới (A: giữa 2 ống, B: thân thiết bị giữa 2 côn). ongio01 còn chưa nối: cổ miệng gió 150/100, vùng ống thải 8402/8490 (cổ 450 vs ống 650), 3576 450/300, 30648 500/450. Cút không thử được ngoài Revit (nhật ký quét không có ARC).
- Xem gần 1 vùng: đặt biến `HDT_ZOOM=x0,y0,x1,y1` (mm) trước `ChayLai.ps1 -Case <tên>` -> `ket-qua\zoom.png`.
- Mỗi bản vẽ còn ghi `ket-qua\xacnhan.txt`: điểm tin cậy + lý do từng ống, `CAN-XAC-NHAN` = không tự dựng. V169: tes 0, tes2 0, tang1 3/39, ongio01 V171 20/57 (đoạn ngắn lẻ không ghi chú; cụm 3 nét 3805x667 cũ là khung tên quạt, đã bỏ). Đổi điểm / ngưỡng thì xem lại file này.

- So **liên kết theo toạ độ**, không chỉ đếm số ống. Mọi dòng khác chuẩn phải giải thích được trước khi `-LuuChuan`.
- Bản vẽ trong Revit lệch toạ độ so với DWG (tes 2: dx 45294, dy -2579mm) -> so Revit với kết quả từ DWG phải trừ độ lệch; vì vậy bản vẽ đã có nhật ký quét luôn chạy bằng nhật ký quét.

## 6. Bẫy đã gặp (đừng lặp lại)
- `CadDuctSegment.Length` là **mm**, toạ độ XYZ là **feet**.
- Revit có thể **gộp nhiều hình nối nhau thành 1 PolyLine**; DWG thì vẫn là hình rời -> lỗi chỉ thấy trong Revit (mất SAD 400x250).
- Nhật ký quét **không ghi cung (ARC)**; Revit cũng thường không nhận được phụ kiện chữ Y vẽ cong -> phải xử lý được cả khi không có hình phụ kiện.
- Block xref kiến trúc lớn từng bị coi là vùng loại trừ, xoá sạch ống tầng 1 (giới hạn 8000mm).
- Ống vẽ xuyên vào khung trục đứng: gạch chéo nằm trong đầu ống làm cả đoạn bị lọc là hình giả.
- 2 đường dẫn ghi chú song song bị ghép thành ống (975x350, 2550 thiếu H).
- Nhiều ống cùng đạt dung sai -> phải chọn "khớp nhất", không lấy ống xét sau cùng.
- Sửa quy tắc rộng tay (nới khe, bỏ điều kiện liên kết) phải kèm điều kiện chặn: ví dụ nhánh đã là chân rẽ của ống khác thì không gắn thêm (tầng 1 từng bị gắn trùng).
- Bấm dựng nhiều lần = nhiều lớp ống chồng nhau; tool đã chặn, nhưng sau khi **quét lại** thì không nhận ra ống cũ.
- Đổi `ClientSize` lúc `InitializeComponent` không làm control neo (Anchor) giãn theo; phóng to trong `OnLoad`.
