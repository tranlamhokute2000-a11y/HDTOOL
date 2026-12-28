# HƯỚNG DẪN SỬ DỤNG BỘ ADD-IN HDTOOL (REVIT)

---

## 1. GIỚI THIỆU TỔNG QUAN

> **Ribbon HDTOOL (Version 177) xếp theo đầu mục**, theo trình tự làm việc:
> - **Xây Dựng**: Dựng Lưới Trục Từ CAD, Tổng Hợp Family 3D.
> - **Cơ Điện**: Dựng Ống Gió / Ống Gas / Ống Cấp Nước / Ống Thoát Nước Từ CAD; Thống Kê Ống Nước, Khối Lượng Ống Gió.
> - **Trình Bày Bản Vẽ**: Căn Chỉnh Grids / Level, Tự Động Crop View, Cỡ Đầu Trục Theo View, Căn Chỉnh Mặt Cắt, Chụp Ảnh Khung Nhìn; Xuất Danh Mục Bản Vẽ, Cập Nhật Danh Mục; Xuất CAD Quy Đổi Layer.
> - **Hệ Thống**: Menu HDTOOL, Cập Nhật Tool.
>
> Menu HDTOOL chia nhóm giống Ribbon. Sau khi cài bản mới phải tắt và mở lại Revit thì Ribbon mới xếp lại.

**HDTOOL (Version 151)** là bộ công cụ chuyên nghiệp toàn diện dành riêng cho Autodesk Revit (hỗ trợ đa phiên bản: Revit 2024, 2025, 2026, 2027...), phục vụ đắc lực cho Kỹ sư MEP và Kiến trúc sư:

> [!NOTE]
> **ĐẶC QUYỀN TRẢI NGHIỆM TỰ DO TRÊN BẢN VẼ & ẤN PHÍM `ESC` THOÁT LỆNH TỨC THÌ (VERSION 84)**:
> Toàn bộ các công cụ của HDTOOL (Dựng Ống Gió Từ Hình Vẽ CAD, Tự Động Crop View, Căn Chỉnh Grids/Level, Thống Kê Ống Nước, Khối Lượng Ống Gió, Xuất CAD Quy Đổi Layer MEP, Xuất/Cập Nhật Danh Mục Bản Vẽ, Menu HDTOOL, Cập Nhật Tool) đều hoạt động ở chế độ **Modeless Dialog 60 FPS** — khi mở bất kỳ cửa sổ nào, kỹ sư **VẪN THAO TÁC HOÀN TOÀN TỰ DO TRÊN BẢN VẼ REVIT** (Pan, Zoom, xoay 3D Isometric, chọn đối tượng, chuyển Tab View/Sheet). Khi không dùng nữa, **chỉ cần ấn phím `ESC` là thoát/đóng ngay công cụ** mà không cần di chuột bấm `Đóng`.

1. **Dựng Mô Hình Hệ Thống Ống Gió 3D Từ HÌNH VẼ CAD Link [CHUẨN KỸ SƯ BIM]**:
   - **Ống + côn vẽ liền nhau (Version 173)**: Ống và côn vẽ sát nhau trên CAD (Revit đọc thành 1 hình) được tách lại đúng thành ống thẳng + côn; cặp côn kẹp quạt được nối qua thân quạt như bản vẽ.
   - **Mọi Y gió dựng thành ống thẳng + côn + chân rẽ (Version 172)**: Chỗ chia Y vẽ cong trên CAD không còn bị bỏ trống hay đọc thành ống giả. Ống lớn chạy thẳng qua chỗ chia, nhánh rẽ gắn bằng chân rẽ, sau chân rẽ mới đặt côn sang ống nhỏ hơn. Áp dụng cho mọi bản vẽ.
   - **Không dựng nhầm ký hiệu thành ống (Version 171)**: Kích thước ống chỉ lấy từ chữ dạng WxH (vd `700x250`, `SAD:400x250`, `OAD 500x350: EI60`). Chữ tên miệng gió / cửa gió (`2xEAG-350x350 W/OBD-228L/S`, `FAL-800x250 W/IS-455L/S`) và lưu lượng quạt (L/S, Pa) không còn bị hiểu là kích thước ống. Khung tên quạt (EAF-B1-Z2-1 / 510 L/S-150PA) và ô cảm biến nhiệt "T" được nhận theo hình (khung chữ nhật có chữ bên trong), không phụ thuộc layer, nên không bị dựng thành ống.
   - **Côn / cút đặt đúng như bản vẽ (Version 170)**: Côn vẽ sẵn trên CAD quyết định đầu ống (mặt lớn / mặt nhỏ) và chiều dài côn trong Revit (nếu Family cho sửa chiều dài). Hai côn quay đầu nhỏ vào nhau (quạt / van hộp nằm giữa) được thay bằng 1 đoạn ống cỡ cổ côn, bảng ghi "Thân thiết bị giữa 2 côn". Sau khi dựng, nhật ký dựng có mục "Vị trí côn / cút so với bản vẽ" ghi độ lệch từng côn / cút (mm).
   - **Van gió đặt đúng vị trí bản vẽ (Version 169)**: Tool đọc chữ ký hiệu van (NRD, MFD, FD, VCD...) cạnh hình van, tìm đúng chỗ hình van trên ống (2 vạch cắt ngang ống / hộp van) và đặt van tại đó; hộp van không còn bị nhận nhầm là ống. Chọn family ở ô **Family Van Gió** (mục 4): để "Tự chọn theo ký hiệu" thì tool lấy family có tên khớp NRD / FD / MFD / VCD (hoặc Non Return, Fire, Volume...). Cột Kết Nối ghi "Van NRD (đúng vị trí bản vẽ)". Van không nằm trên ống nào thì không dựng, có trong nhật ký. Kích thước ống lấy theo ghi chú WxH, đoạn không ghi chú lan truyền từ tuyến nối.
   - **Bấm dòng là Revit nhảy tới chỗ đó + Hỏi lại chỗ nghi ngờ (Version 168)**: Bấm 1 dòng trong bảng "3. Danh Sách" (hoặc dùng phím mũi tên, hoặc chọn ống ở cửa sổ 3D) -> view Revit đang mở zoom ngay tới vùng đoạn ống đó, có dấu tròn hồng ở tâm. Tool tự chấm điểm "đúng là ống gió" theo kinh nghiệm đọc bản vẽ (có ghi chú kích thước, nối vào tuyến ống, bề rộng chuẩn, không phải khung / ký hiệu ngắn). Đoạn điểm thấp hiện **dòng hồng "CẦN XÁC NHẬN"** và **không dựng**; rê chuột vào ô Phân loại xem điểm + lý do. Chọn dòng (Shift / Ctrl để chọn nhiều) rồi bấm **Dựng đoạn đang chọn** (đúng là ống gió) hoặc **Bỏ đoạn đang chọn**; nút **Cần xác nhận kế tiếp (N)** nhảy lần lượt từng chỗ.
   - **Nhận diện mũi tên `QLEADER` / `MULTILEADER` & Đọc đúng `W` trước `H` sau**: Tự động trích xuất cả mũi tên chỉ dẫn (`LEADER` / `MULTILEADER`) gắn với Text `WxH` ở xa ngoài ống (ví dụ `OAD 2200x550: EI60`), tự sửa hướng trục cho đoạn ống cổ ngắn (`Length < Width`, như `647x2200` hay `911x2000`) và ưu tiên gán chuẩn `W` trước `H` sau ngay tại đầu mũi tên chỉ tới.
   - **Tách riêng hoàn toàn các tuyến giao chéo (Crossing Duct Isolation)**: Tự động phân tách các tuyến ống đi ngang qua nhau ở khác cao độ / khác hệ thống / khác màu CAD (ví dụ tuyến dọc `OAD 1700x400` màu Cyan cắt ngang qua tuyến ngang `EAD 1200x300` màu Đỏ), **không gộp chung khi Pick tuyến, không nối nhầm Tap/Cross và không bắt chéo Text WxH**; tự động nối cầu 2 nửa ống đồng trục nếu nét CAD bị cắt ở chỗ đi ngang qua ống khác.
   - **Phân rã Quần ống gió / Chạc Y / Ngã ba thành Ống thẳng + Côn đồng tâm + Chân rẽ đúng chiều CAD & Lọc mũi tên rỗng**: Tại mọi vị trí ngã 3, chạc chia chữ Y / quần ống gió hoặc giật cấp trên CAD (ví dụ `OAD 600x300` + `1000x300` + `OAD 400x250`), Add-in gộp liền mạch ống chủ, nối chuyển size bằng **Côn thu đồng tâm**, đâm nhánh bằng **Chân rẽ `TakeoffTap` tự xoay khớp đúng chiều vát 45° bản vẽ CAD**, ưu tiên sử dụng **Family phụ kiện có sẵn trong Revit**, và bỏ qua hoàn toàn mũi tên chỉ hướng gió không kèm text để bảo toàn 100% ống thật.
   - **Nhận diện đúng 100% Ống Gió & Loại bỏ triệt để đối tượng giả ống**: Tự động nhận diện Hình chữ nhật (Ống gió thẳng), **Cút cong bán kính lớn** (`Arc` đồng tâm & `PolyLine` đến 250 đỉnh), Côn thu đồng tâm, Chân rẽ Tap; đồng thời **tự động loại bỏ không cần chọn Layer**: hộp miệng gió gạch chéo X/V, miệng gió đầu nhánh, khung nét đứt `IAQ`, và thiết bị phòng máy (`ATT`, `MFD`/`OBD`/`NRD`, quạt, Hatch `ANSI37`).
   - **Trích xuất Text `.dwg` chuẩn xác, Đúng thứ tự `W` trước `H` sau & Không mặc định Cao Độ Tim**: Bấm **`🎯 PICK CHỌN HÌNH VẼ TUYẾN ỐNG`** $\to$ Tool đọc Text `WxH` chuẩn **`W` trước – `H` sau** (`EAD 350x300` $\Rightarrow W=350, H=300$), khớp ống **bọc chống cháy EI60**, hiển thị chẩn đoán trong **Live Preview DataGridView**; kỹ sư tự nhập **Cao Độ Tim Hệ Thống (mm)** rồi bấm **`🚀 DỰNG MÔ HÌNH REVIT 3D`**.
