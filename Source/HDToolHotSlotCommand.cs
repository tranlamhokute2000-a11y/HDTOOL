using System;
using System.Linq;
using System.Reflection;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace HDTool
{
    /// <summary>
    /// Ô lệnh dự phòng cho nút MỚI thêm sau "Cập nhật Tool" (Hot Reload).
    /// Revit chỉ tìm lớp lệnh trong HDTOOL.dll nạp lúc khởi động; nút mới có lớp chưa có trong DLL cũ
    /// thì gắn vào ô này, ô đọc tên lớp thật (AppDomain data "HDTOOL_SLOT_n") rồi chạy bản Hot Reload.
    /// </summary>
    public static class HDToolHotSlots
    {
        public const int Count = 12;

        /// <summary>HDTOOL.dll do Revit nạp lúc khởi động (nạp từ file, có Location).</summary>
        public static Assembly StartupAssembly()
        {
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
            {
                try { return !a.IsDynamic && a.GetName().Name == "HDTOOL" && !string.IsNullOrEmpty(a.Location); }
                catch { return false; }
            });
        }

        /// <summary>Trả lớp lệnh Revit dùng được cho nút: lớp thật nếu DLL khởi động có, không thì 1 ô trống; null nếu không có ô.</summary>
        public static string ResolveClass(string commandClass)
        {
            Assembly st = StartupAssembly();
            if (st == null || st.GetType(commandClass) != null) return commandClass;
            for (int i = 1; i <= Count; i++)
            {
                string cls = "HDTool.HDToolHotSlot" + i + "Command";
                if (st.GetType(cls) == null) return null;
                object cur = AppDomain.CurrentDomain.GetData("HDTOOL_SLOT_" + i);
                if (cur == null || (string)cur == commandClass)
                {
                    AppDomain.CurrentDomain.SetData("HDTOOL_SLOT_" + i, commandClass);
                    return cls;
                }
            }
            return null;
        }

        internal static Result Run(int slot, ExternalCommandData data, ref string message, ElementSet elements)
        {
            string target = AppDomain.CurrentDomain.GetData("HDTOOL_SLOT_" + slot) as string;
            if (string.IsNullOrEmpty(target) || !ToolHotReloadManager.HasActiveHotReloadAssembly())
            {
                TaskDialog.Show("HDTOOL", "Nút này cần bản HDTOOL mới. Hãy tắt và mở lại Revit.");
                return Result.Cancelled;
            }
            return ToolHotReloadManager.ExecuteDynamicCommand(target, data, ref message, elements);
        }
    }

    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot1Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(1, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot2Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(2, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot3Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(3, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot4Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(4, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot5Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(5, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot6Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(6, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot7Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(7, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot8Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(8, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot9Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(9, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot10Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(10, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot11Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(11, d, ref m, e); } }
    [Transaction(TransactionMode.Manual)] public class HDToolHotSlot12Command : IExternalCommand { public Result Execute(ExternalCommandData d, ref string m, ElementSet e) { return HDToolHotSlots.Run(12, d, ref m, e); } }
}
