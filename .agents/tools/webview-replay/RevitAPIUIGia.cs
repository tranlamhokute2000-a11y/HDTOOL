// RevitAPIUI giả cho lượt "up": RevitAPIUI.dll thật không nạp được ngoài Revit, mà nạp nóng phải đọc kiểu lệnh Ribbon của HDTOOL.dll mới.
[assembly: System.Reflection.AssemblyVersion("24.3.10.0")]
namespace Autodesk.Revit.UI
{
    public enum Result { Succeeded = 0, Failed = -1, Cancelled = 1 }
    public enum ExternalEventRequest { Accepted, Pending, Denied, TimedOut }
    public class UIDocument { }
    public class UIApplication { public System.IntPtr MainWindowHandle { get { return System.IntPtr.Zero; } } }
    public class ExternalCommandData { public UIApplication Application { get { return null; } } }
    public interface IExternalCommand { Result Execute(ExternalCommandData c, ref string m, Autodesk.Revit.DB.ElementSet e); }
    public interface IExternalEventHandler { void Execute(UIApplication app); string GetName(); }
    public class ExternalEvent { public static ExternalEvent Create(IExternalEventHandler h) { return null; } public ExternalEventRequest Raise() { return ExternalEventRequest.Denied; } }
}