2. **Xuất CAD Quy Đổi Layer**: xuất khung nhìn đang mở, nhiều bản vẽ hoặc nhiều khung nhìn ra DWG, mỗi hệ thống MEP về đúng layer, màu, kiểu nét. Cách dùng ở phần riêng bên dưới.
3. **Tự Động Tạo & Căn Chỉnh Crop View (Auto Crop Box) [CƠ CHẾ HIỂU Ý NGƯỜI DÙNG]**: Tự động tính toán Bounding Box 3D bao quanh toàn bộ các đối tượng mô hình có trong View vừa tạo (Sơ đồ không gian 3D, Mặt bằng, Mặt cắt, Viewport trên Sheet), chỉ giữ đối tượng trong phạm vi Crop hiện tại, không dãn to ra trục khác.
4. **Căn chỉnh Lưới trục (Grids)** trên Mặt bằng, Mặt đứng, Mặt cắt & Trang in (Sheet) theo khung **Crop View** theo 4 hướng **Top, Bottom, Left, Right (mm)** cân đối chuẩn xác. Tự động kiểm tra Unhide và kéo các trục bị ẩn / kéo lệch về sát mép bản vẽ.
5. **Căn chỉnh Cao độ (Level)** trên Mặt cắt, Mặt đứng & Trang in (Sheet) theo khung **Crop View** theo 2 đầu **Left, Right (mm)**.
6. **Thống Kê Khối Lượng Ống Gió & Phụ Kiện HVAC (TCVN 5687:2010 / SMACNA)**: Tự động tính diện tích tôn m², nhận diện Cút góc/R, Côn thu đọc chuẩn Parameter Chiều dài $L$ ($200\text{ mm}$), Lượn Z có độ chênh cao $H$, sắp xếp hết toàn bộ ống thẳng từ to đến nhỏ rồi mới đến phụ kiện, giao diện **Modeless Dialog 60 FPS**, **Live Tracking** và **Tự Động Cập Nhật thời gian thực** khi sửa thông số trên Revit.
7. **Thống Kê Khối Lượng Ống Nước & Phụ Kiện MEP**: Bóc cục bộ theo vùng quét, gộp 3 tham số tên phụ kiện phân mảnh làm 1 cột duy nhất, soi sáng 2 chiều (Highlight), kéo thả Schedule vào Sheet.
8. **Quản Lý & Xuất Danh Mục Bản Vẽ (Sheet List)**: Sửa trực tiếp Số Hiệu & Tên bản vẽ (Inline Edit), đổi số hiệu hàng loạt có kéo chuột tăng đuôi giống Excel, xuất PDF gộp, xuất CAD DWG gộp có đầy đủ Khung tên (TitleBlock), xuất Excel và cập nhật 2 chiều từ Excel.
9. **Cập Nhật Tool Nóng (In-Memory Hot Reload)**: Cập nhật DLL và tính năng mới trực tiếp ngay trong khi đang mở Revit mà không cần tắt phần mềm.

---

## PHẦN I: TỰ ĐỘNG TẠO & CĂN CHỈNH CROP VIEW (AUTO CROP BOX) — [MỚI VERSION 62]

Khi người dùng vừa tạo một khung nhìn mới trong Revit (đặc biệt là **View 3D Isometric / Sơ đồ không gian SĐKG** như *SĐKG TRỤC THOÁT BẾP CĂN HỘ PH-5*, Mặt bằng, Mặt cắt... hoặc kéo View vào Sheet tạo Viewport):
Khung viền Crop View mặc định của Revit hoặc Section Box thường rất rộng, chứa khoảng trắng thừa thãi mênh mông, làm bản vẽ bị loãng và tốn diện tích Sheet.

Tính năng **Tự Động Crop View** giải quyết triệt để vấn đề này chỉ với 1 cú click!

```
      +-----------------------------------------------------------+
      |  (Khoảng trắng thừa thãi mênh mông của Crop View cũ)      |
      |                                                           |
      |          + - - - - - - - - - - - - - - - - - - +          |
      |          | [Khung Crop Box Mới Sau Khi Fit]    |          |
      |          |                                     |          |
      |          |       ┌──┐ (Cụm Ống Thoát Nước/     |          |
      |          |       │  └───┐ Thiết Bị Vừa Tạo)    |          |
      |          |       │  ┌───┘                      |          |
      |          |       └──┘                          |          |
      |          |                                     |          |
      |          + - - - - - - - - - - - - - - - - - - +          |
      |                                                           |
      +-----------------------------------------------------------+
```

### Căn Chỉnh Khung Nhìn, một cửa sổ cho Crop, Lưới trục, Level (Version 193)

Bấm **Tự Động Crop View** hoặc **Căn Chỉnh Grids / Level** ở Ribbon **Trình Bày Bản Vẽ** (hoặc trong Menu). Các nút mở cùng một cửa sổ, đúng thẻ của nút đó.

1. **Bên trái:** tích các khung nhìn cần căn. Trang in hiện các khung nhìn trên trang; đang chọn sẵn khung nhìn nào trong Revit thì chỉ tích khung nhìn đó. Bấm Shift để tích cả dải, Ctrl + A để tích hết.
2. **Thẻ Khung Crop:** nhập khoảng chừa quanh đối tượng (mm) hoặc bấm số có sẵn, rồi bấm **Ôm khít**. Đang chọn sẵn đối tượng trong khung nhìn thì khung ôm theo các đối tượng đó.
3. **Thẻ Lưới trục, Level:** nhập khoảng nhô ra ở từng phía. Tích **Ký hiệu**, hoặc bấm vòng tròn đầu trục trên hình, để bật tắt ký hiệu phía đó. Rồi bấm **Căn trục** hoặc **Căn level**.
4. **Chọn trên bản vẽ:** cửa sổ tạm ẩn để chọn, bấm Finish thì căn ngay phần vừa chọn và hiện lại. ESC lúc đang chọn là hủy chọn.

- Kết quả báo ở góc dưới bên trái. Làm sai thì Ctrl + Z trong Revit.
- Đổi sang khung nhìn khác trong Revit rồi bấm lại vào cửa sổ, danh sách tự đọc lại.
- Thẻ Level khi không mở trang in liệt kê cả các mặt cắt đang mở ở tab khác: bỏ tích nếu không muốn căn.
- Số mm và lựa chọn được nhớ cho lần sau, trừ ô "cắt lại cả Section Box" và "Mở rộng khung nhìn mặt cắt theo".

### Thẻ Mặt cắt: co dãn, to nhỏ ký hiệu, hiện vùng Far Clip (Version 210)

Mở mặt bằng (hoặc trang in có mặt bằng) có bật khung Crop, bấm **Căn Chỉnh Mặt Cắt** ở Ribbon **Trình Bày Bản Vẽ** (hoặc trong Menu). Cửa sổ mở thẳng vào thẻ **Mặt cắt**.

1. **Bên trái:** tích các mặt cắt cần làm. Bấm vào tên để chọn mặt cắt đang chỉnh.
2. **Cỡ ký hiệu:** 6 đến 18 mm trên giấy in, gõ số, kéo thanh hoặc bấm 8 / 10 / 12.
   - **Chữ trong vòng tròn:** mặc định ghi đúng tên view mặt cắt (SS-9). Chọn **Tên ở giữa** thì bỏ vạch ngang, **Số / trang in** thì ghi số chi tiết và số trang như Revit. Kiểu chữ lấy theo ký hiệu Section đang có trong dự án.
3. **Nhìn sâu:** chính là Far Clip Offset của mặt cắt đang chọn. Đổi số này thì view mặt cắt trong Revit đổi theo.
4. **Đường cắt dài tới:**
   - **Vùng Far Clip** (mặc định): đường cắt dài đúng bằng vùng nhìn của mặt cắt. Muốn dài thêm thì kéo chấm tròn trên hình hoặc nhập mm cho từng đầu; chỉ mặt cắt đang chọn đổi, trừ khi tích **Áp cho mọi mặt cắt đang tích**.
   - **Khung Crop:** đường cắt chạy hết mặt bằng, nhập khoảng nhô ra ở từng phía. Số âm là lùi vào trong.
5. **Vùng nhìn:** tô nhạt, gạch chéo, chỉ khung hoặc tắt; bốn màu; có thể ghi "Nhìn sâu 3200".
6. Bấm **Căn mặt cắt**. Tool ẩn ký hiệu gốc ở mặt bằng đó rồi vẽ ký hiệu mới, các mặt bằng khác giữ nguyên.

- **Cập nhật lại:** bấm sau khi dời mặt cắt, đổi tên, đổi số trang hoặc đổi tỷ lệ. Ký hiệu tool vẽ không tự chạy theo.
- **Trả về gốc:** xóa ký hiệu tool vẽ và hiện lại ký hiệu của Revit cho các mặt cắt đang tích.
- Ký hiệu tool vẽ không bấm đúp để mở mặt cắt được như ký hiệu gốc.
- **Mở rộng khung nhìn mặt cắt theo:** chỉ tích khi muốn view mặt cắt rộng bằng đường cắt. Bình thường view mặt cắt giữ nguyên.
- Đường cắt gãy khúc và mặt cắt nằm ngoài khung Crop thì tool giữ nguyên.

---

## PHẦN II: CĂN CHỈNH LƯỚI TRỤC (GRIDS) THEO KHUNG CROP VIEW (MM)

Khi trình bày bản vẽ trên Mặt bằng (Floor Plan), Mặt đứng (Elevation), Mặt cắt (Section) hoặc Sheet chứa các Viewport này, khung viền màu trắng là **Crop View**. Các đường lưới trục ngang (như **Y2, Y3, Y4**) và lưới trục dọc (như **X8**) được căn đều, thò ra ngoài khung Crop một khoảng cách tiêu chuẩn:

```
                            [X8] (Top Offset)
                             |
                   +---------+---------+ (Khung Crop View Trên)
                   |                   |
   (Left Offset)   |                   |   (Right Offset)
   (Y4) ===========+===================+=========== (Y4)
   (Y3) ===========+===================+=========== (Y3)
   (Y2) ===========+===================+=========== (Y2)
                   |                   |
                   +---------+---------+ (Khung Crop View Dưới)
                             |
                            [X8] (Bottom Offset)
```

