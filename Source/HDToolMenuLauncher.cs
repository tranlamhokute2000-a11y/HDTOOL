using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace HDTool
{
    public class HDToolMenuGroup
    {
        public readonly string Title, Icon, Badge;
        /// <summary>Mỗi công cụ: khóa (cũng là khóa icon), tên, mô tả, từ khóa tìm không dấu.</summary>
        public readonly string[][] Tools;
        public HDToolMenuGroup(string title, string icon, string badge, string[][] tools) { Title = title; Icon = icon; Badge = badge; Tools = tools; }
    }

    /// <summary>Danh sách công cụ của Menu, dùng chung cho Menu WebView2 (HDToolMenuWebForm) và Menu WinForms cũ (HDToolMainForm). Thứ tự theo đầu mục Ribbon (V177).
    /// Thêm công cụ: thêm dòng ở đây, thêm lệnh mở ở HDToolMenuLauncher, thêm icon SVG cùng khóa ở Source/Web/icons.js.</summary>
    public static class HDToolMenuCatalog
    {
        public static readonly HDToolMenuGroup[] Groups = new HDToolMenuGroup[] {
            new HDToolMenuGroup("Xây Dựng", "cad2grid", "Xây dựng", new string[][] {
                new string[] { "cad2grid", "Dựng Lưới Trục Từ CAD", "Tên trong vòng tròn và nét dài, dựng một lần bấm", "cad dwg dung luoi truc grid bubble xay dung" },
                new string[] { "family", "Tổng Hợp Family 3D", "Xem trước 3D, tìm nhanh, đặt vào bản vẽ", "family thu vien 3d dat xay dung" }
            }),
            new HDToolMenuGroup("HTOOL ART", "glasswall", "Kiến trúc", new string[][] {
                new string[] { "glasswall", "Dựng Cửa Kính Mullion", "Chia đố đứng, ngang; cửa 1 cánh, 2 cánh có sẵn", "vach kinh cua di curtain wall mullion do cua kinh 2 canh htool art kien truc" },
                new string[] { "stair", "Dựng Cầu Thang Bộ", "Nhập khoảng bậc, chiếu nghỉ; tự nối các tầng", "cau thang bo bac chieu nghi ve thang lan can nhieu tang stair htool art kien truc" }
            }),
            new HDToolMenuGroup("Cơ Điện", "duct", "Cơ điện", new string[][] {
                new string[] { "cad2duct", "Dựng Ống Gió Từ CAD", "Nhận diện tuyến, size WxH, dựng mô hình 3D", "cad dwg dung ong gio link co dien mep" },
                new string[] { "cad2gas", "Dựng Ống Gas Từ CAD", "Ống gas VRV 1 nét, size theo ghi chú, Refnet DAIKIN", "cad dwg dung ong gas vrv refnet daikin lanh co dien mep" },
                new string[] { "cad2water", "Dựng Ống Cấp Nước Từ CAD", "Lạnh, nóng theo layer; cút, tê, côn, van", "cad dwg dung ong cap nuoc ppr thep lanh nong co dien mep" },
                new string[] { "cad2drain", "Dựng Ống Thoát Nước Từ CAD", "Phân, thải, mưa, thông hơi; độ dốc và ống đứng", "cad dwg dung ong thoat nuoc phan thai mua thong hoi do doc xi phong co dien mep" },
                new string[] { "mepopening", "Mở Lỗ Tường / Dầm", "Quét ống, nhập độ hở, cắt lỗ cả file link", "mo lo xuyen tuong dam ong gio ong nuoc mang cap link sleeve opening co dien mep" },
                new string[] { "pipe", "Thống Kê Ống Nước", "Ống và phụ kiện, soi sáng mô hình, đưa vào Sheet", "ong nuoc pipe thong ke phu kien khoi luong co dien mep" },
                new string[] { "duct", "Khối Lượng Ống Gió", "m² tôn theo TCVN 5687:2010, cút, côn, van", "ong gio duct khoi luong ton m2 hvac co dien mep" }
            }),
            new HDToolMenuGroup("Trình Bày Bản Vẽ", "sheetlist", "Trình bày", new string[][] {
                new string[] { "align", "Tự Nhận Theo View", "Mặt bằng chỉnh Grids, mặt cắt chỉnh Level", "tu nhan view grids level smart trinh bay" },
                new string[] { "grid", "Căn Chỉnh Grids", "Căn đầu trục theo mm tới mép Crop hoặc Sheet", "truc luoi grids can chinh trinh bay" },
                new string[] { "level", "Căn Chỉnh Level", "Căn hai đầu cao độ trên mặt cắt, mặt đứng", "cao do level can chinh mat cat trinh bay" },
                new string[] { "gridhead", "Cỡ Đầu Trục Theo View", "Vòng tên trục to, nhỏ riêng từng view", "co dau truc luoi truc bubble grid head to nho view sheet trinh bay" },
                new string[] { "section", "Căn Chỉnh Mặt Cắt", "Co dãn, to nhỏ ký hiệu; hiện vùng Far Clip", "can chinh mat cat section far clip offset ky hieu co dan nhin sau trinh bay" },
                new string[] { "viewshot", "Chụp Ảnh Khung Nhìn", "Full HD, 2K, 4K; render có nắng và bóng đổ", "chup anh khung nhin full hd render camera view 3d trinh bay" },
                new string[] { "crop", "Tự Động Crop View", "Khung Crop ôm khít đối tượng", "crop view khung cat tu dong trinh bay" },
                new string[] { "sheetlist", "Xuất Danh Mục Bản Vẽ", "Excel, CSV; sửa số hiệu và tên trực tiếp", "danh muc ban ve sheet xuat excel trinh bay" },
                new string[] { "sheetsync", "Cập Nhật Danh Mục", "Đối chiếu Excel rồi cập nhật Sheet trong Revit", "cap nhat danh muc sheet excel trinh bay" },
                new string[] { "layers", "Xuất CAD Quy Đổi Layer", "DWG, layer và màu ACI theo hệ thống MEP", "xuat cad dwg layer aci trinh bay" }
            }),
            new HDToolMenuGroup("Hệ Thống", "update", "Hệ thống", new string[][] {
                new string[] { "update", "Cập Nhật Tool", "Nạp bản mới cho cả HDTOOL và HTOOL ART, không cần tắt Revit", "cap nhat tool hot reload phien ban he thong" }
            })
        };
    }

    /// <summary>Mở công cụ từ Menu: đóng Menu rồi hiện cửa sổ công cụ (tách khỏi HDToolMainForm ở V191 để hai Menu dùng chung).</summary>
    public class HDToolMenuLauncher
    {
        private readonly UIDocument _uidoc;
        private readonly Document _doc;
        private readonly Autodesk.Revit.DB.View _activeView;
        private readonly System.Windows.Forms.Form _menu;
        private readonly Dictionary<string, EventHandler> _actions = new Dictionary<string, EventHandler>();

        public HDToolMenuLauncher(UIDocument uidoc, System.Windows.Forms.Form menu)
        {
            _uidoc = uidoc;
            _doc = uidoc != null ? uidoc.Document : null;
            _activeView = uidoc != null ? uidoc.ActiveView : null;
            _menu = menu;

            _actions["grid"] = (s_, e_) => OpenCrop("grid");
            _actions["level"] = (s_, e_) => OpenCrop("level");
            _actions["section"] = (s_, e_) => OpenCrop("section");
            _actions["crop"] = (s_, e_) => OpenCrop("crop");
            _actions["align"] = (s_, e_) => OpenCrop(null);
            _actions["pipe"] = BtnMepQuantity_Click;
            _actions["duct"] = BtnDuctQuantity_Click;
            _actions["cad2duct"] = delegate { OpenCad("duct"); };
            _actions["cad2gas"] = delegate { OpenCad("gas"); };
            _actions["cad2water"] = delegate { OpenCad("water"); };
            _actions["cad2drain"] = delegate { OpenCad("drain"); };
            _actions["mepopening"] = delegate { OpenTool(OpeningWebForm.Open); };
            _actions["gridhead"] = delegate { OpenTool(GridHeadWebForm.Open); };
            _actions["viewshot"] = (s_, e_) => { try { HDToolModelessHost.EnsureInitialized(); IntPtr h = _uidoc.Application.MainWindowHandle; _menu.Close(); ViewShotBar.Open(h); } catch (Exception ex) { TaskDialog.Show("HDTOOL", ex.Message); } };
            _actions["cad2grid"] = delegate { OpenCad("grid"); };
            _actions["sheetlist"] = BtnSheetList_Click;
            _actions["sheetsync"] = BtnUpdateSheetList_Click;
            _actions["layers"] = BtnExportCad_Click;
            _actions["family"] = delegate { OpenTool(FamilyWebForm.Open); };
            _actions["glasswall"] = delegate { OpenTool(GlassWallWebForm.Open); };
            _actions["stair"] = delegate { OpenTool(StairWebForm.Open); };
            _actions["update"] = BtnReloadTool_Click;
        }

        public bool Has(string key) { return key != null && _actions.ContainsKey(key); }

        public void Open(string key)
        {
            if (!Has(key)) return;
            HDToolRecent.Touch(key);
            _actions[key](_menu, EventArgs.Empty);
        }

        private void BtnDuctQuantity_Click(object sender, EventArgs e) { OpenQuantity(true); }

        private void BtnExportCad_Click(object sender, EventArgs e)
        {
            try
            {
                IntPtr h = _uidoc.Application.MainWindowHandle;
                _menu.Close();
                CadLayerWebForm.Open(_uidoc, h);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL XUẤT CAD", "Lỗi mở giao diện Xuất CAD & Quy Đổi Layer MEP: " + ex.Message);
            }
        }

        /// <summary>Nhóm Dựng Từ CAD: mở trong ExternalEvent vì form cũ (đường lui) cần API context.</summary>
        /// <summary>Mở công cụ trong ExternalEvent, đúng dự án đang làm việc.</summary>
        private void OpenTool(Action<UIDocument, IntPtr> open)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                HDToolModelessHost.Run(app => { if (app.ActiveUIDocument != null) open(app.ActiveUIDocument, app.MainWindowHandle); });
                _menu.Close();
            }
            catch (Exception ex) { TaskDialog.Show("HDTOOL", "Lỗi mở công cụ: " + ex.Message); }
        }

        private void OpenCad(string tool)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                HDToolModelessHost.Run(app => { if (app.ActiveUIDocument != null) CadWebForm.Open(app.ActiveUIDocument, app.MainWindowHandle, tool); });
                _menu.Close();
            }
            catch (Exception ex) { TaskDialog.Show("HDTOOL", "Lỗi mở công cụ dựng từ CAD: " + ex.Message); }
        }

        private void OpenChildModeless(System.Windows.Forms.Form childForm)
        {
            HDToolModelessHost.EnsureInitialized();
            IntPtr mainHwnd = IntPtr.Zero;
            try { mainHwnd = _uidoc.Application.MainWindowHandle; } catch { }
            _menu.Close();
            HDToolModelessHost.ShowModeless(childForm, mainHwnd);
        }

        private void BtnMepQuantity_Click(object sender, EventArgs e) { OpenQuantity(false); }

        /// <summary>Thống Kê Ống Nước / Khối Lượng Ống Gió: mở trong ExternalEvent vì form cũ (đường lui) cần tạo ExternalEvent trong API context.</summary>
        private void OpenQuantity(bool duct)
        {
            HDToolModelessHost.EnsureInitialized();
            HDToolModelessHost.Run(app =>
            {
                if (app.ActiveUIDocument != null) QuantityWebForm.Open(app.ActiveUIDocument, app.MainWindowHandle, duct);
            });
            _menu.Close();
        }

        private void BtnReloadTool_Click(object sender, EventArgs e)
        {
            try
            {
                UIApplication app = _uidoc.Application;
                IntPtr h = app.MainWindowHandle;
                _menu.Close();
                UpdateToolWebForm.Open(app, h, null);
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi mở cập nhật tool: " + ex.Message);
            }
        }

        private void BtnUpdateSheetList_Click(object sender, EventArgs e)
        {
            try
            {
                OpenFileDialog ofd = new OpenFileDialog();
                ofd.Title = "Chọn File Excel hoặc CSV Đã Đổi Tên Bản Vẽ";
                ofd.Filter = "Tất cả file bảng tính (*.xls;*.xlsx;*.csv)|*.xls;*.xlsx;*.csv|" +
                             "Excel 97-2003 / XML (*.xls)|*.xls|" +
                             "Excel Workbook (*.xlsx)|*.xlsx|" +
                             "File CSV chuẩn UTF-8 (*.csv)|*.csv|" +
                             "Tất cả các file (*.*)|*.*";
                ofd.FilterIndex = 1;
                ofd.RestoreDirectory = true;

                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    List<List<string>> rawRows = UpdateSheetListService.ReadRowsFromFile(ofd.FileName);
                    if (rawRows != null && rawRows.Count > 0)
                    {
                        List<SheetUpdateItem> items = UpdateSheetListService.MatchAndCompare(_doc, rawRows);
                        if (items.Count > 0)
                        {
                            OpenChildModeless(SheetSyncWebForm.Create(_doc, items, null));
                            return;
                        }
                        else
                        {
                            TaskDialog.Show("Thông Báo", "Không tìm thấy số hiệu bản vẽ nào trong file khớp với dự án Revit.");
                        }
                    }
                    else
                    {
                        TaskDialog.Show("Thông Báo", "File đã chọn không có dữ liệu bảng tính hợp lệ.");
                    }
                }
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Lỗi Cập Nhật", "Lỗi: " + ex.Message);
            }
            _menu.Close();
        }

        private void BtnSheetList_Click(object sender, EventArgs e)
        {
            try
            {
                HDToolModelessHost.EnsureInitialized();
                OpenChildModeless(SheetListWebForm.Create(_doc));
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HDTOOL", "Lỗi mở Danh mục bản vẽ: " + ex.Message);
            }
        }

        /// <summary>Căn Chỉnh Khung Nhìn, mở đúng thẻ (null = theo khung nhìn đang mở).</summary>
        private void OpenCrop(string tab)
        {
            try
            {
                IntPtr h = _uidoc.Application.MainWindowHandle;
                _menu.Close();
                CropAlignWebForm.Open(_uidoc, h, tab);
            }
            catch (Exception ex) { TaskDialog.Show("HDTOOL", "Lỗi mở Căn Chỉnh Khung Nhìn: " + ex.Message); }
        }
    }
}
