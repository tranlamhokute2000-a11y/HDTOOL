using System;
using System.Collections.Generic;
using System.Reflection;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace HDTool
{
    public class App : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                string tabName = "HDTOOL";

                // 1. Tao Ribbon Tab HDTOOL (neu chua co)
                try
                {
                    application.CreateRibbonTab(tabName);
                }
                catch
                {
                    // Tab co the da ton tai tu truoc
                }

                string assemblyPath = Assembly.GetExecutingAssembly().Location;

                // ==================================================================
                // RIBBON THEO ĐẦU MỤC (V177, Sếp chốt qua PreviewStudio/HDTool_SapXepRibbon.html)
                // Xây Dựng | Cơ Điện | Trình Bày Bản Vẽ | Hệ Thống — thứ tự theo trình tự làm việc
                // ==================================================================

                // ---------- PANEL 1 : XÂY DỰNG (mô hình nền) ----------
                RibbonPanel pXd = GetOrCreateRibbonPanel(application, tabName, PanelXayDung);
                AddBtn(pXd, "cmdHDToolCadToGrid", "Dựng Lưới Trục\nTừ CAD", assemblyPath, "HDTool.CadToGridCommand", GridTooltip, "cad2grid");
                AddBtn(pXd, "cmdHDToolFamilyPalette", "Tổng Hợp\nFamily 3D", assemblyPath, "HDTool.FamilyPaletteCommand",
                    "[HDTOOL] Palette trực quan tổng hợp toàn bộ Family trong dự án: Xem trước ảnh 3D Isometric, tìm kiếm nhanh và kéo/đặt trực tiếp vào bản vẽ Revit đang vẽ.", "family");

                // ---------- PANEL 2 : CƠ ĐIỆN (dựng ống từ CAD | khối lượng) ----------
                RibbonPanel pCe = GetOrCreateRibbonPanel(application, tabName, PanelCoDien);
                AddBtn(pCe, "cmdHDToolCadToDuct", "Dựng Ống Gió\nTừ CAD", assemblyPath, "HDTool.CadToDuctCommand",
                    "[HDTOOL] Tự động nhận diện tuyến ống, size WxH, cút, côn đồng tâm, chân rẽ Tap và dựng lại mô hình 3D ống gió hoàn chỉnh từ bản vẽ CAD Link.", "cad2duct");
                AddBtn(pCe, "cmdHDToolCadToGas", "Dựng Ống Gas\nTừ CAD", assemblyPath, "HDTool.CadToGasCommand", GasTooltip, "cad2gas");
                AddBtn(pCe, "cmdHDToolCadToWater", "Dựng Ống Cấp\nNước Từ CAD", assemblyPath, "HDTool.CadToWaterCommand", WaterTooltip, "cad2water");
                AddBtn(pCe, "cmdHDToolCadToDrain", "Dựng Ống Thoát\nNước Từ CAD", assemblyPath, "HDTool.CadToDrainCommand", DrainTooltip, "cad2drain");
                pCe.AddSeparator();
                AddBtn(pCe, "cmdHDToolMepOpening", "Mở Lỗ\nTường / Dầm", assemblyPath, "HDTool.MepOpeningCommand", OpeningTooltip, "mepopening");
                pCe.AddSeparator();
                AddBtn(pCe, "cmdHDToolMepQuantity", "Thống Kê\nỐng Nước", assemblyPath, "HDTool.MepQuantityCommand",
                    "[HDTOOL] Thống kê khối lượng ống nước & phụ kiện: Gộp parameter, soi sáng mô hình và đưa vào Sheet.", "pipe");
                AddBtn(pCe, "cmdHDToolDuctQuantity", "Khối Lượng\nỐng Gió", assemblyPath, "HDTool.DuctQuantityCommand",
                    "[HDTOOL] Thống kê khối lượng ống gió HVAC: Tính diện tích tôn m², phân loại cút, côn, lượn, van gió VCD và miệng gió.", "duct");

                // ---------- PANEL 3 : TRÌNH BÀY BẢN VẼ (view | sheet & danh mục | xuất bản vẽ) ----------
                RibbonPanel pTb = GetOrCreateRibbonPanel(application, tabName, PanelTrinhBay);
                SplitButton cmdHDToolCropAlignSplit_Btn = pTb.AddItem(new SplitButtonData("cmdHDToolCropAlignSplit", "Căn Chỉnh\nGrids / Level")) as SplitButton;
                if (cmdHDToolCropAlignSplit_Btn != null)
                {
                    cmdHDToolCropAlignSplit_Btn.IsSynchronizedWithCurrentItem = true;
                    cmdHDToolCropAlignSplit_Btn.AddPushButton(BtnData("cmdCropAlignUnified", "Căn Chỉnh Grids / Level", assemblyPath, "HDTool.CropAlignCommand", null, "align"));
                    cmdHDToolCropAlignSplit_Btn.AddPushButton(BtnData("cmdGridCrop_Item", "Căn Chỉnh Grids", assemblyPath, "HDTool.GridCropCommand", null, "grid"));
                    cmdHDToolCropAlignSplit_Btn.AddPushButton(BtnData("cmdLevelCrop_Item", "Căn Chỉnh Level", assemblyPath, "HDTool.LevelCropCommand", null, "level"));
                }
                AddBtn(pTb, "cmdHDToolAutoCrop", "Tự Động\nCrop View", assemblyPath, "HDTool.AutoCropCommand",
                    "[HDTOOL] Tự động tạo và căn chỉnh Crop View bao quanh toàn bộ các đối tượng có trong View vừa tạo (Sơ đồ không gian 3D, Mặt bằng, Mặt cắt, Viewport trên Sheet).", "crop");
                AddBtn(pTb, "cmdHDToolGridHead", "Cỡ Đầu Trục\nTheo View", assemblyPath, "HDTool.GridHeadCommand", GridHeadTooltip, "gridhead");
                AddBtn(pTb, "cmdHDToolSectionMark", "Căn Chỉnh\nMặt Cắt", assemblyPath, "HDTool.SectionMarkCommand", SectionMarkTooltip, "section");
                AddBtn(pTb, "cmdHDToolViewShot", "Chụp Ảnh\nKhung Nhìn", assemblyPath, "HDTool.ViewShotCommand", ViewShotTooltip, "viewshot");
                pTb.AddSeparator();
                AddBtn(pTb, "cmdHDToolSheetList", "Xuất Danh Mục\nBản Vẽ", assemblyPath, "HDTool.ExportSheetListCommand",
                    "[HDTOOL] Xuất danh mục bản vẽ (Sheet List) ra Excel (.xls, .csv) hoặc Clipboard.", "sheetlist");
                AddBtn(pTb, "cmdHDToolUpdateSheetList", "Cập Nhật\nDanh Mục", assemblyPath, "HDTool.UpdateSheetListCommand",
                    "[HDTOOL] Cập nhật lại tên và thông tin Sheet trong Revit từ file Excel.", "sheetsync");
                pTb.AddSeparator();
                AddBtn(pTb, "cmdHDToolExportCad", "Xuất CAD\nQuy Đổi Layer", assemblyPath, "HDTool.ExportCadCommand",
                    "[HDTOOL] Xuất bản vẽ hoặc View đang vẽ sang AutoCAD (.dwg) & tự động quy đổi Layer/Màu/Nét chuẩn hệ thống MEP (Ducts, Pipes, Equipment).", "layers");

                // ---------- PANEL 4 : HỆ THỐNG ----------
                RibbonPanel pHt = GetOrCreateRibbonPanel(application, tabName, PanelHeThong);
                AddBtn(pHt, "cmdHDToolMenu", "Menu\nHDTOOL", assemblyPath, "HDTool.HDToolMainCommand",
                    "[HDTOOL] Bảng điều khiển trung tâm: Tự do lựa chọn công cụ mong muốn.", "menu");
                AddBtn(pHt, "cmdHDToolUpdateTool", "Cập Nhật\nTool", assemblyPath, "HDTool.UpdateToolCommand",
                    "[HDTOOL] Nạp bản mới cho cả tab HDTOOL và HTOOL ART, không cần tắt Revit.", "update");

                // ========== TAB THỨ 2 : HTOOL ART (kiến trúc, cùng HDTOOL.dll, mã ở SourceArt/) ==========
                try { application.CreateRibbonTab(TabArt); } catch { }
                RibbonPanel pArt = GetOrCreateRibbonPanel(application, TabArt, PanelArtCuaKinh);
                AddBtn(pArt, "cmdHDToolGlassWall", "Dựng Cửa Kính\nMullion", assemblyPath, "HDTool.GlassWallCommand", GlassWallTooltip, "glasswall");
                AddBtn(GetOrCreateRibbonPanel(application, TabArt, PanelArtCauThang), "cmdHDToolStair", "Dựng Cầu Thang\nBộ", assemblyPath, "HDTool.StairCommand", StairTooltip, "stair");

                // Dam bao CLR nhan dien Assembly dong cho Hot Reload
                ToolHotReloadManager.EnsureAssemblyResolve();

                // Khởi tạo ExternalEvent dùng chung ngay trong API context lúc khởi động Revit,
                // để mọi Form Modeless luôn có kênh ExternalEvent hợp lệ (không phải tạo từ sự kiện Click)
                HDToolModelessHost.EnsureInitialized();

                // Dang ky tu dong kiem tra va can khop ty le Bang Khoi Luong khi kich hoat View/Sheet
                try
                {
                    application.ViewActivated += OnViewActivated;
                }
                catch { }

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Loi Khoi Dong HDTOOL", ex.Message);
                return Result.Failed;
            }
        }

        /// <summary>
        /// Bơm nút Tự Động Crop View vào Ribbon Panel động khi Revit đang mở (Hot Reload Ribbon Injection)
        /// </summary>
        public static void EnsureAutoCropButtonDynamic(UIApplication uiapp)
        {
            try
            {
                if (uiapp == null) return;
                string tabName = "HDTOOL";
                List<RibbonPanel> panels = uiapp.GetRibbonPanels(tabName);
                if (panels != null)
                {
                    EnsureButtonDynamic(panels, PanelCoDien, "cmdHDToolMepOpening", "Mở Lỗ\nTường / Dầm", "HDTool.MepOpeningCommand", OpeningTooltip, "mepopening");
                    EnsureButtonDynamic(panels, PanelTrinhBay, "cmdHDToolGridHead", "Cỡ Đầu Trục\nTheo View", "HDTool.GridHeadCommand", GridHeadTooltip, "gridhead");
                    EnsureButtonDynamic(panels, PanelTrinhBay, "cmdHDToolSectionMark", "Căn Chỉnh\nMặt Cắt", "HDTool.SectionMarkCommand", SectionMarkTooltip, "section");
                    EnsureButtonDynamic(panels, PanelTrinhBay, "cmdHDToolViewShot", "Chụp Ảnh\nKhung Nhìn", "HDTool.ViewShotCommand", ViewShotTooltip, "viewshot");
                }
                EnsureArtDynamic(uiapp, panels);
                if (panels == null || IsNewLayout(panels)) return;

                foreach (RibbonPanel p in panels)
                {
                    if (p.Name.Equals("Căn Chỉnh Đối Tượng", StringComparison.OrdinalIgnoreCase))
                    {
                        bool hasAutoCrop = false;
                        IList<RibbonItem> items = p.GetItems();
                        if (items != null)
                        {
                            foreach (RibbonItem it in items)
                            {
                                if (it != null && (it.Name.Equals("cmdHDToolAutoCrop", StringComparison.OrdinalIgnoreCase) ||
                                    it.ItemText.Contains("Crop View")))
                                {
                                    hasAutoCrop = true;
                                    break;
                                }
                            }
                        }

                        if (!hasAutoCrop)
                        {
                            string assemblyPath = string.Empty;
                            // 1. Lấy chính xác đường dẫn Assembly gốc từ các nút có sẵn trên Panel để tương thích 100% với LoadContext của Revit
                            foreach (RibbonPanel pnlCheck in panels)
                            {
                                foreach (RibbonItem ri in pnlCheck.GetItems())
                                {
                                    PushButton pb = ri as PushButton;
                                    if (pb != null && !string.IsNullOrEmpty(pb.AssemblyName) && System.IO.File.Exists(pb.AssemblyName))
                                    {
                                        assemblyPath = pb.AssemblyName;
                                        break;
                                    }
                                    SplitButton sb = ri as SplitButton;
                                    if (sb != null)
                                    {
                                        foreach (PushButton subPb in sb.GetItems())
                                        {
                                            if (subPb != null && !string.IsNullOrEmpty(subPb.AssemblyName) && System.IO.File.Exists(subPb.AssemblyName))
                                            {
                                                assemblyPath = subPb.AssemblyName;
                                                break;
                                            }
                                        }
                                    }
                                    if (!string.IsNullOrEmpty(assemblyPath)) break;
                                }
                                if (!string.IsNullOrEmpty(assemblyPath)) break;
                            }

                            if (string.IsNullOrEmpty(assemblyPath) || !System.IO.File.Exists(assemblyPath))
                            {
                                assemblyPath = Assembly.GetExecutingAssembly().Location;
                            }
                            if (string.IsNullOrEmpty(assemblyPath) || !System.IO.File.Exists(assemblyPath))
                            {
                                assemblyPath = @"c:\Users\Nguye\Desktop\ADDIN REVIT\Build\HDTOOL.dll";
                            }

                            PushButtonData btnData = new PushButtonData(
                                "cmdHDToolAutoCrop",
                                "Tự Động\nCrop View",
                                assemblyPath,
                                "HDTool.AutoCropCommand"
                            );
                            btnData.ToolTip = "[HDTOOL] Tự động tạo và căn chỉnh Crop View bao quanh toàn bộ các đối tượng có trong View vừa tạo (Sơ đồ không gian 3D, Mặt bằng, Mặt cắt, Viewport trên Sheet).";
                            btnData.LargeImage = HDToolIcons.Ribbon("crop", 32);
                            btnData.Image = HDToolIcons.Ribbon("crop", 16);
                            p.AddItem(btnData);
                        }
                        break;
                    }
                }
                EnsureCadToDuctButtonDynamic(uiapp, panels);
                EnsureCadToGasButtonDynamic(uiapp, panels);
                EnsureCadToWaterButtonDynamic(uiapp, panels);
                EnsureCadToDrainButtonDynamic(uiapp, panels);
                EnsureCadToGridButtonDynamic(uiapp, panels);
                EnsureExportCadButtonDynamic(uiapp, panels);
                EnsureFamilyPaletteButtonDynamic(uiapp, panels);
            }
            catch { }
        }

        /// <summary>
        /// Bơm nút Dựng Ống Gió Từ CAD Link vào Panel Khối Lượng MEP khi Hot Reload
        /// </summary>
        public static void EnsureCadToDuctButtonDynamic(UIApplication uiapp, List<RibbonPanel> panels = null)
        {
            try
            {
                if (uiapp == null) return;
                if (panels == null) panels = uiapp.GetRibbonPanels("HDTOOL");
                if (panels == null) return;

                foreach (RibbonPanel p in panels)
                {
                    if (p.Name.Equals("Khối Lượng MEP", StringComparison.OrdinalIgnoreCase))
                    {
                        bool hasCadToDuct = false;
                        foreach (RibbonItem it in p.GetItems())
                        {
                            if (it != null && (it.Name.Equals("cmdHDToolCadToDuct", StringComparison.OrdinalIgnoreCase) ||
                                it.ItemText.Contains("Ống Gió")))
                            {
                                hasCadToDuct = true;
                                break;
                            }
                        }

                        if (!hasCadToDuct)
                        {
                            string assemblyPath = Assembly.GetExecutingAssembly().Location;
                            foreach (RibbonItem ri in p.GetItems())
                            {
                                PushButton pb = ri as PushButton;
                                if (pb != null && !string.IsNullOrEmpty(pb.AssemblyName) && System.IO.File.Exists(pb.AssemblyName))
                                {
                                    assemblyPath = pb.AssemblyName;
                                    break;
                                }
                            }
                            if (string.IsNullOrEmpty(assemblyPath) || !System.IO.File.Exists(assemblyPath))
                            {
                                assemblyPath = @"c:\Users\Nguye\Desktop\ADDIN REVIT\Build\HDTOOL.dll";
                            }

                            PushButtonData btnData = new PushButtonData("cmdHDToolCadToDuct", "Dựng Ống Gió\nTừ CAD", assemblyPath, "HDTool.CadToDuctCommand");
                            btnData.ToolTip = "[HDTOOL] Tự động nhận diện tuyến ống, size WxH, cút, côn đồng tâm, chân rẽ Tap và dựng lại mô hình 3D ống gió hoàn chỉnh từ bản vẽ CAD Link.";
                            btnData.LargeImage = HDToolIcons.Ribbon("cad2duct", 32);
                            btnData.Image = HDToolIcons.Ribbon("cad2duct", 16);
                            p.AddItem(btnData);
                        }
                        break;
                    }
                }
            }
            catch { }
        }

        public const string GasTooltip = "[HDTOOL] Nhận diện tuyến ống gas VRV 1 nét theo layer trong CAD Link, đọc ghi chú size (ưu tiên mũi tên, lan truyền qua cút, dừng ở refnet), dựng ống theo Type gas có sẵn (Ø41.3), cút chếch theo Routing Preferences và bộ chia DAIKIN Refnet.";

        public const string WaterTooltip = "[HDTOOL] Dựng hệ thống cấp nước sinh hoạt lạnh / nóng từ CAD Link theo layer (nét đơn = tim ống). Size theo ghi chú: mũi tên > chữ trên thân ống > chữ cạnh đầu ống, lan truyền thẳng / qua cút / sang nhánh tê, dừng ở côn. D·· = ống PPR (đường kính ngoài), DN·· = ống thép. Cút, tê, côn theo Routing Preferences; van tại block van; trục đứng chọn tay (khoanh vùng, cao độ, lên / xuống) + cút chân trục.";

        public const string DrainTooltip = "[HDTOOL] Dựng hệ thống thoát nước (phân SP, thải WP, mưa RWP, thông hơi VP) từ CAD Link theo layer (nét đơn = tim ống), size theo ghi chú. Mỗi cụm: chỉ điểm cao nhất + nhập cao độ đáy ống, chỉ điểm cuối; hướng chảy tự suy, sai thì đảo cục bộ. Độ dốc chung, sửa từng đoạn. Đầu thoát: ống đứng tim đúng đầu ống CAD, nối 2 chếch 45° + bù 50mm; Thoát sàn nối xi phông. VP dựng phẳng.";
        public const string StairTooltip = "[HTOOL ART] Dựng cầu thang bộ nhiều tầng: nhập bề rộng vế và mặt bậc, vẽ 1 đường theo hướng lên, vẽ hoặc pick line chiếu nghỉ. Số bậc tự chia theo cao từng tầng, đầu vế trùng sàn mọi tầng, đặt được theo góc xiên. Cảnh báo khi bậc cao, bậc hẹp, thiếu chỗ.";
        public const string GlassWallTooltip = "[HTOOL ART] Dựng cửa kính Mullion bằng Curtain Wall: nhập chiều dài, chiều cao, khoảng chia đố đứng / đố ngang (khoảng cách, số ô đều hoặc danh sách vị trí; bấm vào số kích thước trên mặt đứng để nhập). Bấm vào ô để đặt cửa 1 cánh / 2 cánh có sẵn trong dự án (bấm phải: đổi loại, gộp 2 ô). Đặt bằng Pick 2 điểm trên mặt bằng hoặc chọn tường có sẵn (khoét vào tường).";
        public const string OpeningTooltip = "[HDTOOL] Mở lỗ xuyên tường / dầm: quét ống gió, ống nước, máng cáp, nhập độ hở mỗi bên, tool tự tìm chỗ xuyên và cắt lỗ. Cấu kiện trong file link: đặt khối lỗ chờ hoặc cắt thật vào file link.";

        public const string ViewShotTooltip = "[HDTOOL] Chụp khung nhìn đang mở ra ảnh Full HD / 2K / 4K sắc nét, quét riêng được vị trí cần chú ý. Chụp ở view 3D thì render được: có nắng, bóng đổ, phản xạ. Lưu PNG / JPG hoặc chép dán thẳng.";
        public const string SectionMarkTooltip = "[HDTOOL] Căn chỉnh ký hiệu mặt cắt trên mặt bằng: co dãn đầu cắt, chỉnh to / nhỏ ký hiệu, hiện vùng nhìn Far Clip Offset để biết cắt ở đâu, nhìn sâu bao nhiêu. Mở trên mặt bằng có bật khung Crop.";
        public const string GridHeadTooltip = "[HDTOOL] Chỉnh to / nhỏ đầu trục (vòng tròn tên lưới trục) riêng cho từng view, các view và sheet khác giữ nguyên. Cỡ tính theo mm trên giấy in.";

        /// <summary>Cập Nhật Tool áp cho cả tab HTOOL ART: thiếu tab, nhóm hay nút nào thì thêm nút đó, không cần mở lại Revit.</summary>
        private static void EnsureArtDynamic(UIApplication uiapp, List<RibbonPanel> main)
        {
            try
            {
                string asm = null;
                if (main != null) foreach (RibbonPanel p in main) foreach (RibbonItem it in p.GetItems())
                {
                    PushButton b = it as PushButton;
                    if (asm == null && b != null && !string.IsNullOrEmpty(b.AssemblyName) && System.IO.File.Exists(b.AssemblyName)) asm = b.AssemblyName;
                }
                if (asm == null) return;
                try { uiapp.CreateRibbonTab(TabArt); } catch { } // đã có tab thì Revit báo lỗi, bỏ qua
                EnsureArtButton(uiapp, asm, PanelArtCuaKinh, "cmdHDToolGlassWall", "Dựng Cửa Kính\nMullion", "HDTool.GlassWallCommand", GlassWallTooltip, "glasswall");
                EnsureArtButton(uiapp, asm, PanelArtCauThang, "cmdHDToolStair", "Dựng Cầu Thang\nBộ", "HDTool.StairCommand", StairTooltip, "stair");
            }
            catch (Exception ex) { HDToolWeb.Log("Thêm nút tab HTOOL ART lỗi: " + ex); }
        }
        private static void EnsureArtButton(UIApplication uiapp, string asm, string panel, string name, string text, string command, string tip, string icon)
        {
            RibbonPanel p = null;
            foreach (RibbonPanel x in uiapp.GetRibbonPanels(TabArt))
            {
                if (x.Name == panel) p = x;
                foreach (RibbonItem it in x.GetItems()) if (it.Name == name) return;
            }
            string cls = HDToolHotSlots.ResolveClass(command);
            if (cls == null) { HDToolWeb.Log("Hết ô nút trống cho " + command + ", cần mở lại Revit."); return; }
            AddBtn(p ?? uiapp.CreateRibbonPanel(TabArt, panel), name, text, asm, cls, tip, icon);
        }

        /// <summary>Nút mới có sau Cập Nhật Tool: gắn vào Panel của nó (Ribbon theo đầu mục) mà không cần mở lại Revit.</summary>
        private static void EnsureButtonDynamic(List<RibbonPanel> panels, string panel, string name, string text, string command, string tip, string icon)
        {
            try
            {
                foreach (RibbonPanel p in panels)
                {
                    if (p == null || p.Name != panel) continue;
                    string asm = null;
                    foreach (RibbonItem it in p.GetItems())
                    {
                        if (it != null && it.Name == name) return;
                        PushButton pb = it as PushButton;
                        if (asm == null && pb != null && !string.IsNullOrEmpty(pb.AssemblyName) && System.IO.File.Exists(pb.AssemblyName)) asm = pb.AssemblyName;
                    }
                    string cls = HDToolHotSlots.ResolveClass(command);
                    if (asm == null || cls == null) return;
                    AddBtn(p, name, text, asm, cls, tip, icon);
                    return;
                }
            }
            catch { }
        }

        public const string GridTooltip ="[HDTOOL] Dựng lưới trục Revit từ CAD Link 1 lần bấm: tự nhận bubble (vòng tròn có tên trục) + nét trục chạy vào bubble, gom hệ lưới, phương đứng / ngang / xiên, đối chiếu DIM. Grid cùng tên, vị trí, chiều dài, bubble đúng đầu như CAD. Trùng tên: bỏ qua hoặc thêm hậu tố -CAD. Dòng cam = cần xác nhận trước khi dựng.";

        /// <summary>Bơm nút Dựng Lưới Trục Từ CAD vào Panel Căn Chỉnh Đối Tượng khi Hot Reload</summary>
        public static void EnsureCadToGridButtonDynamic(UIApplication uiapp, List<RibbonPanel> panels = null)
        {
            try
            {
                if (uiapp == null) return;
                if (panels == null) panels = uiapp.GetRibbonPanels("HDTOOL");
                if (panels == null) return;
                foreach (RibbonPanel p in panels)
                {
                    if (!p.Name.Equals("Căn Chỉnh Đối Tượng", StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (RibbonItem it in p.GetItems())
                        if (it != null && it.Name.Equals("cmdHDToolCadToGrid", StringComparison.OrdinalIgnoreCase)) return;
                    string assemblyPath = Assembly.GetExecutingAssembly().Location;
                    foreach (RibbonItem ri in p.GetItems())
                    {
                        PushButton pb = ri as PushButton;
                        if (pb != null && !string.IsNullOrEmpty(pb.AssemblyName) && System.IO.File.Exists(pb.AssemblyName)) { assemblyPath = pb.AssemblyName; break; }
                    }
                    string cls = HDToolHotSlots.ResolveClass("HDTool.CadToGridCommand");
                    if (cls == null) return;
                    PushButtonData btnData = new PushButtonData("cmdHDToolCadToGrid", "Dựng Lưới Trục\nTừ CAD", assemblyPath, cls);
                    btnData.ToolTip = GridTooltip;
                    btnData.LargeImage = HDToolIcons.Ribbon("cad2grid", 32);
                    btnData.Image = HDToolIcons.Ribbon("cad2grid", 16);
                    p.AddItem(btnData);
                    break;
                }
            }
            catch { }
        }

        /// <summary>Bơm nút Dựng Ống Thoát Nước Từ CAD vào Panel Khối Lượng MEP khi Hot Reload</summary>
        public static void EnsureCadToDrainButtonDynamic(UIApplication uiapp, List<RibbonPanel> panels = null)
        {
            try
            {
                if (uiapp == null) return;
                if (panels == null) panels = uiapp.GetRibbonPanels("HDTOOL");
                if (panels == null) return;
                foreach (RibbonPanel p in panels)
                {
                    if (!p.Name.Equals("Khối Lượng MEP", StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (RibbonItem it in p.GetItems())
                        if (it != null && it.Name.Equals("cmdHDToolCadToDrain", StringComparison.OrdinalIgnoreCase)) return;
                    string assemblyPath = Assembly.GetExecutingAssembly().Location;
                    foreach (RibbonItem ri in p.GetItems())
                    {
                        PushButton pb = ri as PushButton;
                        if (pb != null && !string.IsNullOrEmpty(pb.AssemblyName) && System.IO.File.Exists(pb.AssemblyName)) { assemblyPath = pb.AssemblyName; break; }
                    }
                    string cls = HDToolHotSlots.ResolveClass("HDTool.CadToDrainCommand");
                    if (cls == null) return;
                    PushButtonData btnData = new PushButtonData("cmdHDToolCadToDrain", "Dựng Ống Thoát\nNước Từ CAD", assemblyPath, cls);
                    btnData.ToolTip = DrainTooltip;
                    btnData.LargeImage = HDToolIcons.Ribbon("cad2drain", 32);
                    btnData.Image = HDToolIcons.Ribbon("cad2drain", 16);
                    p.AddItem(btnData);
                    break;
                }
            }
            catch { }
        }

        /// <summary>Bơm nút Dựng Ống Cấp Nước Từ CAD vào Panel Khối Lượng MEP khi Hot Reload</summary>
        public static void EnsureCadToWaterButtonDynamic(UIApplication uiapp, List<RibbonPanel> panels = null)
        {
            try
            {
                if (uiapp == null) return;
                if (panels == null) panels = uiapp.GetRibbonPanels("HDTOOL");
                if (panels == null) return;
                foreach (RibbonPanel p in panels)
                {
                    if (!p.Name.Equals("Khối Lượng MEP", StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (RibbonItem it in p.GetItems())
                        if (it != null && it.Name.Equals("cmdHDToolCadToWater", StringComparison.OrdinalIgnoreCase)) return;
                    string assemblyPath = Assembly.GetExecutingAssembly().Location;
                    foreach (RibbonItem ri in p.GetItems())
                    {
                        PushButton pb = ri as PushButton;
                        if (pb != null && !string.IsNullOrEmpty(pb.AssemblyName) && System.IO.File.Exists(pb.AssemblyName)) { assemblyPath = pb.AssemblyName; break; }
                    }
                    string cls = HDToolHotSlots.ResolveClass("HDTool.CadToWaterCommand");
                    if (cls == null) return;
                    PushButtonData btnData = new PushButtonData("cmdHDToolCadToWater", "Dựng Ống Cấp\nNước Từ CAD", assemblyPath, cls);
                    btnData.ToolTip = WaterTooltip;
                    btnData.LargeImage = HDToolIcons.Ribbon("cad2water", 32);
                    btnData.Image = HDToolIcons.Ribbon("cad2water", 16);
                    p.AddItem(btnData);
                    break;
                }
            }
            catch { }
        }

        /// <summary>Bơm nút Dựng Ống Gas Từ CAD vào Panel Khối Lượng MEP khi Hot Reload</summary>
        public static void EnsureCadToGasButtonDynamic(UIApplication uiapp, List<RibbonPanel> panels = null)
        {
            try
            {
                if (uiapp == null) return;
                if (panels == null) panels = uiapp.GetRibbonPanels("HDTOOL");
                if (panels == null) return;
                foreach (RibbonPanel p in panels)
                {
                    if (!p.Name.Equals("Khối Lượng MEP", StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (RibbonItem it in p.GetItems())
                        if (it != null && it.Name.Equals("cmdHDToolCadToGas", StringComparison.OrdinalIgnoreCase)) return;
                    string assemblyPath = Assembly.GetExecutingAssembly().Location;
                    foreach (RibbonItem ri in p.GetItems())
                    {
                        PushButton pb = ri as PushButton;
                        if (pb != null && !string.IsNullOrEmpty(pb.AssemblyName) && System.IO.File.Exists(pb.AssemblyName)) { assemblyPath = pb.AssemblyName; break; }
                    }
                    // DLL Revit nạp lúc khởi động chưa có lớp lệnh -> dùng ô dự phòng; không có ô thì không thêm nút hỏng (dùng Menu HDTOOL / mở lại Revit)
                    string cls = HDToolHotSlots.ResolveClass("HDTool.CadToGasCommand");
                    if (cls == null) return;
                    PushButtonData btnData = new PushButtonData("cmdHDToolCadToGas", "Dựng Ống Gas\nTừ CAD", assemblyPath, cls);
                    btnData.ToolTip = GasTooltip;
                    btnData.LargeImage = HDToolIcons.Ribbon("cad2gas", 32);
                    btnData.Image = HDToolIcons.Ribbon("cad2gas", 16);
                    p.AddItem(btnData);
                    break;
                }
            }
            catch { }
        }

        /// <summary>
        /// Bơm nút Xuất CAD Quy Đổi Layer vào Panel Quản Lý Bản Vẽ & Sheet khi Hot Reload
        /// </summary>
        public static void EnsureExportCadButtonDynamic(UIApplication uiapp, List<RibbonPanel> panels = null)
        {
            try
            {
                if (uiapp == null) return;
                if (panels == null) panels = uiapp.GetRibbonPanels("HDTOOL");
                if (panels == null) return;

                foreach (RibbonPanel p in panels)
                {
                    if (p.Name.Equals("Quản Lý Bản Vẽ & Sheet", StringComparison.OrdinalIgnoreCase))
                    {
                        bool hasExportCad = false;
                        foreach (RibbonItem it in p.GetItems())
                        {
                            if (it != null && (it.Name.Equals("cmdHDToolExportCad", StringComparison.OrdinalIgnoreCase) ||
                                it.ItemText.Contains("Xuất CAD")))
                            {
                                hasExportCad = true;
                                break;
                            }
                        }

                        if (!hasExportCad)
                        {
                            string assemblyPath = Assembly.GetExecutingAssembly().Location;
                            foreach (RibbonItem ri in p.GetItems())
                            {
                                PushButton pb = ri as PushButton;
                                if (pb != null && !string.IsNullOrEmpty(pb.AssemblyName) && System.IO.File.Exists(pb.AssemblyName))
                                {
                                    assemblyPath = pb.AssemblyName;
                                    break;
                                }
                            }
                            if (string.IsNullOrEmpty(assemblyPath) || !System.IO.File.Exists(assemblyPath))
                            {
                                assemblyPath = @"c:\Users\Nguye\Desktop\ADDIN REVIT\Build\HDTOOL.dll";
                            }

                            PushButtonData btnData = new PushButtonData("cmdHDToolExportCad", "Xuất CAD\nQuy Đổi Layer", assemblyPath, "HDTool.ExportCadCommand");
                            btnData.ToolTip = "[HDTOOL] Xuất bản vẽ hoặc View đang vẽ sang AutoCAD (.dwg) & tự động quy đổi Layer/Màu/Nét chuẩn hệ thống MEP (Ducts, Pipes, Equipment).";
                            btnData.LargeImage = HDToolIcons.Ribbon("layers", 32);
                            btnData.Image = HDToolIcons.Ribbon("layers", 16);
                            p.AddItem(btnData);
                        }
                        break;
                    }
                }
            }
            catch { }
        }

        /// <summary>
        /// Bơm nút Tổng Hợp Family 3D vào Panel Thư Viện & Family (hoặc Panel kế cận) khi Hot Reload (Revit đang mở)
        /// </summary>
        public static void EnsureFamilyPaletteButtonDynamic(UIApplication uiapp, List<RibbonPanel> panels = null)
        {
            try
            {
                if (uiapp == null) return;
                string tabName = "HDTOOL";
                if (panels == null) panels = uiapp.GetRibbonPanels(tabName);
                if (panels == null || IsNewLayout(panels)) return;

                RibbonPanel targetPanel = null;
                // 1. Thử tìm hoặc tạo Panel "Thư Viện & Family"
                foreach (RibbonPanel p in panels)
                {
                    if (p.Name.Equals("Thư Viện & Family", StringComparison.OrdinalIgnoreCase))
                    {
                        targetPanel = p;
                        break;
                    }
                }

                if (targetPanel == null)
                {
                    try
                    {
                        targetPanel = uiapp.CreateRibbonPanel(tabName, "Thư Viện & Family");
                    }
                    catch { }
                }

                // 2. Dự phòng an toàn: nếu Revit không cho tạo Panel mới lúc đang chạy, gắn vào Panel Quản Lý Bản Vẽ & Sheet
                if (targetPanel == null)
                {
                    foreach (RibbonPanel p in panels)
                    {
                        if (p.Name.Equals("Quản Lý Bản Vẽ & Sheet", StringComparison.OrdinalIgnoreCase))
                        {
                            targetPanel = p;
                            break;
                        }
                    }
                }

                if (targetPanel != null)
                {
                    bool hasBtn = false;
                    foreach (RibbonItem it in targetPanel.GetItems())
                    {
                        if (it != null && (it.Name.Equals("cmdHDToolFamilyPalette", StringComparison.OrdinalIgnoreCase) ||
                            it.ItemText.Contains("Family 3D") || it.ItemText.Contains("Tổng Hợp")))
                        {
                            hasBtn = true;
                            break;
                        }
                    }

                    if (!hasBtn)
                    {
                        string assemblyPath = Assembly.GetExecutingAssembly().Location;
                        foreach (RibbonPanel rp in panels)
                        {
                            foreach (RibbonItem ri in rp.GetItems())
                            {
                                PushButton pb = ri as PushButton;
                                if (pb != null && !string.IsNullOrEmpty(pb.AssemblyName) && System.IO.File.Exists(pb.AssemblyName))
                                {
                                    assemblyPath = pb.AssemblyName;
                                    break;
                                }
                            }
                            if (!string.IsNullOrEmpty(assemblyPath) && System.IO.File.Exists(assemblyPath)) break;
                        }

                        if (string.IsNullOrEmpty(assemblyPath) || !System.IO.File.Exists(assemblyPath))
                        {
                            assemblyPath = @"c:\Users\Nguye\Desktop\ADDIN REVIT\Build\HDTOOL.dll";
                        }

                        PushButtonData btnData = new PushButtonData(
                            "cmdHDToolFamilyPalette",
                            "Tổng Hợp\nFamily 3D",
                            assemblyPath,
                            "HDTool.FamilyPaletteCommand"
                        );
                        btnData.ToolTip = "[HDTOOL] Palette trực quan tổng hợp toàn bộ Family trong dự án: Xem trước ảnh 3D Isometric, tìm kiếm nhanh và kéo/đặt trực tiếp vào bản vẽ Revit đang vẽ.";
                        btnData.LargeImage = HDToolIcons.Ribbon("family", 32);
                        btnData.Image = HDToolIcons.Ribbon("family", 16);
                        targetPanel.AddItem(btnData);
                    }
                }
            }
            catch { }
        }

        private void OnViewActivated(object sender, Autodesk.Revit.UI.Events.ViewActivatedEventArgs e)
        {
            try
            {
                if (e == null || e.Document == null) return;
                Autodesk.Revit.DB.View curView = e.CurrentActiveView;
                if (curView != null && (curView is ViewSheet || curView is ViewDrafting))
                {
                    MepQuantityService.CheckAndRescaleAllTables(e.Document, curView);
                }
            }
            catch { }
        }

        // Tên Panel Ribbon theo đầu mục (V177)
        public const string PanelXayDung = "Xây Dựng", PanelCoDien = "Cơ Điện", PanelTrinhBay = "Trình Bày Bản Vẽ", PanelHeThong = "Hệ Thống";
        // Tab thứ 2 "HTOOL ART" (kiến trúc) — cùng HDTOOL.dll, mã nguồn ở SourceArt/
        public const string TabArt = "HTOOL ART", PanelArtCuaKinh = "Cửa & Vách Kính", PanelArtCauThang = "Cầu Thang";

        /// <summary>Ribbon đã dựng theo đầu mục (mọi nút có sẵn từ lúc khởi động) -> không cần bơm nút Hot Reload kiểu cũ.</summary>
        private static bool IsNewLayout(List<RibbonPanel> panels)
        {
            foreach (RibbonPanel p in panels)
                if (p != null && (p.Name == PanelXayDung || p.Name == PanelCoDien || p.Name == PanelTrinhBay)) return true;
            return false;
        }

        private static PushButtonData BtnData(string name, string text, string asm, string cls, string tip, string icon)
        {
            PushButtonData d = new PushButtonData(name, text, asm, cls);
            if (!string.IsNullOrEmpty(tip)) d.ToolTip = tip;
            d.LargeImage = HDToolIcons.Ribbon(icon, 32);
            d.Image = HDToolIcons.Ribbon(icon, 16);
            return d;
        }

        private static void AddBtn(RibbonPanel p, string name, string text, string asm, string cls, string tip, string icon)
        {
            p.AddItem(BtnData(name, text, asm, cls, tip, icon));
        }

        private RibbonPanel GetOrCreateRibbonPanel(UIControlledApplication application, string tabName, string panelName)
        {
            List<RibbonPanel> panels = application.GetRibbonPanels(tabName);
            foreach (RibbonPanel p in panels)
            {
                if (p.Name.Equals(panelName, StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }
            return application.CreateRibbonPanel(tabName, panelName);
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            HDToolWeb.Shutdown();
            return Result.Succeeded;
        }
    }
}