- **Giữ nguyên bảng điều khiển để tinh chỉnh liên tục (Live Tuning)**: Khi bấm nút *Tự động căn chỉnh* hoặc *Pick chọn*, tool lập tức cập nhật vị trí các lưới trục Grids trực tiếp trên màn hình Revit mà **vẫn giữ nguyên bảng điều khiển mở**, đồng thời **hoàn toàn không hiện bảng pop-up thông báo phiền phức**. Người dùng có thể quan sát bản vẽ và thoải mái thay đổi thông số (ví dụ từ 1500 sang 1200, 1000...) rồi bấm căn chỉnh tiếp cho đến khi hoàn toàn ưng ý, khi xong chỉ cần bấm nút *Đóng* hoặc phím `ESC` để tắt bảng.
- **Phía Trên (Top)**: Khoảng cách lưới trục dọc nhô lên trên mép Crop (mặc định: `1500 mm`).
- **Phía Dưới (Bottom)**: Khoảng cách lưới trục dọc nhô xuống dưới mép Crop (mặc định: `1500 mm`).
- **Bên Trái (Left)**: Khoảng cách lưới trục ngang nhô sang trái mép Crop (mặc định: `1500 mm`).
- **Bên Phải (Right)**: Khoảng cách lưới trục ngang nhô sang phải mép Crop (mặc định: `1500 mm`).
- **Bốn phía bằng nhau**: nhập 1 ô, cả 4 phía đổi theo.
- **Tùy chọn bật/tắt Symbol (Bong bóng trục) độc lập ở cả 4 hướng**: Top, Bottom, Left, Right.
- **Tự động Unhide & Khôi phục các trục bị ẩn / kéo lệch từ View trước**:
  - Khi một View bị thiếu trục hoành hoặc trục tung do ở View khác người vẽ đã kéo đầu mút Grid ra ngoài phạm vi hoặc bị ẩn trong View:
  - HDTOOL tự động quét tìm đường tim Grid của công trình đi qua phạm vi Crop View hiện tại.
  - Tự động bật Unhide và kéo 2 đầu mút ôm sát 4 cạnh Crop View của bản vẽ hiện tại kèm đầy đủ ký hiệu bong bóng!

---

## PHẦN III: CĂN CHỈNH CAO ĐỘ (LEVEL) TRÊN MẶT CẮT / MẶT ĐỨNG / SHEET

Khi trình bày mặt cắt hoặc trang in (Sheet) chứa nhiều khung nhìn:

```
       [Đầu Trái] <---- Left Offset (mm) ----> [Khung Crop View] <---- Right Offset (mm) ----> [Đầu Phải + Bubble]
           |                                         |                                            |
   ========+=========================================+============================================( Tầng 17 - 52000 )
   ========+=========================================+============================================( Tầng 16 - 48850 )
```

- Hỗ trợ căn chỉnh **Đồng loạt tất cả các View trên cùng màn hình làm việc hoặc Sheet** chỉ với 1 cú click!
- Bật/tắt ký hiệu đầu tầng (Symbols / Bubbles) độc lập Bên Trái và Bên Phải.
- Giữ nguyên bảng để tinh chỉnh khoảng cách liên tục, nhấn `ESC` để thoát nhanh.

---

## PHẦN IV: THỐNG KÊ KHỐI LƯỢNG ỐNG GIÓ & PHỤ KIỆN HVAC (TCVN 5687:2010 / SMACNA)

Công cụ bóc tách khối lượng chuyên sâu dành riêng cho hệ thống Thông gió & Điều hòa không khí (HVAC):
- **Vị trí nút bấm trên Ribbon Revit**: Tab `HDTOOL` ➔ Panel `Cơ Điện` ➔ Nút **`Khối Lượng Ống Gió`**.
- **Các tính năng đột phá hàng đầu**:

Cách dùng cửa sổ: xem mục **Khối Lượng Ống Gió, Thống Kê Ống Nước, giao diện mới (Version 196)**.

### 4. Phân Biệt Cút Ống Gió (Elbow) Theo Góc Uốn Thực Tế & Bán Kính Cong $R$
- Trích xuất góc uốn thực tế ($90^\circ, 45^\circ, 60^\circ, 30^\circ...$) và bán kính cong $R150$. Tính diện tích m² tôn chuẩn xác theo góc uốn.

### 5. Côn Thu Chuyển Tiết Diện (Transition) Trích Xuất Chiều Dài $L$
- Đọc trực tiếp Parameter kích thước `Length` ($200\text{ mm}$), chiếu theo trục dòng chảy (BasisZ). Cột `Chiều Dài (m)`: $0.20\text{ m}$, Quy cách: `800x250 - 500x250 (L=200)`, Diện tích tôn: $0.45\text{ m²}$.

### 6. Lượn Z Ống Gió (Offset) Trích Xuất Chiều Dài $L$ & Độ Chênh Cao $H$
- Quy cách chuẩn gọn: `250x800 (L=555, H=400)` (bỏ triệt để chữ Chênh). Hiển thị chiều dài $L$ trên cột Chiều Dài.

### 7. Bảng Khối Lượng Sắp Xếp Chuẩn: HẾT ỐNG THẲNG TỪ TO ĐẾN NHỎ $\rightarrow$ MỚI ĐẾN PHỤ KIỆN
- Ống Gió Thẳng luôn đứng đầu bảng từ TO ĐẾN NHỎ $\rightarrow$ Phụ Kiện (Cút, Côn, Tê, Lượn Z) $\rightarrow$ Van Gió $\rightarrow$ Miệng Gió. Đánh số STT $1..N$.

---

## PHẦN V: THỐNG KÊ KHỐI LƯỢNG ỐNG NƯỚC & PHỤ KIỆN MEP

Cách dùng cửa sổ: xem mục **Khối Lượng Ống Gió, Thống Kê Ống Nước, giao diện mới (Version 196)**.

- Tên phụ kiện nằm rải ở 3 tham số được gộp thành một cột.

---

## PHẦN VI: QUẢN LÝ, GOM NHÓM & XUẤT HỒ SƠ BẢN VẼ (SHEET LIST)

1. **Sửa Trực Tiếp Cả Số Hiệu & Tên Bản Vẽ (Inline Edit)**: Nhấn `F2` gõ lại như Excel, đổi tên 2 giai đoạn chống xung đột.
2. **Cây Thư Mục & Gom Nhóm Bản Vẽ (Folder Tree & Sheet Grouping)**: Lọc theo thư mục, kéo thả, điền dải (`Ctrl+D`), sao chép dán nhóm.
3. **Sửa & Thay Thế Số Hiệu Hàng Loạt (Batch Edit Prefix) — [MỚI VERSION 68: KÉO CHUỘT TĂNG ĐUÔI GIỐNG EXCEL]**:
   - **Kéo Chuột Tự Động Tăng Số Đuôi (Excel Fill Handle)**: Trong cột `Số Hiệu Mới`, ô đang chọn có chấm vuông xanh góc dưới-phải. Rê chuột vào chấm xanh, giữ và kéo chuột xuống/lên để tự động tăng dần số đuôi (`/C2/00 -> /C2/01 -> /C2/02...` hoặc `05.1 -> 05.2...`).
   - **Double-Click chấm xanh**: Tự động đánh số tăng dần xuống đến hết danh sách bản vẽ.
   - **Phím tắt `Ctrl+D` / Nút `⚡ Kéo Tăng Đuôi Theo Ô Đang Chọn`**: Quét chọn dải ô và bấm `Ctrl+D` hoặc chuột phải chọn AutoFill để điền tăng dần số đuôi ngay lập tức.
4. **Xuất Gộp Cùng 1 File CAD (.dwg) Duy Nhất Có Đầy Đủ Khung Tên Model / Layout**.
5. **Xuất PDF Native Revit 2024 (.pdf) & Xuất Excel (.xls, .csv)**.
6. **Cập Nhật Danh Mục Từ Excel (Hai Chiều)**.

---

## PHẦN VII: CẬP NHẬT TOOL TRỰC TIẾP / IN-MEMORY HOT RELOAD

- Bấm nút **`Cập Nhật Tool`** trên thanh công cụ HDTOOL: Nạp nóng file DLL mới trực tiếp vào bộ nhớ AppDomain của Revit mà **hoàn toàn không cần tắt Revit hay mở lại dự án**.
- Toàn bộ các nút bấm và tính năng mới lập tức có hiệu lực ngay trong 1 giây!

---

## PHẦN IX: XUẤT BẢN VẼ SANG AUTOCAD & QUY ĐỔI LAYER MEP (MỚI VERSION 85)

Giao diện mới từ Version 194. Mở bằng nút **Xuất CAD Quy Đổi Layer** ở Ribbon **Trình Bày Bản Vẽ** hoặc trong Menu.

1. **Chọn cái cần xuất** ở cột trái: **Đang mở**, **Bản vẽ** hoặc **Khung nhìn**. Tool tự dò các hệ thống ống gió, ống nước, thiết bị có trên đó.
2. **Sửa bảng**: bấm vào tên layer, màu, kiểu nét để đổi. Chọn nhiều dòng (Shift, Ctrl) rồi đổi một dòng là đổi cả vùng. Bỏ tích dòng nào thì hệ thống đó giữ layer của Revit.
3. **Bộ quy đổi**: áp mẫu TCVN MEP hoặc AIA NCS, mở hoặc lưu bộ quy đổi ra file để dùng ở máy khác. **Thêm dòng** cho hệ thống tool không tự dò ra.
4. Chọn thư mục, kiểu tên file, phiên bản AutoCAD rồi bấm **Xuất CAD**.

**Màu theo cả hệ thống (Version 206)**: ống, co, côn, tê, van, miệng gió, đầu phun, bảo ôn, ống đứng, đường tim thuộc hệ nào thì về đúng layer và màu của hệ đó. Máng cáp, ống luồn dây cũng kéo theo phụ kiện. Ghi chú, kích thước giữ màu riêng. Thiết bị có dòng riêng trong bảng.

- Revit chỉ bận lúc xuất DWG. Phần đổi layer chạy ngầm sau đó, khoảng 10 giây mỗi file, trong lúc này vẫn vẽ tiếp được.
- Máy phải có AutoCAD thì mới đổi được layer. Không có thì vẫn xuất DWG, chân cửa sổ báo rõ.
- Mọi phần đã sửa được nhớ cho lần sau, kể cả hệ thống của bản vẽ khác.

---

## PHẦN X: HƯỚNG DẪN CÀI ĐẶT ADD-IN HDTOOL (BỘ CÀI ĐẶT 1-FILE)

