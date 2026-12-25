// RevitAPIUI giả cho lượt "up": RevitAPIUI.dll thật không nạp được ngoài Revit, mà nạp nóng phải đọc kiểu lệnh Ribbon của HDTOOL.dll mới.
[assembly: System.Reflection.AssemblyVersion("24.3.10.0")]
namespace Autodesk.Revit.UI
{
    using System; using System.Collections.Generic; using System.Windows.Media;
    public enum Result { Succeeded = 0, Failed = -1, Cancelled = 1 }
    public enum ExternalEventRequest { Accepted, Pending, Denied, TimedOut }
    public class UIDocument { }
    // Ribbon giả: như Revit, tạo trùng tab hoặc hỏi tab chưa có đều báo lỗi
    public class UIApplication
    {
        public System.IntPtr MainWindowHandle { get { return System.IntPtr.Zero; } }
        public Dictionary<string, List<RibbonPanel>> Tabs = new Dictionary<string, List<RibbonPanel>>();
        public void CreateRibbonTab(string t) { if (Tabs.ContainsKey(t)) throw new ArgumentException("trung tab"); Tabs[t] = new List<RibbonPanel>(); }
        public RibbonPanel CreateRibbonPanel(string t, string n) { RibbonPanel p = new RibbonPanel { Name = n }; Tabs[t].Add(p); return p; }
        public List<RibbonPanel> GetRibbonPanels(string t) { if (!Tabs.ContainsKey(t)) throw new ArgumentException("chua co tab"); return new List<RibbonPanel>(Tabs[t]); }
    }
    public enum UITheme { Dark = 0, Light = 1 }
    public static class UIThemeManager { public static UITheme CurrentTheme { get { return UITheme.Light; } } }
    public class UIControlledApplication { }
    public interface IExternalApplication { Result OnStartup(UIControlledApplication a); Result OnShutdown(UIControlledApplication a); }
    public class RibbonItemData { public string Name { get; set; } public string ToolTip { get; set; } public ImageSource ToolTipImage { get; set; } }
    public class ButtonData : RibbonItemData { public ImageSource Image { get; set; } public ImageSource LargeImage { get; set; } }
    public class PushButtonData : ButtonData { public string Text, Cls; public string AssemblyName { get; set; } public PushButtonData(string n, string t, string a, string c) { Name = n; Text = t; AssemblyName = a; Cls = c; } }
    public class RibbonItem { public string Name { get; set; } public string ItemText { get; set; } public string ToolTip { get; set; } }
    public class RibbonButton : RibbonItem { public ImageSource Image { get; set; } public ImageSource LargeImage { get; set; } }
    public class PushButton : RibbonButton { public string AssemblyName { get; set; } public string ClassName { get; set; } }
    public class PulldownButton : RibbonButton { public IList<PushButton> GetItems() { return new List<PushButton>(); } }
    public class SplitButton : PulldownButton { }
    public class RibbonPanel
    {
        public string Name { get; set; } List<RibbonItem> items = new List<RibbonItem>();
        public IList<RibbonItem> GetItems() { return new List<RibbonItem>(items); }
        public RibbonItem AddItem(RibbonItemData d) { PushButtonData b = (PushButtonData)d; PushButton r = new PushButton { Name = b.Name, ItemText = b.Text, ToolTip = b.ToolTip, AssemblyName = b.AssemblyName, ClassName = b.Cls, LargeImage = b.LargeImage, Image = b.Image }; items.Add(r); return r; }
    }
    public class ExternalCommandData { public UIApplication Application { get { return null; } } }
    public interface IExternalCommand { Result Execute(ExternalCommandData c, ref string m, Autodesk.Revit.DB.ElementSet e); }
    public interface IExternalEventHandler { void Execute(UIApplication app); string GetName(); }
    public class ExternalEvent { public static ExternalEvent Create(IExternalEventHandler h) { return null; } public ExternalEventRequest Raise() { return ExternalEventRequest.Denied; } }
}
