using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using Autodesk.Revit.UI;

namespace HDTool
{
    /// <summary>Add-in riêng HTOOL ART (HTOOLART.dll): tab Ribbon "HTOOL ART", độc lập với HDTOOL.dll.</summary>
    public class ArtApp : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                try { application.CreateRibbonTab(App.TabArt); } catch { }
                RibbonPanel p = null;
                foreach (RibbonPanel x in application.GetRibbonPanels(App.TabArt))
                    if (x.Name.Equals(App.PanelArtCuaKinh, StringComparison.OrdinalIgnoreCase)) { p = x; break; }
                if (p == null) p = application.CreateRibbonPanel(App.TabArt, App.PanelArtCuaKinh);

                PushButtonData d = new PushButtonData("cmdHToolArtGlassWall", "Dựng Cửa Kính\nMullion",
                    Assembly.GetExecutingAssembly().Location, "HDTool.GlassWallCommand");
                d.ToolTip = GlassWallTooltip;
                d.LargeImage = HDToolIcons.Ribbon("glasswall", 32);
                d.Image = HDToolIcons.Ribbon("glasswall", 16);
                p.AddItem(d);
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("HTOOL ART", "Lỗi khởi tạo Ribbon HTOOL ART: " + ex.Message);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication application) { return Result.Succeeded; }

        public const string GlassWallTooltip = "[HTOOL ART] Dựng cửa kính Mullion bằng Curtain Wall: nhập chiều dài, chiều cao, khoảng chia đố đứng / đố ngang (khoảng cách, số ô đều hoặc danh sách vị trí). Rê chuột trên mặt đứng xem trước, bấm vào ô để đặt cửa đi 1 cánh / 2 cánh (bấm phải chọn loại cửa, gộp 2 ô). Đặt bằng Pick 2 điểm trên mặt bằng hoặc chọn tường có sẵn (khoét vào tường).";
    }

    /// <summary>Hằng tên tab / panel dùng cho đường dẫn trên thanh trên (MacCrumb) trong HTOOLART.dll.</summary>
    internal static class App
    {
        public const string PanelXayDung = "Xây Dựng", PanelCoDien = "Cơ Điện", PanelTrinhBay = "Trình Bày Bản Vẽ", PanelHeThong = "Hệ Thống";
        public const string TabArt = "HTOOL ART", PanelArtCuaKinh = "Cửa & Vách Kính";
    }

    /// <summary>Bọc cửa sổ Revit làm Owner cho form modeless.</summary>
    public class RevitWindowWrapper : IWin32Window
    {
        private IntPtr _hwnd;
        public RevitWindowWrapper(IntPtr handle) { _hwnd = handle; }
        public IntPtr Handle { get { return _hwnd; } }
    }
}