Bộ cài đặt HDTOOL được đóng gói thành **1 file `.exe` duy nhất**, độc lập hoàn toàn:
- **Tên file cài đặt**: **`HDTOOL_Setup_Version_85.exe`** (tự động lưu 2 version gần nhất là Version 84 và Version 85).
- **Vị trí lưu trữ**: Tất cả file cài đặt và đóng gói **chỉ sinh ra bên trong thư mục dự án (`c:\Users\Nguye\Desktop\ADDIN REVIT`)**, tuyệt đối không sinh file ra Desktop.
- **Cơ chế lưu trữ 2 Version gần nhất**: Hệ thống tự động lưu giữ **đúng 2 version mới nhất** (hiện tại là `Version 84` và `Version 85`), các version cũ hơn tự động xóa sạch.

### Cách sử dụng bộ cài đặt:
1. Gửi duy nhất 1 file **`HDTOOL_Setup_Version_85.exe`** qua Zalo, Drive, USB hoặc Email.
2. Nhấp đúp chuột vào file **`HDTOOL_Setup_Version_85.exe`**.
3. Cửa sổ cài đặt HadoMEE mở ra, tự động phát hiện phiên bản Revit trên máy (Revit 2024, 2025, 2026, 2027...).
4. Bấm nút màu đỏ: **`🚀 CÀI ĐẶT ADD-IN HDTOOL`**. Báo "Cài đặt thành công" là xong ngay trong 1 giây!

## Tổng Hợp Family 3D, giao diện mới (Version 198)

1. Bên trái lọc theo chuyên ngành và từng Category. Ô tìm nhận tên, size, không cần dấu.
2. Chọn dòng để xem hình 3D: kéo để xoay, lăn chuột để phóng, có nút nhìn từ trên, trước, bên.
3. Bấm đúp hoặc Enter để đặt vào bản vẽ. Có ô tích để ẩn cửa sổ trong lúc đặt.
4. **Đổi Category**: chọn một hoặc nhiều family (Shift, Ctrl), chọn Category mới, bấm Đổi rồi xác nhận. Mọi Type và đối tượng đã vẽ đổi theo, thông số giữ nguyên. Tag, ký hiệu chú thích và Family In-Place không đổi được. Nếu Revit từ chối, tool hiện lý do.

## Chọn nhiều dòng trong bảng kiểu Excel (Version 147, mọi bảng của HDTOOL)
- **Shift + bấm**: chọn liền một dải dòng (từ dòng đang đứng tới dòng bấm). **Ctrl + bấm**: thêm / bớt từng dòng. **Ctrl + A**: chọn tất cả.
- **Bấm ô tích** của một dòng nằm trong vùng đang chọn -> tích / bỏ tích **cả vùng**, vùng chọn vẫn giữ để làm tiếp. **Phím cách**: còn dòng chưa tích thì tích hết, đã tích hết thì bỏ hết. Chuột phải: **Tích / Bỏ tích cho n dòng đang chọn**, **Chọn tất cả dòng**, **Bỏ chọn**.
- Bảng có cột chọn sẵn (Size...): chuột phải -> **Đặt "Size" cho n dòng đang chọn** rồi chọn giá trị. Ô khoá (không sửa được) không bị đổi.

## Giao diện Web Portal (Version 144–146)
- Mọi cửa sổ HDTOOL có **thanh trên xanh đen**: bên trái là logo **HD** và đường dẫn **HDTOOL / Nhóm / Tên công cụ**; bên phải là nhắc **ESC để đóng**, ô **Sáng | Tối** và 3 nút cửa sổ (thu nhỏ, phóng to, đóng — rê chuột vào nút đóng thấy nền đỏ). Kéo thanh trên để di chuyển cửa sổ, nhấp đúp để phóng to, kéo mép để đổi kích thước.
- Dưới thanh trên là đầu trang trắng: icon công cụ, tên, mô tả và các bước thao tác dạng viên (bước xong có dấu ✓ xanh, bước đang làm viền tím).
- Icon trên Ribbon, Menu và trong cửa sổ vẽ kiểu **3D như Revit** (ống tròn, khối hộp có bóng đổ).
- Bấm **Sáng | Tối** để đổi giao diện; các cửa sổ đang mở đổi màu ngay, lần mở sau tool nhớ lựa chọn.
- **Menu HDTOOL (giao diện mới, Version 191)**: bấm vào công cụ là mở. Ô **Tìm công cụ** ở thanh trên: gõ chữ ở đâu cũng được, không cần dấu, Enter mở kết quả đầu, Ctrl+F nhảy vào ô tìm. Cột trái chọn **Tất cả công cụ** hoặc từng nhóm, mục **Gần đây** mở lại công cụ vừa dùng. Phím **1–9** mở nhanh 9 công cụ đầu. Máy chưa có WebView2 Runtime thì mở Menu cũ.

## Dựng cửa kính Mullion, giao diện mới (Version 198)

Mở bằng tab Ribbon **HTOOL ART > Cửa & Vách Kính > Dựng Cửa Kính Mullion**. HTOOL ART nằm chung bộ cài HDTOOL, tab chỉ hiện sau khi mở lại Revit.

1. **Kích thước, chia đố** ở cột trái: khoảng cách cố định (phần lẻ dồn vào ô cuối), số ô chia đều, hoặc danh sách vị trí cách nhau dấu `;` (đố ngang `2400` là đỉnh cửa).
2. **Đặt cửa**: chọn kiểu ở thanh trên (1 cánh, 2 cánh trong 1 ô, 2 cánh gộp 2 ô) và loại cửa, rồi bấm vào ô trên hình. Bấm lại để bỏ. Dự án thiếu cửa thì bấm **Nạp cửa .rfa**.
3. **Bấm phải vào ô**: đổi loại, gộp với ô bên cạnh, tách, thêm đố, chia đôi ô. **Kéo đố** để dời, **bấm phải vào đố** để xóa.
4. **Bấm vào số kích thước** để nhập. Đổi một ô thì ô kế bên tự bù, giữ nguyên tổng.
5. **Hoàn tác** (Ctrl + Z) lùi từng bước trên hình.
6. Bảng dưới hình: chọn nhiều dòng rồi đổi loại cửa hoặc **Bỏ cửa** (phím Delete).
7. **Vị trí**: bấm 2 điểm trên mặt bằng, hoặc chọn tường có sẵn để khoét. Vách ngắn hơn tường thì đặt giữa tường.
8. Bấm **Dựng vách kính**. **Chọn vách vừa dựng** để Revit chọn và phóng tới.

Lựa chọn và các ô cửa được nhớ cho lần mở sau.

## Dựng cầu thang bộ (Version 205)

Mở bằng tab Ribbon **HTOOL ART > Cầu Thang > Dựng Cầu Thang Bộ** hoặc trong Menu HDTOOL.

1. **Kích thước thang**: nhập bề rộng 1 vế, mặt bậc, cao bậc lớn nhất, khe giữa 2 vế. Tool tự chia số bậc theo cao từng tầng, cao bậc thật không vượt số đã nhập.
2. **Hướng lên**: mở mặt bằng, bấm **Vẽ 1 đường theo hướng lên**. Điểm 1 ở giữa bậc đầu tiên (chân mũi tên), điểm 2 theo chiều mũi tên. Đường dài hay ngắn đều được. Lệch dưới 3 độ so với tường hoặc lưới trục thì tool tự nắn thẳng. Trên bản vẽ có **mũi tên cam** chạy theo chuột, ghi góc và báo khi đã nắn.
3. **Trái / Phải**: chọn bên rẽ khi lên tới chiếu nghỉ.
4. **Chiếu nghỉ**: bấm **Vẽ line** (2 điểm) hoặc **Pick line** (nét CAD, line, cạnh tường) để lấy mép ngoài, chiếu nghỉ tự kéo tới line ở mọi tầng. Chưa có line thì dùng ô **Chiều sâu**. **Bỏ line** để quay lại chiều sâu. Chỉ nhận line thẳng; thang thẳng thì luôn nhập chiều sâu.
5. **Bảng tầng**: tích các Level thang dừng. Mỗi cặp Level liền nhau là một tầng, cao khác nhau vẫn tự khớp. Chọn dòng để sửa riêng số bậc hoặc số vế của tầng đó.
6. Cột **Ghi chú** báo bậc cao, bậc hẹp, line chiếu nghỉ quá gần. Dòng đỏ là chưa dựng được, dòng cam là cảnh báo.
7. Bấm **Dựng cầu thang**. Bấm lần nữa khi chưa vẽ lại hướng lên thì tool hỏi rồi thay thang cũ bằng bản mới.

**Nét nổi trên bản vẽ**: vẽ xong, mũi tên cam (hướng lên), nét xanh (mép chiếu nghỉ) và khung thang nét mảnh vẫn hiện trên mặt bằng để kiểm tra trước khi dựng. Đây chỉ là hình phủ, không ghi vào dự án, vẫn zoom / bấm chọn bình thường. Dựng xong hoặc đóng cửa sổ thì tự mất.

**Hình minh họa**: mỗi thông số có mũi tên chỉ đúng chỗ đo. Gõ ô nào thì chỗ đó sáng lên; bấm vào ghi chú để nhảy tới ô nhập. Khung **Chi tiết bậc thang** phóng to bậc và đổi theo số đang gõ. Thước **Độ dễ đi** nằm trong khoảng xanh (600 đến 650) là dễ đi.

**Tùy chọn thêm** có bề dày, loại thang, lan can, khoét sàn, mũi tên hướng lên. Khoét sàn mặc định tắt. Muốn bỏ thang vừa dựng: bấm **Chọn thang vừa dựng** rồi xóa.

## Nhóm Dựng Từ CAD, giao diện mới (Version 197)

Năm công cụ dùng chung một kiểu cửa sổ: **Lưới Trục, Ống Gió, Ống Gas, Ống Cấp Nước, Ống Thoát Nước**. Mở như cũ ở Ribbon hoặc Menu.

1. **Chọn bản vẽ** ở góc trái trên, hoặc **Chọn trên bản vẽ** rồi bấm vào CAD Link trong Revit.
2. **Quét toàn bộ**, **Quét vùng** (kéo khung trên View Revit) hoặc **Chọn tuyến** (bấm một nét ống, tool lấy cả tuyến nối với nó). Đang chọn mà ấn ESC thì kết quả cũ còn nguyên. Lưới trục có **Quét lưới trục** và **Đọc lại DWG**.
3. **Ô bên trái** là thiết lập: layer, cao độ, tầng, hệ thống, loại ống, family. Ô nào tool cũng nhớ cho lần sau.
4. **Chân cửa sổ** ghi việc còn thiếu bằng chữ đỏ. Bấm vào dòng đó, cửa sổ nhảy tới đúng chỗ cần làm. Hết việc thiếu thì nút **Dựng** mới bấm được.
5. **Mặt bằng:** lăn chuột để phóng, kéo để dời, bấm đúp chỗ trống để vừa khung. **2D / 3D** đổi cách nhìn (lưới trục chỉ có 2D). Bấm vào ống thì bảng nhảy tới dòng đó.
6. **Bảng:** Shift, Ctrl, Ctrl + A để chọn nhiều dòng; sửa một ô là ghi cho cả vùng đang chọn; phím cách để tích hoặc bỏ tích. Nút **Bảng sang phải / xuống dưới** đổi chỗ bảng. **Revit phóng theo** đang bật thì bấm dòng nào Revit nhảy tới chỗ đó.
7. Dựng xong mở tab **Kết quả dựng**. Dòng lỗi bấm được sẽ nhảy tới đoạn ống lỗi. Bấm Dựng lần nữa tool hỏi trước để không chồng hai lớp.

- **Cấp nước:** bấm **Chọn trục đứng**, nhập cao độ đầu trục, rồi bấm hoặc kéo khung các đầu ống. Chuột phải vào đầu ống để đổi cao độ, đặt cút chân, chọn hướng cút. Tắt một layer rồi bật lại, size và trục đứng đã đặt vẫn còn.
- **Thoát nước:** hàng nút trên mặt bằng gồm **Cao nhất, Điểm cuối, Đảo chiều, Loại đầu thoát, Thông tắc, Trục đứng**. Dấu **?** đỏ là chỗ hai ống giao nhau, bấm vào để trả lời có nối hay không. Tuyến đang làm tự lưu, mở lại là hiện tiếp; **Làm mới** để bỏ các điểm đã đặt.
- **Ống gió:** đoạn nghi không phải ống nằm ở tab **Cần xác nhận**, đoạn chưa có chiều cao ở tab **Thiếu chiều cao**. Ô kích thước gõ 400x250, hoặc chỉ gõ chiều cao.
- **Ống gas:** chọn Type một lần cho mỗi ghi chú ở tab **Ghi chú và Type**; đoạn riêng thì sửa ở tab **Đoạn ống**.
- **Lưới trục:** hai trục trùng tên thì tool báo để sửa, không tự bỏ tích.

## Khối Lượng Ống Gió, Thống Kê Ống Nước, giao diện mới (Version 196)

Mở như cũ: hai nút ở Ribbon **Cơ Điện** hoặc trong Menu. Hai cửa sổ dùng giống nhau. Đang chọn sẵn ống hoặc khung nhìn trong Revit thì cửa sổ bóc đúng phần đó.

1. **Phạm vi:** View hiện tại, Vùng đã quét hoặc Toàn dự án. **Quét vùng** rồi kéo khung trên mặt bằng; trong View 3D chọn đối tượng rồi bấm Finish; trên Sheet bấm vào khung nhìn. **Quét thêm** để cộng vùng khác.
2. **Lọc:** cây bên trái theo Tầng, Hệ thống, Khu vực (Ctrl + bấm để chọn nhiều nhóm). Hàng loại trên bảng: bấm để ẩn / hiện, bấm đúp để chỉ xem loại đó.
3. **Ống nước:** chọn **Gộp mét dài** hoặc **Từng đoạn**. Ở Từng đoạn, cột Chiều dài là dài một đoạn, dòng tổng đã nhân số lượng.
4. **Cột:** nút **Cột** để ẩn, hiện, kéo đổi chỗ, thêm cột từ tham số Revit, lấy cột giống Schedule có sẵn.
5. **Sửa:** bấm đúp vào ô có gạch chân, Enter là ghi vào Revit. Nhiều dòng: chọn, chuột phải, **Gán giá trị**. Ô ghi "Nhiều giá trị" là các đối tượng trong dòng đang khác nhau, chưa sửa thì tool không đụng tới.
6. **Trên bản vẽ:** bấm dòng nào đối tượng dòng đó sáng. Có Phóng tới, Cách ly, Tắt sáng. **Soi từ Sheet**: mở Sheet, bấm vào một dòng của bảng đã đặt. Tắt sáng hoặc đóng cửa sổ thì màu, nét riêng của đối tượng trở lại như cũ.
7. **Chép bảng, Xuất Excel, Đặt vào Sheet** lấy đúng dòng và cột đang xem. Đặt lại cùng tên thì bảng cũ được cập nhật tại chỗ.

- **Chọn trên Revit thì bóc:** bật lên rồi chọn ống trong Revit, bảng tính theo phần vừa chọn.
- Sửa ống trên bản vẽ thì bảng tự đọc lại sau hơn 1 giây. Bảng quá lớn thì tool chỉ nhắc, bấm **Đọc lại** hoặc F5.
- Schedule của Revit chỉ chứa một loại: ống, phụ kiện hoặc van.

## Cập Nhật Tool, giao diện mới (Version 195)

Mở bằng nút **Cập Nhật Tool** ở Ribbon **Hệ Thống** hoặc trong Menu.

Từ Version 201, một lần cập nhật áp cho cả tab **HDTOOL** và **HTOOL ART**: nút mới ở HTOOL ART tự hiện, không cần tắt Revit. Riêng lần đầu lên từ bản cũ, nếu chưa thấy nút thì bấm **Cập Nhật Tool** thêm một lần.

1. Dòng trên cùng cho biết đang chạy Version nào, đã là bản mới nhất chưa.
2. **File cập nhật** tự tìm bản mới nhất trên máy. Muốn dùng file khác thì bấm **Chọn file**, rồi bấm **Cập nhật**. Không cần tắt Revit.
3. **Cửa sổ HDTOOL đang mở**: cửa sổ báo đỏ vẫn chạy bản cũ. Bấm **Đóng** rồi mở lại từ Ribbon để dùng bản mới. Phần đang làm dở trong cửa sổ đó có thể mất, làm xong hãy đóng.

## Xuất Danh Mục Bản Vẽ, giao diện mới (Version 192)

Mở như cũ: nút **Xuất Danh Mục Bản Vẽ** ở Ribbon **Trình Bày Bản Vẽ** hoặc trong Menu.

1. **Sửa:** bấm đúp vào ô (hoặc F2 để sửa số hiệu), Enter xuống dòng dưới. Giá trị cũ của số hiệu và tên hiện gạch ngang bên dưới. Số trùng báo đỏ và khóa nút Lưu.
2. **Đổi số hiệu hàng loạt:** chọn hoặc tích bản vẽ rồi bấm nút, chọn Thay thế, Thêm hoặc Đánh số. Số mới hiện ngay trong bảng, ưng thì bấm **Áp dụng**.
3. **Nhóm và thứ tự:** giữ chuột ở cột STT rồi kéo. Thả vào nhóm bên trái để đổi nhóm, thả trong bảng để đổi thứ tự. Bấm tiêu đề **Số hiệu** để xếp lại theo số. Chuột phải vào nhóm để tích cả nhóm, đổi tên, bỏ nhóm.
4. **Lưu vào Revit** ghi số hiệu, tên, ngày, người vẽ. Một bản vẽ bị lỗi thì không bản vẽ nào bị đổi, lý do ghi chữ đỏ ngay dòng đó.
5. **Chép bảng, Xuất Excel, Xuất PDF, Xuất CAD** làm theo các bản vẽ đang tích. Từ Version 194, Xuất PDF và Xuất CAD mở ngăn bên phải: chọn gộp 1 file hoặc mỗi bản vẽ 1 file, thư mục, tên file. File gộp đã có sẵn thì tool hỏi trước khi ghi đè.

- ESC đóng ngay, không hỏi. Phần sửa chưa lưu, nhóm, thứ tự và dấu tích được giữ cho lần mở sau; không cần nữa thì bấm **Bỏ phần sửa**.
- Cột Rev do Revit quản lý, sửa ở đây chỉ đổi trong file xuất ra.
- Dự án chưa lưu thành file thì chỉ nhớ tới khi tắt Revit.

## Cập Nhật Danh Mục Từ Excel, giao diện mới (Version 190)

Mở như cũ: nút **Cập Nhật Danh Mục** ở Ribbon **Trình Bày Bản Vẽ**, rồi chọn file Excel.

1. Phần chữ khác nhau được tô sẵn: đỏ gạch ngang là tên cũ, xanh là tên mới.
2. Tích bản vẽ cần đổi. Bấm dòng rồi Shift, Ctrl hoặc kéo chuột để chọn nhiều, bấm ô tích trong vùng chọn là tích cả vùng; phím cách, Ctrl + A và chuột phải đều dùng được.
3. Bấm **Cập nhật ... bản vẽ vào Revit**. Ghi xong cửa sổ vẫn mở; dòng nào Revit không cho đổi thì cột **Trạng thái** ghi rõ lý do.

- ESC đóng cửa sổ. Kéo thanh trên cùng để dời, kéo mép để đổi cỡ, bấm đúp để phóng to. Cỡ cửa sổ và mục đang xem được nhớ cho lần sau.
- Máy chưa có WebView2 Runtime của Microsoft thì tool báo và cho mở giao diện cũ.
- Từ Version 191 Menu HDTOOL cũng dùng giao diện mới; từ Version 198 mọi cửa sổ đều đã chuyển. Riêng hộp nhỏ Chụp ảnh giữ kiểu cũ vì nằm đè lên bản vẽ.

## Chụp ảnh khung nhìn và render (Version 189)

Nút **Chụp Ảnh Khung Nhìn** ở Ribbon **Trình Bày Bản Vẽ**.

1. Hộp nhỏ nổi lên trên bản vẽ, khung cam là phần sẽ có trong ảnh. Xoay, phóng to tới chỗ cần chú ý rồi bấm **Chụp ảnh**. Hoặc bấm **Quét vùng cần chụp** rồi kéo chuột quanh chỗ đó.
2. Cửa sổ ảnh mở ra. Lăn chuột để phóng ảnh, bấm đúp để về vừa khung. Bấm **Render ảnh** để có nắng, bóng đổ, phản xạ. Render chạy nền, vẫn vẽ tiếp được; bấm **Dừng** để lấy ảnh ở mức đang có.
3. Bấm **Lưu ảnh** (Ctrl + S, ra PNG / JPG) hoặc **Chép ảnh** (Ctrl + C) rồi dán vào Zalo, Word, Excel. **Chụp tiếp** để chụp chỗ khác.

- Độ phân giải Full HD, 2K, 4K: đổi xong áp dụng cho lần chụp sau.
- Render chỉ dùng cho view 3D. Mặt bằng, mặt cắt chỉ chụp được. View phối cảnh thì chụp trọn khung camera, không quét vùng.
- Render trong HDTOOL lấy vật liệu theo màu, chưa có vân ảnh. Cần vân thật thì chọn **Mở hộp Render của Revit**.
- **Lưu ảnh** là chép thêm một bản ra thư mục `Ảnh HDTOOL` cạnh file Revit, đổi được.

### Kho ảnh theo dự án (Version 200)

Ảnh chụp và ảnh render tự lưu vào kho, tắt Revit vẫn còn. Mở cửa sổ ảnh lên là thấy lại ảnh của dự án đang mở, mới nhất đứng đầu.

1. Đổi dự án ở ô **Dự án** phía trên dải ảnh.
2. Bấm **Kho ảnh** trên thanh tiêu đề để xem cả kho theo ngày, tìm theo tên, lọc đã render hoặc chưa render.
3. Chọn nhiều ảnh bằng Shift, Ctrl, Ctrl + A rồi bấm **Lưu ra thư mục** (ảnh đã render thì lưu bản render) hoặc **Xóa**. Bấm đúp để mở ảnh.

- Kho nằm ở `Documents\HDTOOL\Kho ảnh`, mỗi file Revit một thư mục. Kho ở trên máy đang dùng, không tự sang máy khác.
- Đổi tên file Revit thì ảnh mới vào thư mục mới, ảnh cũ vẫn xem được trong kho.
- Ảnh đã xóa nằm trong Thùng rác Windows.
- Render lại ảnh cũ được khi dự án đó đang mở. Góc nhìn theo lúc chụp, mô hình theo hiện tại.

## Cỡ đầu trục riêng từng view (Version 188)

Nút **Cỡ Đầu Trục Theo View** ở Ribbon **Trình Bày Bản Vẽ**.

1. Chọn view: **Lấy view đang mở** (đang mở sheet thì lấy hết view trên sheet), **Chọn trên sheet**, hoặc tích trong bảng.
2. Kéo thanh cỡ hoặc nhập đường kính vòng tròn, tính theo mm trên giấy in. Chữ tự to nhỏ theo vòng.
3. Bấm **Áp dụng**. View và sheet không tích giữ nguyên.

- **Cập nhật lại**: bấm sau khi dời trục, đổi tên trục, đổi tỷ lệ view hoặc chạy Căn Chỉnh Grids.
- **Trả về gốc**: tích view rồi bấm, đầu trục gốc của Revit hiện lại.
- Muốn đổi tên trục thì bấm vào đường trục, không bấm vào vòng thay thế.
- Đầu trục có đoạn gấp khúc và trục nằm trong file link được giữ nguyên.

## Mở lỗ tường / dầm cho ống (Version 186)

Nút **Mở Lỗ Tường / Dầm** ở Ribbon **Cơ Điện**.

1. Bấm **Quét chọn ống** rồi quét ống gió, ống nước, máng cáp trên bản vẽ (bấm Finish), hoặc **Lấy cả view**.
2. Nhập **độ hở mỗi bên**: ống chữ nhật nhập ngang và cao, ống tròn nhập 1 số. Ống 500x300, hở 50 / 30 ra lỗ 600x360; ống D114, hở 25 ra lỗ D164. Có thể cộng cả bảo ôn.
3. Xem bảng chỗ xuyên. Bấm dòng thì Revit zoom tới; bấm đúp số độ hở để sửa riêng, đang chọn nhiều dòng thì sửa cả vùng. Dòng cam cần xem lại (lỗ quá cao so với dầm, sát mép dầm, ống dừng trong tường, 2 lỗ đè nhau), tích thì vẫn tạo.
4. Bấm **Tạo lỗ**.

Cấu kiện trong file link có 2 cách:
- **Đặt khối lỗ chờ**: không đụng file link, size và cao độ đáy ghi ở Comments.
- **Cắt lỗ vào file link**: tool hỏi lại, sao lưu file link, cắt, lưu rồi nạp lại. Các lệnh Undo trước đó sẽ mất. Không cắt được file workshared, cloud hoặc khác đời Revit, khi đó tool đặt khối lỗ chờ.

Đổi độ hở rồi chạy lại thì lỗ cũ được cập nhật, không sinh thêm. Tool chưa mở lỗ sàn, lỗ cho ống đứng và phụ kiện (cút, tê) nằm trong tường.

## Dựng lưới trục từ CAD (Version 176)

> Từ Version 197 cửa sổ có giao diện mới, chỗ bấm xem mục **Nhóm Dựng Từ CAD, giao diện mới (Version 197)**. Các bước dưới đây nói theo tên nút cũ; quy tắc nhận diện và dựng không đổi.

- Mở: Ribbon **HDTOOL > Xây Dựng > Dựng Lưới Trục Từ CAD** (hoặc Menu HDTOOL). Cửa sổ không khoá Revit, **ESC** để đóng.
- **1 · Nguồn CAD**: chọn CAD Link (hoặc **Pick CAD** trên bản vẽ) rồi bấm **Quét Lưới Trục**. Lần đầu đọc DWG mất vài giây; file CAD vừa sửa thì bấm **Đọc lại DWG**.
- Tool tự nhận mọi kiểu vẽ lưới trục, bản vẽ đơn vị mm hay mét: bubble tròn (circle, polyline hoặc 2 cung); nét trục chạm, hở hoặc xuyên qua bubble; trục Revit xuất ra chỉ vẽ 2 đầu; bubble nối bằng nét gấp khúc; trục đứng, ngang, xiên, **trục cong** và trục hướng tâm; nét trục cắt nhiều đoạn; lưới trục nằm trong block hoặc **xref** (file xref để cùng thư mục với file CAD chính).
- Trục = **tên nằm trong vòng tròn + nét dài chạy vào**. Chữ trong ô vuông / chữ nhật (tag diện tích, tag phòng) hoặc chữ trần ở đầu nét: không nhận. Không tìm thấy file DWG gốc: tool đọc hình CAD trong Revit, tự đặt tên 1, 2, 3... / A, B, C..., dòng cam để Sếp sửa tên.
- Tự bỏ: tag cửa, ký hiệu thiết bị, cột tròn, dấu mặt cắt / chi tiết (vòng có 2 chữ), tag chạm ống, khung tên (nét đơn lẻ không cắt hệ lưới nào - ghi trong ô kết quả quét).
- **2 · Hệ lưới**: bản vẽ có nhiều mặt bằng thì mỗi mặt bằng là 1 hệ; chọn hệ cần dựng.
- **3 · Thiết lập Revit**: Grid Type (tool tự bật Symbol đầu trục và Plan View Symbols End 1 / End 2 của loại này), cách xử lý tên đã có trong Revit (bỏ qua / thêm hậu tố -CAD), kéo dài thêm mỗi đầu (0 = đúng như CAD), bubble đúng đầu như CAD ở mọi mặt bằng.
- Bảng trục: tích = dựng. **Dòng cam = cần Sếp xác nhận** (trùng tên, 2 đầu ghi khác tên, DIM ghi khác khoảng cách thật, trục đơn lẻ): xem lý do ở cột Trạng thái, sửa tên ở cột Tên trục hoặc tích để vẫn dựng. Bấm 1 dòng hoặc 1 trục trên khung xem trước: Revit zoom tới trục đó.
- Bấm **DỰNG LƯỚI TRỤC REVIT**: Grid cùng tên, cùng vị trí, cùng chiều dài, bubble đúng đầu như CAD. Mọi lựa chọn được nhớ cho lần mở sau.

## Dựng ống thoát nước từ CAD (Version 148)

> Từ Version 197 cửa sổ có giao diện mới, chỗ bấm xem mục **Nhóm Dựng Từ CAD, giao diện mới (Version 197)**. Các bước dưới đây nói theo tên nút cũ; quy tắc nhận diện và dựng không đổi.

Nút **Dựng Ống Thoát Nước Từ CAD** ở Panel Cơ Điện (cạnh nút cấp nước), cũng có trong Menu HDTOOL. Cửa sổ không khoá Revit, ấn **ESC** để đóng.
1. Chọn **CAD Link** (hoặc **Pick CAD**), bấm **Quét Toàn Bộ CAD**. Tool tự chọn layer thoát nước và đoán hệ: **Phân (SP)**, **Thải (WP)**, **Mưa (RWP)**, **Thông hơi (VP)** theo tên layer (NB, NS, NK, NM, NV...) và tiền tố ghi chú (`SP-DN100`, `WP-DN50`...). Sửa hệ ở ô dưới mỗi layer nếu sai.
2. Thẻ **Hệ thống Revit**: chọn Piping System cho từng hệ SP / WP / RWP / VP (tool nhớ cho lần sau). Thẻ **Loại ống & phụ kiện**: chọn Pipe Type ống thoát (cút, tê / Y 45°, côn theo Routing Preferences) và family **xi phông** cho Thoát sàn (không chọn thì Thoát sàn cũng nối 2 chếch 45°).
3. Thẻ **Cao độ & độ dốc**: **Tầng đặt thiết bị (đầu chờ)**, **Cao độ ống ngang tính theo Level** (tự lấy Level dưới: vẽ tầng 2 thì cao độ ống tính theo Level 1, ống dựng với Reference Level 1; đổi được), **độ dốc chung %**, **đỉnh ống đứng / đầu chờ** (mặc định + 500 so với tầng thiết bị), **đáy ống thông hơi VP** (**bắt buộc nhập**, so với Level ống ngang như ống thoát, VP dựng phẳng; để trống thì báo lỗi, không cho Dựng).
   - Thẻ **Loại ống & phụ kiện**: ô **Y 45° nối nhánh** — family Y dùng cho mọi điểm nhập nhánh cùng tuyến, trục đứng, thông tắc (tool tự đặt, không cần sửa Routing Preferences).
   - **Trục đứng thông hơi**: đầu ống VP có ký hiệu trục CAD (vòng tròn) tự thành trục đứng thông hơi Level dưới → Level trên, ống VP ngang nối vào trục bằng chếch 45° + ống bù 100 mm + Y 45° hướng lên tầng trên (chấm xanh "TH" trên hình). Bật / tắt: chế độ **Trục đứng** rồi bấm đầu ống VP, hoặc chuột phải đầu ống VP. Nếu Revit không đặt được Y / tê theo góc, tool tự đặt thẳng family rồi xoay khớp ống ("Y / tê đặt trực tiếp" trong kết quả).
   - **Y 45° nối chếch 45°** (trục đứng, ống đứng thông tắc, VP nối Y): giữa Y và chếch luôn có **ống bù 100 mm**. Tool đo thật chiều dài Y / chếch của family trước khi dựng nên ống bù ra đúng 100 mm. Lỗi Revit báo lúc lưu (mất kết nối, ống đảo chiều) được tool tự xử lý, không hiện hộp thoại, và ghi trong kết quả.
   - Thẻ **Loại ống & phụ kiện**: **Nắp bịt đầu chờ ống đứng** (đặt ở đỉnh mọi ống đứng; mục đầu = nắp theo Routing Preferences) và **Tê nối ống thông hơi (VP)** (VP nối T 90° vào ống thoát; không chọn thì nối Y 45° + chếch 45°).
   - **Mở lại tuyến lần trước**: mọi thiết lập tuyến ống (điểm cao nhất / cuối, đảo hướng, độ dốc riêng, size chọn tay, bật / tắt dựng, loại đầu thoát, thông tắc, trục đứng, trả lời điểm giao) tự lưu theo bản vẽ; mở tool là hiện lại để sửa tiếp và dựng cập nhật. Muốn làm lại từ đầu bấm **Làm Mới**.
   - Nút **Lưu Cấu Hình** (chân form): lưu toàn bộ cài đặt + layer đã tick / hệ của từng layer; lần sau mở form tự áp dụng, không phải cài lại.
   - Mọi lựa chọn (hệ Revit, Pipe Type, xi phông, nắp thông tắc, độ dốc, đỉnh đầu chờ, đáy VP, Level ống ngang, cao độ điểm cao nhất) **tự nhớ cho lần mở sau**.
4. Với **mỗi cụm ống** (nhóm ống nối liền):
   - Chọn chế độ **Điểm cao nhất** trên mặt bằng, bấm vào điểm cao nhất của cụm, nhập **cao độ ĐÁY ống** so với Level ống ngang (ví dụ vẽ tầng 2 cao 3500, ống theo Level 1: 3200), Enter.
   - Chọn chế độ **Điểm cuối**, bấm đầu xả của cụm (ống ngang dừng tại đây).
   - Tool tự suy hướng chảy (mũi tên trên ống) và tính cao độ đáy từng đoạn. Đoạn nào mũi tên sai: chế độ **Đảo hướng**, bấm vào đoạn đó (bấm lại để trả về), hoặc tích cột **Đảo** ở bảng Đoạn ống.
5. **Loại đầu thoát**: đầu ống có block thiết bị CAD được đặt sẵn "Thiết bị (block)". Đầu khác: chế độ **Gán đầu thoát**, chọn loại (Thoát sàn, Thoát xí, Thoát tiểu, Thoát lavabo / chậu, Thoát chậu bếp, Thoát máy giặt) rồi bấm đầu ống; **Bỏ loại** = không dựng ống đứng. Hoặc chọn ở cột **Loại đầu thoát** bảng Đầu ống (Shift / Ctrl chọn nhiều dòng, chuột phải đặt hàng loạt). Chuột phải vào đầu ống trên mặt bằng cũng có menu điểm cao nhất / điểm cuối / loại đầu thoát.
6. Bảng **Đoạn ống**: cột **Dốc %** để trống = độ dốc chung, gõ số để sửa riêng; cột **Đáy đầu → cuối** là cao độ đáy theo chiều chảy. Bảng **Đầu ống**: cột **Đỉnh đứng** để trống = đỉnh chung.
7. Hết lỗi ở tab **Cảnh báo** thì bấm **Dựng Mô Hình Revit 3D**. Ống ngang dựng dốc thật; mỗi đầu thoát dựng ống đứng tim đúng đầu ống CAD, nối ống ngang bằng **2 chếch 45° + đoạn bù 50mm** (ống ngang tự rút ngắn); Thoát sàn nối bằng **xi phông**. Nhật ký: `%LOCALAPPDATA%\HDTOOL\Logs\CadDrain_build.log`.
8. **Thông tắc (Version 149)**: tool tự đặt thông tắc ở đầu tuyến chính thoát xí và thoát sàn của mỗi cụm (nhiều nhánh xí gom vào 1 tuyến thì ở cuối tuyến đó, không phải đầu nối vào trục) và ở các block tên thông tắc / TT / cleanout. Đầu có thông tắc: ống ngang kéo dài thêm 200mm ra phía sau, cuối đoạn là chếch 45° hướng lên + ống 50mm + nắp (chọn family ở ô **Nắp thông tắc**); ống đứng nối vào bằng **Y 45° + 1 chếch 45°**. Bật / tắt từng điểm: chế độ **Điểm thông tắc** trên mặt bằng, cột **Thông tắc** ở bảng Đầu ống, hoặc chuột phải vào đầu ống.
9. **Trục đứng (Version 150)**: điểm cuối của cụm nằm cạnh ký hiệu trục CAD (vòng tròn hoặc block `ONG 114`...) thì tool tự nối vào trục. Trục dựng từ **Level dưới lên Level trên**, cùng size ống cuối; ống ngang vào trục bằng **Y 45° + 1 chếch 45°**. Không nhận ra thì chọn chế độ **Trục đứng**: bấm ▼ điểm cuối để bật / tắt, bấm vào vòng tròn ký hiệu (hoặc chỗ bất kỳ) để đặt trục cho điểm cuối gần nhất; hoặc chuột phải điểm cuối > **Nối vào trục đứng**.
10. **Điểm giao (Version 151)**: thoát nước không nối bằng T vuông góc, nên chỗ 2 ống cùng hệ cắt chéo nhau hoặc nhánh vuông góc mà tool không tự nhận ra (không có block tê / Y CAD) sẽ hiện **? đỏ** và báo lỗi ở tab Cảnh báo. Bấm vào ? (hoặc bấm dòng lỗi) để chọn **Cùng 1 tuyến** (nối Y 45°) hay **2 tuyến tách rời** (đi vượt, không nối); có nút áp cho tất cả điểm còn lại. Ống khác hệ cắt nhau tự hiểu là tách rời.
11. **Ống thông hơi (Version 151)**: đầu ống VP chạm ống thoát tự nối **T**, ống đứng từ ống thoát lên cao độ VP chung — không cần nhập cao độ đầu / cuối cho VP.
12. **Bấm vào lỗi ở tab Cảnh báo** để mặt bằng tự phóng tới vị trí lỗi (vòng cam nhấp nháy).

## Dựng ống cấp nước từ CAD (Version 139–143)

> Từ Version 197 cửa sổ có giao diện mới, chỗ bấm xem mục **Nhóm Dựng Từ CAD, giao diện mới (Version 197)**. Các bước dưới đây nói theo tên nút cũ; quy tắc nhận diện và dựng không đổi.

Nút **Dựng Ống Cấp Nước Từ CAD** ở Panel Cơ Điện (cạnh nút gas), cũng có trong Menu HDTOOL. Cửa sổ không khoá Revit, ấn **ESC** để đóng.
1. Chọn **CAD Link** (hoặc **Pick CAD**), bấm **Quét Toàn Bộ CAD**. Lần đầu tool đọc DWG mất vài chục giây, các lần sau dùng lại.
2. Thẻ **Layer ống → Hệ thống Revit**: tool tự tick layer có ghi chú size ống và đoán hệ lạnh / nóng. Bỏ tick layer không phải ống, đổi hệ nếu sai, thêm layer ở ô **Thêm layer khác**. Hệ Sếp đã chọn cho layer được tool nhớ: lần sau layer đó (hoặc layer cùng loại lạnh / nóng) tự chọn lại hệ lần trước, không về mặc định. Muốn dựng 1 phần: **Quét vùng (Box)** hoặc **Pick chọn tuyến**.
3. Thẻ **Loại ống & van**: ghi chú `d20`, `D25`, `Ø32` = ống **PPR** (ghép theo đường kính ngoài); `DN25` = ống **thép** (ghép theo size danh định). Chọn family van nếu bản vẽ có block van (chưa có thì **Load...**).
4. Kiểm tra bảng bên phải:
   - **Ghi chú**: mỗi size ghép với Pipe Type và size Revit nào (dòng đỏ = Pipe Type không có size đó).
   - **Đoạn ống**: dòng đỏ = chưa có size, chọn ở cột **Size**. Bấm vào dòng nào (kể cả ô Size) thì mặt bằng tự zoom tới ống đó, ống nhấp nháy vàng kèm vòng cam và nhãn "Đoạn #n"; dòng đang chọn có viền xanh, vạch cam bên trái; dòng vàng = size lấy từ ống chính sang nhánh tê, nên kiểm tra. Bỏ tick **Dựng** để bỏ cả nhóm nét.
   - **Đầu ống** (trục đứng, Version 142): tool KHÔNG tự tích trục đứng nữa. Bật **Chọn trục đứng** trên thanh mặt bằng (mặt bằng tự về 2D, bảng sang tab Đầu ống). Bấm vào vòng tròn đầu ống cụt để tích / bỏ; kéo khung để quét chọn nhiều điểm (giữ **Shift** để chọn thêm); kéo chuột phải để di chuyển mặt bằng. Điểm vừa chọn có vòng cam nét đứt.
   - Thanh dưới bảng: nhập **Cao độ đầu** rồi bấm **Áp cao độ**, **Sinh cút chân**, **Bỏ cút** hoặc **Bỏ trục đứng**. Các nút áp cho các điểm vừa quét chọn; chưa quét chọn thì áp cho mọi trục đứng đã tích.
   - **Bấm thẳng trên mặt bằng (Version 147)**: ở chế độ **Xem**, bấm vào đầu trục đứng (vòng tròn có ▲/▼ cao độ) hoặc ô vuông cuối cút để **sinh / bỏ cút chân** tại điểm đó. **Chuột phải** vào đầu ống để chọn **Hướng cút** (Đông / Tây / Bắc / Nam), **Bỏ trục đứng**, hoặc với đầu ống cụt chưa là trục: **Thành trục đứng + sinh cút chân**. Rê chuột lên đầu ống sẽ hiện ghi chú đang có cút hay không; bảng Đầu ống tự chọn dòng của điểm vừa đổi.
   - Cao độ đầu lớn hơn cao độ ống ngang = trục **▲ Lên** (xanh), nhỏ hơn = **▼ Xuống** (cam). Cột **Cút** tích để sinh cút ở chân trục (đầu xa của ống đứng), **Hướng cút** chọn → Đông / ← Tây / ↑ Bắc / ↓ Nam (mặc định theo hướng ống ngang đi ra). Sửa cao độ từng điểm ngay trong cột **Cao độ**.
   - **Cảnh báo**: lỗi phải sửa trước khi dựng; mục Kiểm tra / Thông tin không chặn nút Dựng.
5. Thẻ **Thiết lập Revit**: chọn **Tầng**, nhập **Cao độ tim ống ngang so với tầng** (bắt buộc).
6. Bấm **Dựng Mô Hình Revit 3D**.
- Size đọc theo thứ tự: mũi tên ghi chú → chữ nằm dọc trên thân ống → chữ cạnh đầu ống. Đoạn không ghi chú lấy size theo ống thẳng / qua cút, rồi sang nhánh tê; dừng ở côn.
- Cút, tê, côn, chữ thập theo Routing Preferences của Pipe Type. Côn chỉ đặt ở chỗ có block côn trên CAD; đổi size mà không có côn sẽ báo đỏ.
- Nét kiến trúc (nhóm nét không có ghi chú size, côn, van) hiện màu xám và không dựng. Ống giao chéo không có điểm nối thì đi vượt cùng cao độ.
- Đoạn cụt quá ngắn ở đầu ống được kéo dài đủ đặt cút (tắt được bằng công tắc).
- Bấm Dựng lần 2 sẽ hỏi trước để không dựng chồng. Có lỗi thì gửi nhật ký `%LOCALAPPDATA%\HDTOOL\Logs\CadWater_scan.log` và `CadWater_build.log`.

## Dựng ống gas (VRV) từ CAD (Version 131–136)

> Từ Version 197 cửa sổ có giao diện mới, chỗ bấm xem mục **Nhóm Dựng Từ CAD, giao diện mới (Version 197)**. Các bước dưới đây nói theo tên nút cũ; quy tắc nhận diện và dựng không đổi.

Nút **Dựng Ống Gas Từ CAD** nằm ở Panel Cơ Điện, cạnh nút ống gió. Cửa sổ không khoá Revit, ấn **ESC** để đóng.
Giao diện (Version 136): thanh 4 bước trên cùng cho biết đang ở bước nào; cột trái là thẻ **1 Nguồn CAD & nhận diện** và thẻ **3 Thiết lập Revit**; 5 ô số liệu (Đoạn ống, Tổng dài, Refnet, Cút chếch, Chưa có Type); giữa là mặt bằng xem trước (2D/3D); phải là bảng 2 tab **Ghi chú → Type** / **Danh sách đoạn**. Dòng trạng thái dưới cùng nói rõ còn thiếu gì, nút **DỰNG MÔ HÌNH REVIT 3D** chỉ sáng khi đủ điều kiện.
1. Chọn **CAD Link** và **Layer** ống gas (tool tự chọn layer có chữ GAS).
2. Bấm **Quét Toàn Bộ CAD**, **Quét Vùng** (quét 1 khung trên bản vẽ) hoặc **Chọn Tuyến Ống** (click 1 nét, lấy cả mạng nối với nét đó).
3. Bảng **Ghi chú CAD -> Type**: tool tự ghép ghi chú (`Ø9.5x15.9`...) với type ống gas có sẵn (`D9.52/15.9`...). Sửa nếu ghép sai.
4. Tuyến **màu đỏ nét đứt** là tuyến chưa có cỡ ống: click vào nó trên khung xem trước (bảng tự chuyển sang tab Danh sách đoạn) rồi chọn type ở cột Type Revit. Ngược lại, bấm vào dòng nào trong Danh sách đoạn (kể cả ô Type) thì khung xem trước tự zoom tới tuyến đó, tuyến nhấp nháy vàng kèm vòng cam (Version 140).
5. Ở thẻ **3 Thiết lập Revit**: chọn **Hệ thống ống**, **Tầng**, nhập **Cao độ tim ống (mm) so với sàn** (trống thì chữ đỏ), chọn **Refnet** (chưa có thì bấm **Load...** chọn `FAMILY\DAIKIN Refnet_ThangTam.rfa`).
6. Bấm **DỰNG MÔ HÌNH REVIT 3D**.
- Mỗi nét CAD thành 1 ống. Đường kính luôn là 41.3, cỡ ống thật nằm ở tên type.
- Ghi chú có mũi tên được ưu tiên. Ghi chú không mũi tên gán cho ống gần nhất (kể cả ghi chú nhiều dòng như `Ø 6.35/9.58` + `BOP=...` + dây điện: tool chỉ lấy dòng có size). Cỡ ống truyền qua cút, dừng ở refnet.
- Cút theo Routing Preferences của type ống. Góc bo cong / vát góc trong CAD được kéo thẳng 2 ống tới giao điểm, mỗi góc 1 cút (vuông hoặc chếch đúng góc giữa 2 ống), không bám theo đường cong. Refnet đặt theo block CAD; chỗ chia không có block thì tool tự đặt. Refnet tự xoay theo hướng refnet trên CAD: ống thẳng đi tiếp đồng trục ống vào, nhánh rẽ ra đúng phía nhánh CAD. Ống nhánh nối thẳng vào đầu ra refnet, đoạn đầu được nắn thẳng hàng với đầu ra (có thể lệch nét CAD vài cm). Nên dùng family DAIKIN Refnet_ThangTam (đồng tâm) để ống thẳng trùng nét CAD.
- Bấm Dựng lần 2 sẽ hỏi trước để không dựng chồng.
- Có lỗi thì gửi nhật ký: `%LOCALAPPDATA%\HDTOOL\Logs\CadGas_scan.log` và `CadGas_build.log`.

## Dựng ống gió từ CAD: chọn Layer
- Để mục **(Tự động - chỉ các Layer ống gió)**. Sau khi quét, xem dòng **Layer đã đọc** để kiểm tra.
- Nếu tool báo không nhận ra layer ống gió (hoặc thiếu hệ thống), chọn đúng layer đó ở ô Layer rồi quét lại.

## Ống đổi kích thước và nhật ký dựng (Version 122)
- Đoạn ngắn nằm giữa 2 ống khác cỡ (vd 400x150 và 400x250) được dựng thành **côn thu**, kích thước 2 bên lấy theo ghi chú trên bản vẽ.
- Sau khi dựng, nếu thông báo có dòng **CHƯA DỰNG ĐƯỢC**, mở file nhật ký ghi ngay bên dưới để biết đoạn / phụ kiện nào lỗi và vì sao.
- (Version 123) Mọi vị trí tay nhánh được dựng bằng **chân rẽ**, không dùng chạc 3: cả chỗ 2 nhánh tách ra từ đầu một ống qua hộp gió, và nhánh nhỏ rẽ ra ở cuối tuyến. Hình xem trước chưa vẽ phần ống chính kéo thêm; khi dựng, tool tự kéo ống chính tới đủ chỗ gắn 2 chân rẽ.

## Đường dẫn ghi chú không bị nhận thành ống (Version 130)
- Các đường kẻ từ chữ ghi chú tới mũi tên (đường dẫn) được nhận ra và bỏ qua, kể cả khi 2 đường dẫn chạy song song cạnh nhau như 2 mép ống.

## Không dựng chồng ống (Version 129)
- Trong lúc đang dựng, nút đổi thành **ĐANG DỰNG...**; bấm thêm (kể cả bấm đúp) không tạo thêm ống.
- Bấm dựng lại khi ống của lần quét đó vẫn còn trong mô hình: tool hỏi trước, mặc định là **Huỷ, không dựng chồng**. Muốn dựng lại cho sạch: xoá ống cũ rồi bấm dựng.
- Đã quét lại thì tool không biết ống cũ: tự xoá ống cũ trước khi dựng.

## Chỗ chia chữ Y và bảng danh sách ống (Version 128)
- Chỗ ống lớn chia làm 2 nhánh (chữ Y) được dựng bằng **ống thẳng + 2 chân rẽ**: ống lớn kéo thẳng qua, 2 nhánh gắn chân rẽ vào sườn. Không dựng chạc Y.
- Cửa sổ dựng ống mở to hơn (tự thu nhỏ nếu màn hình không đủ chỗ), bảng danh sách ống hiện khoảng 10 dòng, tiêu đề cột không bị cắt. Ô chữ dài: rê chuột để xem đủ.

## Ống trục đứng (Version 126)
- Tool tự tìm khung có gạch chéo (trục đứng) khi quét. Cỡ lấy theo ghi chú trùng khung (VD `KT: 450x1000 mm`), không có thì lấy theo ống ngang đấu vào.
- Chiều cao bằng 1 tầng: từ tầng đang chọn ở ô **Cao Độ Tầng** tới tầng kế trên. Không có tầng trên thì dùng 3300mm (bảng tổng kết sẽ ghi rõ).
- (Version 127) Bản vẽ kéo ống xuyên vào khung trục vẫn nhận được: tool cắt đầu ống về mặt khung rồi đấu vào trục.
- Trong bảng và hình xem trước 3D hiện là **Ống trục đứng**. Trục không có ống ngang đấu vào được tô đỏ để kiểm tra; bỏ chọn nếu không muốn dựng.

## Ống có ghi chú mà không được vẽ (Version 124-125)
- (Version 125) Sửa lỗi mất đoạn ống nằm sát cổ loe: Revit gộp 2 hình thành 1 đường gấp khúc, tool nay tự tách ra trước khi nhận diện.
- Đoạn chữ nhật trên layer ống có ghi chú `WxH` bên trong (rộng đúng bằng W) luôn được lấy lại, kể cả khi bước lọc đã bỏ.
- Nếu vẫn thiếu: quét lại rồi gửi 2 file trong `%LOCALAPPDATA%\HDTOOL\Logs\`: `CadDuct_scan.log` và `CadDuct_build.log`.

## Xem trước 3D ống gió trước khi dựng
1. Quét xong, cửa sổ **Xem Trước 3D** tự mở. Đóng rồi muốn xem lại thì bấm **Xem 3D**.
2. Giống Revit: giữ **chuột giữa** để kéo view, `Shift` + chuột giữa để xoay, lăn để phóng, nhấp đúp để vừa khung. Chuột trái cũng xoay được.
3. Xem các đoạn **đỏ** (chưa nối) ở danh sách bên phải. Đoạn sai thì chọn rồi bấm **Bỏ đoạn này, không dựng**.
4. Bấm **Dựng hàng loạt**. Nếu còn thiếu cao độ hoặc chiều cao H, tool đưa về form chính để nhập.
